using System.Windows.Input;

namespace FitSyntax.Controls;

public partial class KineticListCard : ContentView
{
    public static readonly BindableProperty AccentColorProperty =
        BindableProperty.Create(nameof(AccentColor), typeof(Color), typeof(KineticListCard), Colors.Transparent,
            propertyChanged: OnLeadingChanged);

    public static readonly BindableProperty IconGlyphProperty =
        BindableProperty.Create(nameof(IconGlyph), typeof(string), typeof(KineticListCard), string.Empty);

    public static readonly BindableProperty ShowIconProperty =
        BindableProperty.Create(nameof(ShowIcon), typeof(bool), typeof(KineticListCard), true,
            propertyChanged: OnLeadingChanged);

    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(KineticListCard), string.Empty);

    public static readonly BindableProperty SubtitleProperty =
        BindableProperty.Create(nameof(Subtitle), typeof(string), typeof(KineticListCard), string.Empty,
            propertyChanged: OnSubtitleChanged);

    public static readonly BindableProperty SubtitleContentProperty =
        BindableProperty.Create(nameof(SubtitleContent), typeof(View), typeof(KineticListCard), null,
            propertyChanged: OnSubtitleContentChanged);

    public static readonly BindableProperty ExtraContentProperty =
        BindableProperty.Create(nameof(ExtraContent), typeof(View), typeof(KineticListCard), null,
            propertyChanged: OnExtraContentChanged);

    public static readonly BindableProperty TrailingContentProperty =
        BindableProperty.Create(nameof(TrailingContent), typeof(View), typeof(KineticListCard), null,
            propertyChanged: OnTrailingContentChanged);

    public static readonly BindableProperty MetaTextProperty =
        BindableProperty.Create(nameof(MetaText), typeof(string), typeof(KineticListCard), string.Empty,
            propertyChanged: OnMetaChanged);

    public static readonly BindableProperty MetaSubtextProperty =
        BindableProperty.Create(nameof(MetaSubtext), typeof(string), typeof(KineticListCard), string.Empty,
            propertyChanged: OnMetaChanged);

    public static readonly BindableProperty MetaColorProperty =
        BindableProperty.Create(nameof(MetaColor), typeof(Color), typeof(KineticListCard), Colors.White);

    public static readonly BindableProperty ShowChevronProperty =
        BindableProperty.Create(nameof(ShowChevron), typeof(bool), typeof(KineticListCard), false);

    public static readonly BindableProperty TapCommandProperty =
        BindableProperty.Create(nameof(TapCommand), typeof(ICommand), typeof(KineticListCard));

    public static readonly BindableProperty TapCommandParameterProperty =
        BindableProperty.Create(nameof(TapCommandParameter), typeof(object), typeof(KineticListCard));

    public static readonly BindableProperty LongPressCommandProperty =
        BindableProperty.Create(nameof(LongPressCommand), typeof(ICommand), typeof(KineticListCard));

    public static readonly BindableProperty LongPressCommandParameterProperty =
        BindableProperty.Create(nameof(LongPressCommandParameter), typeof(object), typeof(KineticListCard));

    public Color AccentColor
    {
        get => (Color)GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public bool ShowIcon
    {
        get => (bool)GetValue(ShowIconProperty);
        set => SetValue(ShowIconProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public View? SubtitleContent
    {
        get => (View?)GetValue(SubtitleContentProperty);
        set => SetValue(SubtitleContentProperty, value);
    }

    public View? ExtraContent
    {
        get => (View?)GetValue(ExtraContentProperty);
        set => SetValue(ExtraContentProperty, value);
    }

    public View? TrailingContent
    {
        get => (View?)GetValue(TrailingContentProperty);
        set => SetValue(TrailingContentProperty, value);
    }

    public string MetaText
    {
        get => (string)GetValue(MetaTextProperty);
        set => SetValue(MetaTextProperty, value);
    }

    public string MetaSubtext
    {
        get => (string)GetValue(MetaSubtextProperty);
        set => SetValue(MetaSubtextProperty, value);
    }

    public Color MetaColor
    {
        get => (Color)GetValue(MetaColorProperty);
        set => SetValue(MetaColorProperty, value);
    }

    public bool ShowChevron
    {
        get => (bool)GetValue(ShowChevronProperty);
        set => SetValue(ShowChevronProperty, value);
    }

    public ICommand? TapCommand
    {
        get => (ICommand?)GetValue(TapCommandProperty);
        set => SetValue(TapCommandProperty, value);
    }

    public object? TapCommandParameter
    {
        get => GetValue(TapCommandParameterProperty);
        set => SetValue(TapCommandParameterProperty, value);
    }

    public ICommand? LongPressCommand
    {
        get => (ICommand?)GetValue(LongPressCommandProperty);
        set => SetValue(LongPressCommandProperty, value);
    }

    public object? LongPressCommandParameter
    {
        get => GetValue(LongPressCommandParameterProperty);
        set => SetValue(LongPressCommandParameterProperty, value);
    }

    public bool HasAccent => AccentColor != null && AccentColor.Alpha > 0;
    public bool HasLeading => HasAccent || ShowIcon;
    public bool HasDefaultSubtitle => SubtitleContent is null && !string.IsNullOrEmpty(Subtitle);
    public bool HasMeta => !string.IsNullOrEmpty(MetaText);
    public bool HasMetaSubtext => !string.IsNullOrEmpty(MetaSubtext);

    public KineticListCard()
    {
        InitializeComponent();
    }

    private static void OnLeadingChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticListCard card)
        {
            card.OnPropertyChanged(nameof(HasAccent));
            card.OnPropertyChanged(nameof(HasLeading));
        }
    }

    private static void OnSubtitleChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticListCard card)
        {
            card.OnPropertyChanged(nameof(HasDefaultSubtitle));
        }
    }

    private static void OnSubtitleContentChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticListCard card)
        {
            var hasCustom = newValue is View;
            card.OnPropertyChanged(nameof(HasDefaultSubtitle));
            card.CustomSubtitleHost.IsVisible = hasCustom;
        }
    }

    private static void OnExtraContentChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticListCard card)
        {
            card.ExtraContentHost.IsVisible = newValue is View;
        }
    }

    private static void OnTrailingContentChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticListCard card)
        {
            card.TrailingContentHost.IsVisible = newValue is View;
        }
    }

    private static void OnMetaChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is KineticListCard card)
        {
            card.OnPropertyChanged(nameof(HasMeta));
            card.OnPropertyChanged(nameof(HasMetaSubtext));
        }
    }
}
