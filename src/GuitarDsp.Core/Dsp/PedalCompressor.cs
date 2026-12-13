namespace GuitarDsp.Core.Dsp;

public sealed class PedalCompressor(int sampleRate)
{
    private float _envelope,_gain=1,_target=1;
    private int _cadence;
    private readonly float _attack=1-MathF.Exp(-1f/(.005f*sampleRate));
    private readonly float _release=1-MathF.Exp(-1f/(.1f*sampleRate));
    public void Process(float[] audio,int count,CompressorSettings settings)
    {
        for(int n=0;n<count;n++) {
            float level=Math.Abs(audio[n]);
            _envelope+=(level>_envelope?_attack:_release)*(level-_envelope);
            if((_cadence++&15)==0) {
                float db=20*MathF.Log10(Math.Max(_envelope,1e-10f));
                float reduction=Math.Max(0,db-settings.ThresholdDb)*(1-1/settings.Ratio);
                _target=settings.Enabled?MathF.Pow(10,(settings.MakeupDb-reduction)/20):1;
            }
            _gain+=(_target<_gain?_attack:_release)*(_target-_gain);
            if(Math.Abs(_gain-1)<1e-6f && !settings.Enabled)_gain=1;
            audio[n]*=_gain;
        }
    }
}
