using System.Runtime.InteropServices;
using GuitarDsp.Core.Dsp;

namespace GuitarDsp.Core.Audio;

public sealed partial class WasapiEngine
{
    private sealed class DspWorker : IDisposable
    {
        private readonly WasapiEngine _owner;
        private readonly string? _model,_ir;
        private readonly int _inputRate,_dspRate,_outputRate;
        private readonly DuplexBufferPlan _plan;
        private readonly Thread _thread;
        private readonly EventWaitHandle _wake=new(false,EventResetMode.AutoReset);
        private readonly ManualResetEvent _ready=new(false);
        private int _streaming;
        public readonly EventWaitHandle WetAvailable=new(false,EventResetMode.AutoReset);
        public readonly SpscAudioQueue Input,Wet;
        public string ModelNote {get;private set;}="";
        public string SchedulingNote {get;private set;}="";
        public DspWorker(WasapiEngine owner,string? model,string? ir,int inputRate,int dspRate,int outputRate,DuplexBufferPlan plan)
        {
            _owner=owner;_model=model;_ir=ir;_inputRate=inputRate;_dspRate=dspRate;_outputRate=outputRate;_plan=plan;
            Input=new(Math.Max(4096,8*plan.CaptureTargetFrames));Wet=new(Math.Max(4096,2*plan.InitialWetFrames));
            _thread=new Thread(Run){Name="GuitarDSP DSP producer",IsBackground=true};_thread.SetApartmentState(ApartmentState.MTA);
        }
        public void Start()
        {
            _thread.Start();
            if(!_ready.WaitOne(TimeSpan.FromSeconds(45)))throw new TimeoutException("DSP não iniciou em 45 s.");
            if(_owner.FatalError!=null)throw new IOException(_owner.FatalError);
        }
        public void Notify()=>_wake.Set();
        public void BeginStreaming(){Volatile.Write(ref _streaming,1);_wake.Set();}
        private void Run()
        {
            IntPtr mmcss=IntPtr.Zero;uint previous=0;bool floating=false;
            try {
                previous=NativeModel.BeginAudioThread();floating=true;
                WarmUpDsp(_model,_ir,_dspRate,Volatile.Read(ref _owner._controls));
                using var chain=new DspChain(_model,_ir,_dspRate,Volatile.Read(ref _owner._controls));ModelNote=chain.ModelNote;
                var pipeline=new AudioPipeline(Input,chain,_inputRate,_dspRate,_outputRate,_plan.CaptureTargetFrames,Volatile.Read(ref _owner._controls));
                int chunk=Math.Max(1,(int)Math.Floor((double)DspChain.BlockSize*_outputRate/_dspRate));
                var left=new float[chunk];var right=new float[chunk];
                mmcss=AvSetMmThreadCharacteristics("Audio",out _);
                if(mmcss!=IntPtr.Zero){bool high=AvSetMmThreadPriority(mmcss,1);SchedulingNote=high?"DSP MMCSS Audio / HIGH":$"DSP MMCSS Audio / padrão (erro {Marshal.GetLastPInvokeError()})";}
                else {int error=Marshal.GetLastPInvokeError();Thread.CurrentThread.Priority=ThreadPriority.AboveNormal;SchedulingNote=$"DSP acima do normal (MMCSS indisponível: {error})";}
                var waits=new WaitHandle[]{_owner._stop,_wake};_ready.Set();
                while(!_owner._stop.WaitOne(0)) {
                    int target=Volatile.Read(ref _streaming)==0?_plan.InitialWetFrames:_plan.WetTargetFrames;
                    int budget=Math.Max(0,target-Wet.Count),clockFrames=budget;bool clockUpdated=false;
                    while(budget>0 && !_owner._stop.WaitOne(0)) {
                        int count=Math.Min(chunk,budget);
                        var controls=Volatile.Read(ref _owner._controls);
                        if(!pipeline.BeginRender(controls,count,!clockUpdated && Volatile.Read(ref _streaming)!=0,clockFrames,
                            clockErrorOverride:Volatile.Read(ref _owner._clockError))) {Interlocked.Increment(ref _owner._captureWaits);break;}
                        clockUpdated=true;
                        for(int n=0;n<count;n++)pipeline.Read(out left[n],out right[n]);
                        // Publish one atomic inventory adjustment for the completed chunk.
                        // While computing the next chunk I/O treats its data as in flight,
                        // rather than briefly seeing samples disappear from both queues.
                        Volatile.Write(ref _owner._clockAdjustment,pipeline.BufferedInputFrames+
                            (Wet.WritePosition+count)*(double)_inputRate/_outputRate-Input.ReadPosition);
                        if(!Wet.TryWrite(left,right,count))throw new InvalidOperationException("Fila wet sem espaço reservado.");
                        budget-=count;WetAvailable.Set();
                    }
                    _owner._dropped=Input.Dropped;_owner._queued=Input.Count;
                    _owner._clipped=chain.Clipped;_owner._underflows=pipeline.Underflows;_owner._worstDsp=pipeline.WorstDspMs;
                    _owner._gateReduction=chain.GateReductionDb;_owner._driftPpm=pipeline.DriftPpm;_owner._dspLoad=pipeline.DspLoadPercent;
                    _owner._recentDspMs=pipeline.RecentDspMs;_owner._activeEffects=chain.ActiveEffects;_owner._pitchWindowSamples=chain.PitchWindowSamples;
                    _owner._wetQueued=Wet.Count;
                    // Events avoid continuous polling on the compute thread. Capture and
                    // output consumption both notify; no lost wake-up between check/wait.
                    if(WaitHandle.WaitAny(waits)==0)break;
                }
            } catch(Exception ex) {
                Volatile.Write(ref _owner._failureDetails,ex.ToString());Volatile.Write(ref _owner._fatalError,$"DSP: {ex.Message} (0x{ex.HResult:X8})");
                _owner._stop.Set();
            } finally {
                if(mmcss!=IntPtr.Zero)AvRevertMmThreadCharacteristics(mmcss);
                if(floating)NativeModel.EndAudioThread(previous);
                _ready.Set();WetAvailable.Set();
            }
        }
        public void Dispose()
        {
            _owner._stop.Set();_wake.Set();if(_thread.IsAlive)_thread.Join();
            WetAvailable.Dispose();_wake.Dispose();_ready.Dispose();
        }
    }
}
