using System.ComponentModel;
using System.Windows.Threading;

namespace KaoyanGuardian.App.Services;

public sealed class FocusService : INotifyPropertyChanged
{
    private readonly GuardianStore _store;
    private readonly DispatcherTimer _timer;
    private DateTime _startedAt;
    private long _sessionId;
    private int _plannedMinutes = 25;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? FocusStateChanged;

    public bool IsActive { get; private set; }
    public string Goal { get; private set; } = "";
    public string Subject { get; private set; } = "通用";
    public FocusModeKind Mode { get; private set; } = FocusModeKind.Countdown;
    public TimeSpan Remaining { get; private set; } = TimeSpan.FromMinutes(25);
    public TimeSpan Elapsed => IsActive ? DateTime.Now - _startedAt : TimeSpan.Zero;
    public int PlannedMinutes => _plannedMinutes;

    public FocusService(GuardianStore store)
    {
        _store = store;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
    }

    public void Start(string goal, string subject, FocusModeKind mode, int minutes)
    {
        if (IsActive)
        {
            return;
        }

        Goal = string.IsNullOrWhiteSpace(goal) ? "考研专注" : goal.Trim();
        Subject = string.IsNullOrWhiteSpace(subject) ? "通用" : subject.Trim();
        Mode = mode;
        _plannedMinutes = mode == FocusModeKind.Stopwatch ? 0 : Math.Max(1, minutes);
        _startedAt = DateTime.Now;
        _sessionId = _store.StartFocusSession(Goal, Subject, Mode, _plannedMinutes);
        IsActive = true;
        Remaining = mode == FocusModeKind.Stopwatch ? TimeSpan.Zero : TimeSpan.FromMinutes(_plannedMinutes);
        _timer.Start();
        RaiseChanged();
    }

    public void Stop(string completedBy = "manual")
    {
        if (!IsActive)
        {
            return;
        }

        var actual = Math.Max(1, (int)Math.Round((DateTime.Now - _startedAt).TotalMinutes));
        _store.EndFocusSession(_sessionId, actual, 0, completedBy);
        IsActive = false;
        Remaining = TimeSpan.Zero;
        _timer.Stop();
        RaiseChanged();
    }

    private void Tick()
    {
        if (Mode == FocusModeKind.Countdown)
        {
            Remaining = TimeSpan.FromMinutes(_plannedMinutes) - Elapsed;
            if (Remaining <= TimeSpan.Zero)
            {
                Stop("timer");
                return;
            }
        }
        else
        {
            Remaining = Elapsed;
        }

        RaiseChanged();
    }

    private void RaiseChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsActive)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Goal)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Subject)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Mode)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Remaining)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Elapsed)));
        FocusStateChanged?.Invoke(this, EventArgs.Empty);
    }
}
