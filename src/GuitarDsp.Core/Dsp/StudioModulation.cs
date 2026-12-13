namespace GuitarDsp.Core.Dsp;

public sealed class StudioModulation(int sampleRate)
{
    private readonly float[] _left=new float[6],_right=new float[6];
    private float _mix,_tremDepth,_feedback,_lastL,_lastR,_aL,_aR;
    private double _phaserPhase,_tremPhase;
    private int _sample;
    public void Process(float[] left,float[] right,int count,ModulationSettings settings)
    {
        if(!settings.PhaserEnabled && !settings.TremoloEnabled && _mix==0 && _tremDepth==0)return;
        float smooth=1-MathF.Exp(-1f/(.02f*sampleRate));
        for(int n=0;n<count;n++) {
            _mix=PitchPedal.Move(_mix,settings.PhaserEnabled?settings.PhaserMix:0,1f/(.02f*sampleRate));
            _tremDepth=PitchPedal.Move(_tremDepth,settings.TremoloEnabled?settings.TremoloDepth:0,1f/(.02f*sampleRate));
            _feedback+=smooth*(settings.PhaserFeedback-_feedback);
            _phaserPhase+=settings.PhaserRateHz/sampleRate;_phaserPhase-=Math.Floor(_phaserPhase);
            _tremPhase+=settings.TremoloRateHz/sampleRate;_tremPhase-=Math.Floor(_tremPhase);
            if((_sample++&31)==0) {
                _aL=Coefficient((float)(350*Math.Pow(2,settings.PhaserDepth*(1+Math.Sin(2*Math.PI*_phaserPhase))*2)));
                _aR=Coefficient((float)(350*Math.Pow(2,settings.PhaserDepth*(1+Math.Sin(2*Math.PI*_phaserPhase+.6))*2)));
            }
            float l=left[n],r=right[n];
            _lastL=AllPass(l+_feedback*_lastL,_left,_aL);_lastR=AllPass(r+_feedback*_lastR,_right,_aR);
            l+=_mix*(_lastL*(1-_feedback)-l);r+=_mix*(_lastR*(1-_feedback)-r);
            float gainL=1-_tremDepth*.5f*(1+(float)Math.Sin(2*Math.PI*_tremPhase));
            float gainR=1-_tremDepth*.5f*(1+(float)Math.Sin(2*Math.PI*_tremPhase+settings.TremoloStereo*Math.PI));
            left[n]=l*gainL;right[n]=r*gainR;
        }
    }
    private float Coefficient(float frequency) { float g=MathF.Tan(MathF.PI*Math.Clamp(frequency,50,sampleRate*.35f)/sampleRate);return(1-g)/(1+g); }
    private static float AllPass(float x,float[] state,float a) {
        for(int i=0;i<state.Length;i++){float y=a*x+state[i];float next=x-a*y;state[i]=Math.Abs(next)<1e-20f?0:Math.Clamp(next,-8,8);x=y;}
        return Math.Clamp(x,-8,8);
    }
}
