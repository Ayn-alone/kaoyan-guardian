using System.IO;

namespace KaoyanGuardian.App.Services;

public sealed class HostsBlocker
{
    private const string StartMarker = "# KaoyanGuardian START";
    private const string EndMarker = "# KaoyanGuardian END";
    private readonly GuardianStore _store;

    public HostsBlocker(GuardianStore store)
    {
        _store = store;
    }

    public void Apply()
    {
        var hostsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
        var current = File.Exists(hostsPath) ? File.ReadAllText(hostsPath) : "";
        var cleaned = RemoveManagedBlock(current);
        var domains = _store.GetBlockRules()
            .Where(r => r.Enabled && r.TargetKind == RuleTargetKind.Website && r.PatternKind == RulePatternKind.Domain && r.Action == RuleActionKind.Block)
            .Select(r => r.Pattern.Trim())
            .Where(d => d.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var block = string.Join(Environment.NewLine, domains.Select(d => $"0.0.0.0 {d}"));
        File.WriteAllText(hostsPath, $"{cleaned.TrimEnd()}{Environment.NewLine}{StartMarker}{Environment.NewLine}{block}{Environment.NewLine}{EndMarker}{Environment.NewLine}");
    }

    public void Clear()
    {
        var hostsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
        if (!File.Exists(hostsPath))
        {
            return;
        }
        File.WriteAllText(hostsPath, RemoveManagedBlock(File.ReadAllText(hostsPath)).TrimEnd() + Environment.NewLine);
    }

    private static string RemoveManagedBlock(string content)
    {
        var start = content.IndexOf(StartMarker, StringComparison.Ordinal);
        var end = content.IndexOf(EndMarker, StringComparison.Ordinal);
        if (start < 0 || end < start)
        {
            return content;
        }
        return content.Remove(start, end + EndMarker.Length - start);
    }
}
