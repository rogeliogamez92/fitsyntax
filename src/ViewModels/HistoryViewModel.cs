using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;
using Microsoft.Extensions.Logging;

namespace FitSyntax.ViewModels;

public class WorkoutHistoryGroup : ObservableCollection<WorkoutHistoryItem>
{
    public string GroupTitle { get; }
    public string CountLabel => Count == 1 ? "1 Workout" : $"{Count} Workouts";

    public WorkoutHistoryGroup(string groupTitle, IEnumerable<WorkoutHistoryItem> items)
        : base(items)
    {
        GroupTitle = groupTitle.ToUpperInvariant();
    }
}

public partial class HistoryViewModel : BaseViewModel, IDisposable
{
    private readonly IWorkoutStore _store;
    private readonly ILogger<HistoryViewModel> _logger;
    private DateTime _currentMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private bool _isSubscribed;
    private bool _calendarBuilt;
    private int _lastHistoryCount = -1;
    private string? _lastFirstHistoryId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListMode))]
    [NotifyPropertyChangedFor(nameof(IsCalendarMode))]
    [NotifyPropertyChangedFor(nameof(PageHeading))]
    public partial int SelectedSegmentIndex { get; set; }

    public string TodayDateLabel => _store.TodayDateLabel;
    public bool IsListMode => SelectedSegmentIndex == 0;
    public bool IsCalendarMode => SelectedSegmentIndex == 1;
    public string PageHeading => IsListMode ? "Recent Workouts" : "Workout History";

    partial void OnSelectedSegmentIndexChanged(int value)
    {
        if (value == 1 && !_calendarBuilt)
        {
            BuildMonthCalendar();
        }
    }

    [ObservableProperty]
    public partial string MonthLabel { get; set; }

    [ObservableProperty]
    public partial string MonthWorkoutCountLabel { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedDateHeading))]
    [NotifyPropertyChangedFor(nameof(SelectedDateBadge))]
    [NotifyPropertyChangedFor(nameof(HasSelectedWorkout))]
    [NotifyPropertyChangedFor(nameof(IsRestDay))]
    [NotifyPropertyChangedFor(nameof(SelectedWorkout))]
    public partial CalendarDay? SelectedDay { get; set; }

    public string SelectedDateHeading => SelectedDay?.Date.ToString("ddd, MMM d") ?? string.Empty;
    public string SelectedDateBadge => SelectedDay?.HasWorkout == true ? "1 Workout" : "Rest";
    public bool HasSelectedWorkout => SelectedDay?.HasWorkout == true;
    public bool IsRestDay => SelectedDay != null && !SelectedDay.HasWorkout;
    public WorkoutHistoryItem? SelectedWorkout => SelectedDay?.Workout;

    public ObservableCollection<WorkoutHistoryGroup> GroupedHistory { get; } = new();

    [ObservableProperty]
    public partial IList<CalendarDay> CalendarDays { get; set; }

    [ObservableProperty]
    public partial bool IsLogPastSheetOpen { get; set; }

    [ObservableProperty]
    public partial DateTime LogPastDate { get; set; } = DateTime.Today.AddDays(-1);

    public DateTime TodayDate => DateTime.Today;

    public ObservableCollection<string> PastRoutineOptions { get; } = new();

    public HistoryViewModel(IWorkoutStore store, ILogger<HistoryViewModel> logger)
    {
        _store = store;
        _logger = logger;
        Title = "History";
        MonthLabel = string.Empty;
        MonthWorkoutCountLabel = string.Empty;
        CalendarDays = Array.Empty<CalendarDay>();
        RebuildAll();
    }

    public override void OnAppearing()
    {
        if (!_isSubscribed)
        {
            _store.HistoryItems.CollectionChanged += OnHistoryItemsChanged;
            _store.RoutinesChanged += OnRoutinesChanged;
            _isSubscribed = true;
        }

        RebuildAll();
    }

    public override void OnDisappearing()
    {
        Unsubscribe();
    }

    private bool HasHistoryChanged()
    {
        var count = _store.HistoryItems.Count;
        var firstId = count > 0 ? _store.HistoryItems[0].Id : null;
        return count != _lastHistoryCount || !string.Equals(firstId, _lastFirstHistoryId, StringComparison.Ordinal);
    }

    private void OnHistoryItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RebuildAll();
    }

    private void RebuildAll()
    {
        var sw = Stopwatch.StartNew();
        _lastHistoryCount = _store.HistoryItems.Count;
        _lastFirstHistoryId = _lastHistoryCount > 0 ? _store.HistoryItems[0].Id : null;
        LoadGroupedHistory();
        if (IsCalendarMode)
        {
            BuildMonthCalendar();
        }
        else
        {
            _calendarBuilt = false;
        }
        sw.Stop();
        PerfLog.HistoryRebuilt(_logger, sw.Elapsed.TotalMilliseconds, GroupedHistory.Count, CalendarDays.Count);
    }

    private void OnRoutinesChanged()
    {
        RebuildAll();
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        _store.HistoryItems.CollectionChanged -= OnHistoryItemsChanged;
        _store.RoutinesChanged -= OnRoutinesChanged;
        _isSubscribed = false;
    }

    public void Dispose()
    {
        Unsubscribe();
    }

    private void LoadGroupedHistory()
    {
        GroupedHistory.Clear();
        var groups = _store.HistoryItems
            .GroupBy(h => h.WeekGroup)
            .Select(g => new WorkoutHistoryGroup(g.Key, g));

        foreach (var group in groups)
            GroupedHistory.Add(group);
    }

    private void BuildMonthCalendar()
    {
        var days = new List<CalendarDay>(42);
        MonthLabel = _currentMonth.ToString("MMMM yyyy");

        var firstOfMonth = new DateTime(_currentMonth.Year, _currentMonth.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(_currentMonth.Year, _currentMonth.Month);

        // Monday = 0, ..., Sunday = 6
        int leadingDays = ((int)firstOfMonth.DayOfWeek + 6) % 7;
        var prevMonth = firstOfMonth.AddMonths(-1);
        int daysInPrevMonth = DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month);

        for (int i = leadingDays - 1; i >= 0; i--)
        {
            int dayNum = daysInPrevMonth - i;
            days.Add(new CalendarDay
            {
                DayNumber = dayNum,
                Date = new DateTime(prevMonth.Year, prevMonth.Month, dayNum),
                IsCurrentMonth = false
            });
        }

        int workoutCount = 0;
        CalendarDay? defaultSelected = null;

        for (int day = 1; day <= daysInMonth; day++)
        {
            var date = new DateTime(_currentMonth.Year, _currentMonth.Month, day);
            var workout = _store.HistoryItems.FirstOrDefault(h => h.Date.Date == date);
            if (workout != null) workoutCount++;

            var model = new CalendarDay
            {
                DayNumber = day,
                Date = date,
                IsCurrentMonth = true,
                Workout = workout
            };

            if (defaultSelected == null && workout != null)
                defaultSelected = model;

            days.Add(model);
        }

        var nextMonth = firstOfMonth.AddMonths(1);
        int trailingDay = 1;
        while (days.Count % 7 != 0)
        {
            days.Add(new CalendarDay
            {
                DayNumber = trailingDay,
                Date = new DateTime(nextMonth.Year, nextMonth.Month, trailingDay),
                IsCurrentMonth = false
            });
            trailingDay++;
        }

        MonthWorkoutCountLabel = workoutCount == 1 ? "1 Workout" : $"{workoutCount} Workouts";

        var targetSelection = defaultSelected ?? days.FirstOrDefault(d => d.IsCurrentMonth);
        if (targetSelection != null)
        {
            targetSelection.IsSelected = true;
            SelectedDay = targetSelection;
        }
        else
        {
            SelectedDay = null;
        }

        // Single batch assignment so MonthCalendarView refreshes its 42 cells once
        _calendarBuilt = true;
        CalendarDays = days;
    }

    [RelayCommand]
    private void PreviousMonth()
    {
        _currentMonth = _currentMonth.AddMonths(-1);
        BuildMonthCalendar();
    }

    [RelayCommand]
    private void NextMonth()
    {
        _currentMonth = _currentMonth.AddMonths(1);
        BuildMonthCalendar();
    }

    [RelayCommand]
    private void SelectDay(CalendarDay? tapped)
    {
        if (tapped == null || !tapped.IsCurrentMonth) return;

        if (SelectedDay != null)
            SelectedDay.IsSelected = false;

        tapped.IsSelected = true;
        SelectedDay = tapped;
    }

    [RelayCommand]
    private async Task OpenWorkoutAsync(WorkoutHistoryItem? workout)
    {
        if (workout is null || string.IsNullOrWhiteSpace(workout.Id))
            return;

        await NavigateToAsync($"workout-history-detail?historyId={Uri.EscapeDataString(workout.Id)}");
    }

    [RelayCommand]
    private void OpenLogPastSheet()
    {
        var defaultDate = IsCalendarMode && SelectedDay is not null && SelectedDay.Date.Date <= DateTime.Today
            ? SelectedDay.Date.Date
            : DateTime.Today.AddDays(-1);
        LogPastDate = defaultDate;

        PastRoutineOptions.Clear();
        var options = _store.SplitRoutines
            .Select(r => r.Name)
            .Concat(_store.LibraryRoutines.Select(r => r.Name))
            .Append("Custom Empty Workout")
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var option in options)
            PastRoutineOptions.Add(option);

        IsLogPastSheetOpen = true;
    }

    [RelayCommand]
    private void CloseLogPastSheet()
    {
        IsLogPastSheetOpen = false;
    }

    [RelayCommand]
    private async Task CreatePastWorkoutAsync(string? routineName)
    {
        if (string.IsNullOrWhiteSpace(routineName))
            return;

        IsLogPastSheetOpen = false;
        var created = _store.CreateHistoryWorkout(LogPastDate, routineName);
        await NavigateToAsync($"workout-history-detail?historyId={Uri.EscapeDataString(created.Id)}&edit=true");
    }
}
