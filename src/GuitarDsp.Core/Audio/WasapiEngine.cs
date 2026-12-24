using System.Diagnostics;
using System.Runtime.InteropServices;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Tuning;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace GuitarDsp.Core.Audio;

public sealed partial class WasapiEngine : IAsyncDisposable
{
    private readonly bool _useEventWakeups;
    // Timer-only mode is also useful for diagnosing a driver that fails to signal events.
    public WasapiEngine(bool useEventWakeups = true) => _useEventWakeups=useEventWakeups;
    private readonly EventWaitHandle _stop = new(false, EventResetMode.ManualReset);
    private readonly TaskCompletionSource<EngineReport> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private DspControls _controls = new();
    private GuitarDsp.Core.Looping.FourTrackLooper? _looper;
    public void SetLooper(GuitarDsp.Core.Looping.FourTrackLooper? looper)=>Volatile.Write(ref _looper,looper);
    private volatile WetSend? _send;
    public void SetSend(WetSend? send)=>_send=send;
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
    private double _clockAdjustment,_clockError;
    private int _activeEffects, _pitchWindowSamples, _wetQueued, _wetTarget;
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
        Volatile.Read(ref _worstServiceMs), Volatile.Read(ref _worstRenderMs), Volatile.Read(ref _firstRenderStarvationMs), Volatile.Read(ref _recentDspMs), Volatile.Read(ref _activeEffects), Volatile.Read(ref _pitchWindowSamples), Volatile.Read(ref _wetQueued), Volatile.Read(ref _wetTarget));

    public static IReadOnlyList<DeviceChoice> Devices(DataFlow flow)
    {
        using var enumerator = new MMDeviceEnumerator();
        var result = new List<DeviceChoice>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active)) {
            using (device) {
                try {
                    using var client = device.CreateAudioClient(); var f = client.MixFormat;
                    int min=0,def=0,max=0,step=0;
                    try { var p=client.GetSharedModeEnginePeriod(f);min=(int)p.MinPeriodInFrames;def=(int)p.DefaultPeriodInFrames;max=(int)p.MaxPeriodInFrames;step=(int)p.FundamentalPeriodInFrames; }
                    catch(Exception ex) when(ex is not OutOfMemoryException) { /* Optional capability query; fallback stays available. */ }
                    string? ReadProperty(PropertyKey key) { try { return device.Properties[key].Value?.ToString(); } catch { return null; } }
                    // Windows SDK functiondiscoverykeys_devpkey.h, PKEY_Device_ContainerId.
                    var container=ReadProperty(new PropertyKey(new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"),2));
                    result.Add(new(device.ID, device.FriendlyName, f.Channels, f.SampleRate,
                        ReadProperty(PropertyKeys.PKEY_DeviceInterface_FriendlyName),container,min,def,max,step));
                } catch { /* Unavailable endpoints do not hide usable endpoints. */ }
            }
        }
        return result;
    }

    public Task<EngineReport> StartAsync(AudioSettings settings, string? model, string? ir, DspControls controls)
    {
        if (_thread != null) throw new InvalidOperationException("Create a new engine for each session.");
        if (settings.SafetyBufferMs is < 0 or > 80) throw new ArgumentOutOfRangeException(nameof(settings), "Reserva do app deve estar entre 0 e 80 ms.");
        SetControls(controls with{LiveResponse=settings.LiveResponse});
        _thread = new Thread(() => Run(settings, model, ir)) { IsBackground = true, Name = "GuitarDSP WASAPI + DSP" };
        _thread.SetApartmentState(ApartmentState.MTA); _thread.Start();
        return _ready.Task;
    }

    private void Run(AudioSettings settings, string? model, string? ir)
    {
        IntPtr mmcss=IntPtr.Zero;uint previousFloatMode=0;bool floating=false,timerResolutionChanged=false;
        try {
            previousFloatMode=NativeModel.BeginAudioThread();floating=true;
            using var enumerator=new MMDeviceEnumerator();
            using var inputDevice=enumerator.GetDevice(settings.InputId);using var outputDevice=enumerator.GetDevice(settings.OutputId);
            using var captureEvent=new EventWaitHandle(false,EventResetMode.AutoReset);using var renderEvent=new EventWaitHandle(false,EventResetMode.AutoReset);
            using var input=Endpoint.Open(inputDevice,captureEvent,settings.RequestedFrames);using var output=Endpoint.Open(outputDevice,renderEvent,settings.RequestedFrames);
            var inFormat=input.Format;var outFormat=output.Format;
            if(settings.InputChannel<0 || settings.InputChannel>=inFormat.Channels)throw new InvalidOperationException("Canal de entrada indisponível. Atualize os dispositivos.");
            if(outFormat.Channels>8)throw new NotSupportedException("Este MVP suporta saída de até 8 canais; usa L/R nos dois primeiros.");
            var decoder=new SampleCodec(inFormat);var encoder=new SampleCodec(outFormat);
            int dspRate=48000;
            if(model!=null){using var probe=NativeModel.Open(model,0,DspChain.BlockSize,false);if(probe.ExpectedRate>0)dspRate=checked((int)Math.Round(probe.ExpectedRate));}
            var plan=DuplexBufferPlan.Create(inFormat.SampleRate,dspRate,outFormat.SampleRate,input.Report.PeriodFrames,output.Report.PeriodFrames,output.Client.BufferSize,settings.SafetyBufferMs);
            _captureTarget=plan.CaptureTargetFrames;_renderTarget=plan.RenderTargetFrames;_wetTarget=plan.WetTargetFrames;
            using var worker=new DspWorker(this,model,ir,inFormat.SampleRate,dspRate,outFormat.SampleRate,plan);worker.Start();
            using var tuner=new LiveTuner(inFormat.SampleRate);lock(_tunerSync){_tuner=tuner;tuner.SetEnabled(_tunerEnabled);}
            var guard=new RenderQueueGuard(outFormat.SampleRate,output.Report.PeriodFrames,output.Client.BufferSize,plan.RenderTargetFrames);
            int packet=Math.Min(output.Report.PeriodFrames,Math.Max(1,(int)Math.Floor((double)DspChain.BlockSize*outFormat.SampleRate/dspRate)));
            var left=new float[packet];var right=new float[packet];
            var capture=input.Client.AudioCaptureClient;var render=output.Client.AudioRenderClient;
            var waits=_useEventWakeups?new WaitHandle[]{_stop,captureEvent,renderEvent,worker.WetAvailable}:new WaitHandle[]{_stop,worker.WetAvailable};
            mmcss=AvSetMmThreadCharacteristics("Pro Audio",out _);
            string scheduling;
            if(mmcss!=IntPtr.Zero){bool high=AvSetMmThreadPriority(mmcss,1);scheduling=high?"I/O MMCSS Pro Audio / HIGH":"I/O MMCSS Pro Audio / padrão";}
            else {Thread.CurrentThread.Priority=ThreadPriority.Highest;scheduling=$"I/O prioridade alta (MMCSS indisponível: {Marshal.GetLastPInvokeError()})";}
            scheduling+="; "+worker.SchedulingNote+"; entrega de áudio separada do DSP";
            timerResolutionChanged=TimeBeginPeriod(1)==0;
            // Capture and prepare wet audio first; prime the render client with real
            // prepared frames before starting its clock, rather than queued startup silence.
            _renderedFrames=0;
            try {
                input.Client.Start();long started=Stopwatch.GetTimestamp();bool outputStarted=false;

                int poll=Math.Clamp((int)Math.Floor(500.0*Math.Min((double)input.Report.PeriodFrames/inFormat.SampleRate,(double)output.Report.PeriodFrames/outFormat.SampleRate)),1,5);
                long lastService=Stopwatch.GetTimestamp(),lastCapture=lastService,lastRender=lastService;
                bool audioStarted=false,empty=false;
                while(!_stop.WaitOne(0)){
                    double remaining=poll-Stopwatch.GetElapsedTime(lastService).TotalMilliseconds;
                    int timeout=remaining<=0?0:Math.Min(poll,(int)Math.Ceiling(remaining));int signaled=WaitHandle.WaitAny(waits,timeout);
                    if(signaled==0)break;
                    double gap=Stopwatch.GetElapsedTime(lastService).TotalMilliseconds;_worstServiceMs=Math.Max(_worstServiceMs,gap);guard.ObserveServiceGap(gap);lastService=Stopwatch.GetTimestamp();
                    if(signaled==WaitHandle.WaitTimeout)_timerPolls++;
                    bool captured=false;
                    while(capture.GetNextPacketSize()>0){
                        var ptr=capture.GetBuffer(out var frames,out var flags);
                        try {
                            if((flags&AudioClientBufferFlags.DataDiscontinuity)!=0)_discontinuities++;
                            unsafe {
                                bool silent=(flags&AudioClientBufferFlags.Silent)!=0;
                                var bytes=silent?ReadOnlySpan<byte>.Empty:new ReadOnlySpan<byte>((void*)ptr,frames*inFormat.BlockAlign);float peak=0;
                                for(int n=0;n<frames;n++){
                                    float v=silent?0:decoder.Read(bytes.Slice(n*inFormat.BlockAlign+settings.InputChannel*decoder.Bytes,decoder.Bytes));
                                    peak=Math.Max(peak,Math.Abs(v));worker.Input.TryPush(v);tuner.Push(v);
                                }
                                _inputPeak=Math.Max(peak,_inputPeak*.9f);
                            }
                        } finally {capture.ReleaseBuffer(frames);}
                        _capturedFrames+=frames;lastCapture=Stopwatch.GetTimestamp();captured=true;
                    }
                    if(captured)worker.Notify();
                    int padding=output.Client.CurrentPadding;
                    if(audioStarted && padding==0 && !empty){if(_renderStarvations==0)_firstRenderStarvationMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds;_renderStarvations++;guard.ObserveStarvation();}
                    empty=padding==0;
                    if(!audioStarted){
                        if(worker.Wet.Count<plan.InitialWetFrames){
                            if(Stopwatch.GetElapsedTime(lastCapture).TotalSeconds>10)throw new IOException("Entrada sem buffers durante a preparação.");
                            continue;
                        }
                        audioStarted=true;worker.BeginStreaming();
                    }
                    int budget=guard.FramesToWrite(padding);
                    while(budget>0){
                        int count=Math.Min(packet,budget);long workStarted=Stopwatch.GetTimestamp();
                        if(audioStarted){count=worker.Wet.Read(left,right,count);if(count==0)break;worker.Notify();}
                        else {Array.Clear(left,0,count);Array.Clear(right,0,count);}
                        // Optional nonblocking copy, before Windows mixes the separate loop output.
                        // Loops never feed back into their own recording or the NAM/CAB chain.
                        _send?.Push(left,right,count);
                        Volatile.Read(ref _looper)?.PushWet(left,right,count,outFormat.SampleRate);
                        if(outputStarted && output.Client.CurrentPadding==0 && !empty){
                            if(_renderStarvations==0)_firstRenderStarvationMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                            _renderStarvations++;empty=true;guard.ObserveStarvation();
                        }
                        using var lease=render.GetBufferLease(count,outFormat.BlockAlign);var bytes=lease.Buffer;bytes.Clear();float peak=0;
                        for(int n=0;n<count;n++){
                            float l=Math.Clamp(left[n],-.98f,.98f),r=Math.Clamp(right[n],-.98f,.98f);int at=n*outFormat.BlockAlign;
                            encoder.Write(bytes.Slice(at,encoder.Bytes),outFormat.Channels==1?(l+r)*.5f:l);
                            if(outFormat.Channels>1)encoder.Write(bytes.Slice(at+encoder.Bytes,encoder.Bytes),r);
                            peak=Math.Max(peak,Math.Max(Math.Abs(l),Math.Abs(r)));
                        }
                        lease.Release();_outputPeak=Math.Max(peak,_outputPeak*.9f);_renderedFrames+=count;lastRender=Stopwatch.GetTimestamp();budget-=count;
                        double work=Stopwatch.GetElapsedTime(workStarted).TotalMilliseconds;_worstRenderMs=Math.Max(_worstRenderMs,work);guard.ObserveWork(work);
                        padding=output.Client.CurrentPadding;if(padding>0)empty=false;
                    }
                    if(!outputStarted){output.Client.Start();outputStarted=true;started=Stopwatch.GetTimestamp();_ready.TrySetResult(new(dspRate,input.Report,output.Report,worker.ModelNote,inFormat.SampleRate,outFormat.SampleRate,settings.SafetyBufferMs,plan.CaptureTargetFrames,plan.RenderTargetFrames,scheduling,plan.WetTargetFrames));}
                    _outputPadding=padding;_renderTarget=guard.TargetFrames;_protectionIncreases=guard.ProtectionIncreases;_wetQueued=worker.Wet.Count;
                    // Sample total inventory on the I/O timeline, including the driver.
                    // Transfers from prepared audio into the driver must not look like
                    // clock drift merely because DSP woke in the middle of a refill.
                    double ratio=(double)inFormat.SampleRate/outFormat.SampleRate;
                    double inventory=worker.Input.WritePosition-worker.Wet.ReadPosition*ratio+Volatile.Read(ref _clockAdjustment)+padding*ratio;
                    Volatile.Write(ref _clockError,inventory-(plan.CaptureTargetFrames+plan.WetTargetFrames*ratio+guard.TargetFrames*ratio));
                    if(Stopwatch.GetElapsedTime(lastCapture).TotalSeconds>10)throw new IOException("Entrada sem buffers por 10 s. Confira a conexão USB.");
                    if(Stopwatch.GetElapsedTime(lastRender).TotalSeconds>10)throw new IOException("Saída sem buffers por 10 s. Confira o dispositivo.");
                }
            } finally {try{output.Client.Stop();}catch{}try{input.Client.Stop();}catch{}}
            if(FatalError!=null)_ready.TrySetException(new IOException(FatalError));
        } catch(Exception ex){Volatile.Write(ref _failureDetails,ex.ToString());Volatile.Write(ref _fatalError,$"{ex.Message} (0x{ex.HResult:X8})");_ready.TrySetException(ex);}
        finally {
            lock(_tunerSync){_tuner=null;}
            if(mmcss!=IntPtr.Zero)AvRevertMmThreadCharacteristics(mmcss);
            if(timerResolutionChanged)TimeEndPeriod(1);
            if(floating)NativeModel.EndAudioThread(previousFloatMode);
            if(!_ready.Task.IsCompleted)_ready.TrySetException(new OperationCanceledException("Monitor interrompido durante a preparação."));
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
                Tuning = (p.Tuning ?? DigitalTuningSettings.Default) with { Enabled=true },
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
