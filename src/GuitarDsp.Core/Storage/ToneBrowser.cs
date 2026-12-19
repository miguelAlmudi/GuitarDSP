using System.Globalization;
using System.Text;

namespace GuitarDsp.Core.Storage;

public enum ToneItemKind { Amp, Cabinet, Preset }
public sealed record ToneBrowserEntry(string Key,string Name,ToneUse Use,ToneItemKind Kind,string Details,string Summary)
{
    public string SearchText { get; }=ToneBrowser.Normalize(Name+" "+Details+" "+Summary+" "+ToneUseGuide.Label(Use));
    public string CategoryLabel=>Kind==ToneItemKind.Cabinet && Key.Length==0?"Sem processamento de caixa":(Kind==ToneItemKind.Cabinet?"Sug.: ":"")+ToneUseGuide.Label(Use);
    public bool IsMatch=>Kind==ToneItemKind.Cabinet && Details.Contains("correspondência espectral",StringComparison.OrdinalIgnoreCase);
    // Illustrative layout from an explicit size in the display name, never a sound classification.
    public int CabinetSize=>Kind==ToneItemKind.Cabinet && Key.Length==0?0:Name.Contains("1x",StringComparison.OrdinalIgnoreCase)?1:Name.Contains("2x",StringComparison.OrdinalIgnoreCase)?2:4;
}
/// <summary>Presentation data only. No file reads, DSP handles or audio controls.</summary>
public static class ToneBrowser
{
    public static bool MatchesCategory(ToneBrowserEntry entry,PresetKinds category)
    {
        if(entry.Kind!=ToneItemKind.Cabinet)return (category & PresetFilterSettings.Kind(entry.Use))!=0;
        // IR categories describe suggested combinations, so a versatile IR can also
        // appear under clean/crunch/distortion. Presets keep their existing exclusive categories.
        return ((int)category & (int)entry.Use & 15)!=0 ||
            (category & PresetFilterSettings.Kind(entry.Use) & (PresetKinds.Multi|PresetKinds.Unclassified))!=0;
    }
    public static string Normalize(string value)
    {
        var result=new StringBuilder(value.Length);
        foreach(char c in value.Normalize(NormalizationForm.FormD))
            if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)result.Append(char.ToLowerInvariant(c));
        return result.ToString().Normalize(NormalizationForm.FormC);
    }
    public static IReadOnlyList<ToneBrowserEntry> Filter(IEnumerable<ToneBrowserEntry> entries,PresetKinds category,string query)
    {
        var words=Normalize(query).Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        return entries.Where(e=>MatchesCategory(e,category) && words.All(w=>e.SearchText.Contains(w,StringComparison.Ordinal))).ToArray();
    }
}
