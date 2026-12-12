namespace GuitarDsp.Core.Dsp;

public sealed record NoiseGateSettings(bool Enabled = false, float ThresholdDb = -55, float ReleaseMs = 150)
{
    public static readonly NoiseGateSettings Default = new();
    public void Validate()
    {
        if (!float.IsFinite(ThresholdDb) || ThresholdDb is < -90 or > -15 ||
            !float.IsFinite(ReleaseMs) || ReleaseMs is < 30 or > 1000)
            throw new InvalidDataException("Noise gate fora dos limites.");
    }
}

/// <summary>Dry sidechain peak envelope, 6 dB hysteresis, 40 ms hold, 1 ms opening ramp.
/// Applied after CAB and before time effects, preserving delay and reverb tails.</summary>
public sealed class NoiseGate(int sampleRate)
{
    private readonly float _envelopeDecay = MathF.Exp(-1f / (.01f * sampleRate));
    private readonly float _attack = 1 - MathF.Exp(-1f / (.001f * sampleRate));
    private readonly int _holdFrames = (int)(sampleRate * .04);
    private float _envelope, _gain = 1;
    private bool _open;
    private int _hold;
    public float ReductionDb => -20 * MathF.Log10(Math.Max(_gain, .000001f));

    public void Process(float[] dry, float[] left, float[] right, int count, NoiseGateSettings settings)
    {
        float threshold = MathF.Pow(10, settings.ThresholdDb / 20);
        float release = 1 - MathF.Exp(-1f / (settings.ReleaseMs * .001f * sampleRate));
        for (int n = 0; n < count; n++) {
            _envelope = Math.Max(Math.Abs(dry[n]), _envelope * _envelopeDecay);
            if (_envelope >= threshold) { _open = true; _hold = _holdFrames; }
            else if (_envelope < threshold * .501187f) {
                if (_hold > 0) _hold--; else _open = false;
            }
            // Disabled is exactly neutral; enabling starts with a soft release rather than a click.
            if (!settings.Enabled) _gain = 1;
            else _gain += (_open ? _attack : release) * ((_open ? 1 : 0) - _gain);
            if (_gain < 1e-8f) _gain = 0;
            left[n] *= _gain; right[n] *= _gain;
        }
    }
}
