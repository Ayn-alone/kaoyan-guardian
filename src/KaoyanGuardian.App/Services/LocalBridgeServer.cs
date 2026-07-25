using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;

namespace KaoyanGuardian.App.Services;

public sealed class LocalBridgeServer : IDisposable
{
    private readonly GuardianStore _store;
    private readonly FocusService _focus;
    private readonly HttpListener _listener = new();
    private CancellationTokenSource? _cts;

    public LocalBridgeServer(GuardianStore store, FocusService focus)
    {
        _store = store;
        _focus = focus;
        _listener.Prefixes.Add("http://127.0.0.1:43157/");
    }

    public void Start()
    {
        if (_listener.IsListening)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _listener.Start();
        _ = Task.Run(() => RunAsync(_cts.Token));
    }

    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && _listener.IsListening)
        {
            try
            {
                var context = await _listener.GetContextAsync();
                _ = Task.Run(() => HandleAsync(context), token);
            }
            catch when (token.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                await Task.Delay(500, token);
            }
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        AddCors(context.Response);
        if (context.Request.HttpMethod == "OPTIONS")
        {
            context.Response.StatusCode = 204;
            context.Response.Close();
            return;
        }

        if (context.Request.Url?.AbsolutePath == "/activity" && context.Request.HttpMethod == "POST")
        {
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            var payload = JsonSerializer.Deserialize<BrowserActivityPayload>(body, JsonOptions()) ?? new BrowserActivityPayload();
            var category = string.IsNullOrWhiteSpace(payload.Category) ? Categorize(payload.Url, payload.Domain) : payload.Category;
            _store.AddActivity(payload.EventType, payload.Browser, payload.Browser, payload.Url, payload.Domain, category, payload.Title, Math.Max(1, payload.DurationSeconds));
            await WriteJson(context.Response, new { ok = true, focusActive = _focus.IsActive, category });
            return;
        }

        if (context.Request.Url?.AbsolutePath == "/rules")
        {
            var rules = _store.GetBlockRules()
                .Where(r => r.Enabled)
                .Select(r => new
                {
                    id = r.Id,
                    targetKind = r.TargetKind.ToString(),
                    patternKind = r.PatternKind.ToString(),
                    pattern = r.Pattern,
                    category = r.Category,
                    action = r.Action.ToString(),
                    scheduleScope = r.ScheduleScope.ToString(),
                    priority = r.Priority,
                    note = r.Note
                })
                .ToArray();
            await WriteJson(context.Response, new { focusActive = _focus.IsActive, rules });
            return;
        }

        context.Response.StatusCode = 404;
        context.Response.Close();
    }

    public static string Categorize(string url, string domain)
    {
        if (GuardianStore.IsComputerOrganizationCourse(url))
        {
            return "学习";
        }

        if (GuardianStore.IsAiQuestionTool(url, domain))
        {
            return "AI问答";
        }

        var value = $"{domain} {url}".ToLowerInvariant();
        if (value.Contains("sr.mihoyo.com") || value.Contains("steam") || value.Contains("mihoyo") || value.Contains("hoyoverse"))
        {
            return "游戏";
        }
        if (value.Contains("bilibili.com") || value.Contains("youtube.com") || value.Contains("douyin.com"))
        {
            return "视频娱乐";
        }
        if (value.Contains("live") || value.Contains("douyu") || value.Contains("huya"))
        {
            return "直播";
        }
        return "";
    }

    private static async Task WriteJson(HttpListenerResponse response, object value)
    {
        AddCors(response);
        response.ContentType = "application/json; charset=utf-8";
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions());
        await response.OutputStream.WriteAsync(bytes);
        response.Close();
    }

    private static void AddCors(HttpListenerResponse response)
    {
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Headers"] = "content-type";
        response.Headers["Access-Control-Allow-Methods"] = "GET,POST,OPTIONS";
    }

    private static JsonSerializerOptions JsonOptions() => new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public void Dispose()
    {
        _cts?.Cancel();
        if (_listener.IsListening)
        {
            _listener.Stop();
        }
        _listener.Close();
    }

    private sealed class BrowserActivityPayload
    {
        public string EventType { get; set; } = "browser-tab";
        public string Browser { get; set; } = "browser";
        public string Url { get; set; } = "";
        public string Domain { get; set; } = "";
        public string Category { get; set; } = "";
        public string Title { get; set; } = "";
        public int DurationSeconds { get; set; } = 1;
    }
}
