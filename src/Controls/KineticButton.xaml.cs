using System.Windows.Input;
using FitSyntax.Services;
using Microsoft.Maui.Controls.Shapes;

namespace FitSyntax.Controls;

public partial class KineticButton : ContentView
{
    public static readonly BindableProperty TextProperty =
        BindableProperty.Create(nameof(Text), typeof(string), typeof(KineticButton), string.Empty);

    public static readonly BindableProperty IconGlyphProperty =
        BindableProperty.Create(nameof(IconGlyph), typeof(string), typeof(KineticButton), string.Empty,
            propertyChanged: OnIconGlyphChanged);

    public static readonly BindableProperty IsPrimaryProperty =
        BindableProperty.Create(nameof(IsPrimary), typeof(bool), typeof(KineticButton), false,
            propertyChanged: OnIsPrimaryChanged);

    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(KineticButton));

    public static readonly BindableProperty CommandParameterProperty =
        BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(KineticButton));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public bool IsPrimary
    {
        get => (bool)GetValue(IsPrimaryProperty);
        set => SetValue(IsPrimaryProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public bool HasIcon => !string.IsNullOrEmpty(IconGlyph);

    public KineticButton()
    {
        InitializeComponent();
        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        if (IsPrimary)
        {
            ButtonBorder.Style = null;
            ButtonBorder.StrokeThickness = 0;
            ButtonBorder.ClearValue(Border.BackgroundColorProperty);
            ButtonBorder.SetDynamicResource(Border.BackgroundColorProperty, "Primary");

            IconLabelView.ClearValue(Label.TextColorProperty);
            IconLabelView.SetDynamicResource(Label.TextColorProperty, "OnPrimary");

            TextLabelView.ClearValue(Label.TextColorProperty);
            TextLabelView.SetDynamicResource(Label.TextColorProperty, "OnPrimary");
        }
        else
        {
            ButtonBorder.ClearValue(Border.BackgroundColorProperty);
            ButtonBorder.Style = ThemeResources.GetStyle("KineticCard");
            ButtonBorder.Padding = new Thickness(0);
            ButtonBorder.StrokeThickness = 1;
            ButtonBorder.StrokeShape = new RoundRectangle { CornerRadius = 10 };

            IconLabelView.ClearValue(Label.TextColorProperty);
            IconLabelView.SetDynamicResource(Label.TextColorProperty, "TextPrimary");

            TextLabelView.ClearValue(Label.TextColorProperty);
            TextLabelView.SetDynamicResource(Label.TextColorProperty, "TextPrimary");
        }
    }

    private static void OnIconGlyphChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticButton button)
        {
            button.OnPropertyChanged(nameof(HasIcon));
        }
    }

    private static void OnIsPrimaryChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticButton button)
        {
            button.UpdateAppearance();
        }
    }
}
