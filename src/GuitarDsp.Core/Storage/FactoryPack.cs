using System.Security.Cryptography;
using System.Text.Json;

namespace GuitarDsp.Core.Storage;

public sealed record FactoryAsset(string Kind, string File, string Name, string Author, string License,
    string SourceUrl, string DownloadUrl, string Sha256, int TestedSampleRate, int? TrainingSampleRate, string Notes,
    string OriginType = "community", ToneUse SuggestedUse = ToneUse.Unspecified, string? UsageNotes = null);
public sealed record FactoryPresetCollection(string Id, List<Preset> Presets);

public static class FactoryPack
{
    public static IReadOnlyList<FactoryAsset> Read(string directory)
    {
        var entries = JsonSerializer.Deserialize<FactoryAsset[]>(System.IO.File.ReadAllText(Path.Combine(directory, "manifest.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Pacote de timbres vazio.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries) {
            ToneUseGuide.Validate(entry.SuggestedUse);
            if (entry.Kind is not ("model" or "ir") || string.IsNullOrWhiteSpace(entry.Name) ||
                string.IsNullOrWhiteSpace(entry.Author) || string.IsNullOrWhiteSpace(entry.License) ||
                entry.OriginType is not ("community" or "cabinet-ir" or "digital-modeler" or "unspecified-source" or "tone-match" or "experimental") ||
                entry.Sha256 is not { Length: 64 } || !entry.Sha256.All(Uri.IsHexDigit) || !seen.Add(entry.File))
                throw new InvalidDataException("Manifesto do pacote de timbres inválido.");
            string path = Resolve(directory, entry);
            using var file = System.IO.File.OpenRead(path);
            if (!Convert.ToHexString(SHA256.HashData(file)).Equals(entry.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Arquivo do pacote alterado: " + entry.Name);
        }
        return entries;
    }
    public static FactoryPresetCollection? ReadPresets(string directory, string fileName = "presets.json")
    {
        if (Path.GetFileName(fileName) != fileName || !fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Caminho de presets inválido.");
        string path = Path.Combine(directory, fileName);
        if (!File.Exists(path)) return null;
        var collection = JsonSerializer.Deserialize<FactoryPresetCollection>(System.IO.File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Presets do pack inválidos.");
        if (string.IsNullOrWhiteSpace(collection.Id) || collection.Presets == null || collection.Presets.Count > 128 ||
            collection.Presets.Any(p => p == null || p.Tone == null || string.IsNullOrWhiteSpace(p.Name)) ||
            collection.Presets.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != collection.Presets.Count)
            throw new InvalidDataException("Presets do pack inválidos.");
        foreach(var preset in collection.Presets)preset.ValidateMetadata();
        return collection;
    }
    public static IReadOnlyList<FactoryPresetCollection> ReadPresetCollections(string directory)
    {
        var names = new[] { "presets.json" }.Concat(Directory.EnumerateFiles(directory, "presets-*.json")
            .Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal));
        var collections = names.Select(name => ReadPresets(directory, name)).OfType<FactoryPresetCollection>().ToArray();
        if (collections.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count() != collections.Length)
            throw new InvalidDataException("Identificadores de packs de presets repetidos.");
        return collections;
    }
    public static string Resolve(string directory, FactoryAsset entry)
    {
        var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(root, entry.File));
        if (Path.IsPathRooted(entry.File) || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetExtension(path).Equals(entry.Kind == "ir" ? ".wav" : ".nam", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Caminho inválido no pacote de timbres.");
        return path;
    }
}
