namespace GuitarDsp.Core.Dsp;

// Original drive, with an optional pre-distortion bright shelf and a simple
// envelope-based sag effect. These controls belong to this algorithm only.
public sealed class BasicDrive
{
    private readonly ToneFilter _bright;
    private readonly double _smoothing, _attack, _release;
    private double _envelope, _sag;
    public BasicDrive(int sampleRate, AmpSettings settings)
    {
        _bright = new(sampleRate, 2000, FilterShape.HighShelf);
        _bright.SetInitial(settings.Bright * .6);
        _sag = settings.Sag / 10;
        _smoothing = 1 - Math.Exp(-1.0 / (.015 * sampleRate));
        _attack = 1 - Math.Exp(-1.0 / (.02 * sampleRate));
        _release = 1 - Math.Exp(-1.0 / (.15 * sampleRate));
    }
    public void Process(float[] input, float[] output, int count, AmpSettings settings)
    {
        _bright.Target = settings.Bright * .6;
        for (int n = 0; n < count; n++) {
            _bright.Advance(_smoothing); float driven = (float)_bright.Tick(input[n]);
            double level = Math.Abs(driven);
            _envelope += (level > _envelope ? _attack : _release) * (level - _envelope);
            _sag += _smoothing * (settings.Sag / 10 - _sag);
            float reduction = (float)(1 / (1 + _sag * 2 * _envelope));
            output[n] = MathF.Tanh(driven * 8 * reduction) * .4f;
        }
    }
}
