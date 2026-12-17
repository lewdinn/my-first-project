using System.Text;
using System.Text.Json;

namespace RetrieveBeforeModel;

static class Program
{
    static string ArgValue(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return "";
    }

    static int Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;
        var config = Config.Load();
        if (args.Length == 0) return McpHost.Run(config);
        var rest = string.Join(' ', args.Skip(1));
        switch (args[0].ToLowerInvariant())
        {
            case "survey":
                Console.WriteLine(Library.Survey(config, rest));
                return 0;
            case "assign":
                Console.WriteLine(Library.Assign(config, ArgValue(args, "--local"), ArgValue(args, "--model")));
                return 0;
            case "plan":
                Console.WriteLine(Library.ShowPlan(config));
                return 0;
            case "search":
                Console.WriteLine(Library.Search(config, rest, null));
                return 0;
            default:
                Console.WriteLine("用法：survey [路径] | assign --local 检索 --model 步骤 | plan | search 查询");
                return 1;
        }
    }
}

static class McpHost
{
    static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static int Run(Config config)
    {
        var input = Console.OpenStandardInput();
        var output = Console.OpenStandardOutput();
        string? protocol = "2024-11-05";

        while (true)
        {
            var message = ReadMessage(input);
            if (message == null) return 0;
            using var doc = JsonDocument.Parse(message);
            var root = doc.RootElement;
            if (!root.TryGetProperty("method", out var methodEl)) continue;
            var method = methodEl.GetString() ?? "";
            JsonElement id = default;
            var hasId = root.TryGetProperty("id", out id) && id.ValueKind != JsonValueKind.Null;
            root.TryGetProperty("params", out var parms);

            switch (method)
            {
                case "initialize":
                    if (parms.ValueKind == JsonValueKind.Object && parms.TryGetProperty("protocolVersion", out var version))
                        protocol = version.GetString();
                    Write(output, Response(id, new
                    {
                        protocolVersion = protocol,
                        capabilities = new { tools = new { } },
                        serverInfo = new { name = "retrieve-before-model", version = "2.0.0" }
                    }));
                    break;
                case "notifications/initialized":
                    break;
                case "ping":
                    if (hasId) Write(output, Response(id, new { }));
                    break;
                case "tools/list":
                    Write(output, Response(id, new { tools = Tools() }));
                    break;
                case "tools/call":
                    Write(output, Response(id, Call(config, parms)));
                    break;
                case "prompts/list":
                    Write(output, Response(id, new { prompts = Array.Empty<object>() }));
                    break;
                case "resources/list":
                    Write(output, Response(id, new { resources = Array.Empty<object>() }));
                    break;
                default:
                    if (hasId)
                        Write(output, Error(id, -32601, "method not found"));
                    break;
            }
        }
    }

    static object Call(Config config, JsonElement parms)
    {
        var name = parms.ValueKind == JsonValueKind.Object && parms.TryGetProperty("name", out var nameEl) ? nameEl.GetString() : null;
        JsonElement args = default;
        var hasArgs = parms.ValueKind == JsonValueKind.Object && parms.TryGetProperty("arguments", out args) && args.ValueKind == JsonValueKind.Object;
        string Arg(string key)
        {
            if (!hasArgs || !args.TryGetProperty(key, out var value)) return "";
            return value.GetString() ?? "";
        }

        switch (name)
        {
            case "survey":
                return ToolText(Library.Survey(config, Arg("path")), false);
            case "assign":
                return ToolText(Library.Assign(config, Arg("local"), Arg("model")), false);
            case "plan":
                return ToolText(Library.ShowPlan(config), false);
            case "search":
                var root = Arg("root");
                return ToolText(Library.Search(config, Arg("query"), string.IsNullOrWhiteSpace(root) ? null : root), false);
            default:
                return ToolText("没有这个工具。用 survey、assign、plan 或 search。", true);
        }
    }

    static object ToolText(string text, bool isError) => new
    {
        content = new[] { new { type = "text", text } },
        isError
    };

    static object[] Tools() => new object[]
    {
        new
        {
            name = "survey",
            description = "Call this first for any question about files, a folder, or a long document. Local compute returns only a short catalog, never the full text. Then analyze the task, optimize the split, and call assign. 用户一提问就先调用。只返回短目录，不返回全文。",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    path = new { type = "string", description = "Optional file or folder. Empty uses the configured roots." }
                }
            }
        },
        new
        {
            name = "assign",
            description = "After survey, save the optimized split and run the local part immediately. local is one search query or path:start-end per line. Those run on the machine and only short passages come back. model is the judgment that still needs the model, answered only from those passages. 拆解并优化后立刻调用。本地任务马上执行，只返回短结果。",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    local = new { type = "string", description = "Local jobs, one search or path:start-end per line." },
                    model = new { type = "string", description = "Steps that still need the model." }
                },
                required = new[] { "local", "model" }
            }
        },
        new
        {
            name = "plan",
            description = "Show the saved split without reading the source again. 查看已保存的分工，不重读原文。",
            inputSchema = new
            {
                type = "object",
                properties = new { }
            }
        },
        new
        {
            name = "search",
            description = "Run one more local lookup when a short passage is missing. Returns only the matching lines. 缺了原句时再查，只返回短段落。",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    query = new { type = "string", description = "Question, id, name, error text, or path." },
                    root = new { type = "string", description = "Optional file or folder to search instead of the configured roots." }
                },
                required = new[] { "query" }
            }
        }
    };

    static string Response(JsonElement id, object result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("jsonrpc", "2.0");
            WriteId(writer, id);
            writer.WritePropertyName("result");
            JsonSerializer.Serialize(writer, result, Json);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    static string Error(JsonElement id, int code, string message)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("jsonrpc", "2.0");
            WriteId(writer, id);
            writer.WritePropertyName("error");
            writer.WriteStartObject();
            writer.WriteNumber("code", code);
            writer.WriteString("message", message);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    static void WriteId(Utf8JsonWriter writer, JsonElement id)
    {
        writer.WritePropertyName("id");
        if (id.ValueKind == JsonValueKind.Number) writer.WriteNumberValue(id.GetInt64());
        else if (id.ValueKind == JsonValueKind.String) writer.WriteStringValue(id.GetString());
        else writer.WriteNullValue();
    }

    static void Write(Stream output, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json + "\n");
        output.Write(bytes, 0, bytes.Length);
        output.Flush();
    }

    static string? ReadMessage(Stream input)
    {
        var buffer = new List<byte>();
        var one = new byte[1];
        while (true)
        {
            var read = input.Read(one, 0, 1);
            if (read == 0) return buffer.Count == 0 ? null : Encoding.UTF8.GetString(buffer.ToArray());
            if (one[0] == (byte)'\n')
            {
                var line = Encoding.UTF8.GetString(buffer.ToArray()).Trim('\r', ' ', '\t');
                buffer.Clear();
                if (line.Length == 0) continue;
                if (line.StartsWith("Content-Length", StringComparison.OrdinalIgnoreCase))
                    return ReadContentLength(input, line);
                return line;
            }
            buffer.Add(one[0]);
        }
    }

    static string ReadContentLength(Stream input, string firstHeader)
    {
        var length = HeaderLength(firstHeader);
        var header = new StringBuilder(firstHeader);
        var one = new byte[1];
        while (true)
        {
            var read = input.Read(one, 0, 1);
            if (read == 0) break;
            header.Append((char)one[0]);
            if (header.Length >= 4 && header[^4] == '\r' && header[^3] == '\n' && header[^2] == '\r' && header[^1] == '\n')
                break;
            if (header.Length >= 2 && header[^2] == '\n' && header[^1] == '\n')
                break;
            if (one[0] == '\n')
            {
                var line = header.ToString().Split('\n').Last(part => part.Length > 0);
                if (line.StartsWith("Content-Length", StringComparison.OrdinalIgnoreCase))
                    length = HeaderLength(line);
            }
        }
        var body = new byte[length];
        var got = 0;
        while (got < length)
        {
            var n = input.Read(body, got, length - got);
            if (n == 0) break;
            got += n;
        }
        return Encoding.UTF8.GetString(body, 0, got);
    }

    static int HeaderLength(string line)
    {
        var parts = line.Split(':');
        return parts.Length == 2 && int.TryParse(parts[1].Trim(), out var length) ? length : 0;
    }
}
