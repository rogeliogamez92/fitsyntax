using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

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
    private DateTime _currentMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private bool _isSubscribed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListMode))]
    [NotifyPropertyChangedFor(nameof(IsCalendarMode))]
    [NotifyPropertyChangedFor(nameof(PageHeading))]
    public partial int SelectedSegmentIndex { get; set; }

    public bool IsListMode => SelectedSegmentIndex == 0;
    public bool IsCalendarMode => SelectedSegmentIndex == 1;
    public string PageHeading => IsListMode ? "Recent Workouts" : "Workout History";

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
    public ObservableCollection<CalendarDay> CalendarDays { get; } = new();

    public HistoryViewModel(IWorkoutStore store)
    {
        _store = store;
        Title = "History";
        MonthLabel = string.Empty;
        MonthWorkoutCountLabel = string.Empty;
        LoadGroupedHistory();
        BuildMonthCalendar();
    }

    public override void OnAppearing()
    {
        if (!_isSubscribed)
        {
            _store.HistoryItems.CollectionChanged += OnHistoryItemsChanged;
            _isSubscribed = true;
        }

        LoadGroupedHistory();
        BuildMonthCalendar();
    }

    public override void OnDisappearing()
    {
        Unsubscribe();
    }

    private void OnHistoryItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        LoadGroupedHistory();
        BuildMonthCalendar();
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        _store.HistoryItems.CollectionChanged -= OnHistoryItemsChanged;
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
        CalendarDays.Clear();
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
            CalendarDays.Add(new CalendarDay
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

            CalendarDays.Add(model);
        }

        var nextMonth = firstOfMonth.AddMonths(1);
        int trailingDay = 1;
        while (CalendarDays.Count % 7 != 0)
        {
            CalendarDays.Add(new CalendarDay
            {
                DayNumber = trailingDay,
                Date = new DateTime(nextMonth.Year, nextMonth.Month, trailingDay),
                IsCurrentMonth = false
            });
            trailingDay++;
        }

        MonthWorkoutCountLabel = workoutCount == 1 ? "1 Workout" : $"{workoutCount} Workouts";

        var targetSelection = defaultSelected ?? CalendarDays.FirstOrDefault(d => d.IsCurrentMonth);
        if (targetSelection != null)
            SelectDay(targetSelection);
        else
            SelectedDay = null;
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
}
