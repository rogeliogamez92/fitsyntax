using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using FitSyntax.Converters;
using FitSyntax.Models;
using Microsoft.Maui.Controls.Shapes;

namespace FitSyntax.Controls;

public partial class MonthCalendarView : ContentView
{
    public static readonly BindableProperty MonthLabelProperty =
        BindableProperty.Create(nameof(MonthLabel), typeof(string), typeof(MonthCalendarView), string.Empty);

    public static readonly BindableProperty WorkoutCountLabelProperty =
        BindableProperty.Create(nameof(WorkoutCountLabel), typeof(string), typeof(MonthCalendarView), string.Empty);

    public static readonly BindableProperty DaysProperty =
        BindableProperty.Create(nameof(Days), typeof(IList<CalendarDay>), typeof(MonthCalendarView), null,
            propertyChanged: OnDaysChanged);

    public static readonly BindableProperty PreviousMonthCommandProperty =
        BindableProperty.Create(nameof(PreviousMonthCommand), typeof(ICommand), typeof(MonthCalendarView));

    public static readonly BindableProperty NextMonthCommandProperty =
        BindableProperty.Create(nameof(NextMonthCommand), typeof(ICommand), typeof(MonthCalendarView));

    public static readonly BindableProperty DaySelectedCommandProperty =
        BindableProperty.Create(nameof(DaySelectedCommand), typeof(ICommand), typeof(MonthCalendarView));

    public string MonthLabel
    {
        get => (string)GetValue(MonthLabelProperty);
        set => SetValue(MonthLabelProperty, value);
    }

    public string WorkoutCountLabel
    {
        get => (string)GetValue(WorkoutCountLabelProperty);
        set => SetValue(WorkoutCountLabelProperty, value);
    }

    public IList<CalendarDay>? Days
    {
        get => (IList<CalendarDay>?)GetValue(DaysProperty);
        set => SetValue(DaysProperty, value);
    }

    public ICommand? PreviousMonthCommand
    {
        get => (ICommand?)GetValue(PreviousMonthCommandProperty);
        set => SetValue(PreviousMonthCommandProperty, value);
    }

    public ICommand? NextMonthCommand
    {
        get => (ICommand?)GetValue(NextMonthCommandProperty);
        set => SetValue(NextMonthCommandProperty, value);
    }

    public ICommand? DaySelectedCommand
    {
        get => (ICommand?)GetValue(DaySelectedCommandProperty);
        set => SetValue(DaySelectedCommandProperty, value);
    }

    private sealed class DayCell
    {
        public required Border Container { get; init; }
        public required Label DayLabel { get; init; }
        public required Ellipse Dot { get; init; }
        public CalendarDay? BoundDay { get; set; }
    }

    private readonly DayCell[] _cells = new DayCell[42];
    private INotifyCollectionChanged? _subscribedCollection;

    public MonthCalendarView()
    {
        InitializeComponent();
        BuildStaticGrid();
    }

    private void BuildStaticGrid()
    {
        for (int i = 0; i < 42; i++)
        {
            var row = i / 7;
            var col = i % 7;

            var label = new Label
            {
                FontFamily = "JetBrainsMonoBold",
                FontSize = 12,
                HorizontalOptions = LayoutOptions.Fill,
                HorizontalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.NoWrap
            };

            var dot = new Ellipse
            {
                WidthRequest = 6,
                HeightRequest = 6,
                HorizontalOptions = LayoutOptions.Center,
                Fill = Colors.Transparent
            };

            var stack = new VerticalStackLayout
            {
                Spacing = 4,
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.Fill,
                Children = { label, dot }
            };

            var border = new Border
            {
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 8 },
                HeightRequest = 44,
                Padding = new Thickness(2, 4),
                Content = stack
            };

            var cell = new DayCell
            {
                Container = border,
                DayLabel = label,
                Dot = dot
            };

            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) =>
            {
                if (cell.BoundDay is { IsCurrentMonth: true } day)
                    DaySelectedCommand?.Execute(day);
            };
            border.GestureRecognizers.Add(tap);

            _cells[i] = cell;
            DaysGrid.Add(border, col, row);
        }
    }

    private static void OnDaysChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is MonthCalendarView view)
            view.AttachDays(oldValue as IList<CalendarDay>, newValue as IList<CalendarDay>);
    }

    private void AttachDays(IList<CalendarDay>? oldList, IList<CalendarDay>? newList)
    {
        if (_subscribedCollection != null)
        {
            _subscribedCollection.CollectionChanged -= OnDaysCollectionChanged;
            _subscribedCollection = null;
        }

        if (newList is INotifyCollectionChanged incc)
        {
            _subscribedCollection = incc;
            _subscribedCollection.CollectionChanged += OnDaysCollectionChanged;
        }

        RefreshCells();
    }

    private void OnDaysCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshCells();
    }

    private void RefreshCells()
    {
        var list = Days;
        for (int i = 0; i < 42; i++)
        {
            var cell = _cells[i];
            if (cell.BoundDay != null)
                cell.BoundDay.PropertyChanged -= OnDayPropertyChanged;

            if (list != null && i < list.Count)
            {
                var day = list[i];
                cell.BoundDay = day;
                day.PropertyChanged += OnDayPropertyChanged;
                cell.Container.IsVisible = true;
                UpdateCellVisuals(cell, day);
            }
            else
            {
                cell.BoundDay = null;
                cell.Container.IsVisible = false;
            }
        }
    }

    private void OnDayPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not CalendarDay day || e.PropertyName != nameof(CalendarDay.IsSelected))
            return;

        foreach (var cell in _cells)
        {
            if (cell.BoundDay == day)
            {
                UpdateCellVisuals(cell, day);
                break;
            }
        }
    }

    private static void UpdateCellVisuals(DayCell cell, CalendarDay day)
    {
        cell.DayLabel.Text = day.DayNumber.ToString();
        cell.Dot.Fill = day.HasWorkout
            ? HexToColorConverter.Resolve(day.DotColorHex)
            : Colors.Transparent;

        cell.Container.ClearValue(VisualElement.BackgroundColorProperty);
        if (day.IsSelected)
        {
            cell.Container.SetDynamicResource(Border.BackgroundColorProperty, "SurfaceContainerHighest");
        }
        else if (day.HasWorkout)
        {
            cell.Container.SetDynamicResource(Border.BackgroundColorProperty, "SurfaceContainer");
        }
        else
        {
            cell.Container.RemoveDynamicResource(Border.BackgroundColorProperty);
            cell.Container.BackgroundColor = Colors.Transparent;
        }

        var textKey = !day.IsCurrentMonth
            ? "TextMuted"
            : day.IsSelected
                ? "Primary"
                : day.HasWorkout
                    ? "TextPrimary"
                    : "TextSecondary";

        cell.DayLabel.SetDynamicResource(Label.TextColorProperty, textKey);
    }
}
