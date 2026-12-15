using System.Diagnostics;
using System.Runtime.InteropServices;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Tuning;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace GuitarDsp.Core.Audio;

public sealed class WasapiEngine : IAsyncDisposable
{
    private readonly bool _useEventWakeups;
    // Timer-only mode is also useful for diagnosing a driver that fails to signal events.
    public WasapiEngine(bool useEventWakeups = true) => _useEventWakeups = useEventWakeups;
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
    private string? _failureDetails;
    public string? FailureDetails => Volatile.Read(ref _failureDetails);
    private float _gateReduction;
    private double _driftPpm;
    private long _timerPolls;
    private double _dspLoad, _recentDspMs;
    private int _activeEffects, _pitchWindowSamples;
    private long _capturedFrames, _renderedFrames;
    private int _captureTarget, _renderTarget, _outputPadding, _protectionIncreases;
    private long _renderStarvations, _captureWaits;
    private double _worstServiceMs, _worstRenderMs, _firstRenderStarvationMs = -1;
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
        value.Gate?.Validate();
        value.Pedals?.Validate();
        if (!float.IsFinite(value.GainDb) || !float.IsFinite(value.MasterDb) || value.GainDb is < -24 or > 36 || value.MasterDb is < -60 or > 6)
            throw new ArgumentOutOfRangeException(nameof(value));
        Volatile.Write(ref _controls, value);
    }
    public EngineStats GetStats() => new(Volatile.Read(ref _inputPeak), Volatile.Read(ref _outputPeak),
        Interlocked.Read(ref _underflows), Interlocked.Read(ref _dropped), Interlocked.Read(ref _discontinuities),
        Interlocked.Read(ref _clipped), Volatile.Read(ref _queued), Volatile.Read(ref _worstDsp),
        Volatile.Read(ref _gateReduction), Volatile.Read(ref _driftPpm), Interlocked.Read(ref _timerPolls),
        Volatile.Read(ref _dspLoad), Interlocked.Read(ref _capturedFrames), Interlocked.Read(ref _renderedFrames),
        Volatile.Read(ref _captureTarget), Volatile.Read(ref _renderTarget), Volatile.Read(ref _outputPadding),
        Interlocked.Read(ref _renderStarvations), Interlocked.Read(ref _captureWaits), Volatile.Read(ref _protectionIncreases),
        Volatile.Read(ref _worstServiceMs), Volatile.Read(ref _worstRenderMs), Volatile.Read(ref _firstRenderStarvationMs), Volatile.Read(ref _recentDspMs), Volatile.Read(ref _activeEffects), Volatile.Read(ref _pitchWindowSamples));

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
        if (settings.SafetyBufferMs is < 0 or > 80) throw new ArgumentOutOfRangeException(nameof(settings), "Reserva do app deve estar entre 0 e 80 ms.");
        SetControls(controls);
        _thread = new Thread(() => Run(settings, model, ir)) { IsBackground = true, Name = "GuitarDSP WASAPI + DSP" };
        _thread.SetApartmentState(ApartmentState.MTA); _thread.Start();
        return _ready.Task;
    }

    private void Run(AudioSettings settings, string? model, string? ir)
    {
        IntPtr mmcss = IntPtr.Zero;
        uint previousFloatMode = 0; bool floatModeChanged = false;
        bool timerResolutionChanged = false;
        try {
            previousFloatMode = NativeModel.BeginAudioThread(); floatModeChanged = true;
            using var enumerator = new MMDeviceEnumerator();
            using var inputDevice = enumerator.GetDevice(settings.InputId);
            using var outputDevice = enumerator.GetDevice(settings.OutputId);
            using var captureEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
            using var renderEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
            using var input = Endpoint.Open(inputDevice, captureEvent, settings.RequestedFrames);
            using var output = Endpoint.Open(outputDevice, renderEvent, settings.RequestedFrames);
            var inFormat = input.Format; var outFormat = output.Format;
            if (settings.InputChannel < 0 || settings.InputChannel >= inFormat.Channels)
                throw new InvalidOperationException("Canal de entrada indisponível. Atualize os dispositivos.");
            if (outFormat.Channels > 8) throw new NotSupportedException("Este MVP suporta saída de até 8 canais; usa L/R nos dois primeiros.");
            var decoder = new SampleCodec(inFormat); var encoder = new SampleCodec(outFormat);
            // A model's declared rate takes priority over the endpoints. Legacy NAMs and the
            // built-in drive use 48 kHz, the rate at which the factory pack was validated.
            int dspRate = 48000;
            if (model != null) {
                using var probe = NativeModel.Open(model, 0, DspChain.BlockSize, false);
                if (probe.ExpectedRate > 0) dspRate = checked((int)Math.Round(probe.ExpectedRate));
            }
            WarmUpDsp(model, ir, dspRate, Volatile.Read(ref _controls));
            using var chain = new DspChain(model, ir, dspRate, Volatile.Read(ref _controls));
            using var tuner = new LiveTuner(inFormat.SampleRate);
            lock (_tunerSync) { _tuner = tuner; tuner.SetEnabled(_tunerEnabled); }
            var plan = AudioBufferPlan.Create(inFormat.SampleRate, dspRate, outFormat.SampleRate,
                input.Report.PeriodFrames, output.Report.PeriodFrames, output.Client.BufferSize, settings.SafetyBufferMs);
            int target = plan.CaptureTargetFrames;
            var renderGuard = new RenderQueueGuard(outFormat.SampleRate, output.Report.PeriodFrames, output.Client.BufferSize, plan.RenderTargetFrames);
            _captureTarget = target; _renderTarget = renderGuard.TargetFrames;
            var queue = new MonoQueue(Math.Max(4096, 8 * target));
            var pipeline = new AudioPipeline(queue, chain, inFormat.SampleRate, dspRate, outFormat.SampleRate, target, Volatile.Read(ref _controls));
            var preparedLeft = new float[output.Client.BufferSize]; var preparedRight = new float[output.Client.BufferSize];
            int renderPacketFrames = Math.Min(output.Report.PeriodFrames,
                Math.Max(1, (int)Math.Floor((double)DspChain.BlockSize * outFormat.SampleRate / dspRate)));
            var capture = input.Client.AudioCaptureClient; var render = output.Client.AudioRenderClient;
            var waits = _useEventWakeups ? new WaitHandle[] { _stop, captureEvent, renderEvent } : [_stop];
            mmcss = AvSetMmThreadCharacteristics("Pro Audio", out _);
            string scheduling;
            if (mmcss != IntPtr.Zero) {
                bool high = AvSetMmThreadPriority(mmcss, 1); // AVRT_PRIORITY_HIGH, per avrt.h
                scheduling = high ? "MMCSS Pro Audio / HIGH" : $"MMCSS Pro Audio / prioridade padrão (erro {Marshal.GetLastPInvokeError()})";
            } else {
                int error = Marshal.GetLastPInvokeError();
                Thread.CurrentThread.Priority = ThreadPriority.Highest;
                scheduling = $"MMCSS indisponível (erro {error}); prioridade alta apenas na thread de áudio";
            }
            timerResolutionChanged = TimeBeginPeriod(1) == 0;
            try {
                input.Client.Start(); output.Client.Start();
                long monitorStarted = Stopwatch.GetTimestamp();
                _ready.TrySetResult(new(dspRate, input.Report, output.Report, chain.ModelNote, inFormat.SampleRate, outFormat.SampleRate,
                    settings.SafetyBufferMs, target, renderGuard.TargetFrames, scheduling));
                // Events are a wake-up hint, not proof of device health. Poll on a bounded
                // timeout as well; silent capture packets still count as progress.
                int pollMs = Math.Clamp((int)Math.Floor(500.0 * Math.Min(
                    (double)input.Report.PeriodFrames / inFormat.SampleRate,
                    (double)output.Report.PeriodFrames / outFormat.SampleRate)), 1, 5);
                long lastCapture = Stopwatch.GetTimestamp(), lastRender = lastCapture;
                long lastService = lastCapture;
                bool audioStarted = false, renderEmpty = false;
                while (!_stop.WaitOne(0)) {
                    // Processing time belongs to the service interval. Sleeping a full poll
                    // period AFTER inference makes the timer-only path progressively late.
                    double remainingMs = pollMs - Stopwatch.GetElapsedTime(lastService).TotalMilliseconds;
                    int timeout = remainingMs <= 0 ? 0 : Math.Min(pollMs, (int)Math.Ceiling(remainingMs));
                    var signaled = WaitHandle.WaitAny(waits, timeout);
                    if (signaled == 0) break;
                    double serviceMs = Stopwatch.GetElapsedTime(lastService).TotalMilliseconds;
                    _worstServiceMs = Math.Max(_worstServiceMs, serviceMs);
                    renderGuard.ObserveServiceGap(serviceMs);
                    lastService = Stopwatch.GetTimestamp();
                    if (signaled == WaitHandle.WaitTimeout) _timerPolls++;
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
                        _capturedFrames += frames;
                        lastCapture = Stopwatch.GetTimestamp();
                    }
                    int padding = output.Client.CurrentPadding;
                    if (audioStarted && padding == 0 && !renderEmpty) {
                        if (_renderStarvations == 0) _firstRenderStarvationMs = Stopwatch.GetElapsedTime(monitorStarted).TotalMilliseconds;
                        _renderStarvations++; renderGuard.ObserveStarvation();
                    }
                    renderEmpty = padding == 0;
                    // Publish small packets promptly. A long catch-up must not hold the first
                    // packet behind all remaining NAM work, nor monopolize capture indefinitely.
                    int writeBudget = audioStarted ? renderGuard.FramesToWrite(padding) : output.Client.BufferSize - padding;
                    int clockFrames = writeBudget; bool clockUpdated = false;
                    while (writeBudget > 0) {
                        int available = Math.Min(writeBudget, renderPacketFrames);
                        // Compute before acquiring the WASAPI buffer; hand the prepared frames
                        // back promptly instead of holding the driver lease through NAM inference.
                        bool ready = pipeline.BeginRender(Volatile.Read(ref _controls), available, !clockUpdated, clockFrames);
                        if (!ready && pipeline.Primed) { _captureWaits++; break; }
                        if (ready) clockUpdated = true;
                        long renderStarted = Stopwatch.GetTimestamp();
                        for (int offset = 0; offset < available; offset++) pipeline.Read(out preparedLeft[offset], out preparedRight[offset]);
                        // Observe emptiness during DSP too; checking only after ReleaseBuffer
                        // would conceal a deadline missed while preparing this very packet.
                        if (audioStarted && output.Client.CurrentPadding == 0 && !renderEmpty) {
                            if (_renderStarvations == 0) _firstRenderStarvationMs = Stopwatch.GetElapsedTime(monitorStarted).TotalMilliseconds;
                            _renderStarvations++; renderEmpty = true; renderGuard.ObserveStarvation();
                        }
                        using var lease = render.GetBufferLease(available, outFormat.BlockAlign);
                        var bytes = lease.Buffer; bytes.Clear();
                        float peak = 0;
                        for (int offset = 0; offset < available; offset++) {
                            float left = preparedLeft[offset], right = preparedRight[offset];
                            int at = offset * outFormat.BlockAlign;
                            // The FIR converter may overshoot a bounded input; protect the final endpoint too.
                            left = Math.Clamp(left, -.98f, .98f); right = Math.Clamp(right, -.98f, .98f);
                            encoder.Write(bytes.Slice(at, encoder.Bytes), outFormat.Channels == 1 ? (left + right) * .5f : left);
                            if (outFormat.Channels > 1) encoder.Write(bytes.Slice(at + encoder.Bytes, encoder.Bytes), right);
                            peak = Math.Max(peak, Math.Max(Math.Abs(left), Math.Abs(right)));
                        }
                        lease.Release(); _outputPeak = Math.Max(peak, _outputPeak * .9f);
                        _renderedFrames += available;
                        lastRender = Stopwatch.GetTimestamp();
                        if (ready) {
                            audioStarted = true;
                            double workMs = Stopwatch.GetElapsedTime(renderStarted).TotalMilliseconds;
                            _worstRenderMs = Math.Max(_worstRenderMs, workMs);
                            renderGuard.ObserveWork(workMs);
                        }
                        writeBudget -= available;
                        padding = output.Client.CurrentPadding;
                        if (padding > 0) renderEmpty = false;
                    }
                    _outputPadding = padding; _renderTarget = renderGuard.TargetFrames;
                    _protectionIncreases = renderGuard.ProtectionIncreases;
                    _dropped = queue.Dropped; _queued = queue.Count; _clipped = chain.Clipped;
                    _underflows = pipeline.Underflows; _worstDsp = pipeline.WorstDspMs;
                    _gateReduction = chain.GateReductionDb; _driftPpm = pipeline.DriftPpm;
                    _dspLoad = pipeline.DspLoadPercent;
                    _recentDspMs = pipeline.RecentDspMs; _activeEffects = chain.ActiveEffects; _pitchWindowSamples = chain.PitchWindowSamples;
                    if (Stopwatch.GetElapsedTime(lastCapture).TotalSeconds > 10)
                        throw new IOException("Entrada sem entregar buffers por 10 s. Confira a conexão USB e reinicie o monitor.");
                    if (Stopwatch.GetElapsedTime(lastRender).TotalSeconds > 10)
                        throw new IOException("Saída sem consumir buffers por 10 s. Confira o dispositivo e reinicie o monitor.");
                }
            } finally {
                try { output.Client.Stop(); } catch { }
                try { input.Client.Stop(); } catch { }
            }
        } catch (Exception ex) {
            Volatile.Write(ref _failureDetails, ex.ToString());
            Volatile.Write(ref _fatalError, $"{ex.Message} (0x{ex.HResult:X8})");
            _ready.TrySetException(ex);
        } finally {
            lock (_tunerSync) { _tuner = null; }
            if (mmcss != IntPtr.Zero) AvRevertMmThreadCharacteristics(mmcss);
            if (timerResolutionChanged) TimeEndPeriod(1);
            if (floatModeChanged) NativeModel.EndAudioThread(previousFloatMode);
            _finished.TrySetResult();
        }
    }

    private static void WarmUpDsp(string? model, string? ir, int rate, DspControls controls)
    {
        // Exercise JIT/FFT/PInvoke paths before either stream starts. Throw this chain away:
        // synthetic warmup must not leave pedal tails, envelopes or model history in live audio.
        var p = controls.Pedals ?? PedalSettings.Default;
        var warm = controls with {
            Muted = true, AmpBypass = false, CabBypass = false, PitchActive = true, WahActive = true, DropActive = true,
            Effects = (controls.Effects ?? EffectSettings.Default) with { ChorusEnabled = true, DelayEnabled = true, ReverbEnabled = true },
            Pedals = p with {
                Pitch = (p.Pitch ?? PitchSettings.Default) with { Enabled = true },
                Drop = (p.Drop ?? PitchSettings.DropDefault) with { Enabled = true },
                Tuning = new DigitalTuningSettings(true),
                Wah = (p.Wah ?? WahSettings.Default) with { Enabled = true },
                Filter = (p.Filter ?? FilterSettings.Default) with { Enabled = true },
                Compressor = (p.Compressor ?? CompressorSettings.Default) with { Enabled = true },
                Modulation = (p.Modulation ?? ModulationSettings.Default) with { PhaserEnabled = true, TremoloEnabled = true }
            }
        };
        using var temporary = new DspChain(model, ir, rate, warm);
        var input = new float[DspChain.BlockSize]; var left = new float[DspChain.BlockSize]; var right = new float[DspChain.BlockSize];
        for (int n = 0; n < 64; n++) temporary.Process(input, left, right, DspChain.BlockSize, warm);
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Set();
        if (_thread != null) await _finished.Task.ConfigureAwait(false);
        _stop.Dispose();
    }

    [DllImport("avrt.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr AvSetMmThreadCharacteristics(string taskName, out uint taskIndex);
    [DllImport("avrt.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool AvSetMmThreadPriority(IntPtr handle, int priority);
    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] private static extern uint TimeBeginPeriod(uint period);
    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")] private static extern uint TimeEndPeriod(uint period);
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
