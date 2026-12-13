namespace GuitarDsp.Core.Dsp;

public enum FilterMode { EnvelopeUp, EnvelopeDown, AutoWah, Step, Vowel, SampleHold, RingMod, MonoSynth }
public sealed record PitchSettings(bool Enabled = false, float Semitones = 12, float RiseMs = 180, float FallMs = 250, float Mix = 1)
{
    public static readonly PitchSettings Default = new();
    public void Validate()
    {
        if (!PedalSettings.Valid(Semitones,-24,24) || !PedalSettings.Valid(RiseMs,10,2000) ||
            !PedalSettings.Valid(FallMs,10,2000) || !PedalSettings.Valid(Mix,0,1)) throw new InvalidDataException("Pitch fora dos limites.");
    }
}
public sealed record FilterSettings(bool Enabled = false, FilterMode Mode = FilterMode.EnvelopeUp,
    float FrequencyHz = 700, float Resonance = 2, float SpeedHz = 2, float Sensitivity = 3, float Depth = .65f, float Mix = .8f)
{
    public static readonly FilterSettings Default = new();
    public void Validate()
    {
        if (!Enum.IsDefined(Mode) || !PedalSettings.Valid(FrequencyHz,100,6000) || !PedalSettings.Valid(Resonance,.5f,6) ||
            !PedalSettings.Valid(SpeedHz,.1f,8) || !PedalSettings.Valid(Sensitivity,.1f,10) || !PedalSettings.Valid(Depth,0,1) ||
            !PedalSettings.Valid(Mix,0,1)) throw new InvalidDataException("Filter Lab fora dos limites.");
    }
}
public sealed record CompressorSettings(bool Enabled = false, float ThresholdDb = -24, float Ratio = 3, float MakeupDb = 0)
{
    public static readonly CompressorSettings Default = new();
    public void Validate()
    {
        if (!PedalSettings.Valid(ThresholdDb,-50,-6) || !PedalSettings.Valid(Ratio,1,10) || !PedalSettings.Valid(MakeupDb,0,12))
            throw new InvalidDataException("Compressor fora dos limites.");
    }
}
public sealed record ModulationSettings(bool PhaserEnabled = false, float PhaserRateHz = .4f, float PhaserDepth = .7f,
    float PhaserMix = .5f, float PhaserFeedback = .2f, bool TremoloEnabled = false, float TremoloRateHz = 4,
    float TremoloDepth = .6f, float TremoloStereo = 0)
{
    public static readonly ModulationSettings Default = new();
    public void Validate()
    {
        if (!PedalSettings.Valid(PhaserRateHz,.1f,8) || !PedalSettings.Valid(PhaserDepth,0,1) || !PedalSettings.Valid(PhaserMix,0,1) ||
            !PedalSettings.Valid(PhaserFeedback,0,.75f) || !PedalSettings.Valid(TremoloRateHz,.1f,12) ||
            !PedalSettings.Valid(TremoloDepth,0,1) || !PedalSettings.Valid(TremoloStereo,0,1)) throw new InvalidDataException("Modulação fora dos limites.");
    }
}
public sealed record PedalSettings(PitchSettings? Pitch = null, FilterSettings? Filter = null, CompressorSettings? Compressor = null,
    ModulationSettings? Modulation = null, bool CabAfterEffects = false)
{
    public static readonly PedalSettings Default = new();
    internal static bool Valid(float v,float min,float max) => float.IsFinite(v) && v>=min && v<=max;
    public void Validate() { Pitch?.Validate(); Filter?.Validate(); Compressor?.Validate(); Modulation?.Validate(); }
}

public sealed record PedalKeySettings(string PitchKey = "Space", bool Toggle = false)
{
    public static IReadOnlyList<string> AllowedKeys { get; } = Array.AsReadOnly(new[]{"Space"}
        .Concat(Enumerable.Range(1,12).Select(n=>"F"+n)).Concat(Enumerable.Range('A',26).Select(n=>((char)n).ToString())).ToArray());
    public void Validate() { if (!AllowedKeys.Contains(PitchKey,StringComparer.Ordinal)) throw new InvalidDataException("Tecla do pitch inválida."); }
}
