using System.Text;
using System.Text.RegularExpressions;

namespace RetrieveBeforeModel;

static class Searcher
{
    static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "bin", "obj", "node_modules", ".vs", "dist", "build", "packages", ".retrieve"
    };

    static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".json", ".cs", ".py", ".js", ".ts", ".tsx", ".jsx", ".java",
        ".go", ".rs", ".html", ".css", ".xml", ".yml", ".yaml", ".csv", ".log",
        ".sql", ".cpp", ".c", ".h", ".hpp", ".rb", ".php", ".vue", ".mjs", ".toml",
        ".ini", ".ps1", ".sh", ".mdc"
    };

    static readonly HashSet<string> CodeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".py", ".js", ".ts", ".tsx", ".jsx", ".java", ".go", ".rs", ".cpp", ".c", ".h", ".hpp", ".rb", ".php"
    };

    static readonly string[] Particles = { "的", "了", "吗", "呢", "以及", "什么", "如何", "怎么", "请问", "多少", "是否", "这个", "那个", "一下" };

    public static string Search(Config config, string query, IReadOnlyList<string>? rootsOverride, IReadOnlyList<string>? extraFiles = null)
    {
        var terms = Terms(query);
        if (terms.Count == 0) return "查询是空的。";

        var roots = rootsOverride is { Count: > 0 } ? rootsOverride : config.Roots;
        var hits = new List<Hit>();
        foreach (var root in roots)
        {
            if (File.Exists(root))
            {
                Collect(root, Path.GetDirectoryName(root) ?? root, terms, config.NeighborLines, hits);
                continue;
            }
            if (!Directory.Exists(root)) continue;
            foreach (var file in Files(root))
                Collect(file, root, terms, config.NeighborLines, hits);
        }
        if (extraFiles != null)
        {
            foreach (var file in extraFiles)
            {
                if (!File.Exists(file)) continue;
                Collect(file, Path.GetDirectoryName(file) ?? file, terms, config.NeighborLines, hits);
            }
        }

        hits.Sort(static (a, b) =>
        {
            var byScore = b.Score.CompareTo(a.Score);
            return byScore != 0 ? byScore : a.Text.Length.CompareTo(b.Text.Length);
        });

        var chosen = new List<Hit>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenText = new HashSet<string>(StringComparer.Ordinal);
        var chars = 0;
        foreach (var hit in hits)
        {
            if (chosen.Count >= config.MaxPassages || chars >= config.MaxChars) break;
            if (!seen.Add(hit.Path + ":" + hit.Line)) continue;
            if (!seenText.Add(hit.Normalized)) continue;
            chosen.Add(hit);
            chars += hit.Text.Length;
        }

        AddLinked(roots, terms, chosen, config, seen, seenText);

        if (chosen.Count == 0) return "没有命中。换一个编号、人名或报错原文再查。";

        var sb = new StringBuilder();
        for (var i = 0; i < chosen.Count; i++)
        {
            if (sb.Length >= config.MaxChars) break;
            var hit = chosen[i];
            if (i > 0) sb.Append('\n');
            sb.Append('[').Append(i + 1).Append("] ").Append(hit.Path).Append(':').Append(hit.Line).Append('\n');
            sb.Append(hit.Text.Trim());
            sb.Append('\n');
        }
        return sb.ToString().TrimEnd();
    }

    static void AddLinked(IReadOnlyList<string> roots, List<string> terms, List<Hit> chosen, Config config, HashSet<string> seen, HashSet<string> seenText)
    {
        var extra = new List<string>();
        foreach (var hit in chosen.Take(2))
        {
            foreach (Match match in Regex.Matches(hit.Text, @"[A-Za-z]{1,12}-[A-Za-z0-9]+"))
                Consider(match.Value);
            foreach (Match match in Regex.Matches(hit.Text, @"(?:负责人为|负责人是|司机|护士长是)([\u4e00-\u9fff]{2,3})"))
                Consider(match.Groups[1].Value);
            if (extra.Count >= 3) break;
        }

        foreach (var term in extra)
        {
            if (chosen.Count >= config.MaxPassages) break;
            var linked = new List<Hit>();
            foreach (var root in roots)
            {
                if (File.Exists(root))
                {
                    Collect(root, Path.GetDirectoryName(root) ?? root, new List<string> { term }, config.NeighborLines, linked);
                    continue;
                }
                if (!Directory.Exists(root)) continue;
                foreach (var file in Files(root))
                    Collect(file, root, new List<string> { term }, config.NeighborLines, linked);
            }
            linked.Sort(static (a, b) => b.Score.CompareTo(a.Score));
            var best = linked.FirstOrDefault(hit => seen.Add(hit.Path + ":" + hit.Line) && seenText.Add(hit.Normalized));
            if (best != null) chosen.Add(best);
        }

        void Consider(string value)
        {
            if (extra.Count >= 3) return;
            if (value.Length < 2) return;
            if (terms.Any(term => term.Contains(value, StringComparison.OrdinalIgnoreCase) || value.Contains(term, StringComparison.OrdinalIgnoreCase)))
                return;
            if (extra.Contains(value, StringComparer.OrdinalIgnoreCase)) return;
            extra.Add(value);
        }
    }

    static void Collect(string file, string root, List<string> terms, int neighborLines, List<Hit> hits)
    {
        string[] lines;
        try
        {
            if (new FileInfo(file).Length > 2_000_000) return;
            lines = File.ReadAllLines(file);
        }
        catch
        {
            return;
        }

        var relative = Path.GetRelativePath(root, file);
        for (var i = 0; i < lines.Length; i++)
        {
            var score = Score(lines[i], terms);
            if (score == 0) continue;
            var text = Passage(lines, i, file, neighborLines, terms);
            if (text.Length > 1200) text = text[..1200];
            hits.Add(new Hit(relative.Replace('\\', '/'), i + 1, score, text, Normalize(lines[i])));
        }
    }

    static string Passage(string[] lines, int index, string file, int neighborLines, List<string> terms)
    {
        var ext = Path.GetExtension(file);
        if (CodeExtensions.Contains(ext))
        {
            var function = FunctionAround(lines, index);
            if (function != null) return function;
        }

        var line = lines[index];
        if (line.Length > 500)
        {
            var at = 0;
            foreach (var term in terms)
            {
                var found = line.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (found >= 0) { at = found; break; }
            }
            var start = Math.Max(0, at - 180);
            var len = Math.Min(line.Length - start, 420);
            return line.Substring(start, len);
        }

        var from = Math.Max(0, index - neighborLines);
        var to = Math.Min(lines.Length - 1, index + neighborLines);
        var sb = new StringBuilder();
        for (var i = from; i <= to; i++)
        {
            if (lines[i].Length > 400) continue;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(lines[i]);
        }
        return sb.Length == 0 ? line : sb.ToString();
    }

    static string? FunctionAround(string[] lines, int index)
    {
        var start = index;
        while (start > 0 && index - start < 40 && !lines[start].Contains('{') && !Regex.IsMatch(lines[start], @"^\s*(def |function |public |private |protected )"))
            start--;
        var depth = 0;
        var seenBrace = false;
        var end = start;
        for (var i = start; i < lines.Length && i - start < 80; i++)
        {
            foreach (var ch in lines[i])
            {
                if (ch == '{') { depth++; seenBrace = true; }
                else if (ch == '}') depth--;
            }
            end = i;
            if (seenBrace && depth <= 0) break;
        }
        if (!seenBrace || end - start > 80) return null;
        return string.Join('\n', lines.Skip(start).Take(end - start + 1));
    }

    static int Score(string line, List<string> terms)
    {
        var score = 0;
        foreach (var term in terms)
        {
            if (line.Contains(term, StringComparison.OrdinalIgnoreCase))
                score += term.Any(char.IsDigit) || term.Contains('-') ? 3 : 1;
        }
        return score;
    }

    static List<string> Terms(string query)
    {
        var terms = new List<string>();
        var cleaned = Regex.Replace(query, @"[，。！？、；：,.!?;:()（）""“”'‘’\[\]{}]", " ");
        foreach (var part in cleaned.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = new List<string> { part };
            foreach (var particle in Particles)
                pieces = pieces.SelectMany(piece => piece.Split(particle, StringSplitOptions.RemoveEmptyEntries)).ToList();
            foreach (var piece in pieces)
                AddTerm(terms, piece);
        }
        if (terms.Count == 0 && query.Trim().Length > 0) terms.Add(query.Trim());
        return terms;
    }

    static void AddTerm(List<string> terms, string piece)
    {
        if (piece.Length < 2) return;
        if (!terms.Contains(piece, StringComparer.OrdinalIgnoreCase)) terms.Add(piece);
        if (piece.Length <= 4) return;
        foreach (Match match in Regex.Matches(piece, @"[\u4e00-\u9fff]{1,8}\d+[\u4e00-\u9fff]{0,2}"))
        {
            if (!terms.Contains(match.Value, StringComparer.OrdinalIgnoreCase)) terms.Add(match.Value);
        }
        var rest = Regex.Replace(piece, @"[\u4e00-\u9fff]{1,8}\d+[\u4e00-\u9fff]{0,2}", " ");
        foreach (Match match in Regex.Matches(rest, @"[\u4e00-\u9fff]{2,}"))
        {
            if (!terms.Contains(match.Value, StringComparer.OrdinalIgnoreCase)) terms.Add(match.Value);
        }
    }

    static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (!char.IsWhiteSpace(ch)) sb.Append(ch);
        }
        return sb.ToString();
    }

    public static IEnumerable<string> TextFiles(string root) => Files(root);

    static IEnumerable<string> Files(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            IEnumerable<string> children;
            try { children = Directory.EnumerateFileSystemEntries(dir); }
            catch { continue; }
            foreach (var entry in children)
            {
                if (Directory.Exists(entry))
                {
                    if (!SkipDirs.Contains(Path.GetFileName(entry))) pending.Push(entry);
                    continue;
                }
                if (TextExtensions.Contains(Path.GetExtension(entry))) yield return entry;
            }
        }
    }

    sealed record Hit(string Path, int Line, int Score, string Text, string Normalized);
}
