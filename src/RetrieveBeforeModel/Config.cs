using System.Text.Json;

namespace RetrieveBeforeModel;

sealed class Config
{
    public List<string> Roots { get; init; } = new();
    public int NeighborLines { get; init; } = 2;
    public int MaxPassages { get; init; } = 4;
    public int MaxChars { get; init; } = 4000;
    public int OutlineFiles { get; init; } = 80;
    public int OutlineChars { get; init; } = 4000;
    public string StateDir { get; init; } = "";

    public static Config Load()
    {
        var path = Environment.GetEnvironmentVariable("RETRIEVE_CONFIG");
        if (string.IsNullOrWhiteSpace(path))
        {
            var dir = AppContext.BaseDirectory;
            for (var i = 0; i < 4 && !string.IsNullOrEmpty(dir); i++)
            {
                var candidate = Path.Combine(dir, "retrieve.config.json");
                if (File.Exists(candidate))
                {
                    path = candidate;
                    break;
                }
                dir = Path.GetDirectoryName(dir);
            }
        }

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new Config
            {
                Roots = new List<string> { Directory.GetCurrentDirectory() },
                StateDir = Path.Combine(Directory.GetCurrentDirectory(), ".retrieve")
            };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var roots = new List<string>();
        if (root.TryGetProperty("roots", out var rootsEl) && rootsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in rootsEl.EnumerateArray())
            {
                var value = item.GetString();
                if (!string.IsNullOrWhiteSpace(value)) roots.Add(value);
            }
        }
        if (roots.Count == 0) roots.Add(Directory.GetCurrentDirectory());

        return new Config
        {
            Roots = roots,
            NeighborLines = ReadInt(root, "neighborLines", 2),
            MaxPassages = ReadInt(root, "maxPassages", 4),
            MaxChars = ReadInt(root, "maxChars", 4000),
            OutlineFiles = ReadInt(root, "outlineFiles", 80),
            OutlineChars = ReadInt(root, "outlineChars", 4000),
            StateDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, ".retrieve")
        };
    }

    static int ReadInt(JsonElement root, string name, int fallback)
    {
        if (root.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) && number > 0)
            return number;
        return fallback;
    }
}
