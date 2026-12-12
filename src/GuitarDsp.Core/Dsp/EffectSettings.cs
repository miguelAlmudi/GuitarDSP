namespace GuitarDsp.Core.Dsp;

public sealed record EffectSettings(
    bool ChorusEnabled = false, float ChorusRateHz = .8f, float ChorusDepthMs = 3, float ChorusMix = .25f,
    bool DelayEnabled = false, float DelayTimeMs = 350, float DelayFeedback = .3f, float DelayMix = .22f,
    bool ReverbEnabled = false, float ReverbDecaySeconds = 1.8f, float ReverbMix = .18f)
{
    public static readonly EffectSettings Default = new();
    public void Validate()
    {
        static bool Valid(float v, float min, float max) => float.IsFinite(v) && v >= min && v <= max;
        if (!Valid(ChorusRateHz, .1f, 5) || !Valid(ChorusDepthMs, .1f, 8) || !Valid(ChorusMix, 0, .7f) ||
            !Valid(DelayTimeMs, 40, 1200) || !Valid(DelayFeedback, 0, .85f) || !Valid(DelayMix, 0, .7f) ||
            !Valid(ReverbDecaySeconds, .3f, 6) || !Valid(ReverbMix, 0, .7f))
            throw new InvalidDataException("Parâmetros de efeitos fora dos limites.");
    }
}
