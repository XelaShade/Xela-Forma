using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace XelaForma;

internal static class PresetFile
{
    private const int MaxBytes = 16384;
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        MaxDepth = 4,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    private sealed record Document(string Format, int Version, Lengths Settings);

    public static string Encode(Lengths values) =>
        JsonSerializer.Serialize(new Document("XelaForma", 1, values.Safe()), Options);

    public static Lengths Decode(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 4 });
        var file = doc.RootElement.Deserialize<Document>(Options);
        if (file is not { Format: "XelaForma", Version: 1 } ||
            !doc.RootElement.TryGetProperty("Settings", out var data) ||
            !Complete(data) || file.Settings.Safe() != file.Settings)
            throw new InvalidDataException("Invalid or unsupported Xela Forma preset.");
        return file.Settings;
    }

    private static bool Complete(JsonElement data)
    {
        int count = 0;
        foreach (var field in data.EnumerateObject()) ++count;
        return count == 8;
    }

    public static Lengths Read(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > MaxBytes) throw new InvalidDataException("Preset too large.");
        using var reader = new StreamReader(input);
        return Decode(reader.ReadToEnd());
    }

    public static void Write(string path, Lengths values, bool replace)
    {
        if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a JSON file.");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, Encode(values));
            File.Move(temp, path, replace);
        }
        finally { File.Delete(temp); }
    }
}
