using System.Collections;
using System.Windows.Input;
using FitSyntax.Services;

namespace FitSyntax.Controls;

public partial class FilterChipBar : ContentView
{
    public static readonly BindableProperty ItemsSourceProperty =
        BindableProperty.Create(nameof(ItemsSource), typeof(IEnumerable), typeof(FilterChipBar), null,
            propertyChanged: OnItemsSourceChanged);

    public static readonly BindableProperty SelectedItemProperty =
        BindableProperty.Create(nameof(SelectedItem), typeof(string), typeof(FilterChipBar), null, BindingMode.TwoWay,
            propertyChanged: OnSelectedItemChanged);

    public static readonly BindableProperty SelectionChangedCommandProperty =
        BindableProperty.Create(nameof(SelectionChangedCommand), typeof(ICommand), typeof(FilterChipBar));

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public string? SelectedItem
    {
        get => (string?)GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    public ICommand? SelectionChangedCommand
    {
        get => (ICommand?)GetValue(SelectionChangedCommandProperty);
        set => SetValue(SelectionChangedCommandProperty, value);
    }

    public FilterChipBar()
    {
        InitializeComponent();
    }

    private static void OnItemsSourceChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is FilterChipBar bar)
            bar.RebuildChips();
    }

    private static void OnSelectedItemChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is FilterChipBar bar)
            bar.UpdateChipStates();
    }

    private void RebuildChips()
    {
        ChipsStack.Children.Clear();
        if (ItemsSource == null) return;

        var chipStyle = ThemeResources.GetStyle("ChipButton");

        foreach (var item in ItemsSource)
        {
            var text = item?.ToString() ?? string.Empty;
            var btn = new Button
            {
                Text = text,
                Style = chipStyle
            };
            btn.Clicked += (_, _) =>
            {
                var next = string.Equals(SelectedItem, text, StringComparison.OrdinalIgnoreCase) ? null : text;
                SelectedItem = next;
                SelectionChangedCommand?.Execute(next);
            };
            ChipsStack.Children.Add(btn);
        }

        UpdateChipStates();
    }

    private void UpdateChipStates()
    {
        foreach (var child in ChipsStack.Children)
        {
            if (child is Button btn)
            {
                bool active = !string.IsNullOrWhiteSpace(SelectedItem)
                    && string.Equals(btn.Text, SelectedItem, StringComparison.OrdinalIgnoreCase);

                if (active)
                {
                    btn.SetDynamicResource(Button.BackgroundColorProperty, "Primary");
                    btn.SetDynamicResource(Button.TextColorProperty, "OnPrimary");
                    btn.SetDynamicResource(Button.BorderColorProperty, "Primary");
                    btn.BorderWidth = 1;
                    btn.FontFamily = "SpaceGroteskBold";
                }
                else
                {
                    btn.SetDynamicResource(Button.BackgroundColorProperty, "SurfaceElevated");
                    btn.SetDynamicResource(Button.TextColorProperty, "TextSecondary");
                    btn.SetDynamicResource(Button.BorderColorProperty, "BorderDefault");
                    btn.BorderWidth = 1;
                    btn.FontFamily = "SpaceGroteskSemiBold";
                }
            }
        }
    }
}
