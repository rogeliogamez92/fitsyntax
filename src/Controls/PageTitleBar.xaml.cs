using System.Windows.Input;

namespace FitSyntax.Controls;

public partial class PageTitleBar : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(PageTitleBar), string.Empty);

    public static readonly BindableProperty TitleCommandProperty =
        BindableProperty.Create(nameof(TitleCommand), typeof(ICommand), typeof(PageTitleBar));

    public static readonly BindableProperty TitleIconGlyphProperty =
        BindableProperty.Create(nameof(TitleIconGlyph), typeof(string), typeof(PageTitleBar), string.Empty,
            propertyChanged: OnTitleIconGlyphChanged);

    public static readonly BindableProperty TrailingContentProperty =
        BindableProperty.Create(nameof(TrailingContent), typeof(View), typeof(PageTitleBar), null,
            propertyChanged: OnTrailingContentChanged);

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public ICommand? TitleCommand
    {
        get => (ICommand?)GetValue(TitleCommandProperty);
        set => SetValue(TitleCommandProperty, value);
    }

    public string TitleIconGlyph
    {
        get => (string)GetValue(TitleIconGlyphProperty);
        set => SetValue(TitleIconGlyphProperty, value);
    }

    public View? TrailingContent
    {
        get => (View?)GetValue(TrailingContentProperty);
        set => SetValue(TrailingContentProperty, value);
    }

    public bool HasTitleIcon => !string.IsNullOrEmpty(TitleIconGlyph);

    public PageTitleBar()
    {
        InitializeComponent();
    }

    private static void OnTitleIconGlyphChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is PageTitleBar bar)
        {
            bar.OnPropertyChanged(nameof(HasTitleIcon));
        }
    }

    private static void OnTrailingContentChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is PageTitleBar bar)
        {
            bar.TrailingHost.IsVisible = newValue is View;
        }
    }
}
