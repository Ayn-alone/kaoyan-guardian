using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace KaoyanGuardian.App.Services;

public sealed class OpenAiAssistantService
{
    private readonly GuardianStore _store;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(45) };

    public OpenAiAssistantService(GuardianStore store)
    {
        _store = store;
    }

    public async Task<string> GenerateDailyReviewAsync(CancellationToken cancellationToken)
    {
        var key = _store.GetSetting("openai.apiKey", Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "");
        var model = NormalizeModel(_store.GetSetting("openai.model", "gpt-4.1-mini"));
        if (string.IsNullOrWhiteSpace(key))
        {
            return "未配置 OpenAI API Key。请在“设置”页填写 API Key 后保存；番茄钟、记录和封锁功能不受影响。";
        }

        try
        {
            var prompt = BuildPrompt(_store.GetDailySummary(DateTime.Today));
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Trim());
            request.Content = new StringContent(JsonSerializer.Serialize(new
            {
                model,
                store = false,
                input = prompt
            }), Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return $"AI 请求失败：{(int)response.StatusCode} {response.ReasonPhrase}\n{SimplifyApiError(body)}";
            }

            var text = ExtractText(body);
            return string.IsNullOrWhiteSpace(text) ? "AI 返回为空。请检查模型名称或稍后再试。" : text;
        }
        catch (TaskCanceledException)
        {
            return "AI 请求超时。请检查网络，或稍后再试。";
        }
        catch (Exception ex)
        {
            return $"AI 功能异常：{ex.Message}";
        }
    }

    private static string NormalizeModel(string model)
    {
        if (string.IsNullOrWhiteSpace(model) || model.Trim().Equals("gpt-5.6", StringComparison.OrdinalIgnoreCase))
        {
            return "gpt-4.1-mini";
        }
        return model.Trim();
    }

    private static string BuildPrompt(DailySummary summary)
    {
        var domains = summary.DistractingDomains.Count == 0
            ? "无明显分心网站记录"
            : string.Join(", ", summary.DistractingDomains.Select(d => $"{d.Domain}:{Math.Max(1, d.Seconds / 60)}分钟"));
        var processes = summary.BlockedProcesses.Count == 0
            ? "无游戏进程拦截"
            : string.Join(", ", summary.BlockedProcesses.Select(p => $"{p.Process}:{p.Count}次"));
        var apps = summary.AppUsageSlices.Count == 0
            ? "暂无软件使用统计"
            : string.Join(", ", summary.AppUsageSlices.Take(8).Select(a => $"{a.ProcessName}:{Math.Max(1, a.Seconds / 60)}分钟"));

        return $"""
你是一个严格但务实的考研学习管家。只根据下面的聚合数据给建议，不要假装知道用户没有提供的细节。

日期：{summary.Date:yyyy-MM-dd}
今日专注：{summary.FocusMinutes} 分钟
已完成任务：{summary.CompletedTasks}
未完成任务：{summary.PendingTasks}
分心网站排行：{domains}
软件使用排行：{apps}
游戏/应用拦截：{processes}

请输出：
1. 今日复盘，指出最大问题。
2. 明日学习安排，按上午/下午/晚上分块。
3. 一个具体防沉迷规则调整建议。
4. 一句简短提醒。
""";
    }

    private static string SimplifyApiError(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.TryGetProperty("message", out var message))
            {
                return message.GetString() ?? json;
            }
        }
        catch
        {
        }
        return json;
    }

    private static string ExtractText(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("output_text", out var outputText))
        {
            return outputText.GetString() ?? "";
        }

        if (!document.RootElement.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
        {
            return "";
        }

        var parts = new List<string>();
        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            foreach (var contentItem in content.EnumerateArray())
            {
                if (contentItem.TryGetProperty("text", out var text))
                {
                    parts.Add(text.GetString() ?? "");
                }
            }
        }
        return string.Join(Environment.NewLine, parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }
}
