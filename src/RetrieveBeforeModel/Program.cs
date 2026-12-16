using System.Text;
using System.Text.Json;

namespace RetrieveBeforeModel;

static class Program
{
    static int Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;
        var config = Config.Load();
        if (args.Length > 0 && string.Equals(args[0], "search", StringComparison.OrdinalIgnoreCase))
        {
            var query = string.Join(' ', args.Skip(1));
            Console.WriteLine(Searcher.Search(config, query, null));
            return 0;
        }
        return McpHost.Run(config);
    }
}

static class McpHost
{
    static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static int Run(Config config)
    {
        var input = Console.OpenStandardInput();
        var output = Console.OpenStandardOutput();
        var clientRoots = new List<string>();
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
                        serverInfo = new { name = "retrieve-before-model", version = "1.1.0" }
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
                    Write(output, Response(id, Call(config, clientRoots, parms)));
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

    static object Call(Config config, List<string> clientRoots, JsonElement parms)
    {
        var name = parms.ValueKind == JsonValueKind.Object && parms.TryGetProperty("name", out var nameEl) ? nameEl.GetString() : null;
        if (name != "search")
            return ToolText("没有这个工具。用 search。", true);

        var query = "";
        string? root = null;
        if (parms.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.Object)
        {
            if (args.TryGetProperty("query", out var queryEl)) query = queryEl.GetString() ?? "";
            if (args.TryGetProperty("root", out var rootEl)) root = rootEl.GetString();
        }
        IReadOnlyList<string>? roots = null;
        if (!string.IsNullOrWhiteSpace(root)) roots = new[] { root };
        else if (clientRoots.Count > 0) roots = clientRoots;
        return ToolText(Searcher.Search(config, query, roots), false);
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
            name = "search",
            description = "Search configured local folders and return only the short passages that contain the answer. Does not return whole files.",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    query = new { type = "string", description = "Question, id, name, error text, or path." },
                    root = new { type = "string", description = "Optional folder to search instead of retrieve.config.json roots." }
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
