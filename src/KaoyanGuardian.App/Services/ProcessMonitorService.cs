using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace KaoyanGuardian.App.Services;

public sealed class ProcessMonitorService
{
    private readonly GuardianStore _store;
    private readonly FocusService _focus;
    private readonly DispatcherTimer _timer;
    private string _lastWindowTitle = "";
    private string _lastProcessName = "";
    private DateTime _lastWindowAt = DateTime.Now;

    public ProcessMonitorService(GuardianStore store, FocusService focus)
    {
        _store = store;
        _focus = focus;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += (_, _) => Check();
    }

    public void Start() => _timer.Start();

    private void Check()
    {
        RecordActiveWindow();

        var rules = _store.GetBlockRules()
            .Where(r => r.Enabled && r.TargetKind == RuleTargetKind.Process && r.Action == RuleActionKind.Block)
            .Where(r => r.ScheduleScope == RuleScheduleScope.AllDay || _focus.IsActive)
            .ToArray();

        if (rules.Length == 0)
        {
            return;
        }

        foreach (var process in Process.GetProcesses())
        {
            var name = process.ProcessName;
            var rule = rules.FirstOrDefault(r => name.Contains(r.Pattern, StringComparison.OrdinalIgnoreCase));
            if (rule is null)
            {
                continue;
            }

            try
            {
                _store.AddActivity("blocked-process", name, name, "", "", rule.Category, $"{name} / {rule.ScheduleScope}", 0);
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                _store.AddActivity("blocked-process-failed", name, name, "", "", rule.Category, $"{name} / {rule.ScheduleScope}", 0);
            }
        }
    }

    private void RecordActiveWindow()
    {
        var handle = GetForegroundWindow();
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var titleBuilder = new StringBuilder(512);
        _ = GetWindowText(handle, titleBuilder, titleBuilder.Capacity);
        var title = titleBuilder.ToString();
        var processName = GetProcessName(handle);
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }
        if (ShouldIgnoreUsageProcess(processName))
        {
            _lastWindowTitle = "";
            _lastProcessName = "";
            _lastWindowAt = DateTime.Now;
            return;
        }

        var now = DateTime.Now;
        if (title == _lastWindowTitle && processName == _lastProcessName)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_lastWindowTitle) && !string.IsNullOrWhiteSpace(_lastProcessName))
        {
            var duration = Math.Max(1, (int)(now - _lastWindowAt).TotalSeconds);
            var category = _focus.IsActive ? "专注期" : "非专注";
            _store.AddActivity("active-window", _lastWindowTitle, _lastProcessName, "", "", category, _lastWindowTitle, duration);
        }

        _lastWindowTitle = title;
        _lastProcessName = processName;
        _lastWindowAt = now;
    }

    private static string GetProcessName(IntPtr handle)
    {
        _ = GetWindowThreadProcessId(handle, out var pid);
        try
        {
            return Process.GetProcessById((int)pid).ProcessName;
        }
        catch
        {
            return "";
        }
    }

    private static bool ShouldIgnoreUsageProcess(string processName)
    {
        return processName.Equals("KaoyanGuardian.App", StringComparison.OrdinalIgnoreCase)
            || processName.Equals("msedge", StringComparison.OrdinalIgnoreCase);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
}
