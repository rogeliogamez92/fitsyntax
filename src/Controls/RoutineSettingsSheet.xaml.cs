using System.Windows.Input;
using FitSyntax.Resources;

namespace FitSyntax.Controls;

public partial class RoutineSettingsSheet : ContentView
{
    public static readonly BindableProperty IsOpenProperty =
        BindableProperty.Create(nameof(IsOpen), typeof(bool), typeof(RoutineSettingsSheet), false);

    public static readonly BindableProperty RoutineNameProperty =
        BindableProperty.Create(nameof(RoutineName), typeof(string), typeof(RoutineSettingsSheet), string.Empty);

    public static readonly BindableProperty StatusTextProperty =
        BindableProperty.Create(nameof(StatusText), typeof(string), typeof(RoutineSettingsSheet), string.Empty);

    public static readonly BindableProperty IsHiddenFromStartProperty =
        BindableProperty.Create(nameof(IsHiddenFromStart), typeof(bool), typeof(RoutineSettingsSheet), false,
            propertyChanged: OnIsHiddenFromStartChanged);

    public static readonly BindableProperty DismissCommandProperty =
        BindableProperty.Create(nameof(DismissCommand), typeof(ICommand), typeof(RoutineSettingsSheet));

    public static readonly BindableProperty ToggleVisibilityCommandProperty =
        BindableProperty.Create(nameof(ToggleVisibilityCommand), typeof(ICommand), typeof(RoutineSettingsSheet));

    public static readonly BindableProperty RenameCommandProperty =
        BindableProperty.Create(nameof(RenameCommand), typeof(ICommand), typeof(RoutineSettingsSheet));

    public static readonly BindableProperty DeleteCommandProperty =
        BindableProperty.Create(nameof(DeleteCommand), typeof(ICommand), typeof(RoutineSettingsSheet));

    public static readonly BindableProperty MenuVerticalOptionsProperty =
        BindableProperty.Create(nameof(MenuVerticalOptions), typeof(LayoutOptions), typeof(RoutineSettingsSheet), LayoutOptions.Center);

    public static readonly BindableProperty MenuMarginProperty =
        BindableProperty.Create(nameof(MenuMargin), typeof(Thickness), typeof(RoutineSettingsSheet), new Thickness(0, 0, 16, 0));

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public string RoutineName
    {
        get => (string)GetValue(RoutineNameProperty);
        set => SetValue(RoutineNameProperty, value);
    }

    public string StatusText
    {
        get => (string)GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value);
    }

    public bool IsHiddenFromStart
    {
        get => (bool)GetValue(IsHiddenFromStartProperty);
        set => SetValue(IsHiddenFromStartProperty, value);
    }

    public ICommand? DismissCommand
    {
        get => (ICommand?)GetValue(DismissCommandProperty);
        set => SetValue(DismissCommandProperty, value);
    }

    public ICommand? ToggleVisibilityCommand
    {
        get => (ICommand?)GetValue(ToggleVisibilityCommandProperty);
        set => SetValue(ToggleVisibilityCommandProperty, value);
    }

    public ICommand? RenameCommand
    {
        get => (ICommand?)GetValue(RenameCommandProperty);
        set => SetValue(RenameCommandProperty, value);
    }

    public ICommand? DeleteCommand
    {
        get => (ICommand?)GetValue(DeleteCommandProperty);
        set => SetValue(DeleteCommandProperty, value);
    }

    public LayoutOptions MenuVerticalOptions
    {
        get => (LayoutOptions)GetValue(MenuVerticalOptionsProperty);
        set => SetValue(MenuVerticalOptionsProperty, value);
    }

    public Thickness MenuMargin
    {
        get => (Thickness)GetValue(MenuMarginProperty);
        set => SetValue(MenuMarginProperty, value);
    }

    public string VisibilityActionText => IsHiddenFromStart ? "Show on Start" : "Hide from Start";
    public string VisibilityIconGlyph => IsHiddenFromStart ? Icons.Flame : Icons.Rest;

    public RoutineSettingsSheet()
    {
        InitializeComponent();
    }

    private static void OnIsHiddenFromStartChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is RoutineSettingsSheet sheet)
        {
            sheet.OnPropertyChanged(nameof(VisibilityActionText));
            sheet.OnPropertyChanged(nameof(VisibilityIconGlyph));
        }
    }
}
