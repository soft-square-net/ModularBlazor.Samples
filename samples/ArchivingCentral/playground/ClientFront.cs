// The Blazor client reads its identity and gateway addresses from wwwroot/appsettings.json, which names the fixed ports
// of the platform's lab (5090, 5080). This playground runs on other ports (the lab, and other playgrounds, may be
// running), so a front on the client's public port forwards everything to the client's own dev server and answers
// /appsettings.json with the same file, the two addresses changed. No file of the platform checkout is touched.

using System.Net;
using System.Text;

static class ClientFront
{
    public static void Start(int port, int upstreamPort, int identityPort, int gatewayPort)
    {
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Start();
        Console.WriteLine($"Client front on http://localhost:{port}/ (client on {upstreamPort}, identity {identityPort}, gateway {gatewayPort}).");
        var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.None })
        {
            BaseAddress = new Uri($"http://localhost:{upstreamPort}"),
            Timeout = TimeSpan.FromMinutes(5),
        };
        _ = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;
                try { context = await listener.GetContextAsync(); }
                catch (HttpListenerException) { return; }
                catch (ObjectDisposedException) { return; }
                _ = Task.Run(() => ForwardAsync(http, context, identityPort, gatewayPort));
            }
        });
    }

    private static async Task ForwardAsync(HttpClient http, HttpListenerContext context, int identityPort, int gatewayPort)
    {
        var (request, response) = (context.Request, context.Response);
        try
        {
            using var upstream = new HttpRequestMessage(new HttpMethod(request.HttpMethod), request.RawUrl);
            foreach (var name in request.Headers.AllKeys.Where(n => n is not null && !n.Equals("Host", StringComparison.OrdinalIgnoreCase)
                         && !n.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase)))
                upstream.Headers.TryAddWithoutValidation(name!, request.Headers[name!]);
            if (request.HasEntityBody)
            {
                upstream.Content = new StreamContent(request.InputStream);
                if (request.ContentType is { } type) upstream.Content.Headers.TryAddWithoutValidation("Content-Type", type);
            }
            using var answer = await http.SendAsync(upstream, HttpCompletionOption.ResponseHeadersRead);
            response.StatusCode = (int)answer.StatusCode;
            var path = request.Url!.AbsolutePath;
            if (path.EndsWith("/appsettings.json", StringComparison.OrdinalIgnoreCase) && answer.IsSuccessStatusCode)
            {
                var text = (await answer.Content.ReadAsStringAsync())
                    .Replace("localhost:5090", $"localhost:{identityPort}").Replace("localhost:5080", $"localhost:{gatewayPort}");
                var bytes = Encoding.UTF8.GetBytes(text);
                response.ContentType = "application/json";
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes);
            }
            else
            {
                foreach (var header in answer.Content.Headers.Concat(answer.Headers))
                {
                    if (header.Key is "Transfer-Encoding" or "Content-Length" or "Connection") continue;
                    foreach (var value in header.Value) response.AddHeader(header.Key, value);
                }
                var body = await answer.Content.ReadAsByteArrayAsync();
                response.ContentLength64 = body.Length;
                await response.OutputStream.WriteAsync(body);
            }
        }
        catch (Exception ex)
        {
            try { response.StatusCode = 502; var b = Encoding.UTF8.GetBytes(ex.Message); await response.OutputStream.WriteAsync(b); } catch { }
        }
        finally
        {
            try { response.Close(); } catch { }
        }
    }
}
