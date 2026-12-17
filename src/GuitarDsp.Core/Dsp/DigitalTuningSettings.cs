using GuitarDsp.Core.Tuning;

namespace GuitarDsp.Core.Dsp;

public enum DigitalTuningResponse { Quality, Fast }
/// <summary>Uniform transposition of a mono mix; never attempts to isolate individual strings.
/// Response is chosen when the monitor starts, to avoid changing delay mid-note.</summary>
public sealed record DigitalTuningSettings(bool Enabled = false, string SourceId = "standard", string TargetId = "d-standard",
    DigitalTuningResponse Response = DigitalTuningResponse.Quality)
{
    public static readonly DigitalTuningSettings Default = new();
    [System.Text.Json.Serialization.JsonIgnore]
    public int Semitones => DigitalTuningCatalog.Interval(SourceId, TargetId);
    public void Validate() { _ = Semitones; if(!Enum.IsDefined(Response))throw new InvalidDataException("Resposta de afinação inválida."); }
}

public static class DigitalTuningCatalog
{
    public static IReadOnlyList<TuningPreset> Sources { get; } = Array.AsReadOnly(TuningCatalog.All.Where(t=>t.Notes.Count>0).ToArray());
    public static bool TryInterval(TuningPreset source, TuningPreset target, out int semitones)
    {
        semitones=0;
        if(source.Notes.Count==0 || source.Notes.Count!=target.Notes.Count)return false;
        int shift=target.Notes[0]-source.Notes[0];
        if(shift is < -24 or > 24)return false;
        for(int n=1;n<source.Notes.Count;n++)if(target.Notes[n]-source.Notes[n]!=shift)return false;
        semitones=shift;return true;
    }
    public static int Interval(string sourceId,string targetId)
    {
        TuningPreset? source=null,target=null;
        // Also used on control changes in the audio worker: no captured LINQ delegates.
        for(int n=0;n<Sources.Count;n++) {
            var item=Sources[n];if(item.Id==sourceId)source=item;if(item.Id==targetId)target=item;
        }
        if(source==null || target==null || !TryInterval(source,target,out int shift))
            throw new InvalidDataException("A entrada mono permite apenas transposição igual em todas as cordas. Escolha uma afinação compatível com a afinação física.");
        return shift;
    }
}
