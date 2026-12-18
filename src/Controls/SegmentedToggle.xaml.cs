using System.Windows.Input;

namespace FitSyntax.Controls;

public partial class SegmentedToggle : ContentView
{
    public static readonly BindableProperty FirstTextProperty =
        BindableProperty.Create(nameof(FirstText), typeof(string), typeof(SegmentedToggle), "Option 1");

    public static readonly BindableProperty SecondTextProperty =
        BindableProperty.Create(nameof(SecondText), typeof(string), typeof(SegmentedToggle), "Option 2");

    public static readonly BindableProperty SelectedIndexProperty =
        BindableProperty.Create(nameof(SelectedIndex), typeof(int), typeof(SegmentedToggle), 0, BindingMode.TwoWay,
            propertyChanged: OnSelectedIndexChanged);

    public static readonly BindableProperty SelectionChangedCommandProperty =
        BindableProperty.Create(nameof(SelectionChangedCommand), typeof(ICommand), typeof(SegmentedToggle));

    public string FirstText
    {
        get => (string)GetValue(FirstTextProperty);
        set => SetValue(FirstTextProperty, value);
    }

    public string SecondText
    {
        get => (string)GetValue(SecondTextProperty);
        set => SetValue(SecondTextProperty, value);
    }

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public ICommand? SelectionChangedCommand
    {
        get => (ICommand?)GetValue(SelectionChangedCommandProperty);
        set => SetValue(SelectionChangedCommandProperty, value);
    }

    public SegmentedToggle()
    {
        InitializeComponent();
        UpdateVisualState();
    }

    private static void OnSelectedIndexChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is SegmentedToggle toggle)
            toggle.UpdateVisualState();
    }

    private void OnFirstClicked(object? sender, EventArgs e)
    {
        if (SelectedIndex != 0)
        {
            SelectedIndex = 0;
            SelectionChangedCommand?.Execute(0);
        }
    }

    private void OnSecondClicked(object? sender, EventArgs e)
    {
        if (SelectedIndex != 1)
        {
            SelectedIndex = 1;
            SelectionChangedCommand?.Execute(1);
        }
    }

    private void UpdateVisualState()
    {
        bool firstActive = SelectedIndex == 0;

        ApplySegmentState(FirstButton, firstActive);
        ApplySegmentState(SecondButton, !firstActive);
    }

    private static void ApplySegmentState(Button button, bool isActive)
    {
        button.ClearValue(VisualElement.BackgroundColorProperty);
        button.SetDynamicResource(Button.BackgroundColorProperty, isActive ? "Primary" : "SurfaceCard");
        button.SetDynamicResource(Button.TextColorProperty, isActive ? "OnPrimary" : "TextSecondary");
        button.FontFamily = isActive ? "SpaceGroteskBold" : "SpaceGroteskSemiBold";
    }
}
