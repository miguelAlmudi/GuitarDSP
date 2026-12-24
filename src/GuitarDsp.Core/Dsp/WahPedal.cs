namespace GuitarDsp.Core.Dsp;

/// <summary>Original keyboard-expression wah: log frequency sweep and TPT state-variable bandpass.
/// Not a component/circuit model of any commercial pedal. No lookahead or buffering.</summary>
public sealed class WahPedal
{
    private readonly int _rate;
    private readonly float _smooth,_mixStep;
    private float _position,_target,_step,_mix,_lowLog,_highLog,_q;
    private float _ic1,_ic2,_a1,_a2,_a3,_scale;
    private int _remaining,_cadence;
    public float CurrentPosition=>_position;
    public float CurrentFrequencyHz { get; private set; }
    public WahPedal(int sampleRate,WahSettings? initial=null)
    {
        if(sampleRate is <8000 or >192000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        var settings=initial ?? WahSettings.Default;settings.Validate();
        _rate=sampleRate;_smooth=1-MathF.Exp(-1f/(.008f*sampleRate));_mixStep=1f/(.005f*sampleRate);
        _lowLog=MathF.Log(settings.HeelHz);_highLog=MathF.Log(settings.ToeHz);_q=settings.Resonance;
        SetFilter();
    }
    public void Process(float[] audio,int count,WahSettings settings,bool pressed,float amount=1)
    {
        if(count<0 || count>audio.Length)throw new ArgumentOutOfRangeException(nameof(count));
        if(!settings.Enabled && _mix==0){_position=_target=_step=0;_remaining=0;_ic1=_ic2=0;return;}
        float target=settings.Enabled && pressed?amount:0;
        if(target!=_target){
            _target=target;_remaining=Math.Max(1,(int)Math.Round((target==1?settings.RiseMs:target>0?6:settings.FallMs)*_rate/1000));
            _step=(_target-_position)/_remaining;
        }
        float low=MathF.Log(settings.HeelHz),high=MathF.Log(settings.ToeHz);
        for(int n=0;n<count;n++){
            if(_remaining>0){_position=Math.Clamp(_position+_step,0,1);if(--_remaining==0)_position=_target;}
            _lowLog+=_smooth*(low-_lowLog);_highLog+=_smooth*(high-_highLog);_q+=_smooth*(settings.Resonance-_q);
            if((_cadence++&7)==0)SetFilter();
            float dry=audio[n],v3=Math.Clamp(dry,-8,8)-_ic2;
            float band=_a1*_ic1+_a2*v3,lowpass=_ic2+_a2*_ic1+_a3*v3;
            _ic1=State(2*band-_ic1);_ic2=State(2*lowpass-_ic2);
            // The resonant peak grows with sqrt(Q), giving expressive emphasis without full Q gain.
            float wet=band*_scale;
            float mixTarget=settings.Enabled && (pressed || _position>0)?settings.Mix:0;
            _mix=PitchPedal.Move(_mix,mixTarget,_mixStep);
            audio[n]=_mix==0?dry:dry+_mix*(wet-dry);
        }
    }
    private void SetFilter()
    {
        CurrentFrequencyHz=Math.Clamp(MathF.Exp(_lowLog+_position*(_highLog-_lowLog)),40,_rate*.35f);
        float g=MathF.Tan(MathF.PI*CurrentFrequencyHz/_rate),k=1/Math.Clamp(_q,1,8);
        _a1=1/(1+g*(g+k));_a2=g*_a1;_a3=g*_a2;_scale=MathF.Sqrt(k);
    }
    private static float State(float x)=>Math.Abs(x)<1e-20f?0:Math.Clamp(x,-32,32);
}
