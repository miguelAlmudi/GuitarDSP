namespace GuitarDsp.Core.Tuning;

public sealed record TuningPreset(string Id, string Name, IReadOnlyList<int> Notes, bool PreferFlats = false)
{
    public override string ToString() => Notes.Count == 0 ? Name : Name + " · " + string.Join(" ", Notes.Select(n => TuningMath.NoteName(n, PreferFlats, false)));
}
public sealed record TunerPreferences(string TuningId = "standard", int ReferenceA4 = 440, bool MuteWhileTuning = true)
{
    public void Validate()
    {
        if (ReferenceA4 is < 430 or > 450 || !TuningCatalog.All.Any(x => x.Id == TuningId))
            throw new InvalidDataException("Configuração do afinador inválida.");
    }
}
public static class TuningCatalog
{
    private static TuningPreset Make(string id, string name, int[] notes, bool flats = false) => new(id, name, Array.AsReadOnly(notes), flats);
    // Lowest/thickest string first; scientific pitch notation, A4 = 440 by default.
    public static readonly IReadOnlyList<TuningPreset> All = Array.AsReadOnly(new[] {
        Make("standard", "Padrão — E standard", [40,45,50,55,59,64]),
        Make("drop-d", "Drop D", [38,45,50,55,59,64]),
        Make("drop-c-sharp", "Drop C#", [37,44,49,54,58,63]),
        Make("drop-c", "Drop C", [36,43,48,53,57,62]),
        Make("drop-b", "Drop B", [35,42,47,52,56,61]),
        Make("drop-a", "Drop A — 6 cordas", [33,40,45,50,54,59]),
        Make("e-flat", "Meio tom abaixo — Eb standard", [39,44,49,54,58,63], true),
        Make("d-standard", "Um tom abaixo — D standard", [38,43,48,53,57,62]),
        Make("c-standard", "C standard", [36,41,46,51,55,60]),
        Make("double-drop-d", "Double Drop D", [38,45,50,55,59,62]),
        Make("dadgad", "DADGAD", [38,45,50,55,57,62]),
        Make("open-g", "Open G", [38,43,50,55,59,62]),
        Make("open-d", "Open D", [38,45,50,54,57,62]),
        Make("seven-standard", "7 cordas — B standard", [35,40,45,50,55,59,64]),
        Make("seven-drop-a", "7 cordas — Drop A", [33,40,45,50,55,59,64]),
        Make("chromatic", "Cromático — nota mais próxima", [])
    });
    public static TuningPreset Get(string id) => All.First(x => x.Id == id);
}
public readonly record struct TuningTarget(int Midi, int StringNumber, double Frequency, double Cents);
public static class TuningMath
{
    private static readonly string[] Sharps = ["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"];
    private static readonly string[] Flats = ["C","Db","D","Eb","E","F","Gb","G","Ab","A","Bb","B"];
    public static double Frequency(int midi, double a4 = 440) => a4 * Math.Pow(2, (midi - 69) / 12.0);
    public static double Midi(double frequency, double a4 = 440) => 69 + 12 * Math.Log2(frequency / a4);
    public static string NoteName(int midi, bool flats = false, bool octave = true) =>
        (flats ? Flats : Sharps)[((midi % 12) + 12) % 12] + (octave ? (midi / 12 - 1).ToString() : "");
    public static TuningTarget Target(double frequency, TuningPreset tuning, int selectedStringIndex = -1, double a4 = 440)
    {
        if (!double.IsFinite(frequency) || frequency <= 0 || !double.IsFinite(a4) || a4 is < 430 or > 450)
            throw new ArgumentOutOfRangeException(nameof(frequency));
        double measured = Midi(frequency, a4); int index = selectedStringIndex;
        if (tuning.Notes.Count == 0) index = -1;
        else if (index < 0) {
            index = 0;
            for (int n = 1; n < tuning.Notes.Count; n++)
                if (Math.Abs(measured - tuning.Notes[n]) < Math.Abs(measured - tuning.Notes[index])) index = n;
        }
        if (index >= tuning.Notes.Count) throw new ArgumentOutOfRangeException(nameof(selectedStringIndex));
        int midi = index < 0 ? (int)Math.Round(measured) : tuning.Notes[index];
        return new(midi, index < 0 ? 0 : tuning.Notes.Count - index, Frequency(midi, a4), (measured - midi) * 100);
    }
}
