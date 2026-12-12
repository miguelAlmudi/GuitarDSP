using System.Diagnostics;
using System.Runtime.InteropServices;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Tuning;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace GuitarDsp.Core.Audio;

public sealed class WasapiEngine : IAsyncDisposable
{
    private readonly EventWaitHandle _stop = new(false, EventResetMode.ManualReset);
    private readonly TaskCompletionSource<EngineReport> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private DspControls _controls = new();
    private Thread? _thread;
    private float _inputPeak, _outputPeak;
    private long _underflows, _dropped, _discontinuities, _clipped;
    private int _queued;
    private double _worstDsp;
    private string? _fatalError;
    private readonly object _tunerSync = new();
    private LiveTuner? _tuner;
    private bool _tunerEnabled;
    public void SetTunerEnabled(bool enabled) { lock (_tunerSync) { _tunerEnabled = enabled; _tuner?.SetEnabled(enabled); } }
    public TunerReading? GetTunerReading() => Volatile.Read(ref _tuner)?.Reading;
    public string? TunerError => Volatile.Read(ref _tuner)?.Error;
    public string? FatalError => Volatile.Read(ref _fatalError);
    public void SetControls(DspControls value)
    {
        value.Effects?.Validate();
        value.Amp?.Validate();
        if (!float.IsFinite(value.GainDb) || !float.IsFinite(value.MasterDb) || value.GainDb is < -24 or > 36 || value.MasterDb is < -60 or > 6)
            throw new ArgumentOutOfRangeException(nameof(value));
        Volatile.Write(ref _controls, value);
    }
    public EngineStats GetStats() => new(Volatile.Read(ref _inputPeak), Volatile.Read(ref _outputPeak),
        Interlocked.Read(ref _underflows), Interlocked.Read(ref _dropped), Interlocked.Read(ref _discontinuities),
        Interlocked.Read(ref _clipped), Volatile.Read(ref _queued), Volatile.Read(ref _worstDsp));

    public static IReadOnlyList<DeviceChoice> Devices(DataFlow flow)
    {
        using var enumerator = new MMDeviceEnumerator();
        var result = new List<DeviceChoice>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active)) {
            using (device) {
                try {
                    using var client = device.CreateAudioClient(); var f = client.MixFormat;
                    result.Add(new(device.ID, device.FriendlyName, f.Channels, f.SampleRate));
                } catch { /* Unavailable endpoints do not hide usable endpoints. */ }
            }
        }
        return result;
    }

    public Task<EngineReport> StartAsync(AudioSettings settings, string? model, string? ir, DspControls controls)
    {
        if (_thread != null) throw new InvalidOperationException("Create a new engine for each session.");
        SetControls(controls);
        _thread = new Thread(() => Run(settings, model, ir)) { IsBackground = true, Name = "GuitarDSP WASAPI + DSP" };
        _thread.SetApartmentState(ApartmentState.MTA); _thread.Start();
        return _ready.Task;
    }

    private void Run(AudioSettings settings, string? model, string? ir)
    {
        IntPtr mmcss = IntPtr.Zero;
        try {
            using var enumerator = new MMDeviceEnumerator();
            using var inputDevice = enumerator.GetDevice(settings.InputId);
            using var outputDevice = enumerator.GetDevice(settings.OutputId);
            using var captureEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
            using var renderEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
            using var input = Endpoint.Open(inputDevice, captureEvent, settings.RequestedFrames);
            using var output = Endpoint.Open(outputDevice, renderEvent, settings.RequestedFrames);
            var inFormat = input.Format; var outFormat = output.Format;
            if (inFormat.SampleRate != outFormat.SampleRate)
                throw new InvalidOperationException($"Entrada: {inFormat.SampleRate} Hz; saída: {outFormat.SampleRate} Hz. Configure ambas com a mesma taxa nas propriedades de som do Windows.");
            if (settings.InputChannel < 0 || settings.InputChannel >= inFormat.Channels)
                throw new InvalidOperationException("Canal de entrada indisponível. Atualize os dispositivos.");
            if (outFormat.Channels > 8) throw new NotSupportedException("Este MVP suporta saída de até 8 canais; usa L/R nos dois primeiros.");
            var decoder = new SampleCodec(inFormat); var encoder = new SampleCodec(outFormat);
            using var chain = new DspChain(model, ir, inFormat.SampleRate, Volatile.Read(ref _controls));
            using var tuner = new LiveTuner(inFormat.SampleRate);
            lock (_tunerSync) { _tuner = tuner; tuner.SetEnabled(_tunerEnabled); }
            var queue = new MonoQueue(Math.Max(2048, 4 * Math.Max(input.Client.BufferSize, output.Client.BufferSize)));
            var block = new float[DspChain.BlockSize]; var left = new float[block.Length]; var right = new float[block.Length];
            var capture = input.Client.AudioCaptureClient; var render = output.Client.AudioRenderClient;
            var waits = new WaitHandle[] { _stop, captureEvent, renderEvent };
            mmcss = AvSetMmThreadCharacteristics("Pro Audio", out _);
            try {
                input.Client.Start(); output.Client.Start();
                _ready.TrySetResult(new(inFormat.SampleRate, input.Report, output.Report, chain.ModelNote));
                while (!_stop.WaitOne(0)) {
                    var signaled = WaitHandle.WaitAny(waits, 2000);
                    if (signaled == 0) break;
                    if (signaled == WaitHandle.WaitTimeout) throw new IOException("O driver parou de fornecer eventos de áudio. Reconecte a interface e reinicie.");
                    while (capture.GetNextPacketSize() > 0) {
                        var ptr = capture.GetBuffer(out var frames, out var flags);
                        try {
                            if ((flags & AudioClientBufferFlags.DataDiscontinuity) != 0) _discontinuities++;
                            unsafe {
                                bool silent = (flags & AudioClientBufferFlags.Silent) != 0;
                                var bytes = silent ? ReadOnlySpan<byte>.Empty : new ReadOnlySpan<byte>((void*)ptr, frames * inFormat.BlockAlign);
                                float peak = 0;
                                for (int n = 0; n < frames; n++) {
                                    var v = silent ? 0 : decoder.Read(bytes.Slice(n * inFormat.BlockAlign + settings.InputChannel * decoder.Bytes, decoder.Bytes));
                                    peak = Math.Max(peak, Math.Abs(v)); queue.Push(v); tuner.Push(v);
                                }
                                _inputPeak = Math.Max(peak, _inputPeak * .9f);
                            }
                        } finally { capture.ReleaseBuffer(frames); }
                    }
                    int available = output.Client.BufferSize - output.Client.CurrentPadding;
                    if (available > 0) {
                        using var lease = render.GetBufferLease(available, outFormat.BlockAlign);
                        var bytes = lease.Buffer; bytes.Clear();
                        float peak = 0;
                        for (int offset = 0; offset < available; offset += block.Length) {
                            int count = Math.Min(block.Length, available - offset);
                            for (int n = 0; n < count; n++) if (!queue.TryPop(out block[n])) _underflows++;
                            long started = Stopwatch.GetTimestamp();
                            chain.Process(block, left, right, count, Volatile.Read(ref _controls));
                            _worstDsp = Math.Max(_worstDsp, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                            for (int n = 0; n < count; n++) {
                                int at = (offset + n) * outFormat.BlockAlign;
                                encoder.Write(bytes.Slice(at, encoder.Bytes), outFormat.Channels == 1 ? (left[n] + right[n]) * .5f : left[n]);
                                if (outFormat.Channels > 1) encoder.Write(bytes.Slice(at + encoder.Bytes, encoder.Bytes), right[n]);
                                peak = Math.Max(peak, Math.Max(Math.Abs(left[n]), Math.Abs(right[n])));
                            }
                        }
                        lease.Release(); _outputPeak = Math.Max(peak, _outputPeak * .9f);
                    }
                    _dropped = queue.Dropped; _queued = queue.Count; _clipped = chain.Clipped;
                }
            } finally {
                try { output.Client.Stop(); } catch { }
                try { input.Client.Stop(); } catch { }
            }
        } catch (Exception ex) {
            Volatile.Write(ref _fatalError, $"{ex.Message} (0x{ex.HResult:X8})");
            _ready.TrySetException(ex);
        } finally {
            lock (_tunerSync) { _tuner = null; }
            if (mmcss != IntPtr.Zero) AvRevertMmThreadCharacteristics(mmcss);
            _finished.TrySetResult();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Set();
        if (_thread != null) await _finished.Task.ConfigureAwait(false);
        _stop.Dispose();
    }

    [DllImport("avrt.dll", CharSet = CharSet.Unicode)] private static extern IntPtr AvSetMmThreadCharacteristics(string taskName, out uint taskIndex);
    [DllImport("avrt.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);

    private sealed class Endpoint : IDisposable
    {
        public required AudioClient Client { get; init; }
        public required WaveFormat Format { get; init; }
        public required EndpointReport Report { get; init; }
        public static Endpoint Open(MMDevice device, EventWaitHandle signal, int requested)
        {
            AudioClient client = device.CreateAudioClient();
            try {
                var format = client.MixFormat; string? reason = null;
                string mode = "IAudioClient3 compartilhado", range = "não consultado"; int period = 0;
                try {
                    var p = client.GetSharedModeEnginePeriod(format);
                    range = $"mín {p.MinPeriodInFrames} / padrão {p.DefaultPeriodInFrames} / máx {p.MaxPeriodInFrames}; passo {p.FundamentalPeriodInFrames}";
                    var selected = PeriodSelection.Choose(p.MinPeriodInFrames, p.MaxPeriodInFrames, p.FundamentalPeriodInFrames, p.DefaultPeriodInFrames, requested);
                    client.InitializeSharedAudioStream(AudioClientStreamFlags.EventCallback, selected, format, Guid.Empty);
                    period = (int)selected;
                } catch (Exception ex) when (ex is not OutOfMemoryException) {
                    reason = $"{ex.Message} (0x{ex.HResult:X8})";
                    client.Dispose(); client = device.CreateAudioClient(); format = client.MixFormat;
                    // Zero duration asks Windows for its standard shared buffer; no made-up frame size.
                    client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.EventCallback, 0, 0, format, Guid.Empty);
                    mode = "WASAPI compartilhado padrão (fallback)";
                    period = (int)Math.Round(client.DefaultDevicePeriod * format.SampleRate / 10000000.0);
                }
                client.SetEventHandle(signal.SafeWaitHandle.DangerousGetHandle());
                var report = new EndpointReport($"{format.SampleRate} Hz · {format.Channels} ch · {format.BitsPerSample} bits {format.Encoding}",
                    mode, period, client.BufferSize, client.StreamLatency / 10000.0, reason, range);
                return new() { Client = client, Format = format, Report = report };
            } catch { client.Dispose(); throw; }
        }
        public void Dispose() => Client.Dispose();
    }
}
