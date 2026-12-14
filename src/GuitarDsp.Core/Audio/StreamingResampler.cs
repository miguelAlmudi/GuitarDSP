namespace GuitarDsp.Core.Audio;

public delegate void StereoFrameReader(out float left, out float right);

/// <summary>Pull-driven, bounded-memory, 64-tap Blackman windowed sinc converter.
/// The input reader must always supply a frame (silence on starvation). No end-of-file flushing.
/// Tables and history are allocated at construction; rate correction changes phase increment only.</summary>
public sealed class StreamingResampler
{
    private const int Taps = 64, Phases = 256, Half = Taps / 2;
    private readonly float[] _table = new float[(Phases + 1) * Taps];
    private readonly float[] _left = new float[Taps], _right = new float[Taps];
    private readonly StereoFrameReader _reader;
    private readonly double _ratio;
    private readonly bool _direct;
    private int _write, _needed = Half + 1;
    private double _phase, _correction;

    public StreamingResampler(int inputRate, int outputRate, StereoFrameReader reader, bool adaptive = false)
    {
        if (inputRate is < 8000 or > 192000 || outputRate is < 8000 or > 192000)
            throw new NotSupportedException("Taxas suportadas: 8 a 192 kHz.");
        _reader = reader; _ratio = (double)inputRate / outputRate;
        _direct = inputRate == outputRate && !adaptive;
        // Reserve room for +/- 0.2% clock tracking without rebuilding the filter in the audio loop.
        double cutoff = .94 * Math.Min(1, 1 / (_ratio * 1.002));
        for (int p = 0; p <= Phases; p++) {
            double sum = 0, fraction = (double)p / Phases;
            for (int k = 0; k < Taps; k++) {
                double x = k - Half + fraction;
                double sinc = Math.Abs(x) < 1e-12 ? cutoff : Math.Sin(Math.PI * cutoff * x) / (Math.PI * x);
                double window = .42 - .5 * Math.Cos(2 * Math.PI * k / (Taps - 1)) + .08 * Math.Cos(4 * Math.PI * k / (Taps - 1));
                _table[p * Taps + k] = (float)(sinc * window); sum += sinc * window;
            }
            for (int k = 0; k < Taps; k++) _table[p * Taps + k] /= (float)sum;
        }
    }

    public void SetClockCorrection(double fraction) => _correction = Math.Clamp(fraction, -.002, .002);

    // Predict pulls without advancing filter/phase. Tiny tolerance covers accumulated floating-point rounding.
    public int RequiredSourceFrames(int outputFrames)
    {
        if (outputFrames < 0) throw new ArgumentOutOfRangeException(nameof(outputFrames));
        if (outputFrames == 0 || _direct) return outputFrames;
        return checked(_needed + (int)Math.Floor(_phase + (outputFrames - 1) * _ratio * (1 + _correction) + 1e-8));
    }

    public void Read(out float left, out float right)
    {
        if (_direct) { _reader(out left, out right); return; }
        for (int n = 0; n < _needed; n++) {
            _reader(out _left[_write], out _right[_write]); _write = (_write + 1) % Taps;
        }
        double tablePhase = _phase * Phases;
        int p = Math.Min(Phases - 1, (int)tablePhase); float blend = (float)(tablePhase - p);
        left = right = 0;
        int history = (_write + Taps - 1) % Taps;
        for (int k = 0; k < Taps; k++) {
            float a = _table[p * Taps + k];
            float weight = a + blend * (_table[(p + 1) * Taps + k] - a);
            left += _left[history] * weight; right += _right[history] * weight;
            history = (history + Taps - 1) % Taps;
        }
        _phase += _ratio * (1 + _correction);
        _needed = (int)_phase; _phase -= _needed;
    }
}
