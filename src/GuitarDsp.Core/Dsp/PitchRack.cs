namespace GuitarDsp.Core.Dsp;

/// <summary>One transposition graph for tuning/up/drop. Fractional mixes expand to
/// at most four aligned voices; full-wet offsets combine into a single voice.</summary>
public sealed class PitchRack : IDisposable
{
    public const int Quantum=16;
    private readonly NativePitch _short,_long;
    private readonly int _shortLatency,_longLatency;
    private readonly bool _live;
    private readonly float[] _input=new float[Quantum],_shortOutput=new float[Quantum],_longOutput=new float[Quantum];
    private readonly float[] _offsets=new float[4],_weights=new float[4],_zero=new float[4];
    private Bend _up,_down,_tune;
    private readonly int _rate;
    private readonly float _fadeStep,_modeStep;
    private int _position;
    private float _wet,_longBlend;
    public float CurrentUp=>_up.Value;
    public float CurrentDrop=>_down.Value;
    public float CurrentTuning=>_tune.Value;
    public int BufferingSamples=>_wet>.0001f?(_longBlend>0?_longLatency:_shortLatency):0;
    public int ActiveVoices {get;private set;}
    public static int AnalysisSamples(int rate,bool precise)=>PowerOfTwo((precise?4096:2048)*rate/48000.0,512);
    public static int SynthesisSamples(int rate)=>PowerOfTwo(512*rate/48000.0,128);
    public static int ReportedBufferingSamples(int rate,bool precise,bool fastTuning=false,bool liveResponse=false)
    {
        int analysis=AnalysisSamples(rate,precise || liveResponse),synthesis=SynthesisSamples(rate);
        int anchor=liveResponse?Math.Min(7*analysis/8,analysis-synthesis/2):precise && fastTuning?Math.Min(3*analysis/4,analysis-synthesis/2):analysis/2;
        return analysis-anchor+synthesis/2-1+Quantum;
    }
    private static int PowerOfTwo(double value,int minimum){int n=minimum;while(n<value)n<<=1;return n;}
    public PitchRack(int rate,bool fastTuning=false,bool liveResponse=false)
    {
        if(rate is <8000 or >192000)throw new ArgumentOutOfRangeException(nameof(rate));
        _rate=rate;_live=liveResponse;_fadeStep=1f/(.012f*rate);_modeStep=1f/(.020f*rate);
        _short=liveResponse?NativePitch.OpenProfile(AnalysisSamples(rate,true),SynthesisSamples(rate),2):NativePitch.Open(AnalysisSamples(rate,false),SynthesisSamples(rate));
        try{_long=liveResponse?_short:NativePitch.Open(AnalysisSamples(rate,true),SynthesisSamples(rate),fastTuning);}catch{_short.Dispose();throw;}
        _shortLatency=_short.LatencySamples+Quantum;_longLatency=_long.LatencySamples+Quantum;
    }
    public void Process(float[] input,float[] output,int count,PitchSettings up,PitchSettings down,
        bool tuningEnabled,int tuningSemitones,bool upPressed,bool downPressed,float upAmount=1,float downAmount=1)
    {
        if(count<0 || count>input.Length || count>output.Length)throw new ArgumentOutOfRangeException(nameof(count));
        _up.Target(up.Enabled && upPressed?up.Semitones*upAmount:0,upAmount<1?6:up.RiseMs,up.FallMs,_rate);
        _down.Target(down.Enabled && downPressed?down.Semitones*downAmount:0,downAmount<1?6:down.RiseMs,down.FallMs,_rate);
        _tune.Target(tuningEnabled?tuningSemitones:0,40,40,_rate);
        for(int n=0;n<count;n++) {
            _up.Advance(up.Mix,_fadeStep);_down.Advance(down.Mix,_fadeStep);_tune.Advance(1,_fadeStep);
            float b=_tune.Value,u=_up.Value,d=_down.Value,uw=_up.Wet,dw=_down.Wet;
            bool needsPitch=(Math.Abs(b)>=.001f && (1-uw)*(1-dw)>.00001f) ||
                (Math.Abs(b+u)>=.001f && uw*(1-dw)>.00001f) ||
                (Math.Abs(b+d)>=.001f && (1-uw)*dw>.00001f) ||
                (Math.Abs(b+(u+d))>=.001f && uw*dw>.00001f);
            _wet=PitchPedal.Move(_wet,needsPitch?1:0,_fadeStep);
            _longBlend=PitchPedal.Move(_longBlend,Math.Abs(b)>=.001f?1:0,_modeStep);
            float dry=input[n];float processed=_live?_shortOutput[_position]:_shortOutput[_position]+_longBlend*(_longOutput[_position]-_shortOutput[_position]);
            _input[_position]=dry;
            output[n]=_wet==0?dry:dry+_wet*(processed-dry);
            if(++_position==Quantum) {
                _position=0;
                _offsets[0]=b;_offsets[1]=b+u;_offsets[2]=b+d;_offsets[3]=b+(u+d);
                _weights[0]=(1-uw)*(1-dw);_weights[1]=uw*(1-dw);_weights[2]=(1-uw)*dw;_weights[3]=uw*dw;
                // Keep independent voice histories during a return/mix transition.
                // Full-wet still uses one voice; merging temporarily equal partial
                // destinations here would cause a phase jump when a bend returns.
                ActiveVoices=0;for(int v=0;v<4;v++)if(_weights[v]>.00001f && Math.Abs(_offsets[v])>=.001f)ActiveVoices++;
                _short.ProcessVoices(_input,_shortOutput,Quantum,_offsets,_wet>0 && (_live || _longBlend<1)?_weights:_zero);
                if(!_live)_long.ProcessVoices(_input,_longOutput,Quantum,_offsets,_wet>0 && _longBlend>0?_weights:_zero);
            }
        }
    }
    private struct Bend
    {
        public float Value,Wet;
        private float _target,_step;
        private int _remaining;
        public void Target(float target,float rise,float fall,int rate)
        {
            if(target==_target)return;
            _target=target;_remaining=Math.Max(1,(int)Math.Round((target==0?fall:rise)*rate/1000));_step=(target-Value)/_remaining;
        }
        public void Advance(float mix,float fade)
        {
            if(_remaining>0){Value+=_step;if(--_remaining==0)Value=_target;}
            Wet=PitchPedal.Move(Wet,Math.Abs(Value)<.001f?0:mix,fade);
        }
    }
    public void Dispose(){if(!_live)_long.Dispose();_short.Dispose();}
}
