namespace GuitarDsp.Core.Dsp;

// Host tone shaping, not a declaration of controls embedded in a NAM snapshot.
public sealed record AmpSettings(bool EqEnabled = true, float BassDb = 0, float MidDb = 0,
    float TrebleDb = 0, float PresenceDb = 0, float DepthDb = 0,
    float VolumeDb = 0, float Bright = 0, float Sag = 0)
{
    public static readonly AmpSettings Default = new();
    public void Validate()
    {
        static bool Valid(float n, float min, float max) => float.IsFinite(n) && n >= min && n <= max;
        if (!Valid(BassDb, -12, 12) || !Valid(MidDb, -12, 12) || !Valid(TrebleDb, -12, 12) ||
            !Valid(PresenceDb, -9, 9) || !Valid(DepthDb, -9, 9) || !Valid(VolumeDb, -24, 12) ||
            !Valid(Bright, 0, 10) || !Valid(Sag, 0, 10))
            throw new InvalidDataException("Controles do amplificador fora dos limites.");
    }
}

public readonly record struct AmpControlSupport(bool Eq, bool Volume, bool Bright, bool Sag)
{
    // Capabilities of this host implementation; never inferred from brand names.
    public static AmpControlSupport For(bool builtInDrive, bool bypass, bool eqEnabled) =>
        new(!bypass && eqEnabled, !bypass, builtInDrive && !bypass, builtInDrive && !bypass);
}
