namespace GuitarDsp.Core.Tuning;

public readonly record struct PitchEstimate(double Frequency, double Confidence, double Rms)
{
    public bool HasPitch => Frequency > 0;
}

// Original implementation of time-domain YIN (difference function + cumulative
// normalization and quadratic interpolation). Monophonic input, not chord analysis.
public sealed class PitchDetector
{
    public const int FrameSize = 2048;
    private readonly double _rate;
    private readonly int _minLag, _maxLag;
    private readonly double[] _normalized;
    public PitchDetector(double sampleRate)
    {
        if (!double.IsFinite(sampleRate) || sampleRate is < 4000 or > 16000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        _rate = sampleRate; _minLag = (int)(sampleRate / 1000); _maxLag = (int)Math.Ceiling(sampleRate / 45);
        _normalized = new double[_maxLag + 1];
    }
    public PitchEstimate Analyze(ReadOnlySpan<float> frame)
    {
        if (frame.Length != FrameSize) throw new ArgumentException("Pitch analysis requires a complete frame.");
        double sum = 0, sumSquares = 0;
        foreach (float sample in frame) { if (!float.IsFinite(sample)) return default; sum += sample; sumSquares += sample * (double)sample; }
        double rms = Math.Sqrt(Math.Max(0, sumSquares / frame.Length - Math.Pow(sum / frame.Length, 2)));
        if (rms < .0005) return new(0, 0, rms);
        int comparisonLength = FrameSize - _maxLag;
        double cumulative = 0; _normalized[0] = 1;
        for (int lag = 1; lag <= _maxLag; lag++) {
            double difference = 0;
            for (int n = 0; n < comparisonLength; n++) { double delta = frame[n] - frame[n + lag]; difference += delta * delta; }
            cumulative += difference;
            _normalized[lag] = cumulative > 1e-20 ? difference * lag / cumulative : 1;
        }
        int candidate = 0;
        for (int lag = _minLag; lag < _maxLag; lag++) {
            if (_normalized[lag] < .15) {
                while (lag + 1 < _maxLag && _normalized[lag + 1] < _normalized[lag]) lag++;
                candidate = lag; break;
            }
        }
        if (candidate == 0) return new(0, 0, rms);
        double value = candidate;
        if (candidate > 1 && candidate < _maxLag) {
            double l = _normalized[candidate-1], c = _normalized[candidate], r = _normalized[candidate+1];
            double denominator = 2 * (l - 2*c + r);
            if (Math.Abs(denominator) > 1e-20) value += Math.Clamp((l - r) / denominator, -.5, .5);
        }
        double frequency = _rate / value, confidence = Math.Clamp(1 - _normalized[candidate], 0, 1);
        return frequency is >= 45 and <= 1000 && confidence >= .8 ? new(frequency, confidence, rms) : new(0, confidence, rms);
    }
}
