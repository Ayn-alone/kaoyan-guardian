using Microsoft.Data.Sqlite;
using System.IO;

namespace KaoyanGuardian.App.Services;

public sealed class GuardianStore
{
    private readonly string _dbPath;

    public GuardianStore()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KaoyanGuardian");
        Directory.CreateDirectory(dir);
        _dbPath = Path.Combine(dir, "guardian.db");
        Initialize();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();
        return connection;
    }

    private void Initialize()
    {
        using var connection = Open();
        Execute(connection, """
CREATE TABLE IF NOT EXISTS Tasks (
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Title TEXT NOT NULL,
  Subject TEXT NOT NULL,
  EstimatedMinutes INTEGER NOT NULL,
  DueAt TEXT NULL,
  Status TEXT NOT NULL,
  Priority INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS FocusSessions (
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  StartedAt TEXT NOT NULL,
  EndedAt TEXT NULL,
  Goal TEXT NOT NULL,
  PlannedMinutes INTEGER NOT NULL,
  ActualMinutes INTEGER NOT NULL,
  Interruptions INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS ActivityEvents (
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  OccurredAt TEXT NOT NULL,
  EventType TEXT NOT NULL,
  AppName TEXT NOT NULL,
  ProcessName TEXT NOT NULL,
  Domain TEXT NOT NULL,
  Title TEXT NOT NULL,
  DurationSeconds INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS BlockRules (
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Kind TEXT NOT NULL DEFAULT 'Website',
  Target TEXT NOT NULL DEFAULT '',
  Enabled INTEGER NOT NULL DEFAULT 1,
  StrictLevel TEXT NOT NULL DEFAULT 'focus'
);
CREATE TABLE IF NOT EXISTS CheckIns (
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  Date TEXT NOT NULL,
  Score INTEGER NOT NULL DEFAULT 0,
  Note TEXT NOT NULL,
  AiReview TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS Settings (
  Key TEXT PRIMARY KEY,
  Value TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS Subjects (
  Name TEXT PRIMARY KEY,
  IsDeleted INTEGER NOT NULL DEFAULT 0
);
""");

        EnsureColumn(connection, "Tasks", "SortOrder", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "FocusSessions", "Subject", "TEXT NOT NULL DEFAULT '通用'");
        EnsureColumn(connection, "FocusSessions", "Mode", "TEXT NOT NULL DEFAULT 'Countdown'");
        EnsureColumn(connection, "FocusSessions", "CompletedBy", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "ActivityEvents", "Url", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "ActivityEvents", "Category", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "BlockRules", "TargetKind", "TEXT NOT NULL DEFAULT 'Website'");
        EnsureColumn(connection, "BlockRules", "PatternKind", "TEXT NOT NULL DEFAULT 'Domain'");
        EnsureColumn(connection, "BlockRules", "Pattern", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "BlockRules", "Category", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "BlockRules", "Action", "TEXT NOT NULL DEFAULT 'Block'");
        EnsureColumn(connection, "BlockRules", "ScheduleScope", "TEXT NOT NULL DEFAULT 'FocusOnly'");
        EnsureColumn(connection, "BlockRules", "Priority", "INTEGER NOT NULL DEFAULT 10");
        EnsureColumn(connection, "BlockRules", "Note", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "CheckIns", "WakeTime", "TEXT NULL");
        EnsureColumn(connection, "CheckIns", "WorkstationTime", "TEXT NULL");
        EnsureColumn(connection, "CheckIns", "ShutdownTime", "TEXT NULL");

        Execute(connection, """
UPDATE BlockRules
SET TargetKind = CASE WHEN Kind = 'Process' THEN 'Process' ELSE 'Website' END,
    PatternKind = CASE WHEN Kind = 'Process' THEN 'ProcessName' ELSE 'Domain' END,
    Pattern = CASE WHEN Pattern = '' THEN Target ELSE Pattern END,
    ScheduleScope = CASE WHEN StrictLevel = 'all-day' THEN 'AllDay' ELSE ScheduleScope END
WHERE Pattern = '' OR TargetKind = '';
""");
        Execute(connection, "UPDATE Tasks SET SortOrder = Id WHERE SortOrder = 0");

        SeedDefaultRules();
        SeedDefaultSubjects();
        SeedSubjectsFromExistingData();
    }

    private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        using var check = connection.CreateCommand();
        check.CommandText = $"PRAGMA table_info({table})";
        using var reader = check.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }
        Execute(connection, $"ALTER TABLE {table} ADD COLUMN {column} {definition}");
    }

    private void SeedDefaultRules()
    {
        AddBlockRuleIfMissing(RuleTargetKind.Website, RulePatternKind.UrlWildcard, "https://www.bilibili.com/video/BV1qG41197E4*", "课程白名单", RuleActionKind.Allow, RuleScheduleScope.FocusOnly, 100, "计算机组成原理课程系列");
        AddBlockRuleIfMissing(RuleTargetKind.Website, RulePatternKind.UrlWildcard, "https://sr.mihoyo.com/cloud/*", "游戏", RuleActionKind.Block, RuleScheduleScope.AllDay, 95, "云崩铁全天封锁");
        AddBlockRuleIfMissing(RuleTargetKind.Website, RulePatternKind.Domain, "bilibili.com", "视频娱乐", RuleActionKind.Block, RuleScheduleScope.FocusOnly, 30, "专注期只允许课程白名单");
        AddBlockRuleIfMissing(RuleTargetKind.Website, RulePatternKind.Domain, "douyin.com", "视频娱乐", RuleActionKind.Block, RuleScheduleScope.FocusOnly, 30, "短视频");
        AddBlockRuleIfMissing(RuleTargetKind.Website, RulePatternKind.Domain, "youtube.com", "视频娱乐", RuleActionKind.Block, RuleScheduleScope.FocusOnly, 30, "视频娱乐");
        AddBlockRuleIfMissing(RuleTargetKind.Category, RulePatternKind.Category, "游戏", "游戏", RuleActionKind.Block, RuleScheduleScope.FocusOnly, 20, "游戏类网站");
        AddBlockRuleIfMissing(RuleTargetKind.Category, RulePatternKind.Category, "直播", "直播", RuleActionKind.Block, RuleScheduleScope.FocusOnly, 20, "直播类网站");
        AddBlockRuleIfMissing(RuleTargetKind.Category, RulePatternKind.Category, "游戏平台", "游戏平台", RuleActionKind.Block, RuleScheduleScope.FocusOnly, 20, "游戏平台");

        foreach (var target in new[] { "steam", "steamwebhelper", "YuanShen", "GenshinImpact", "launcher", "bilibili", "EpicGamesLauncher", "WeGame" })
        {
            AddBlockRuleIfMissing(RuleTargetKind.Process, RulePatternKind.ProcessName, target, "游戏", RuleActionKind.Block, RuleScheduleScope.FocusOnly, 40, "专注期禁止娱乐/游戏客户端");
        }
    }

    public IReadOnlyList<StudyTask> GetTasks()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Title, Subject, EstimatedMinutes, DueAt, Status, Priority FROM Tasks ORDER BY SortOrder, Id";
        using var reader = command.ExecuteReader();
        var rows = new List<StudyTask>();
        while (reader.Read())
        {
            rows.Add(new StudyTask(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3), reader.IsDBNull(4) ? null : DateTime.Parse(reader.GetString(4)), Enum.Parse<TaskStatusKind>(reader.GetString(5)), reader.GetInt32(6)));
        }
        return rows;
    }

    public IReadOnlyList<string> GetSubjects()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Name FROM Subjects WHERE IsDeleted = 0 ORDER BY Name";
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read())
        {
            rows.Add(reader.GetString(0));
        }
        if (!rows.Contains("通用", StringComparer.OrdinalIgnoreCase))
        {
            rows.Insert(0, "通用");
        }
        return rows;
    }

    public bool SubjectExists(string subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            return false;
        }

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Subjects WHERE Name = $name AND IsDeleted = 0";
        command.Parameters.AddWithValue("$name", subject.Trim());
        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    public void AddSubject(string subject)
    {
        using var connection = Open();
        ActivateSubject(connection, subject);
    }

    public void RenameSubject(string oldSubject, string newSubject)
    {
        if (string.IsNullOrWhiteSpace(oldSubject) || string.IsNullOrWhiteSpace(newSubject))
        {
            return;
        }

        using var connection = Open();
        ActivateSubject(connection, newSubject.Trim());
        ExecuteSubjectUpdate(connection, "Tasks", oldSubject.Trim(), newSubject.Trim());
        ExecuteSubjectUpdate(connection, "FocusSessions", oldSubject.Trim(), newSubject.Trim());
        using var rename = connection.CreateCommand();
        rename.CommandText = """
UPDATE Subjects SET IsDeleted = 1 WHERE Name = $oldSubject;
UPDATE Subjects SET IsDeleted = 0 WHERE Name = $newSubject;
""";
        rename.Parameters.AddWithValue("$oldSubject", oldSubject.Trim());
        rename.Parameters.AddWithValue("$newSubject", newSubject.Trim());
        rename.ExecuteNonQuery();
    }

    public void DeleteSubject(string subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            return;
        }

        using var connection = Open();
        ExecuteSubjectUpdate(connection, "Tasks", subject.Trim(), "通用");
        ExecuteSubjectUpdate(connection, "FocusSessions", subject.Trim(), "通用");
        ActivateSubject(connection, "通用");
        using var delete = connection.CreateCommand();
        delete.CommandText = "UPDATE Subjects SET IsDeleted = 1 WHERE Name = $subject AND Name <> '通用'";
        delete.Parameters.AddWithValue("$subject", subject.Trim());
        delete.ExecuteNonQuery();
    }

    private static void ExecuteSubjectUpdate(SqliteConnection connection, string table, string oldSubject, string newSubject)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE {table} SET Subject = $newSubject WHERE Subject = $oldSubject";
        command.Parameters.AddWithValue("$newSubject", newSubject);
        command.Parameters.AddWithValue("$oldSubject", oldSubject);
        command.ExecuteNonQuery();
    }

    private void SeedDefaultSubjects()
    {
        using var connection = Open();
        foreach (var subject in new[] { "通用", "计算机组成原理", "数学", "英语", "政治", "数据结构" })
        {
            AddSubjectIfMissing(connection, subject);
        }
    }

    private void SeedSubjectsFromExistingData()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
SELECT Subject FROM FocusSessions WHERE Subject <> ''
UNION
SELECT Subject FROM Tasks WHERE Subject <> ''
""";
        using var reader = command.ExecuteReader();
        var subjects = new List<string>();
        while (reader.Read())
        {
            subjects.Add(reader.GetString(0));
        }
        reader.Close();

        foreach (var subject in subjects)
        {
            AddSubjectIfMissing(connection, subject);
        }
    }

    private static void AddSubjectIfMissing(SqliteConnection connection, string subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            subject = "通用";
        }

        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO Subjects (Name, IsDeleted) VALUES ($name, 0)";
        command.Parameters.AddWithValue("$name", subject.Trim());
        command.ExecuteNonQuery();
    }

    private static void ActivateSubject(SqliteConnection connection, string subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            subject = "通用";
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
INSERT INTO Subjects (Name, IsDeleted) VALUES ($name, 0)
ON CONFLICT(Name) DO UPDATE SET IsDeleted = 0
""";
        command.Parameters.AddWithValue("$name", subject.Trim());
        command.ExecuteNonQuery();
    }

    private static int GetMaxTaskSortOrder(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COALESCE(MAX(SortOrder), 0) FROM Tasks";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int? GetTaskSortOrder(SqliteConnection connection, SqliteTransaction transaction, long taskId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT SortOrder FROM Tasks WHERE Id = $id";
        command.Parameters.AddWithValue("$id", taskId);
        var value = command.ExecuteScalar();
        return value is null ? null : Convert.ToInt32(value);
    }

    public void AddTask(string title, string subject, int estimatedMinutes, int priority)
    {
        using var connection = Open();
        ActivateSubject(connection, subject);
        using var command = connection.CreateCommand();
        command.CommandText = """
INSERT INTO Tasks (Title, Subject, EstimatedMinutes, DueAt, Status, Priority, SortOrder)
VALUES ($title, $subject, $estimated, NULL, $status, $priority, (SELECT COALESCE(MAX(SortOrder), 0) + 1000 FROM Tasks))
""";
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$subject", subject);
        command.Parameters.AddWithValue("$estimated", estimatedMinutes);
        command.Parameters.AddWithValue("$status", TaskStatusKind.Todo.ToString());
        command.Parameters.AddWithValue("$priority", priority);
        command.ExecuteNonQuery();
    }

    public long InsertTaskAfter(long anchorTaskId, string title, string subject, int estimatedMinutes, int priority)
    {
        using var connection = Open();
        ActivateSubject(connection, subject);
        using var transaction = connection.BeginTransaction();
        var anchorOrder = GetTaskSortOrder(connection, transaction, anchorTaskId) ?? GetMaxTaskSortOrder(connection, transaction);
        using (var shift = connection.CreateCommand())
        {
            shift.Transaction = transaction;
            shift.CommandText = "UPDATE Tasks SET SortOrder = SortOrder + 1000 WHERE SortOrder > $anchorOrder";
            shift.Parameters.AddWithValue("$anchorOrder", anchorOrder);
            shift.ExecuteNonQuery();
        }

        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
INSERT INTO Tasks (Title, Subject, EstimatedMinutes, DueAt, Status, Priority, SortOrder)
VALUES ($title, $subject, $estimated, NULL, $status, $priority, $sortOrder);
SELECT last_insert_rowid();
""";
        insert.Parameters.AddWithValue("$title", title);
        insert.Parameters.AddWithValue("$subject", subject);
        insert.Parameters.AddWithValue("$estimated", estimatedMinutes);
        insert.Parameters.AddWithValue("$status", TaskStatusKind.Todo.ToString());
        insert.Parameters.AddWithValue("$priority", priority);
        insert.Parameters.AddWithValue("$sortOrder", anchorOrder + 500);
        var id = (long)(insert.ExecuteScalar() ?? 0L);
        transaction.Commit();
        return id;
    }

    public void CompleteTask(long id)
    {
        SetTaskStatus(id, TaskStatusKind.Done);
    }

    public void SetTaskStatus(long id, TaskStatusKind status)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Tasks SET Status = $status WHERE Id = $id";
        command.Parameters.AddWithValue("$status", status.ToString());
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void UpdateTask(long id, string title, string subject)
    {
        using var connection = Open();
        ActivateSubject(connection, subject);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Tasks SET Title = $title, Subject = $subject WHERE Id = $id";
        command.Parameters.AddWithValue("$title", title.Trim());
        command.Parameters.AddWithValue("$subject", string.IsNullOrWhiteSpace(subject) ? "通用" : subject.Trim());
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void DeleteTask(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Tasks WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public long StartFocusSession(string goal, string subject, FocusModeKind mode, int plannedMinutes)
    {
        using var connection = Open();
        ActivateSubject(connection, subject);
        using var command = connection.CreateCommand();
        command.CommandText = """
INSERT INTO FocusSessions (StartedAt, EndedAt, Goal, Subject, Mode, PlannedMinutes, ActualMinutes, Interruptions, CompletedBy)
VALUES ($started, NULL, $goal, $subject, $mode, $planned, 0, 0, '');
SELECT last_insert_rowid();
""";
        command.Parameters.AddWithValue("$started", DateTime.Now.ToString("O"));
        command.Parameters.AddWithValue("$goal", goal);
        command.Parameters.AddWithValue("$subject", subject);
        command.Parameters.AddWithValue("$mode", mode.ToString());
        command.Parameters.AddWithValue("$planned", plannedMinutes);
        return (long)(command.ExecuteScalar() ?? 0L);
    }

    public void EndFocusSession(long id, int actualMinutes, int interruptions, string completedBy)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE FocusSessions SET EndedAt = $ended, ActualMinutes = $actual, Interruptions = $interruptions, CompletedBy = $completedBy WHERE Id = $id";
        command.Parameters.AddWithValue("$ended", DateTime.Now.ToString("O"));
        command.Parameters.AddWithValue("$actual", actualMinutes);
        command.Parameters.AddWithValue("$interruptions", interruptions);
        command.Parameters.AddWithValue("$completedBy", completedBy);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void AddActivity(string eventType, string appName, string processName, string url, string domain, string category, string title, int durationSeconds)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
INSERT INTO ActivityEvents (OccurredAt, EventType, AppName, ProcessName, Url, Domain, Category, Title, DurationSeconds)
VALUES ($at, $type, $app, $process, $url, $domain, $category, $title, $duration)
""";
        command.Parameters.AddWithValue("$at", DateTime.Now.ToString("O"));
        command.Parameters.AddWithValue("$type", eventType);
        command.Parameters.AddWithValue("$app", appName);
        command.Parameters.AddWithValue("$process", processName);
        command.Parameters.AddWithValue("$url", url);
        command.Parameters.AddWithValue("$domain", domain);
        command.Parameters.AddWithValue("$category", category);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$duration", durationSeconds);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<BlockRule> GetBlockRules()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
SELECT Id, TargetKind, PatternKind, Pattern, Category, Action, ScheduleScope, Priority, Enabled, Note
FROM BlockRules
ORDER BY Enabled DESC, Priority DESC, Action, Pattern
""";
        using var reader = command.ExecuteReader();
        var rows = new List<BlockRule>();
        while (reader.Read())
        {
            rows.Add(new BlockRule(
                reader.GetInt64(0),
                Parse(reader.GetString(1), RuleTargetKind.Website),
                Parse(reader.GetString(2), RulePatternKind.Domain),
                reader.GetString(3),
                reader.GetString(4),
                Parse(reader.GetString(5), RuleActionKind.Block),
                Parse(reader.GetString(6), RuleScheduleScope.FocusOnly),
                reader.GetInt32(7),
                reader.GetInt32(8) == 1,
                reader.GetString(9)));
        }
        return rows;
    }

    public void AddBlockRule(RuleTargetKind targetKind, RulePatternKind patternKind, string pattern, string category, RuleActionKind action, RuleScheduleScope scope, int priority, string note)
    {
        using var connection = Open();
        AddBlockRule(connection, targetKind, patternKind, pattern, category, action, scope, priority, true, note);
    }

    public void UpdateBlockRule(BlockRule rule)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
UPDATE BlockRules
SET Kind = $kind,
    Target = $target,
    Enabled = $enabled,
    StrictLevel = $strict,
    TargetKind = $targetKind,
    PatternKind = $patternKind,
    Pattern = $pattern,
    Category = $category,
    Action = $action,
    ScheduleScope = $scope,
    Priority = $priority,
    Note = $note
WHERE Id = $id
""";
        command.Parameters.AddWithValue("$kind", rule.TargetKind == RuleTargetKind.Process ? "Process" : "Website");
        command.Parameters.AddWithValue("$target", rule.Pattern);
        command.Parameters.AddWithValue("$enabled", rule.Enabled ? 1 : 0);
        command.Parameters.AddWithValue("$strict", rule.ScheduleScope == RuleScheduleScope.AllDay ? "all-day" : "focus");
        command.Parameters.AddWithValue("$targetKind", rule.TargetKind.ToString());
        command.Parameters.AddWithValue("$patternKind", rule.PatternKind.ToString());
        command.Parameters.AddWithValue("$pattern", rule.Pattern.Trim());
        command.Parameters.AddWithValue("$category", rule.Category.Trim());
        command.Parameters.AddWithValue("$action", rule.Action.ToString());
        command.Parameters.AddWithValue("$scope", rule.ScheduleScope.ToString());
        command.Parameters.AddWithValue("$priority", rule.Priority);
        command.Parameters.AddWithValue("$note", rule.Note.Trim());
        command.Parameters.AddWithValue("$id", rule.Id);
        command.ExecuteNonQuery();
    }

    public void AddBlockRuleIfMissing(RuleTargetKind targetKind, RulePatternKind patternKind, string pattern, string category, RuleActionKind action, RuleScheduleScope scope, int priority, string note)
    {
        using var connection = Open();
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM BlockRules WHERE Pattern = $pattern AND Action = $action";
        check.Parameters.AddWithValue("$pattern", pattern);
        check.Parameters.AddWithValue("$action", action.ToString());
        if (Convert.ToInt32(check.ExecuteScalar()) > 0)
        {
            return;
        }
        AddBlockRule(connection, targetKind, patternKind, pattern, category, action, scope, priority, true, note);
    }

    private static void AddBlockRule(SqliteConnection connection, RuleTargetKind targetKind, RulePatternKind patternKind, string pattern, string category, RuleActionKind action, RuleScheduleScope scope, int priority, bool enabled, string note)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
INSERT INTO BlockRules (Kind, Target, Enabled, StrictLevel, TargetKind, PatternKind, Pattern, Category, Action, ScheduleScope, Priority, Note)
VALUES ($kind, $target, $enabled, $strict, $targetKind, $patternKind, $pattern, $category, $action, $scope, $priority, $note)
""";
        command.Parameters.AddWithValue("$kind", targetKind == RuleTargetKind.Process ? "Process" : "Website");
        command.Parameters.AddWithValue("$target", pattern);
        command.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
        command.Parameters.AddWithValue("$strict", scope == RuleScheduleScope.AllDay ? "all-day" : "focus");
        command.Parameters.AddWithValue("$targetKind", targetKind.ToString());
        command.Parameters.AddWithValue("$patternKind", patternKind.ToString());
        command.Parameters.AddWithValue("$pattern", pattern);
        command.Parameters.AddWithValue("$category", category);
        command.Parameters.AddWithValue("$action", action.ToString());
        command.Parameters.AddWithValue("$scope", scope.ToString());
        command.Parameters.AddWithValue("$priority", priority);
        command.Parameters.AddWithValue("$note", note);
        command.ExecuteNonQuery();
    }

    public string GetSetting(string key, string fallback = "")
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Settings WHERE Key = $key";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as string ?? fallback;
    }

    public void SetSetting(string key, string value)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Settings (Key, Value) VALUES ($key, $value) ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    public void AddCheckIn(DateTime date, TimeSpan? wakeTime, TimeSpan? workstationTime, TimeSpan? shutdownTime, string note, string aiReview)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
INSERT INTO CheckIns (Date, Score, WakeTime, WorkstationTime, ShutdownTime, Note, AiReview)
VALUES ($date, 0, $wake, $workstation, $shutdown, $note, $review)
""";
        command.Parameters.AddWithValue("$date", date.Date.ToString("O"));
        command.Parameters.AddWithValue("$wake", wakeTime?.ToString(@"hh\:mm") ?? "");
        command.Parameters.AddWithValue("$workstation", workstationTime?.ToString(@"hh\:mm") ?? "");
        command.Parameters.AddWithValue("$shutdown", shutdownTime?.ToString(@"hh\:mm") ?? "");
        command.Parameters.AddWithValue("$note", note);
        command.Parameters.AddWithValue("$review", aiReview);
        command.ExecuteNonQuery();
    }

    public void UpdateCheckIn(CheckIn checkIn)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
UPDATE CheckIns
SET Date = $date,
    WakeTime = $wake,
    WorkstationTime = $workstation,
    ShutdownTime = $shutdown,
    Note = $note,
    AiReview = $review
WHERE Id = $id
""";
        command.Parameters.AddWithValue("$date", checkIn.Date.Date.ToString("O"));
        command.Parameters.AddWithValue("$wake", checkIn.WakeTime?.ToString(@"hh\:mm") ?? "");
        command.Parameters.AddWithValue("$workstation", checkIn.WorkstationTime?.ToString(@"hh\:mm") ?? "");
        command.Parameters.AddWithValue("$shutdown", checkIn.ShutdownTime?.ToString(@"hh\:mm") ?? "");
        command.Parameters.AddWithValue("$note", checkIn.Note);
        command.Parameters.AddWithValue("$review", checkIn.AiReview);
        command.Parameters.AddWithValue("$id", checkIn.Id);
        command.ExecuteNonQuery();
    }

    public void SaveCheckInEvent(DateTime date, string eventName, TimeSpan time)
    {
        using var connection = Open();
        var id = FindCheckInId(connection, date.Date);
        if (id is null)
        {
            using var insert = connection.CreateCommand();
            insert.CommandText = "INSERT INTO CheckIns (Date, Score, WakeTime, WorkstationTime, ShutdownTime, Note, AiReview) VALUES ($date, 0, '', '', '', '', '')";
            insert.Parameters.AddWithValue("$date", date.Date.ToString("O"));
            insert.ExecuteNonQuery();
            id = FindCheckInId(connection, date.Date);
        }

        var column = eventName switch
        {
            "wake" => "WakeTime",
            "workstation" => "WorkstationTime",
            "shutdown" => "ShutdownTime",
            _ => "Note"
        };

        using var update = connection.CreateCommand();
        update.CommandText = $"UPDATE CheckIns SET {column} = $time WHERE Id = $id";
        update.Parameters.AddWithValue("$time", time.ToString(@"hh\:mm"));
        update.Parameters.AddWithValue("$id", id!.Value);
        update.ExecuteNonQuery();
    }

    private static long? FindCheckInId(SqliteConnection connection, DateTime date)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id FROM CheckIns WHERE Date = $date ORDER BY Id DESC LIMIT 1";
        command.Parameters.AddWithValue("$date", date.Date.ToString("O"));
        var result = command.ExecuteScalar();
        return result is null ? null : Convert.ToInt64(result);
    }

    public IReadOnlyList<CheckIn> GetRecentCheckIns()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Date, WakeTime, WorkstationTime, ShutdownTime, Note, AiReview FROM CheckIns ORDER BY Date DESC, Id DESC LIMIT 30";
        using var reader = command.ExecuteReader();
        var rows = new List<CheckIn>();
        while (reader.Read())
        {
            rows.Add(new CheckIn(reader.GetInt64(0), DateTime.Parse(reader.GetString(1)), ParseTime(reader.GetString(2)), ParseTime(reader.GetString(3)), ParseTime(reader.GetString(4)), reader.GetString(5), reader.GetString(6)));
        }
        return rows;
    }

    public DailySummary GetDailySummary(DateTime date)
    {
        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);
        var timelineMinVisibleMinutes = GetTimelineMinVisibleMinutes();
        using var connection = Open();

        int focusMinutes = ScalarInt(connection, "SELECT COALESCE(SUM(ActualMinutes), 0) FROM FocusSessions WHERE StartedAt >= $start AND StartedAt < $end", dayStart, dayEnd);
        int completed = ScalarInt(connection, "SELECT COUNT(*) FROM Tasks WHERE Status = 'Done'", dayStart, dayEnd);
        int pending = ScalarInt(connection, "SELECT COUNT(*) FROM Tasks WHERE Status <> 'Done'", dayStart, dayEnd);
        var domains = QueryPairs(connection, """
SELECT Domain, COALESCE(SUM(DurationSeconds), 0)
FROM ActivityEvents
WHERE Domain <> ''
  AND OccurredAt >= $start AND OccurredAt < $end
  AND COALESCE(NULLIF(Category, ''), '') NOT IN ('学习', 'AI问答')
  AND Url NOT LIKE '%bilibili.com/video/BV1qG41197E4%'
  AND Domain NOT LIKE '%chatgpt.com%'
  AND Domain NOT LIKE '%openai.com%'
  AND Domain NOT LIKE '%gemini.google.com%'
GROUP BY Domain
ORDER BY 2 DESC
LIMIT 8
""", dayStart, dayEnd);
        var processes = QueryPairs(connection, "SELECT ProcessName, COUNT(*) FROM ActivityEvents WHERE EventType LIKE 'blocked%' AND OccurredAt >= $start AND OccurredAt < $end GROUP BY ProcessName ORDER BY 2 DESC LIMIT 8", dayStart, dayEnd);
        return new DailySummary(
            dayStart,
            focusMinutes,
            completed,
            pending,
            domains,
            processes,
            GetTimeline(connection, dayStart, dayEnd, timelineMinVisibleMinutes),
            GetSubjectSlices(connection, dayStart, dayEnd),
            GetDistractionSlices(connection, dayStart, dayEnd),
            GetAppUsageSlices(connection, dayStart, dayEnd));
    }

    private int GetTimelineMinVisibleMinutes()
    {
        return int.TryParse(GetSetting("timeline.minVisibleMinutes", "2"), out var value)
            ? Math.Clamp(value, 0, 120)
            : 2;
    }

    private static IReadOnlyList<TimelineItem> GetTimeline(SqliteConnection connection, DateTime start, DateTime end, int minVisibleMinutes)
    {
        var rows = new List<TimelineItem>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT StartedAt, EndedAt, Goal, Subject, ActualMinutes FROM FocusSessions WHERE StartedAt >= $start AND StartedAt < $end ORDER BY StartedAt";
            command.Parameters.AddWithValue("$start", start.ToString("O"));
            command.Parameters.AddWithValue("$end", end.ToString("O"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var started = DateTime.Parse(reader.GetString(0));
                DateTime? ended = reader.IsDBNull(1) ? null : DateTime.Parse(reader.GetString(1));
                rows.Add(new TimelineItem(started, ended, "专注", reader.GetString(2), reader.GetString(3), reader.GetInt32(4)));
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
SELECT OccurredAt, EventType, Url, Domain, ProcessName, Category, Title, DurationSeconds
FROM ActivityEvents
WHERE OccurredAt >= $start AND OccurredAt < $end
  AND (EventType LIKE 'blocked%' OR EventType = 'browser-tab' OR EventType = 'active-window')
  AND NOT (EventType = 'active-window' AND lower(ProcessName) IN ('kaoyanguardian.app', 'msedge'))
ORDER BY OccurredAt
""";
            command.Parameters.AddWithValue("$start", start.ToString("O"));
            command.Parameters.AddWithValue("$end", end.ToString("O"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var at = DateTime.Parse(reader.GetString(0));
                var eventType = reader.GetString(1);
                var url = reader.GetString(2);
                var domain = reader.GetString(3);
                var process = reader.GetString(4);
                var category = NormalizeCategory(url, domain, reader.GetString(5));
                var durationSeconds = Math.Max(1, reader.GetInt32(7));
                var isBlocked = eventType.StartsWith("blocked", StringComparison.OrdinalIgnoreCase);
                var kind = isBlocked ? "封锁" : category == "学习" ? "学习" : eventType == "active-window" ? "软件" : "浏览";
                var title = category == "学习"
                    ? "计算机组成原理"
                    : !string.IsNullOrWhiteSpace(domain) ? domain : process;
                rows.Add(new TimelineItem(at, at.AddSeconds(durationSeconds), kind, title, category, Math.Max(1, durationSeconds / 60)));
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT Date, WakeTime, WorkstationTime, ShutdownTime, Note FROM CheckIns WHERE Date >= $start AND Date < $end";
            command.Parameters.AddWithValue("$start", start.ToString("O"));
            command.Parameters.AddWithValue("$end", end.ToString("O"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var date = DateTime.Parse(reader.GetString(0));
                var wake = ParseTime(reader.GetString(1));
                var workstation = ParseTime(reader.GetString(2));
                var shutdown = ParseTime(reader.GetString(3));
                if (wake is not null)
                {
                    rows.Add(new TimelineItem(date.Add(wake.Value), null, "打卡", "起床", reader.GetString(4), 0));
                }
                if (workstation is not null)
                {
                    rows.Add(new TimelineItem(date.Add(workstation.Value), null, "打卡", "到达工位", reader.GetString(4), 0));
                }
                if (shutdown is not null)
                {
                    rows.Add(new TimelineItem(date.Add(shutdown.Value), null, "打卡", "睡觉", reader.GetString(4), 0));
                }
            }
        }

        return MergeTimeline(rows.OrderBy(r => r.StartedAt).ToList(), minVisibleMinutes)
            .OrderByDescending(r => r.StartedAt)
            .ToList();
    }

    private static IReadOnlyList<ChartSlice> GetSubjectSlices(SqliteConnection connection, DateTime start, DateTime end)
    {
        var colors = new[] { "#8FA7A0", "#C9A66B", "#9CA7BF", "#B98F8A", "#A8A29E" };
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Subject, COALESCE(SUM(ActualMinutes), 0) FROM FocusSessions WHERE StartedAt >= $start AND StartedAt < $end GROUP BY Subject ORDER BY 2 DESC";
        command.Parameters.AddWithValue("$start", start.ToString("O"));
        command.Parameters.AddWithValue("$end", end.ToString("O"));
        using var reader = command.ExecuteReader();
        var rows = new List<ChartSlice>();
        var i = 0;
        while (reader.Read())
        {
            rows.Add(new ChartSlice(reader.GetString(0), reader.GetInt32(1), colors[i++ % colors.Length]));
        }
        return rows;
    }

    private static IReadOnlyList<ChartSlice> GetDistractionSlices(SqliteConnection connection, DateTime start, DateTime end)
    {
        var colors = new[] { "#B98F8A", "#C6A679", "#8D9A8B", "#A5A8B7", "#9B8E86" };
        using var command = connection.CreateCommand();
        command.CommandText = """
SELECT COALESCE(NULLIF(Category, ''), Domain), COALESCE(SUM(DurationSeconds), 0)
FROM ActivityEvents
WHERE OccurredAt >= $start AND OccurredAt < $end
  AND (Domain <> '' OR Category <> '')
  AND COALESCE(NULLIF(Category, ''), '') NOT IN ('学习', 'AI问答')
  AND Url NOT LIKE '%bilibili.com/video/BV1qG41197E4%'
  AND Domain NOT LIKE '%chatgpt.com%'
  AND Domain NOT LIKE '%openai.com%'
  AND Domain NOT LIKE '%gemini.google.com%'
GROUP BY 1
ORDER BY 2 DESC
LIMIT 5
""";
        command.Parameters.AddWithValue("$start", start.ToString("O"));
        command.Parameters.AddWithValue("$end", end.ToString("O"));
        using var reader = command.ExecuteReader();
        var rows = new List<ChartSlice>();
        var i = 0;
        while (reader.Read())
        {
            rows.Add(new ChartSlice(reader.GetString(0), Math.Max(1, reader.GetInt32(1) / 60), colors[i++ % colors.Length]));
        }
        return rows;
    }

    private static IReadOnlyList<AppUsageSlice> GetAppUsageSlices(SqliteConnection connection, DateTime start, DateTime end)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
SELECT ProcessName,
       COALESCE(MAX(NULLIF(Title, '')), ProcessName),
       COALESCE(SUM(DurationSeconds), 0),
       MAX(CASE WHEN Category = '专注期' THEN 1 ELSE 0 END)
FROM ActivityEvents
WHERE OccurredAt >= $start AND OccurredAt < $end
  AND EventType = 'active-window'
  AND ProcessName <> ''
  AND lower(ProcessName) NOT IN ('kaoyanguardian.app', 'msedge')
GROUP BY ProcessName
ORDER BY 3 DESC
LIMIT 10
""";
        command.Parameters.AddWithValue("$start", start.ToString("O"));
        command.Parameters.AddWithValue("$end", end.ToString("O"));
        using var reader = command.ExecuteReader();
        var rows = new List<AppUsageSlice>();
        while (reader.Read())
        {
            rows.Add(new AppUsageSlice(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt32(3) == 1));
        }
        return rows;
    }

    private static IReadOnlyList<TimelineItem> MergeTimeline(IReadOnlyList<TimelineItem> source, int minVisibleMinutes)
    {
        var merged = new List<TimelineItem>();
        foreach (var item in source)
        {
            if (item.Kind is "封锁" or "打卡" or "专注")
            {
                merged.Add(item);
                continue;
            }

            var last = merged.LastOrDefault();
            if (last is not null
                && last.Kind == item.Kind
                && last.Title == item.Title
                && last.Detail == item.Detail
                && last.EndedAt is not null
                && (item.StartedAt - last.EndedAt.Value).TotalSeconds <= 120)
            {
                var end = item.EndedAt ?? item.StartedAt;
                var minutes = Math.Max(1, (int)Math.Round((end - last.StartedAt).TotalMinutes));
                merged[^1] = last with { EndedAt = end, DurationMinutes = minutes };
                continue;
            }

            merged.Add(item);
        }
        var visible = merged
            .Where(item => IsImportantTimelineItem(item) || item.DurationMinutes > minVisibleMinutes)
            .ToList();
        return MergeAdjacentVisibleTimeline(visible);
    }

    private static bool IsImportantTimelineItem(TimelineItem item)
    {
        return item.Kind is "封锁" or "打卡" or "专注";
    }

    private static IReadOnlyList<TimelineItem> MergeAdjacentVisibleTimeline(IReadOnlyList<TimelineItem> source)
    {
        var merged = new List<TimelineItem>();
        foreach (var item in source)
        {
            var last = merged.LastOrDefault();
            if (last is not null
                && !IsImportantTimelineItem(last)
                && !IsImportantTimelineItem(item)
                && last.Kind == item.Kind
                && last.Title == item.Title
                && last.Detail == item.Detail)
            {
                merged[^1] = last with
                {
                    EndedAt = item.EndedAt ?? last.EndedAt,
                    DurationMinutes = last.DurationMinutes + item.DurationMinutes
                };
                continue;
            }

            merged.Add(item);
        }
        return merged;
    }

    public static string NormalizeCategory(string url, string domain, string category)
    {
        if (IsComputerOrganizationCourse(url))
        {
            return "学习";
        }

        if (IsAiQuestionTool(url, domain))
        {
            return "AI问答";
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            return category;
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

    public static bool IsComputerOrganizationCourse(string url)
    {
        return url.Contains("bilibili.com/video/BV1qG41197E4", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAiQuestionTool(string url, string domain)
    {
        var value = $"{domain} {url}".ToLowerInvariant();
        return value.Contains("chatgpt.com")
            || value.Contains("openai.com")
            || value.Contains("gemini.google.com");
    }

    private static int ScalarInt(SqliteConnection connection, string sql, DateTime start, DateTime end)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$start", start.ToString("O"));
        command.Parameters.AddWithValue("$end", end.ToString("O"));
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static IReadOnlyList<(string, int)> QueryPairs(SqliteConnection connection, string sql, DateTime start, DateTime end)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$start", start.ToString("O"));
        command.Parameters.AddWithValue("$end", end.ToString("O"));
        using var reader = command.ExecuteReader();
        var pairs = new List<(string, int)>();
        while (reader.Read())
        {
            pairs.Add((reader.GetString(0), reader.GetInt32(1)));
        }
        return pairs;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static T Parse<T>(string value, T fallback) where T : struct
    {
        return Enum.TryParse<T>(value, true, out var parsed) ? parsed : fallback;
    }

    private static TimeSpan? ParseTime(string value)
    {
        return TimeSpan.TryParse(value, out var time) ? time : null;
    }
}
