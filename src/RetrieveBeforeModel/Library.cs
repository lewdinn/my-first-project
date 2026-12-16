using System.Text;
using System.Text.Json;

namespace RetrieveBeforeModel;

sealed class Library
{
    public List<string> Sources { get; } = new();

    public static string Open(Config config, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "路径是空的。";
        var full = Path.GetFullPath(path.Trim().Trim('"'));
        if (!File.Exists(full) && !Directory.Exists(full)) return "找不到这个路径。";

        var library = Load(config);
        if (!library.Sources.Contains(full, StringComparer.OrdinalIgnoreCase))
            library.Sources.Add(full);
        library.Save(config);

        var body = new StringBuilder();
        var total = 0;
        var sent = 0;
        if (File.Exists(full))
        {
            var text = ReadFile(full, config.OpenMaxChars, out total, out var note);
            sent = text.Length;
            if (note.Length > 0) body.Append(note).Append('\n');
            body.Append(text);
        }
        else
        {
            var files = Searcher.TextFiles(full).OrderBy(item => item, StringComparer.OrdinalIgnoreCase).ToList();
            var remaining = new List<string>();
            foreach (var file in files)
            {
                var text = ReadFile(file, config.OpenMaxChars - sent, out var chars, out var note);
                total += chars;
                if (sent >= config.OpenMaxChars)
                {
                    remaining.Add(Path.GetRelativePath(full, file));
                    continue;
                }
                if (body.Length > 0) body.Append("\n\n");
                body.Append("--- ").Append(Path.GetRelativePath(full, file)).Append(" ---\n");
                if (note.Length > 0) body.Append(note).Append('\n');
                body.Append(text);
                sent += text.Length;
            }
            if (remaining.Count > 0)
            {
                body.Append("\n\n以下文件留在本地，后续用 search 查：\n");
                foreach (var item in remaining) body.Append(item).Append('\n');
            }
            if (files.Count == 0) body.Append("这个文件夹里没有可读的文本文件。");
        }

        var header = new StringBuilder();
        header.Append("已读取并记下路径：").Append(full).Append('\n');
        header.Append("正文约 ").Append(total).Append(" 字，这次交给模型 ").Append(sent).Append(" 字。\n\n");
        header.Append(body);
        header.Append("\n\n请根据上面的正文拆解、分析并优化，然后调用 save_plan。");
        header.Append("计划里写明：后续交给本地检索的问题、仍由模型完成的步骤、必须保留的原句。");
        header.Append("之后的提问先调用 search，不要再整份读取。本地检索只返回短段落。");
        return header.ToString().TrimEnd();
    }

    public static string SavePlan(Config config, string plan)
    {
        var text = plan.Trim();
        if (text.Length == 0) return "计划是空的。";
        if (text.Length > 100_000) text = text[..100_000];
        Directory.CreateDirectory(config.StateDir);
        File.WriteAllText(Path.Combine(config.StateDir, "plan.md"), text, Encoding.UTF8);
        return "已保存分工。之后的问题先调用 search。search 在已打开的文件和这份计划里查，只返回短段落。计划里交给模型的步骤再由模型完成。";
    }

    public static string ShowPlan(Config config)
    {
        var path = Path.Combine(config.StateDir, "plan.md");
        if (!File.Exists(path)) return "还没有计划。请先 open 文件或路径，读完后调用 save_plan。";
        return File.ReadAllText(path);
    }

    public static string Search(Config config, string query, string? root)
    {
        var library = Load(config);
        IReadOnlyList<string>? roots = null;
        if (!string.IsNullOrWhiteSpace(root)) roots = new[] { Path.GetFullPath(root.Trim().Trim('"')) };
        else if (library.Sources.Count > 0) roots = library.Sources;
        var extra = new List<string>();
        var plan = Path.Combine(config.StateDir, "plan.md");
        if (File.Exists(plan)) extra.Add(plan);
        return Searcher.Search(config, query, roots, extra);
    }

    static Library Load(Config config)
    {
        var library = new Library();
        var path = Path.Combine(config.StateDir, "state.json");
        if (!File.Exists(path)) return library;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (doc.RootElement.TryGetProperty("sources", out var sources) && sources.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in sources.EnumerateArray())
            {
                var value = item.GetString();
                if (!string.IsNullOrWhiteSpace(value)) library.Sources.Add(value);
            }
        }
        return library;
    }

    void Save(Config config)
    {
        Directory.CreateDirectory(config.StateDir);
        var json = JsonSerializer.Serialize(new { sources = Sources });
        File.WriteAllText(Path.Combine(config.StateDir, "state.json"), json, Encoding.UTF8);
    }

    static string ReadFile(string path, int budget, out int total, out string note)
    {
        note = "";
        total = 0;
        if (budget < 0) budget = 0;
        var info = new FileInfo(path);
        if (info.Length > 2_000_000)
        {
            note = "文件超过 2 MB，全文留在本地，用 search 查。";
            return "";
        }
        if (LooksBinary(path))
        {
            note = "这不是文本文件，没有交给模型。";
            return "";
        }
        string text;
        try { text = File.ReadAllText(path); }
        catch
        {
            note = "文件读不了，路径已记下。";
            return "";
        }
        total = text.Length;
        if (text.Length <= budget) return text;
        note = "这里是开头。其余留在本地，用 search 按编号、人名、报错或路径查。";
        if (budget == 0) return "";
        return text[..budget];
    }

    static bool LooksBinary(string path)
    {
        var buffer = new byte[4096];
        using var stream = File.OpenRead(path);
        var count = stream.Read(buffer, 0, buffer.Length);
        for (var i = 0; i < count; i++)
        {
            if (buffer[i] == 0) return true;
        }
        return false;
    }
}
