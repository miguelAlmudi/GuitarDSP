namespace GuitarDsp.Core.Dsp;

/// <summary>Original envelope/LFO filters, formants, ring modulation and a simple monophonic synth.
/// Inspired by filter-pedal workflows, with no Line 6 algorithms or patches.</summary>
public sealed class FilterLab
{
    private readonly int _rate;
    private readonly StateFilter _first=new(),_second=new();
    private float _envelope,_mix,_mod,_frequency=700,_pitch=110,_dc;
    private int _sample,_crossingAge,_stepIndex;
    private bool _armed,_hasPitch;
    private double _phase,_carrier,_oscillator,_sub;
    private uint _random=0x7351c28f;
    private float _held;
    private FilterMode _mode;
    private static readonly float[] Steps=[.05f,.7f,.25f,1,.45f,.15f,.85f,.55f];
    public FilterLab(int sampleRate,FilterSettings settings) { _rate=sampleRate;_mode=settings.Mode; }
    public void Process(float[] audio,int count,FilterSettings settings,bool liveResponse=false)
    {
        if(!settings.Enabled && _mix==0)return;
        float attack=1-MathF.Exp(-1f/((liveResponse?.0005f:.002f)*_rate)),release=1-MathF.Exp(-1f/(.12f*_rate));
        float slew=1-MathF.Exp(-1f/((liveResponse?.002f:.008f)*_rate));
        for(int n=0;n<count;n++) {
            float dry=audio[n],level=Math.Abs(dry);
            _envelope+=(level>_envelope?attack:release)*(level-_envelope);
            float targetMix=settings.Enabled && settings.Mode==_mode?settings.Mix:0;
            _mix=PitchPedal.Move(_mix,targetMix,1f/(.012f*_rate));
            if(_mix==0 && _mode!=settings.Mode) { _mode=settings.Mode;_first.Clear();_second.Clear();_hasPitch=false; }
            _phase+=settings.SpeedHz/_rate;
            if(_phase>=1) { _phase-=1;_stepIndex=(_stepIndex+1)%Steps.Length;_random=unchecked(_random*1664525+1013904223);_held=(_random>>8)/16777215f; }
            float envelope=Math.Clamp(_envelope*settings.Sensitivity*8,0,1);
            float motion=_mode switch {
                FilterMode.EnvelopeUp => envelope,FilterMode.EnvelopeDown => -envelope,
                FilterMode.Step => Steps[_stepIndex],FilterMode.SampleHold=>_held,
                _ => (float)(.5+.5*Math.Sin(2*Math.PI*_phase))
            };
            _mod+=slew*(motion-_mod);
            float desired=(float)(settings.FrequencyHz*Math.Pow(2,_mod*settings.Depth*2.5));
            // One smoothed motion in live mode; the legacy path retains its second slew.
            _frequency=liveResponse?desired:_frequency+slew*(desired-_frequency);
            if((_sample++&31)==0) {
                float first=_mode==FilterMode.Vowel?settings.FrequencyHz/700*(350+600*_mod):_frequency;
                float second=settings.FrequencyHz/700*(2500-1500*_mod);
                _first.Set(first,settings.Resonance,_rate);_second.Set(second,settings.Resonance,_rate);
            }
            float wet;
            if(_mode==FilterMode.RingMod) {
                _carrier+=Math.Clamp(_frequency,30,8000)/_rate;_carrier-=Math.Floor(_carrier);
                wet=dry*(float)Math.Sin(2*Math.PI*_carrier);
            } else if(_mode==FilterMode.MonoSynth) {
                // Zero crossing with hysteresis: intentionally monophonic and experimental.
                _dc+=.002f*(dry-_dc);float high=dry-_dc;
                if(_crossingAge<_rate)_crossingAge++;
                if(high<-.15f*_envelope)_armed=true;
                if(liveResponse && _envelope<.0005f)_hasPitch=false;
                if(_armed && high>.15f*_envelope && _envelope>.0005f) {
                    if(_crossingAge>=_rate/1000 && _crossingAge<=_rate/45){
                        float estimate=(float)_rate/_crossingAge;
                        _pitch=liveResponse && !_hasPitch?estimate:_pitch+(liveResponse?.65f:.25f)*(estimate-_pitch);_hasPitch=true;
                    }
                    _crossingAge=0;_armed=false;
                }
                double dt=Math.Clamp(_pitch,45,1000)/_rate;
                _oscillator+=dt;_oscillator-=Math.Floor(_oscillator);_sub+=dt*.5;_sub-=Math.Floor(_sub);
                float saw=(float)(2*_oscillator-1-PolyBlep(_oscillator,dt));
                wet=_first.Low((saw*.65f+(float)Math.Sin(2*Math.PI*_sub)*.35f)*_envelope*1.5f);
            } else if(_mode==FilterMode.Vowel) wet=(_first.Band(dry)+_second.Band(dry))*.7f;
            else wet=_first.Band(dry);
            audio[n]=_mix==0?dry:dry+_mix*(wet-dry);
        }
    }
    private static double PolyBlep(double t,double dt)
    {
        if(t<dt){t/=dt;return 2*t-t*t-1;}if(t>1-dt){t=(t-1)/dt;return t*t+2*t+1;}return 0;
    }
    private sealed class StateFilter
    {
        private float _i1,_i2,_a1=1,_a2,_a3,_k=.5f;
        public void Set(float frequency,float q,int rate) {
            float g=MathF.Tan(MathF.PI*Math.Clamp(frequency,40,rate*.35f)/rate);_k=1/Math.Clamp(q,.5f,6);
            _a1=1/(1+g*(g+_k));_a2=g*_a1;_a3=g*_a2;
        }
        private (float low,float band) Tick(float input) {
            float v3=Math.Clamp(input,-8,8)-_i2,v1=_a1*_i1+_a2*v3,v2=_i2+_a2*_i1+_a3*v3;
            _i1=Bound(2*v1-_i1);_i2=Bound(2*v2-_i2);return(v2,v1*_k);
        }
        public float Band(float x)=>Tick(x).band;
        public float Low(float x)=>Tick(x).low*Math.Min(1,_k*1.2f);
        public void Clear()=>_i1=_i2=0;
        private static float Bound(float x)=>Math.Abs(x)<1e-20f?0:Math.Clamp(x,-16,16);
    }
}
