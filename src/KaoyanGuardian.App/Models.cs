namespace KaoyanGuardian.App;

public enum TaskStatusKind
{
    Todo,
    Doing,
    Done
}

public enum RuleTargetKind
{
    Website,
    Process,
    Category
}

public enum RulePatternKind
{
    Domain,
    UrlPrefix,
    UrlWildcard,
    ProcessName,
    Category
}

public enum RuleActionKind
{
    Allow,
    Block
}

public enum RuleScheduleScope
{
    FocusOnly,
    AllDay
}

public enum FocusModeKind
{
    Countdown,
    Stopwatch
}

public sealed record StudyTask(
    long Id,
    string Title,
    string Subject,
    int EstimatedMinutes,
    DateTime? DueAt,
    TaskStatusKind Status,
    int Priority);

public sealed record FocusSession(
    long Id,
    DateTime StartedAt,
    DateTime? EndedAt,
    string Goal,
    string Subject,
    FocusModeKind Mode,
    int PlannedMinutes,
    int ActualMinutes,
    int Interruptions,
    string CompletedBy);

public sealed record ActivityEvent(
    long Id,
    DateTime OccurredAt,
    string EventType,
    string AppName,
    string ProcessName,
    string Url,
    string Domain,
    string Category,
    string Title,
    int DurationSeconds);

public sealed record BlockRule(
    long Id,
    RuleTargetKind TargetKind,
    RulePatternKind PatternKind,
    string Pattern,
    string Category,
    RuleActionKind Action,
    RuleScheduleScope ScheduleScope,
    int Priority,
    bool Enabled,
    string Note);

public sealed record CheckIn(
    long Id,
    DateTime Date,
    TimeSpan? WakeTime,
    TimeSpan? WorkstationTime,
    TimeSpan? ShutdownTime,
    string Note,
    string AiReview);

public sealed record TimelineItem(
    DateTime StartedAt,
    DateTime? EndedAt,
    string Kind,
    string Title,
    string Detail,
    int DurationMinutes);

public sealed record ChartSlice(
    string Label,
    int Value,
    string Color);

public sealed record AppUsageSlice(
    string ProcessName,
    string Title,
    int Seconds,
    bool InFocus);

public sealed record DailySummary(
    DateTime Date,
    int FocusMinutes,
    int CompletedTasks,
    int PendingTasks,
    IReadOnlyList<(string Domain, int Seconds)> DistractingDomains,
    IReadOnlyList<(string Process, int Count)> BlockedProcesses,
    IReadOnlyList<TimelineItem> Timeline,
    IReadOnlyList<ChartSlice> SubjectSlices,
    IReadOnlyList<ChartSlice> DistractionSlices,
    IReadOnlyList<AppUsageSlice> AppUsageSlices);
