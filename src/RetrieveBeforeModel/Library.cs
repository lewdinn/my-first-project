using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RetrieveBeforeModel;

static class Library
{
    static readonly Regex LineRange = new(@"^(.+):(\d+)-(\d+)$", RegexOptions.Compiled);

    public static string Survey(Config config, string path)
    {
        var roots = RootsFor(config, path);
        var sb = new StringBuilder();
        sb.Append("下面是本地目录，不是全文。请拆解、分析并优化分工，然后调用 assign。\n");
        sb.Append("local 每一行是一个检索词，或「相对路径:起始行-结束行」。model 只写必须由模型判断的步骤。\n");
        sb.Append("不要把全文要回来。\n\n");

        var listed = 0;
        var hidden = 0;
        foreach (var root in roots)
        {
            if (!Directory.Exists(root) && !File.Exists(root))
            {
                sb.Append("找不到路径：").Append(root).Append('\n');
                continue;
            }

            IEnumerable<string> files = File.Exists(root)
                ? new[] { root }
                : Searcher.TextFiles(root);
            var baseDir = File.Exists(root) ? Path.GetDirectoryName(root)! : root;
            foreach (var file in files)
            {
                if (listed >= config.OutlineFiles || sb.Length >= config.OutlineChars)
                {
                    hidden++;
                    continue;
                }
                var line = sb.Length;
                AppendOutline(sb, baseDir, file);
                if (sb.Length > config.OutlineChars && listed > 0)
                {
                    sb.Length = line;
                    hidden++;
                    continue;
                }
                listed++;
            }
        }

        if (listed == 0) sb.Append("这些路径里没有可读的文本文件。\n");
        if (hidden > 0) sb.Append("\n其余 ").Append(hidden).Append(" 个文件留在本地。需要时用 search，或在 assign 的 local 里写检索词。\n");
        Remember(config, roots);
        return sb.ToString().TrimEnd();
    }

    public static string Assign(Config config, string local, string model)
    {
        var localJobs = SplitJobs(local);
        var modelSteps = model.Trim();
        if (localJobs.Count == 0 && modelSteps.Length == 0) return "分工是空的。local 写本地要做的检索，model 写留给模型的步骤。";

        var plan = new StringBuilder();
        plan.Append("本地：\n");
        if (localJobs.Count == 0) plan.Append("（无）\n");
        foreach (var job in localJobs) plan.Append("- ").Append(job).Append('\n');
        plan.Append("\n模型：\n");
        plan.Append(modelSteps.Length == 0 ? "（无）" : modelSteps);
        Directory.CreateDirectory(config.StateDir);
        File.WriteAllText(Path.Combine(config.StateDir, "plan.md"), plan.ToString().TrimEnd() + "\n", Encoding.UTF8);

        var sb = new StringBuilder();
        sb.Append("已保存分工。本地结果如下，全文仍在本机。\n\n");
        var budget = config.MaxChars;
        if (localJobs.Count == 0) sb.Append("没有本地任务。\n");
        for (var i = 0; i < localJobs.Count; i++)
        {
            if (sb.Length >= budget) break;
            sb.Append("【本地 ").Append(i + 1).Append("】").Append(localJobs[i]).Append('\n');
            var result = RunLocal(config, localJobs[i]);
            if (sb.Length + result.Length > budget)
                result = result[..Math.Max(0, budget - sb.Length)];
            sb.Append(result).Append("\n\n");
        }

        sb.Append("留给模型的步骤：\n");
        sb.Append(modelSteps.Length == 0 ? "（无）" : modelSteps);
        sb.Append("\n\n只根据上面的短结果完成这些步骤。缺了哪一句，再调用 search，不要读取全文。");
        return sb.ToString().TrimEnd();
    }

    public static string ShowPlan(Config config)
    {
        var path = Path.Combine(config.StateDir, "plan.md");
        if (!File.Exists(path)) return "还没有分工。先调用 survey，再调用 assign。";
        return File.ReadAllText(path);
    }

    public static string Search(Config config, string query, string? root)
    {
        IReadOnlyList<string>? roots = string.IsNullOrWhiteSpace(root)
            ? ActiveRoots(config)
            : new[] { Path.GetFullPath(root.Trim().Trim('"')) };
        return Searcher.Search(config, query, roots);
    }

    static void Remember(Config config, List<string> roots)
    {
        Directory.CreateDirectory(config.StateDir);
        var json = JsonSerializer.Serialize(new { roots });
        File.WriteAllText(Path.Combine(config.StateDir, "state.json"), json, Encoding.UTF8);
    }

    static IReadOnlyList<string> ActiveRoots(Config config)
    {
        var path = Path.Combine(config.StateDir, "state.json");
        if (!File.Exists(path)) return config.Roots.Select(Path.GetFullPath).ToList();
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("roots", out var roots) || roots.ValueKind != JsonValueKind.Array)
                return config.Roots.Select(Path.GetFullPath).ToList();
            var saved = new List<string>();
            foreach (var item in roots.EnumerateArray())
            {
                var value = item.GetString();
                if (!string.IsNullOrWhiteSpace(value)) saved.Add(value);
            }
            return saved.Count > 0 ? saved : config.Roots.Select(Path.GetFullPath).ToList();
        }
        catch
        {
            return config.Roots.Select(Path.GetFullPath).ToList();
        }
    }

    static string RunLocal(Config config, string job)
    {
        var match = LineRange.Match(job.Trim());
        if (match.Success
            && int.TryParse(match.Groups[2].Value, out var start)
            && int.TryParse(match.Groups[3].Value, out var end))
            return ReadRange(config, match.Groups[1].Value.Trim(), start, end);
        return Searcher.Search(config, job, ActiveRoots(config));
    }

    static string ReadRange(Config config, string relative, int start, int end)
    {
        if (start < 1) start = 1;
        if (end < start) end = start;
        if (end - start > 80) end = start + 80;
        foreach (var root in ActiveRoots(config))
        {
            var full = Path.GetFullPath(Path.IsPathRooted(relative) ? relative : Path.Combine(root, relative));
            if (!File.Exists(full)) continue;
            string[] lines;
            try { lines = File.ReadAllLines(full); }
            catch { return "文件读不了。"; }
            var from = Math.Min(start, lines.Length);
            var to = Math.Min(end, lines.Length);
            if (from == 0) return "没有这些行。";
            var sb = new StringBuilder();
            sb.Append(relative.Replace('\\', '/')).Append(':').Append(from).Append('-').Append(to).Append('\n');
            for (var i = from - 1; i <= to - 1 && sb.Length < 1500; i++)
                sb.Append(lines[i]).Append('\n');
            return sb.ToString().TrimEnd();
        }
        return "找不到这个文件。用 search 按词查。";
    }

    static void AppendOutline(StringBuilder sb, string root, string file)
    {
        var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
        string? label = null;
        var chars = 0;
        try
        {
            var info = new FileInfo(file);
            if (info.Length > 2_000_000)
            {
                sb.Append(relative).Append(" | 超过 2 MB，全文留在本地\n");
                return;
            }
            foreach (var line in File.ReadLines(file))
            {
                chars += line.Length + 1;
                if (label == null && line.Trim().Length > 0)
                {
                    label = line.Trim();
                    if (label.Length > 80) label = label[..80];
                }
                if (label != null && chars > 4000) break;
            }
        }
        catch
        {
            sb.Append(relative).Append(" | 读不了\n");
            return;
        }

        sb.Append(relative).Append(" | ").Append(chars).Append(" 字");
        if (!string.IsNullOrWhiteSpace(label)) sb.Append(" | ").Append(label);
        sb.Append('\n');
    }

    static List<string> RootsFor(Config config, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return config.Roots.Select(Path.GetFullPath).ToList();
        return new List<string> { Path.GetFullPath(path.Trim().Trim('"')) };
    }

    static List<string> SplitJobs(string local)
    {
        var jobs = new List<string>();
        foreach (var part in local.Split(new[] { '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var job = part.Trim().TrimStart('-', ' ', '\t');
            if (job.Length > 0 && jobs.Count < 8) jobs.Add(job);
        }
        return jobs;
    }
}
