using KaoyanGuardian.App.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using WpfButton = System.Windows.Controls.Button;
using WpfCheckBox = System.Windows.Controls.CheckBox;
using WpfComboBox = System.Windows.Controls.ComboBox;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfKey = System.Windows.Input.Key;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfMessageBox = System.Windows.MessageBox;
using WpfPoint = System.Windows.Point;
using WpfRectangle = System.Windows.Shapes.Rectangle;
using WpfSize = System.Windows.Size;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace KaoyanGuardian.App;

public partial class MainWindow : Window
{
    private readonly GuardianStore _store = new();
    private readonly FocusService _focus;
    private readonly LocalBridgeServer _bridge;
    private readonly ProcessMonitorService _processMonitor;
    private readonly OpenAiAssistantService _assistant;
    private readonly HostsBlocker _hostsBlocker;
    private readonly PasswordService _passwordService;
    private readonly Forms.NotifyIcon _notifyIcon;
    private long? _pendingTodoFocusTaskId;
    private bool _reallyExit;

    public MainWindow()
    {
        InitializeComponent();
        _focus = new FocusService(_store);
        _bridge = new LocalBridgeServer(_store, _focus);
        _processMonitor = new ProcessMonitorService(_store, _focus);
        _assistant = new OpenAiAssistantService(_store);
        _hostsBlocker = new HostsBlocker(_store);
        _passwordService = new PasswordService(_store);
        _notifyIcon = CreateNotifyIcon();

        _focus.PropertyChanged += (_, _) => RefreshFocusUi();
        Loaded += (_, _) => StartServices();
        Closing += MainWindow_Closing;
    }

    private Forms.NotifyIcon CreateNotifyIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("显示", null, (_, _) => ShowFromTray());
        menu.Items.Add("退出", null, (_, _) =>
        {
            _reallyExit = true;
            Close();
        });

        return new Forms.NotifyIcon
        {
            Text = "考研专注管家",
            Icon = Drawing.SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = menu
        };
    }

    private void StartServices()
    {
        _bridge.Start();
        _processMonitor.Start();
        StudyCalendar.SelectedDate = DateTime.Today;
        ModelBox.Text = _store.GetSetting("openai.model", "gpt-4.1-mini");
        TimelineMinVisibleBox.Text = _store.GetSetting("timeline.minVisibleMinutes", "2");
        StatusText.Text = StartupService.IsEnabled()
            ? "本地监督服务运行中，已启用开机自启"
            : "本地监督服务运行中，浏览器扩展可上报活动";
        RefreshAll();
        if (InstallerService.RunFirstLaunchSetup(_store))
        {
            WpfMessageBox.Show(
                "已创建桌面快捷方式。\n\n如果浏览器扩展目录和扩展管理页已打开，请在 Edge/Chrome 的扩展页开启“开发人员模式”，选择“加载解压缩的扩展”，然后选择 browser-extension 文件夹。\n\n浏览器安全限制不允许普通 exe 静默安装扩展，所以这里采用引导安装。",
                "首次使用引导",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_reallyExit)
        {
            e.Cancel = true;
            Hide();
            _notifyIcon.ShowBalloonTip(1200, "考研专注管家", "已最小化到托盘，监督服务仍在运行。", Forms.ToolTipIcon.Info);
            return;
        }

        _bridge.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void RefreshAll()
    {
        RefreshTasks();
        var subjects = _store.GetSubjects();
        FocusSubjectBox.ItemsSource = subjects;
        RulesGrid.ItemsSource = _store.GetBlockRules().Select(EditableBlockRule.From).ToList();
        CheckInsGrid.ItemsSource = _store.GetRecentCheckIns().Select(EditableCheckInRow.From).ToList();
        RefreshCheckInHeatMap();
        RefreshFocusUi();
        RefreshSummary();
    }

    private void RefreshTasks()
    {
        TodoPanel.Children.Clear();
        foreach (var task in _store.GetTasks())
        {
            var isDone = task.Status == TaskStatusKind.Done;
            var row = new Border
            {
                Tag = task,
                Margin = new Thickness(0, 4, 0, 4),
                Padding = new Thickness(8, 6, 8, 6),
                Background = isDone
                    ? new SolidColorBrush(WpfColor.FromRgb(232, 229, 222))
                    : WpfBrushes.Transparent,
                BorderThickness = new Thickness(0),
                Opacity = isDone ? 0.72 : 1
            };
            var panel = new DockPanel { LastChildFill = true };
            var checkBox = new WpfCheckBox
            {
                IsChecked = task.Status == TaskStatusKind.Done,
                Tag = task,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            checkBox.Click += TodoCheckBox_Click;

            var deleteButton = new WpfButton
            {
                Content = "删除",
                Tag = task,
                Width = 56,
                Height = 28,
                Margin = new Thickness(10, 0, 0, 0),
                Padding = new Thickness(4, 0, 4, 0),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            deleteButton.Click += DeleteTaskButton_Click;

            var titleBox = new WpfTextBox
            {
                Text = task.Title,
                Tag = task,
                FontSize = 16,
                VerticalAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = WpfBrushes.Transparent,
                TextDecorations = isDone ? TextDecorations.Strikethrough : null,
                Foreground = isDone
                    ? new SolidColorBrush(WpfColor.FromRgb(119, 123, 115))
                    : new SolidColorBrush(WpfColor.FromRgb(53, 58, 54))
            };
            titleBox.LostFocus += TodoTextBox_LostFocus;
            titleBox.KeyDown += TodoTextBox_KeyDown;

            DockPanel.SetDock(checkBox, Dock.Left);
            DockPanel.SetDock(deleteButton, Dock.Right);
            panel.Children.Add(checkBox);
            panel.Children.Add(deleteButton);
            panel.Children.Add(titleBox);
            row.Child = panel;
            TodoPanel.Children.Add(row);
            if (_pendingTodoFocusTaskId == task.Id)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    titleBox.Focus();
                    titleBox.CaretIndex = titleBox.Text.Length;
                }), DispatcherPriority.Background);
                _pendingTodoFocusTaskId = null;
            }
        }
    }

    private void TodoCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is WpfCheckBox { Tag: StudyTask task, IsChecked: bool isChecked })
        {
            _store.SetTaskStatus(task.Id, isChecked ? TaskStatusKind.Done : TaskStatusKind.Todo);
            RefreshAll();
        }
    }

    private void DeleteTaskButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { Tag: StudyTask task })
        {
            DeleteTaskAndMoveFocus(task.Id);
        }
    }

    private void TodoTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        SaveTodoRowFromChild(sender);
    }

    private void TodoTextBox_KeyDown(object sender, WpfKeyEventArgs e)
    {
        if ((e.Key == WpfKey.Delete || e.Key == WpfKey.Back)
            && sender is WpfTextBox { Tag: StudyTask task } textBox
            && string.IsNullOrWhiteSpace(textBox.Text))
        {
            DeleteTaskAndMoveFocus(task.Id);
            e.Handled = true;
            return;
        }

        if (e.Key != WpfKey.Enter)
        {
            return;
        }

        SaveTodoRowFromChild(sender);
        if (sender is WpfTextBox { Tag: StudyTask currentTask })
        {
            _pendingTodoFocusTaskId = _store.InsertTaskAfter(currentTask.Id, "", currentTask.Subject, 30, 1);
        }
        RefreshAll();
        e.Handled = true;
    }

    private void DeleteTaskAndMoveFocus(long taskId)
    {
        var tasks = _store.GetTasks();
        var index = tasks.ToList().FindIndex(t => t.Id == taskId);
        long? nextFocusId = null;
        if (tasks.Count > 1)
        {
            nextFocusId = index > 0
                ? tasks[index - 1].Id
                : tasks[1].Id;
        }

        _store.DeleteTask(taskId);
        _pendingTodoFocusTaskId = nextFocusId;
        RefreshAll();
    }

    private void SaveTodoRowFromChild(object sender)
    {
        if (sender is not FrameworkElement element || element.Tag is not StudyTask task)
        {
            return;
        }

        var row = FindParent<Border>(element);
        if (row is null)
        {
            return;
        }

        var title = FindChild<WpfTextBox>(row)?.Text.Trim() ?? task.Title;
        _store.UpdateTask(task.Id, title, task.Subject);
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        var current = VisualTreeHelper.GetParent(child);
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
            {
                return match;
            }
            var nested = FindChild<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }
        return null;
    }

    private void RefreshFocusUi()
    {
        if (_focus.IsActive)
        {
            TimerText.Text = _focus.Mode == FocusModeKind.Countdown
                ? _focus.Remaining.ToString(@"mm\:ss")
                : _focus.Elapsed.ToString(@"hh\:mm\:ss");
            StatusText.Text = $"专注中：{_focus.Subject} / {_focus.Goal}";
        }
        else
        {
            TimerText.Text = "25:00";
            StatusText.Text = "本地监督服务运行中";
        }
    }

    private void RefreshSummary()
    {
        var summary = _store.GetDailySummary(DateTime.Today);
        DailySummaryText.Text =
            $"今日专注：{summary.FocusMinutes} 分钟\n" +
            $"任务：完成 {summary.CompletedTasks} / 待完成 {summary.PendingTasks}\n" +
            $"分心网站：{FormatPairs(summary.DistractingDomains)}\n" +
            $"封锁触发：{FormatPairs(summary.BlockedProcesses)}";

        TimelineList.ItemsSource = BuildTimelineDisplay(summary.Timeline);
        SoftwareUsageList.ItemsSource = summary.AppUsageSlices
            .Select(a => $"软件  {a.ProcessName}  {Math.Max(1, a.Seconds / 60)}分钟  {(a.InFocus ? "专注期" : "非专注")}")
            .Concat(summary.DistractingDomains.Select(d => $"网站  {d.Domain}  {Math.Max(1, d.Seconds / 60)}分钟"))
            .ToArray();
        DrawPie(SubjectPieCanvas, summary.SubjectSlices, "暂无学习记录");
        DrawPie(DistractionPieCanvas, summary.DistractionSlices, "暂无分心记录");
    }

    private static string FormatTimelineItem(TimelineItem item)
    {
        var end = item.EndedAt is null ? "" : $"-{item.EndedAt:HH:mm}";
        var duration = item.DurationMinutes > 0 ? $" / {item.DurationMinutes}分钟" : "";
        var detail = string.IsNullOrWhiteSpace(item.Detail) ? "" : $" / {item.Detail}";
        return $"{item.StartedAt:HH:mm}{end} / {item.Kind} / {item.Title}{detail}{duration}";
    }

    private static string[] BuildTimelineDisplay(IReadOnlyList<TimelineItem> timeline)
    {
        return timeline
            .GroupBy(item => new DateTime(item.StartedAt.Year, item.StartedAt.Month, item.StartedAt.Day, item.StartedAt.Hour, item.StartedAt.Minute, 0))
            .OrderByDescending(group => group.Key)
            .Select(group =>
            {
                var items = group.OrderByDescending(item => item.DurationMinutes).ToArray();
                if (items.Length == 1)
                {
                    return FormatTimelineItem(items[0]);
                }

                return $"{group.Key:HH:mm} / 并列 / " + string.Join("；", items.Select(FormatCompactTimelineItem));
            })
            .ToArray();
    }

    private static string FormatCompactTimelineItem(TimelineItem item)
    {
        var duration = item.DurationMinutes > 0 ? $"{item.DurationMinutes}分钟" : "节点";
        var detail = string.IsNullOrWhiteSpace(item.Detail) ? "" : $"({item.Detail})";
        return $"{item.Kind}:{item.Title}{detail} {duration}";
    }

    private static string FormatPairs<T>(IReadOnlyList<(T Name, int Value)> pairs)
    {
        return pairs.Count == 0 ? "暂无" : string.Join("，", pairs.Select(p => $"{p.Name}:{p.Value}"));
    }

    private static void DrawPie(Canvas canvas, IReadOnlyList<ChartSlice> slices, string emptyText)
    {
        canvas.Children.Clear();
        var width = Math.Max(canvas.Width, 260);
        var center = new WpfPoint(82, 96);
        const double radius = 72;
        if (slices.Count == 0 || slices.Sum(s => s.Value) <= 0)
        {
            canvas.Children.Add(new TextBlock
            {
                Text = emptyText,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(119, 123, 115)),
                FontSize = 14,
                Margin = new Thickness(72, 88, 0, 0)
            });
            return;
        }

        var total = slices.Sum(s => Math.Max(1, s.Value));
        var angle = -90.0;
        if (slices.Count == 1)
        {
            var only = slices[0];
            var ellipse = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Fill = (SolidColorBrush)new BrushConverter().ConvertFromString(only.Color)!,
                Stroke = WpfBrushes.White,
                StrokeThickness = 1
            };
            Canvas.SetLeft(ellipse, center.X - radius);
            Canvas.SetTop(ellipse, center.Y - radius);
            canvas.Children.Add(ellipse);
        }
        else
        {
            foreach (var slice in slices)
            {
                var sweep = 360.0 * Math.Max(1, slice.Value) / total;
                var path = new Path
                {
                    Fill = (SolidColorBrush)new BrushConverter().ConvertFromString(slice.Color)!,
                    Stroke = WpfBrushes.White,
                    StrokeThickness = 1
                };
                var geometry = new PathGeometry();
                var figure = new PathFigure { StartPoint = center };
                var start = PointOnCircle(center, radius, angle);
                var end = PointOnCircle(center, radius, angle + sweep);
                figure.Segments.Add(new LineSegment(start, true));
                figure.Segments.Add(new ArcSegment(end, new WpfSize(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true));
                figure.Segments.Add(new LineSegment(center, true));
                geometry.Figures.Add(figure);
                path.Data = geometry;
                canvas.Children.Add(path);
                angle += sweep;
            }
        }

        var legendLeft = Math.Min(166, width - 112);
        var legendTop = 8.0;
        foreach (var slice in slices.Take(5))
        {
            var swatch = new WpfRectangle
            {
                Width = 10,
                Height = 10,
                Fill = (SolidColorBrush)new BrushConverter().ConvertFromString(slice.Color)!
            };
            Canvas.SetLeft(swatch, legendLeft);
            Canvas.SetTop(swatch, legendTop + 4);
            canvas.Children.Add(swatch);
            var label = new TextBlock
            {
                Text = $"{slice.Label} {slice.Value}",
                FontSize = 12,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(81, 86, 80)),
                Width = 120,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Canvas.SetLeft(label, legendLeft + 16);
            Canvas.SetTop(label, legendTop);
            canvas.Children.Add(label);
            legendTop += 24;
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshAll();
    }

    private static WpfPoint PointOnCircle(WpfPoint center, double radius, double angleDegrees)
    {
        var radians = Math.PI * angleDegrees / 180.0;
        return new WpfPoint(center.X + radius * Math.Cos(radians), center.Y + radius * Math.Sin(radians));
    }

    private void StartFocusButton_Click(object sender, RoutedEventArgs e)
    {
        var mode = ((ComboBoxItem)FocusModeBox.SelectedItem).Content?.ToString() == "正向计时"
            ? FocusModeKind.Stopwatch
            : FocusModeKind.Countdown;
        if (!int.TryParse(FocusMinutesBox.Text, out var minutes))
        {
            minutes = 25;
        }
        if (mode == FocusModeKind.Stopwatch)
        {
            minutes = 0;
        }
        _focus.Start(FocusGoalBox.Text, FocusSubjectBox.Text, mode, minutes);
        RefreshAll();
    }

    private void StopFocusButton_Click(object sender, RoutedEventArgs e)
    {
        if (_focus.IsActive && !_passwordService.Verify(AskPassword("输入解锁密码以结束专注")))
        {
            WpfMessageBox.Show("密码错误。", "解锁失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            _store.AddActivity("unlock-failed", "KaoyanGuardian", "KaoyanGuardian", "", "", "", "Stop focus", 0);
            return;
        }
        _store.AddActivity("unlock-success", "KaoyanGuardian", "KaoyanGuardian", "", "", "", "Stop focus", 0);
        _focus.Stop("manual");
        RefreshAll();
    }

    private void AddTaskButton_Click(object sender, RoutedEventArgs e)
    {
        AddQuickTask();
    }

    private void NewTaskBox_KeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == WpfKey.Enter)
        {
            AddQuickTask();
            e.Handled = true;
        }
    }

    private void AddQuickTask()
    {
        if (string.IsNullOrWhiteSpace(NewTaskBox.Text))
        {
            return;
        }
        _store.AddTask(NewTaskBox.Text.Trim(), "通用", 30, 1);
        NewTaskBox.Text = "";
        RefreshAll();
    }

    private void CompleteTaskButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshAll();
    }

    private void AddRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(RulePatternBox.Text))
        {
            return;
        }

        var action = ParseCombo(RuleActionBox, RuleActionKind.Block);
        var targetKind = ParseCombo(RuleTargetKindBox, RuleTargetKind.Website);
        var patternKind = ParseCombo(RulePatternKindBox, RulePatternKind.Domain);
        var scope = ParseCombo(RuleScopeBox, RuleScheduleScope.FocusOnly);
        if (!int.TryParse(RulePriorityBox.Text, out var priority))
        {
            priority = action == RuleActionKind.Allow ? 100 : 30;
        }
        _store.AddBlockRule(targetKind, patternKind, RulePatternBox.Text.Trim(), RuleCategoryBox.Text.Trim(), action, scope, priority, RuleNoteBox.Text.Trim());
        RefreshAll();
    }

    private void RulesGrid_RowEditEnding(object sender, DataGridRowEditEndingEventArgs e)
    {
        SaveRuleRowLater(e.Row.Item);
    }

    private void RulesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        SaveRuleRowLater(e.Row.Item);
    }

    private void SaveRuleRowLater(object row)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (row is not EditableBlockRule editable || string.IsNullOrWhiteSpace(editable.Pattern))
            {
                return;
            }

            _store.UpdateBlockRule(editable.ToBlockRule());
            RefreshSummary();
        }), DispatcherPriority.Background);
    }

    private static T ParseCombo<T>(WpfComboBox combo, T fallback) where T : struct
    {
        var text = (combo.SelectedItem as ComboBoxItem)?.Content?.ToString();
        return Enum.TryParse<T>(text, out var value) ? value : fallback;
    }

    private void ApplyHostsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _hostsBlocker.Apply();
            WpfMessageBox.Show("hosts 兜底规则已应用。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (UnauthorizedAccessException)
        {
            WpfMessageBox.Show("需要以管理员身份运行才能修改 hosts 文件。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "应用失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ClearHostsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _hostsBlocker.Clear();
            WpfMessageBox.Show("hosts 兜底规则已清除。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "清除失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void GenerateReviewButton_Click(object sender, RoutedEventArgs e)
    {
        GenerateReviewButton.IsEnabled = false;
        AiReviewBox.Text = "正在生成...";
        try
        {
            AiReviewBox.Text = await _assistant.GenerateDailyReviewAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            AiReviewBox.Text = $"AI 复盘失败：{ex.Message}";
        }
        finally
        {
            GenerateReviewButton.IsEnabled = true;
        }
    }

    private void SaveCheckInButton_Click(object sender, RoutedEventArgs e)
    {
        _store.AddCheckIn(
            StudyCalendar.SelectedDate ?? DateTime.Today,
            ParseTime(WakeTimeBox.Text),
            ParseTime(WorkstationTimeBox.Text),
            ParseTime(ShutdownTimeBox.Text),
            CheckInNoteBox.Text.Trim(),
            "");
        CheckInNoteBox.Text = "";
        RefreshAll();
    }

    private void CheckInsGrid_RowEditEnding(object sender, DataGridRowEditEndingEventArgs e)
    {
        SaveCheckInRowLater(e.Row.Item);
    }

    private void CheckInsGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        SaveCheckInRowLater(e.Row.Item);
    }

    private void SaveCheckInRowLater(object row)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (row is not EditableCheckInRow editable || !DateTime.TryParse(editable.DateText, out var date))
            {
                return;
            }

            _store.UpdateCheckIn(new CheckIn(
                editable.Id,
                date,
                ParseTime(editable.WakeTimeText),
                ParseTime(editable.WorkstationTimeText),
                ParseTime(editable.ShutdownTimeText),
                editable.Note ?? "",
                editable.AiReview ?? ""));
            RefreshCheckInHeatMap();
            RefreshSummary();
        }), DispatcherPriority.Background);
    }

    private void WakeButton_Click(object sender, RoutedEventArgs e) => SaveCheckInEvent("wake");

    private void WorkstationButton_Click(object sender, RoutedEventArgs e) => SaveCheckInEvent("workstation");

    private void SleepButton_Click(object sender, RoutedEventArgs e) => SaveCheckInEvent("shutdown");

    private void SaveCheckInEvent(string eventName)
    {
        var now = DateTime.Now;
        _store.SaveCheckInEvent(StudyCalendar.SelectedDate ?? now.Date, eventName, now.TimeOfDay);
        RefreshAll();
    }

    private void RefreshCheckInHeatMap()
    {
        CheckInHeatMapPanel.Children.Clear();
        foreach (var checkIn in _store.GetRecentCheckIns().OrderBy(c => c.Date).TakeLast(42))
        {
            var count = new[] { checkIn.WakeTime, checkIn.WorkstationTime, checkIn.ShutdownTime }.Count(t => t is not null);
            var color = count switch
            {
                0 => WpfColor.FromRgb(229, 224, 216),
                1 => WpfColor.FromRgb(191, 211, 204),
                2 => WpfColor.FromRgb(143, 167, 160),
                _ => WpfColor.FromRgb(90, 132, 123)
            };
            var block = new Border
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(3),
                Background = new SolidColorBrush(color),
                ToolTip = $"{checkIn.Date:MM-dd} 打卡 {count}/3"
            };
            CheckInHeatMapPanel.Children.Add(block);
        }
    }

    private static TimeSpan? ParseTime(string text)
    {
        return TimeSpan.TryParse(text, out var value) ? value : null;
    }

    private void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ApiKeyBox.Password))
        {
            _store.SetSetting("openai.apiKey", ApiKeyBox.Password);
        }
        _store.SetSetting("openai.model", string.IsNullOrWhiteSpace(ModelBox.Text) ? "gpt-4.1-mini" : ModelBox.Text.Trim());
        _store.SetSetting("timeline.minVisibleMinutes", NormalizeTimelineMinVisible(TimelineMinVisibleBox.Text));
        if (!string.IsNullOrWhiteSpace(UnlockPasswordBox.Password))
        {
            _passwordService.SetPassword(UnlockPasswordBox.Password);
        }
        WpfMessageBox.Show("设置已保存。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
        RefreshAll();
    }

    private void AddSubjectButton_Click(object sender, RoutedEventArgs e)
    {
        var subject = FocusSubjectBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(subject))
        {
            WpfMessageBox.Show("先在科目输入框里输入科目名。", "无法新增", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _store.AddSubject(subject);
        FocusSubjectBox.Text = subject;
        RefreshAll();
        WpfMessageBox.Show($"已新增/恢复科目：{subject}", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RenameCurrentSubjectMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var oldSubject = FocusSubjectBox.Text.Trim();
        var newSubject = AskText("重命名科目", oldSubject);
        if (string.IsNullOrWhiteSpace(oldSubject) || string.IsNullOrWhiteSpace(newSubject))
        {
            return;
        }
        if (!_store.SubjectExists(oldSubject))
        {
            WpfMessageBox.Show("当前科目不在科目列表中。请先新增科目，或选择已有科目后再重命名。", "无法重命名", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!string.Equals(oldSubject, newSubject, StringComparison.OrdinalIgnoreCase) && _store.SubjectExists(newSubject))
        {
            WpfMessageBox.Show("这个科目已经存在，已取消重命名。", "科目已存在", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _store.RenameSubject(oldSubject, newSubject);
        FocusSubjectBox.Text = newSubject;
        RefreshAll();
        WpfMessageBox.Show($"已将“{oldSubject}”重命名为“{newSubject}”。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void DeleteCurrentSubjectMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var subject = FocusSubjectBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(subject))
        {
            return;
        }
        if (string.Equals(subject, "通用", StringComparison.OrdinalIgnoreCase))
        {
            WpfMessageBox.Show("“通用”是兜底科目，不能删除。", "无法删除", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!_store.SubjectExists(subject))
        {
            WpfMessageBox.Show("当前科目不在科目列表中。", "无法删除", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _store.DeleteSubject(subject);
        FocusSubjectBox.Text = "通用";
        RefreshAll();
        WpfMessageBox.Show($"已删除科目：{subject}。已有记录已归到“通用”。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string NormalizeTimelineMinVisible(string text)
    {
        return int.TryParse(text, out var value)
            ? Math.Clamp(value, 0, 120).ToString()
            : "2";
    }

    private void EnableStartupButton_Click(object sender, RoutedEventArgs e)
    {
        StartupService.SetEnabled(true);
        StatusText.Text = "已启用开机自启";
    }

    private void DisableStartupButton_Click(object sender, RoutedEventArgs e)
    {
        StartupService.SetEnabled(false);
        StatusText.Text = "已关闭开机自启";
    }

    private static string AskText(string title, string defaultText)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 420,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };
        var panel = new StackPanel { Margin = new Thickness(14) };
        var box = new WpfTextBox { Text = defaultText, Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(6) };
        var ok = new WpfButton { Content = "确认", IsDefault = true, Width = 80, HorizontalAlignment = WpfHorizontalAlignment.Right };
        ok.Click += (_, _) => dialog.DialogResult = true;
        panel.Children.Add(box);
        panel.Children.Add(ok);
        dialog.Content = panel;
        dialog.Loaded += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };
        return dialog.ShowDialog() == true ? box.Text.Trim() : "";
    }

    private static string AskPassword(string title)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 360,
            Height = 150,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };
        var panel = new StackPanel { Margin = new Thickness(14) };
        var box = new PasswordBox { Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(6) };
        var ok = new WpfButton { Content = "确认", IsDefault = true, Width = 80, HorizontalAlignment = WpfHorizontalAlignment.Right };
        ok.Click += (_, _) => dialog.DialogResult = true;
        panel.Children.Add(box);
        panel.Children.Add(ok);
        dialog.Content = panel;
        return dialog.ShowDialog() == true ? box.Password : "";
    }

    public sealed class EditableBlockRule
    {
        public long Id { get; set; }
        public string TargetKind { get; set; } = "Website";
        public string PatternKind { get; set; } = "Domain";
        public string Pattern { get; set; } = "";
        public string Category { get; set; } = "";
        public string Action { get; set; } = "Block";
        public string ScheduleScope { get; set; } = "FocusOnly";
        public int Priority { get; set; }
        public bool Enabled { get; set; }
        public string Note { get; set; } = "";

        public static EditableBlockRule From(BlockRule rule) => new()
        {
            Id = rule.Id,
            TargetKind = rule.TargetKind.ToString(),
            PatternKind = rule.PatternKind.ToString(),
            Pattern = rule.Pattern,
            Category = rule.Category,
            Action = rule.Action.ToString(),
            ScheduleScope = rule.ScheduleScope.ToString(),
            Priority = rule.Priority,
            Enabled = rule.Enabled,
            Note = rule.Note
        };

        public BlockRule ToBlockRule() => new(
            Id,
            ParseEnum(TargetKind, RuleTargetKind.Website),
            ParseEnum(PatternKind, RulePatternKind.Domain),
            Pattern,
            Category ?? "",
            ParseEnum(Action, RuleActionKind.Block),
            ParseEnum(ScheduleScope, RuleScheduleScope.FocusOnly),
            Priority,
            Enabled,
            Note ?? "");
    }

    public sealed class EditableCheckInRow
    {
        public long Id { get; set; }
        public string DateText { get; set; } = "";
        public string WakeTimeText { get; set; } = "";
        public string WorkstationTimeText { get; set; } = "";
        public string ShutdownTimeText { get; set; } = "";
        public string Note { get; set; } = "";
        public string AiReview { get; set; } = "";

        public static EditableCheckInRow From(CheckIn checkIn) => new()
        {
            Id = checkIn.Id,
            DateText = checkIn.Date.ToString("yyyy-MM-dd"),
            WakeTimeText = checkIn.WakeTime?.ToString(@"hh\:mm") ?? "",
            WorkstationTimeText = checkIn.WorkstationTime?.ToString(@"hh\:mm") ?? "",
            ShutdownTimeText = checkIn.ShutdownTime?.ToString(@"hh\:mm") ?? "",
            Note = checkIn.Note,
            AiReview = checkIn.AiReview
        };
    }

    private static T ParseEnum<T>(string? value, T fallback) where T : struct
    {
        return Enum.TryParse<T>(value, true, out var parsed) ? parsed : fallback;
    }
}
