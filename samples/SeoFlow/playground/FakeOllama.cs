// A stand-in for Ollama, so Module.Ai's "Suggest with AI" runs in the playground without a GPU or a model download
// (Playground:Ai=fake, the default; Playground:Ai=<url> uses a real Ollama instead, Playground:Ai=off leaves Ai out).
//
// It answers the few calls OllamaSharp makes: GET /api/version, /api/tags, POST /api/show and POST /api/chat. A chat is
// answered from the post in the request, never from a model: the names it gives are the post's capitalized phrases (or,
// asked in Arabic, its most frequent Arabic words), in the JSON shape the request's "format" asks for. So the answers
// are deterministic, and plainly fake: every reason says so.

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

static partial class FakeOllama
{
    public const string Model = "fake-keywords:1b";

    public static void Start(int port)
    {
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Start();
        Console.WriteLine($"Fake Ollama on http://localhost:{port}/ (model {Model}).");
        _ = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;
                try { context = await listener.GetContextAsync(); }
                catch (HttpListenerException) { return; }
                catch (ObjectDisposedException) { return; }
                _ = Task.Run(() => AnswerAsync(context));
            }
        });
    }

    private static async Task AnswerAsync(HttpListenerContext context)
    {
        var (request, response) = (context.Request, context.Response);
        try
        {
            var body = request.HasEntityBody ? await new StreamReader(request.InputStream, Encoding.UTF8).ReadToEndAsync() : "";
            switch (request.Url?.AbsolutePath.TrimEnd('/'))
            {
                case "" or null:
                    await WriteAsync(response, "text/plain", "Ollama is running");
                    break;
                case "/api/version":
                    await WriteAsync(response, "application/json", """{"version":"0.0.0-fake"}""");
                    break;
                case "/api/tags" or "/api/ps":
                    await WriteAsync(response, "application/json",
                        $$$"""{"models":[{"name":"{{{Model}}}","model":"{{{Model}}}","modified_at":"2026-01-01T00:00:00Z","size":1,"digest":"fake","details":{"format":"gguf","family":"fake","parameter_size":"1B","quantization_level":"Q4_0"}}]}""");
                    break;
                case "/api/show":
                    await WriteAsync(response, "application/json", """{"modelfile":"","parameters":"","template":"","details":{"format":"gguf","family":"fake"},"capabilities":["completion"]}""");
                    break;
                case "/api/chat":
                    await ChatAsync(response, JsonNode.Parse(body.Length == 0 ? "{}" : body) as JsonObject ?? []);
                    break;
                default:
                    response.StatusCode = 404;
                    await WriteAsync(response, "application/json", """{"error":"not in the fake"}""");
                    break;
            }
        }
        catch (Exception e)
        {
            Console.WriteLine($"Fake Ollama: {e.Message}");
            try { response.StatusCode = 500; response.Close(); } catch { }
        }
    }

    private static async Task ChatAsync(HttpListenerResponse response, JsonObject chat)
    {
        var messages = chat["messages"] as JsonArray ?? [];
        var system = string.Join("\n", messages.OfType<JsonObject>().Where(m => (string?)m["role"] == "system").Select(m => (string?)m["content"]));
        var user = (string?)messages.OfType<JsonObject>().LastOrDefault(m => (string?)m["role"] == "user")?["content"] ?? "";
        var arabic = system.Contains("Modern Standard Arabic", StringComparison.Ordinal) || user.Contains("in Modern Standard Arabic", StringComparison.Ordinal);
        var answer = new JsonObject { ["concepts"] = Concepts(Post(user), arabic) }.ToJsonString();

        var model = (string?)chat["model"] ?? Model;
        var stream = chat["stream"] is not JsonValue s || !s.TryGetValue<bool>(out var streamed) || streamed;
        response.ContentType = stream ? "application/x-ndjson" : "application/json";
        response.SendChunked = stream;
        var now = DateTimeOffset.UtcNow.ToString("O");
        if (stream)
        {
            // Two chunks of text, then the closing line, as Ollama streams.
            var half = answer.Length / 2;
            foreach (var part in new[] { answer[..half], answer[half..] })
                await WriteLineAsync(response, new JsonObject
                {
                    ["model"] = model, ["created_at"] = now, ["done"] = false,
                    ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = part },
                });
            await WriteLineAsync(response, Done(model, now, ""));
        }
        else
        {
            await WriteLineAsync(response, Done(model, now, answer));
        }
        response.Close();
    }

    private static JsonObject Done(string model, string now, string content) => new()
    {
        ["model"] = model, ["created_at"] = now, ["done"] = true, ["done_reason"] = "stop",
        ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = content },
        ["total_duration"] = 1_000_000, ["load_duration"] = 1, ["prompt_eval_count"] = 100, ["prompt_eval_duration"] = 1,
        ["eval_count"] = 50, ["eval_duration"] = 1,
    };

    /// <summary>The text between &lt;post&gt; and &lt;/post&gt;, or the whole message.</summary>
    private static string Post(string user)
    {
        var start = user.IndexOf("<post>", StringComparison.Ordinal);
        var end = user.LastIndexOf("</post>", StringComparison.Ordinal);
        return start >= 0 && end > start ? user[(start + 6)..end] : user;
    }

    private static JsonArray Concepts(string post, bool arabic)
    {
        var names = arabic ? ArabicNames(post) : EnglishNames(post);
        var concepts = new JsonArray();
        for (var i = 0; i < names.Count && i < 5; i++)
        {
            var (name, inTitle) = names[i];
            concepts.Add(new JsonObject
            {
                ["name"] = name,
                ["type"] = "Thing",
                ["fit"] = i == 0 ? "about" : "mentions",
                ["reason"] = arabic
                    ? (inTitle ? "مذكور في العنوان (نموذج تجريبي)" : "مذكور في النص (نموذج تجريبي)")
                    : (inTitle ? "named in the headline (fake model)" : "named in the text (fake model)"),
                ["score"] = Math.Round(0.9 - i * 0.1, 2),
            });
        }
        return concepts;
    }

    private static readonly HashSet<string> EnglishStop = new(StringComparer.OrdinalIgnoreCase)
    {
        "The", "A", "An", "In", "On", "At", "Of", "And", "But", "Or", "For", "To", "With", "From", "By", "This", "That",
        "It", "He", "She", "They", "We", "I", "Title", "Translation", "Its", "Their", "His", "Her", "As", "After", "Before",
    };

    private static List<(string Name, bool InTitle)> EnglishNames(string post)
    {
        var title = TitleOf(post);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match m in Capitalized().Matches(OwnText(post)))
        {
            var words = m.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).SkipWhile(EnglishStop.Contains).ToArray();
            if (words.Length == 0 || words.Length == 1 && words[0].Length < 4) continue;
            var name = string.Join(' ', words);
            counts[name] = counts.GetValueOrDefault(name) + 1;
        }
        return [.. counts.OrderByDescending(c => title.Contains(c.Key, StringComparison.Ordinal)).ThenByDescending(c => c.Value)
            .ThenBy(c => c.Key, StringComparer.Ordinal).Select(c => (c.Key, title.Contains(c.Key, StringComparison.Ordinal)))];
    }

    private static readonly HashSet<string> ArabicStop =
    [
        "التي", "الذي", "الذين", "هذا", "هذه", "ذلك", "تلك", "على", "إلى", "الى", "عن", "في", "من", "مع", "بعد", "قبل", "كان",
        "كانت", "يكون", "حيث", "بين", "عند", "أن", "إن", "لكن", "حتى", "منذ", "خلال", "وقد", "قد", "كما", "أيضا", "أيضاً", "فيها",
    ];

    private static List<(string Name, bool InTitle)> ArabicNames(string post)
    {
        var title = TitleOf(post);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match m in ArabicWord().Matches(post))
        {
            var word = m.Value;
            if (word.Length < 4 || ArabicStop.Contains(word)) continue;
            counts[word] = counts.GetValueOrDefault(word) + 1;
        }
        return [.. counts.OrderByDescending(c => title.Contains(c.Key, StringComparison.Ordinal)).ThenByDescending(c => c.Value)
            .ThenBy(c => c.Key, StringComparer.Ordinal).Select(c => (c.Key, title.Contains(c.Key, StringComparison.Ordinal)))];
    }

    /// <summary>The post's own text: before the first "[Translation (..)]" part.</summary>
    private static string OwnText(string post)
    {
        var i = post.IndexOf("[Translation (", StringComparison.Ordinal);
        return i >= 0 ? post[..i] : post;
    }

    private static string TitleOf(string post) =>
        post.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("Title:", StringComparison.Ordinal))?[6..].Trim() ?? "";

    private static async Task WriteAsync(HttpListenerResponse response, string type, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        response.ContentType = type;
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes);
        response.Close();
    }

    private static async Task WriteLineAsync(HttpListenerResponse response, JsonObject line)
    {
        var bytes = Encoding.UTF8.GetBytes(line.ToJsonString() + "\n");
        await response.OutputStream.WriteAsync(bytes);
        await response.OutputStream.FlushAsync();
    }

    [GeneratedRegex(@"\b[A-Z][\p{L}'’-]+(?: [A-Z][\p{L}'’-]+){0,2}\b")]
    private static partial Regex Capitalized();

    [GeneratedRegex(@"[ء-ي]+")]
    private static partial Regex ArabicWord();
}
