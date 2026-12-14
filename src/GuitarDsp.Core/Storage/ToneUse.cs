using System.Text.Json.Serialization;

namespace GuitarDsp.Core.Storage;

[Flags, JsonConverter(typeof(JsonStringEnumConverter<ToneUse>))]
public enum ToneUse { Unspecified = 0, Clean = 1, Overdrive = 2, Distortion = 4, Fuzz = 8 }

public static class ToneUseGuide
{
    public const ToneUse Versatile = ToneUse.Clean | ToneUse.Overdrive | ToneUse.Distortion;
    public static void Validate(ToneUse use)
    {
        if ((use & ~(Versatile | ToneUse.Fuzz)) != 0) throw new InvalidDataException("Classificação de timbre inválida.");
    }
    public static string Label(ToneUse use) => use switch {
        ToneUse.Unspecified => "Não classificado",
        ToneUse.Clean => "Clean",
        ToneUse.Overdrive => "Overdrive / Crunch",
        ToneUse.Distortion => "Distorção",
        ToneUse.Fuzz => "Fuzz",
        ToneUse.Clean | ToneUse.Overdrive => "Clean / Overdrive",
        ToneUse.Overdrive | ToneUse.Distortion => "Overdrive / Distorção",
        Versatile => "Versátil",
        _ => string.Join(" / ", new[] { ToneUse.Clean, ToneUse.Overdrive, ToneUse.Distortion, ToneUse.Fuzz }
            .Where(value => use.HasFlag(value)).Select(value => Label(value)))
    };
}
