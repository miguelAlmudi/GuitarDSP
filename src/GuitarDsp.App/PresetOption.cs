using GuitarDsp.Core.Storage;

namespace GuitarDsp.App;

// Presentation only: labels do not rename or alter serialized personal presets.
internal sealed record PresetOption(Preset Preset, ToneUse SuggestedUse)
{
    public string Name => Preset.Name;
    public string UsageLabel => ToneUseGuide.Label(SuggestedUse);
    public string DisplayName => $"[{UsageLabel}] {Name}";
    public string MenuDetails => $"{Name}\nUso sugerido: {UsageLabel}\nIndicação pelo modelo de AMP; Gain e sinal da guitarra mudam o resultado. O IR não determina a distorção.";
    public override string ToString() => Name;
}
