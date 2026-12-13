using System.Security.Cryptography;
using System.Text.Json;

namespace GuitarDsp.Core.Storage;

public sealed record FactoryAsset(string Kind, string File, string Name, string Author, string License,
    string SourceUrl, string DownloadUrl, string Sha256, int TestedSampleRate, int? TrainingSampleRate, string Notes,
    string OriginType = "community");
public sealed record FactoryPresetCollection(string Id, List<Preset> Presets);

public static class FactoryPack
{
    public static IReadOnlyList<FactoryAsset> Read(string directory)
    {
        var entries = JsonSerializer.Deserialize<FactoryAsset[]>(System.IO.File.ReadAllText(Path.Combine(directory, "manifest.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Pacote de timbres vazio.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries) {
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
    public static FactoryPresetCollection? ReadPresets(string directory)
    {
        string path = Path.Combine(directory, "presets.json");
        if (!File.Exists(path)) return null;
        var collection = JsonSerializer.Deserialize<FactoryPresetCollection>(System.IO.File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Presets do pack inválidos.");
        if (string.IsNullOrWhiteSpace(collection.Id) || collection.Presets == null || collection.Presets.Count > 128 ||
            collection.Presets.Any(p => p == null || p.Tone == null || string.IsNullOrWhiteSpace(p.Name)) ||
            collection.Presets.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != collection.Presets.Count)
            throw new InvalidDataException("Presets do pack inválidos.");
        return collection;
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
