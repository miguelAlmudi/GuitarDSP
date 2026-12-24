using System.Security.Cryptography;
using System.Text.Json;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using NAudio.Wave;
using GuitarDsp.Core.Tuning;

namespace GuitarDsp.Core.Storage;

public sealed record LibraryItem(string FileName, string Name, string? Details = null,
    ToneUse SuggestedUse = ToneUse.Unspecified, bool IsCabinet = false)
{
    public string UsageLabel => IsCabinet && FileName.Length == 0 ? "" : (IsCabinet ? "Sug.: " : "") + ToneUseGuide.Label(SuggestedUse);
    public string DisplayName => UsageLabel.Length == 0 ? Name : $"[{UsageLabel}] {Name}";
    public string MenuDetails => $"{Name}\n{UsageLabel}\n{Details}" + (IsCabinet
        ? "\nSugestão de combinação. O IR não cria clean ou distorção por si só."
        : "\nIndicação de uso; o resultado depende do sinal de entrada e do Gain.");
    public override string ToString() => Name;
}
public sealed record Tone(string? Model = null, string? Ir = null, float GainDb = 0, float MasterDb = -18,
    bool AmpBypass = false, bool CabBypass = false, bool Muted = false, EffectSettings? Effects = null, AmpSettings? Amp = null,
    NoiseGateSettings? Gate = null, PedalSettings? Pedals = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public DspControls Controls => new(GainDb, MasterDb, AmpBypass, CabBypass, Muted, Effects, Amp, Gate, Pedals);
}
public sealed record Preset(string Name, Tone Tone,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ToneUse? Usage=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Notes=null)
{
    public override string ToString() => Name;
    public void ValidateMetadata()
    {
        if(Usage is {} use)ToneUseGuide.Validate(use);
        if(Notes?.Length>4000)throw new InvalidDataException("Notas do preset excedem o limite.");
    }
}
public sealed class AppState
{
    public int Version { get; set; } = 1;
    public Tone LastTone { get; set; } = new();
    public string? WetDeviceId {get;set;}
    public AudioSettings? LastAudio { get; set; }
    public string? LastPresetName { get; set; }
    public PresetFilterSettings? PresetFilters { get; set; }
    public List<Preset> Presets { get; set; } = [];
    public TunerPreferences? Tuner { get; set; }
    public PedalKeySettings? PedalKeys { get; set; }
    public List<string> InstalledPacks { get; set; } = [];
}

public sealed class LocalStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly Dictionary<string, string> _factoryDetails = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ToneUse> _factoryUses = new(StringComparer.OrdinalIgnoreCase);
    public string Root { get; }
    public string? LoadWarning { get; private set; }
    public LocalStore(string? root = null)
    {
        Root = root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GuitarDSP");
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Path.Combine(Root, "Models"));
        Directory.CreateDirectory(Path.Combine(Root, "IRs"));
    }
    private string Folder(bool cab) => Path.Combine(Root, cab ? "IRs" : "Models");
    public string Resolve(string fileName, bool cab)
    {
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.Contains(':') ||
            !Path.GetExtension(fileName).Equals(cab ? ".wav" : ".nam", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Referência de biblioteca inválida.");
        var path = Path.Combine(Folder(cab), fileName);
        if (!File.Exists(path)) throw new FileNotFoundException("Arquivo do preset ausente na biblioteca. Importe novamente.", path);
        return path;
    }
    public IReadOnlyList<LibraryItem> List(bool cab) => Directory.EnumerateFiles(Folder(cab), cab ? "*.wav" : "*.nam")
        .Select(p => new LibraryItem(Path.GetFileName(p), DisplayName(Path.GetFileNameWithoutExtension(p)),
            _factoryDetails.GetValueOrDefault(Path.GetFileName(p)), LibraryUse(Path.GetFileName(p)), cab))
        .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    private static string DisplayName(string name) => name.Length > 65 && name[64] == '-' ? name[65..] : name;

    private ToneUse LibraryUse(string fileName)
    {
        if (fileName == "GuitarDSP-Cab-Demo.wav") return ToneUseGuide.Versatile;
        if (_factoryUses.TryGetValue(fileName, out var use)) return use;
        if (fileName.Length <= 65 || fileName[64] != '-' || Path.GetFileName(fileName) != fileName ||
            !_factoryUses.TryGetValue(fileName[..64], out use)) return ToneUse.Unspecified;
        // Imported aliases carry a hash prefix. Verify actual bytes before inheriting curation.
        try {
            using var file = File.OpenRead(Path.Combine(Folder(Path.GetExtension(fileName).Equals(".wav",StringComparison.OrdinalIgnoreCase)), fileName));
            return Convert.ToHexString(SHA256.HashData(file)).Equals(fileName[..64],StringComparison.OrdinalIgnoreCase) ? use : ToneUse.Unspecified;
        } catch (IOException) { return ToneUse.Unspecified; }
        catch (UnauthorizedAccessException) { return ToneUse.Unspecified; }
    }
    public ToneUse PresetUse(Tone tone) => tone.AmpBypass ? ToneUse.Unspecified
        : tone.Model == null ? ToneUseGuide.Versatile : LibraryUse(tone.Model);
    public ToneUse ClassifyPreset(Preset preset)=>preset.Usage ?? PresetUse(preset.Tone);

    public LibraryItem Import(string source, bool cab)
    {
        if (!Path.GetExtension(source).Equals(cab ? ".wav" : ".nam", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(cab ? "Escolha um IR .wav." : "Escolha um modelo .nam.");
        var info = new FileInfo(source);
        if (info.Length < 1 || info.Length > (cab ? 4L : 64L) * 1024 * 1024)
            throw new InvalidDataException("Limite: 64 MB para NAM e 4 MB para IR.");
        var temporary = Path.Combine(Root, Guid.NewGuid() + (cab ? ".wav" : ".nam"));
        try {
            File.Copy(source, temporary);
            if (cab) {
                using var wav = new WaveFileReader(temporary);
                if (wav.WaveFormat.Channels is < 1 or > 2 || wav.TotalTime.TotalSeconds > 1)
                    throw new InvalidDataException("IR deve ser mono ou estéreo com até 1 segundo.");
            }
            using (var verified = NativeModel.Open(temporary, 0, DspChain.BlockSize, cab)) { }
            using var stream = File.OpenRead(temporary);
            string hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant(); stream.Close();
            var safeName = new string(Path.GetFileNameWithoutExtension(source).Where(c => !Path.GetInvalidFileNameChars().Contains(c)).Take(48).ToArray());
            if (safeName.Length == 0) safeName = "Importado";
            var fileName = hash + "-" + safeName + (cab ? ".wav" : ".nam");
            var existing = Directory.EnumerateFiles(Folder(cab), hash + "-*").FirstOrDefault();
            if (existing != null) fileName = Path.GetFileName(existing);
            else File.Move(temporary, Path.Combine(Folder(cab), fileName));
            return new(fileName, DisplayName(Path.GetFileNameWithoutExtension(fileName)),
                _factoryDetails.GetValueOrDefault(fileName), LibraryUse(fileName), cab);
        } finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public void SeedCab(string source)
    {
        var target = Path.Combine(Folder(true), "GuitarDSP-Cab-Demo.wav");
        if (!File.Exists(target)) File.Copy(source, target);
    }
    public void SeedFactory(string directory)
    {
        foreach (var entry in FactoryPack.Read(directory)) {
            var name = entry.Sha256.ToLowerInvariant() + "-" + Path.GetFileName(entry.File);
            var target = Path.Combine(Folder(entry.Kind == "ir"), name);
            bool valid = false;
            if (File.Exists(target)) {
                using var current = File.OpenRead(target);
                valid = Convert.ToHexString(SHA256.HashData(current)).Equals(entry.Sha256, StringComparison.OrdinalIgnoreCase);
            }
            if (!valid) File.Copy(FactoryPack.Resolve(directory, entry), target, true);
            string origin = entry.OriginType switch {
                "experimental" => "EXPERIMENTAL · sintético, sem captura de hardware",
                "digital-modeler" => "Captura de MODELADOR DIGITAL, não do amp físico",
                "tone-match" => "IR de correspondência espectral · caixa não identificada",
                "unspecified-source" => "Origem não detalhada · não atesta hardware físico",
                "cabinet-ir" => "IR de caixa capturada", _ => "Modelo comunitário · não oficial"
            };
            _factoryDetails[name] = $"{entry.Author} · {entry.License}\n{origin}\nTestado em {entry.TestedSampleRate} Hz\n{entry.Notes}\n{entry.UsageNotes}\n{entry.SourceUrl}";
            _factoryUses[name] = _factoryUses[entry.Sha256] = entry.SuggestedUse;
        }
    }
    public int SeedFactoryPresets(AppState state, string directory)
    {
        var pending = FactoryPack.ReadPresetCollections(directory)
            .Where(c => !state.InstalledPacks.Contains(c.Id, StringComparer.Ordinal)).ToArray();
        // Validate the entire collection before changing personal state; never replace a name collision.
        foreach (var preset in pending.SelectMany(c => c.Presets)) {
            preset.ValidateMetadata();
            ValidateTone(preset.Tone);
            if (preset.Tone.Model != null) Resolve(preset.Tone.Model, false);
            if (preset.Tone.Ir != null) Resolve(preset.Tone.Ir, true);
        }
        var existing = state.Presets.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach (var collection in pending) {
            var added = collection.Presets.Where(p => existing.Add(p.Name)).ToArray();
            state.Presets.AddRange(added); state.InstalledPacks.Add(collection.Id); count += added.Length;
        }
        return count;
    }
    public AppState Load()
    {
        var path = Path.Combine(Root, "state.json");
        if (!File.Exists(path)) return new();
        try {
            var state = JsonSerializer.Deserialize<AppState>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("JSON vazio.");
            if (state.Version != 1 || state.LastTone == null || state.Presets == null ||
                state.Presets.Any(p => p == null || p.Tone == null || string.IsNullOrWhiteSpace(p.Name)))
                throw new InvalidDataException("Formato de estado inválido.");
            ValidateTone(state.LastTone);
            state.InstalledPacks ??= [];
            state.Tuner?.Validate();
            state.PedalKeys?.Validate();
            state.PresetFilters?.Validate();
            foreach (var p in state.Presets) { p.ValidateMetadata();ValidateTone(p.Tone); }
            return state;
        } catch (Exception ex) when (ex is JsonException or InvalidDataException) {
            File.Copy(path, path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"), true);
            LoadWarning = "Configuração inválida preservada em state.json.corrupt-*. Configuração padrão carregada.";
            return new();
        }
    }
    public static void ValidateTone(Tone tone)
    {
        tone.Effects?.Validate();
        tone.Amp?.Validate();
        tone.Gate?.Validate();
        tone.Pedals?.Validate();
        if (!float.IsFinite(tone.GainDb) || !float.IsFinite(tone.MasterDb) || tone.GainDb is < -24 or > 36 || tone.MasterDb is < -60 or > 6)
            throw new InvalidDataException("Ganho do preset fora dos limites.");
    }
    public void Save(AppState state)
    {
        state.Tuner?.Validate();
        state.PedalKeys?.Validate();
        state.PresetFilters?.Validate();
        ValidateTone(state.LastTone);
        foreach (var p in state.Presets) { p.ValidateMetadata();ValidateTone(p.Tone); }
        var path = Path.Combine(Root, "state.json"); var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(state, Json));
        if (File.Exists(path)) File.Copy(path, path + ".bak", true);
        File.Move(tmp, path, true);
    }
}
