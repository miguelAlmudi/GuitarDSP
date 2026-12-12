namespace GuitarDsp.Core.Dsp;

// Five host biquads with fixed frequencies. Coefficients follow the RBJ audio EQ
// equations, independently implemented here. States are kept across blocks.
public sealed class ToneStack
{
    private readonly ToneFilter[] _filters;
    private readonly double _smooth;
    public ToneStack(int sampleRate, AmpSettings settings)
    {
        settings.Validate();
        if (sampleRate is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        _smooth = 1 - Math.Exp(-1.0 / (.015 * sampleRate));
        _filters = [new(sampleRate, 70, FilterShape.LowShelf), new(sampleRate, 120, FilterShape.LowShelf),
            new(sampleRate, 750, FilterShape.Peak), new(sampleRate, 2500, FilterShape.HighShelf),
            new(sampleRate, Math.Min(4200, sampleRate * .42), FilterShape.HighShelf)];
        SetInitial(settings);
    }
    private void SetInitial(AmpSettings settings)
    {
        _filters[0].SetInitial(settings.EqEnabled ? settings.DepthDb : 0);
        _filters[1].SetInitial(settings.EqEnabled ? settings.BassDb : 0);
        _filters[2].SetInitial(settings.EqEnabled ? settings.MidDb : 0);
        _filters[3].SetInitial(settings.EqEnabled ? settings.TrebleDb : 0);
        _filters[4].SetInitial(settings.EqEnabled ? settings.PresenceDb : 0);
    }
    public void Process(float[] audio, int count, AmpSettings settings, bool bypass = false)
    {
        if (count < 0 || count > audio.Length) throw new ArgumentOutOfRangeException(nameof(count));
        bool active = settings.EqEnabled && !bypass;
        _filters[0].Target = active ? settings.DepthDb : 0;
        _filters[1].Target = active ? settings.BassDb : 0;
        _filters[2].Target = active ? settings.MidDb : 0;
        _filters[3].Target = active ? settings.TrebleDb : 0;
        _filters[4].Target = active ? settings.PresenceDb : 0;
        for (int n = 0; n < count; n++) {
            // Absolute sample cadence, independent of caller block partitioning.
            foreach (var filter in _filters) filter.Advance(_smooth);
            float input = audio[n];
            double output = input;
            foreach (var filter in _filters) output = filter.Tick(output);
            audio[n] = bypass ? input : (float)output;
        }
    }
}

internal enum FilterShape { LowShelf, Peak, HighShelf }

internal sealed class ToneFilter
{
    private readonly FilterShape _shape;
    private readonly double _cos, _sin;
    private double _current, _last = double.NaN, _b0 = 1, _b1, _b2, _a1, _a2, _z1, _z2;
    private int _cadence;
    private bool _identity = true;
    public double Target { get; set; }
    public ToneFilter(int rate, double frequency, FilterShape shape)
    {
        _shape = shape;
        var omega = 2 * Math.PI * Math.Min(frequency, rate * .45) / rate;
        _cos = Math.Cos(omega); _sin = Math.Sin(omega);
    }
    public void SetInitial(double value) { _current = Target = value; Update(value); }
    public void Advance(double smoothing)
    {
        _current += smoothing * (Target - _current);
        if (Math.Abs(Target - _current) < .00001) _current = Target;
        if (++_cadence == 32) { _cadence = 0; Update(_current); }
    }
    private void Update(double db)
    {
        if (db == _last) return;
        _last = db;
        _identity = db == 0;
        if (_identity) { _z1 = _z2 = 0; return; }
        double a = Math.Pow(10, db / 40), alpha = _sin / 2 * Math.Sqrt(2), a0, b0, b1, b2, a1, a2;
        if (_shape == FilterShape.Peak) {
            alpha = _sin / (2 * .8);
            b0 = 1 + alpha * a; b1 = -2 * _cos; b2 = 1 - alpha * a;
            a0 = 1 + alpha / a; a1 = -2 * _cos; a2 = 1 - alpha / a;
        } else {
            double beta = 2 * Math.Sqrt(a) * alpha;
            if (_shape == FilterShape.LowShelf) {
                b0 = a * ((a + 1) - (a - 1) * _cos + beta);
                b1 = 2 * a * ((a - 1) - (a + 1) * _cos);
                b2 = a * ((a + 1) - (a - 1) * _cos - beta);
                a0 = (a + 1) + (a - 1) * _cos + beta;
                a1 = -2 * ((a - 1) + (a + 1) * _cos);
                a2 = (a + 1) + (a - 1) * _cos - beta;
            } else {
                b0 = a * ((a + 1) + (a - 1) * _cos + beta);
                b1 = -2 * a * ((a - 1) + (a + 1) * _cos);
                b2 = a * ((a + 1) + (a - 1) * _cos - beta);
                a0 = (a + 1) - (a - 1) * _cos + beta;
                a1 = 2 * ((a - 1) - (a + 1) * _cos);
                a2 = (a + 1) - (a - 1) * _cos - beta;
            }
        }
        _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0; _a1 = a1 / a0; _a2 = a2 / a0;
    }
    public double Tick(double sample)
    {
        if (_identity) return sample;
        double result = _b0 * sample + _z1;
        _z1 = _b1 * sample - _a1 * result + _z2;
        _z2 = _b2 * sample - _a2 * result;
        if (Math.Abs(_z1) < 1e-25) _z1 = 0;
        if (Math.Abs(_z2) < 1e-25) _z2 = 0;
        return result;
    }
}
