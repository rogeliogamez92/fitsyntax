using System.Windows.Input;
using FitSyntax.Controls;
using FitSyntax.Services;
using FitSyntax.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;

namespace FitSyntax.Pages.Base;

public class BasePage : ContentPage
{
    public static readonly BindableProperty ShowDateProperty =
        BindableProperty.Create(nameof(ShowDate), typeof(bool), typeof(BasePage), false);

    public static readonly BindableProperty DateTextProperty =
        BindableProperty.Create(nameof(DateText), typeof(string), typeof(BasePage), DateTime.Today.ToString("dddd, MMM d"));

    public static readonly BindableProperty UseSubPageHeaderProperty =
        BindableProperty.Create(nameof(UseSubPageHeader), typeof(bool), typeof(BasePage), false,
            propertyChanged: OnLayoutPropertyChanged);

    public static readonly BindableProperty SubPageTitleProperty =
        BindableProperty.Create(nameof(SubPageTitle), typeof(string), typeof(BasePage), string.Empty);

    public static readonly BindableProperty SubPageSubtitleProperty =
        BindableProperty.Create(nameof(SubPageSubtitle), typeof(string), typeof(BasePage), string.Empty);

    public static readonly BindableProperty BackCommandProperty =
        BindableProperty.Create(nameof(BackCommand), typeof(ICommand), typeof(BasePage));

    public static readonly BindableProperty ShowSubPageMenuProperty =
        BindableProperty.Create(nameof(ShowSubPageMenu), typeof(bool), typeof(BasePage), false);

    public static readonly BindableProperty SubPageMenuCommandProperty =
        BindableProperty.Create(nameof(SubPageMenuCommand), typeof(ICommand), typeof(BasePage));

    public static readonly BindableProperty HeaderContentProperty =
        BindableProperty.Create(nameof(HeaderContent), typeof(View), typeof(BasePage), null,
            propertyChanged: OnLayoutPropertyChanged);

    public static readonly BindableProperty FooterContentProperty =
        BindableProperty.Create(nameof(FooterContent), typeof(View), typeof(BasePage), null);

    public static readonly BindableProperty UseScrollViewProperty =
        BindableProperty.Create(nameof(UseScrollView), typeof(bool), typeof(BasePage), true,
            propertyChanged: OnLayoutPropertyChanged);

    public bool ShowDate
    {
        get => (bool)GetValue(ShowDateProperty);
        set => SetValue(ShowDateProperty, value);
    }

    public string DateText
    {
        get => (string)GetValue(DateTextProperty);
        set => SetValue(DateTextProperty, value);
    }

    public bool UseSubPageHeader
    {
        get => (bool)GetValue(UseSubPageHeaderProperty);
        set => SetValue(UseSubPageHeaderProperty, value);
    }

    public string SubPageTitle
    {
        get => (string)GetValue(SubPageTitleProperty);
        set => SetValue(SubPageTitleProperty, value);
    }

    public string SubPageSubtitle
    {
        get => (string)GetValue(SubPageSubtitleProperty);
        set => SetValue(SubPageSubtitleProperty, value);
    }

    public ICommand? BackCommand
    {
        get => (ICommand?)GetValue(BackCommandProperty);
        set => SetValue(BackCommandProperty, value);
    }

    public bool ShowSubPageMenu
    {
        get => (bool)GetValue(ShowSubPageMenuProperty);
        set => SetValue(ShowSubPageMenuProperty, value);
    }

    public ICommand? SubPageMenuCommand
    {
        get => (ICommand?)GetValue(SubPageMenuCommandProperty);
        set => SetValue(SubPageMenuCommandProperty, value);
    }

    public View? HeaderContent
    {
        get => (View?)GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }

    public View? FooterContent
    {
        get => (View?)GetValue(FooterContentProperty);
        set => SetValue(FooterContentProperty, value);
    }

    public bool UseScrollView
    {
        get => (bool)GetValue(UseScrollViewProperty);
        set => SetValue(UseScrollViewProperty, value);
    }

    private bool _templateApplied;
    private Grid? _menuOverlay;
    private Grid? _dialogOverlay;
    private Label? _dialogTitleLabel;
    private Label? _dialogMessageLabel;
    private Border? _dialogInputBorder;
    private Entry? _dialogEntry;
    private Button? _dialogCancelButton;
    private Button? _dialogAcceptButton;
    private TaskCompletionSource<bool>? _confirmTcs;
    private TaskCompletionSource<string?>? _promptTcs;

    public BasePage()
    {
        Shell.SetNavBarIsVisible(this, false);
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(Content) && !_templateApplied)
        {
            ApplyShellTemplate();
        }
    }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        if (Parent != null && !_templateApplied)
        {
            ApplyShellTemplate();
        }
    }

    protected override void OnAppearing()
    {
        if (!_templateApplied)
        {
            ApplyShellTemplate();
        }

        base.OnAppearing();
#if WINDOWS
        AttachWindowsNavHandler();
#endif
        if (BindingContext is BaseViewModel vm)
            vm.OnAppearing();
    }

    protected override void OnDisappearing()
    {
        if (_menuOverlay != null)
            _menuOverlay.IsVisible = false;
        DismissActiveDialog();
#if WINDOWS
        DetachWindowsNavHandler();
#endif
        if (BindingContext is BaseViewModel vm)
            vm.OnDisappearing();
        base.OnDisappearing();
    }

    public Task<bool> ShowConfirmDialogAsync(string title, string message, string accept = "OK", string cancel = "Cancel")
    {
        DismissActiveDialog();

        if (_dialogOverlay == null || _dialogTitleLabel == null || _dialogMessageLabel == null
            || _dialogInputBorder == null || _dialogCancelButton == null || _dialogAcceptButton == null)
        {
            return Task.FromResult(false);
        }

        _confirmTcs = new TaskCompletionSource<bool>();
        _dialogTitleLabel.Text = title;
        _dialogMessageLabel.Text = message;
        _dialogMessageLabel.IsVisible = !string.IsNullOrWhiteSpace(message);
        _dialogInputBorder.IsVisible = false;
        _dialogCancelButton.Text = cancel;
        _dialogAcceptButton.Text = accept;
        _dialogOverlay.IsVisible = true;

        return _confirmTcs.Task;
    }

    public Task<string?> ShowPromptDialogAsync(string title, string message, string accept = "OK", string cancel = "Cancel", string? placeholder = null)
    {
        DismissActiveDialog();

        if (_dialogOverlay == null || _dialogTitleLabel == null || _dialogMessageLabel == null
            || _dialogInputBorder == null || _dialogEntry == null || _dialogCancelButton == null || _dialogAcceptButton == null)
        {
            return Task.FromResult<string?>(null);
        }

        _promptTcs = new TaskCompletionSource<string?>();
        _dialogTitleLabel.Text = title;
        _dialogMessageLabel.Text = message;
        _dialogMessageLabel.IsVisible = !string.IsNullOrWhiteSpace(message);
        _dialogEntry.Text = string.Empty;
        _dialogEntry.Placeholder = placeholder ?? string.Empty;
        _dialogInputBorder.IsVisible = true;
        _dialogCancelButton.Text = cancel;
        _dialogAcceptButton.Text = accept;
        _dialogOverlay.IsVisible = true;
        _dialogEntry.Focus();

        return _promptTcs.Task;
    }

    private void DismissActiveDialog()
    {
        if (_dialogOverlay != null)
            _dialogOverlay.IsVisible = false;

        _confirmTcs?.TrySetResult(false);
        _confirmTcs = null;

        _promptTcs?.TrySetResult(null);
        _promptTcs = null;
    }

    private static void OnLayoutPropertyChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is BasePage page && page._templateApplied)
            page.ApplyShellTemplate();
    }

    private void ApplyShellTemplate()
    {
        _templateApplied = true;
        var useScroll = UseScrollView;
        var useSubHeader = UseSubPageHeader;
        var customHeader = HeaderContent;

        if (IPlatformApplication.Current?.Services.GetService<ILogger<BasePage>>() is { } logger)
        {
            PerfLog.PageTemplateBuilt(logger, GetType().Name, useSubHeader, useScroll);
        }

        ControlTemplate = new ControlTemplate(() =>
        {
            // Fixed deterministic Row 0 height prevents Android's initial layout pass from
            // flashing Row 1 (body) at Y=0 behind the header before Row 0 finishes measuring.
            var headerRowHeight = customHeader != null
                ? GridLength.Auto
                : new GridLength(useSubHeader ? 62 : 56);

            var rootGrid = new Grid
            {
                RowDefinitions =
                {
                    new RowDefinition(headerRowHeight),
                    new RowDefinition(GridLength.Star),
                    new RowDefinition(GridLength.Auto),
                    new RowDefinition(GridLength.Auto)
                }
            };

            // Row 0: Header
            View headerView;
            if (customHeader != null)
            {
                var host = new ContentView();
                host.SetBinding(BindableObject.BindingContextProperty, new Binding(nameof(BindingContext), source: RelativeBindingSource.TemplatedParent));
                host.SetBinding(ContentView.ContentProperty, new Binding(nameof(HeaderContent), source: RelativeBindingSource.TemplatedParent));
                headerView = host;
            }
            else if (useSubHeader)
            {
                var subHeader = new SubPageHeaderBar();
                subHeader.SetBinding(SubPageHeaderBar.TitleProperty, new Binding(nameof(SubPageTitle), source: RelativeBindingSource.TemplatedParent));
                subHeader.SetBinding(SubPageHeaderBar.SubtitleProperty, new Binding(nameof(SubPageSubtitle), source: RelativeBindingSource.TemplatedParent));
                subHeader.SetBinding(SubPageHeaderBar.BackCommandProperty, new Binding(nameof(BackCommand), source: RelativeBindingSource.TemplatedParent));
                subHeader.SetBinding(SubPageHeaderBar.ShowMenuProperty, new Binding(nameof(ShowSubPageMenu), source: RelativeBindingSource.TemplatedParent));
                subHeader.SetBinding(SubPageHeaderBar.MenuCommandProperty, new Binding(nameof(SubPageMenuCommand), source: RelativeBindingSource.TemplatedParent));
                headerView = subHeader;
            }
            else
            {
                var appHeader = new AppHeaderBar();
                appHeader.SetBinding(AppHeaderBar.ShowDateProperty, new Binding(nameof(ShowDate), source: RelativeBindingSource.TemplatedParent));
                appHeader.SetBinding(AppHeaderBar.DateTextProperty, new Binding(nameof(DateText), source: RelativeBindingSource.TemplatedParent));
                appHeader.MenuRequested += (_, _) =>
                {
                    if (_menuOverlay != null)
                        _menuOverlay.IsVisible = !_menuOverlay.IsVisible;
                };
                headerView = appHeader;
            }

            headerView.ZIndex = 1;
            rootGrid.Add(headerView, 0, 0);

            // Row 1: Body
            var presenter = new ContentPresenter();
            if (useScroll)
            {
                var scrollView = new ScrollView { Content = presenter };
                rootGrid.Add(scrollView, 0, 1);
            }
            else
            {
                rootGrid.Add(presenter, 0, 1);
            }

            // Row 2: Optional Footer
            var footerHost = new ContentView();
            footerHost.SetBinding(BindableObject.BindingContextProperty, new Binding(nameof(BindingContext), source: RelativeBindingSource.TemplatedParent));
            footerHost.SetBinding(ContentView.ContentProperty, new Binding(nameof(FooterContent), source: RelativeBindingSource.TemplatedParent));
            rootGrid.Add(footerHost, 0, 2);

#if WINDOWS
            // Row 3: Android-style bottom tab bar for Windows portrait preview
            if (!useSubHeader)
            {
                rootGrid.Add(CreateWindowsBottomTabBar(), 0, 3);
            }
            else
            {
                DetachWindowsNavHandler();
                _windowsNavigatedHandler = null;
            }
#endif

            var outerGrid = new Grid();
            outerGrid.Add(rootGrid);

            if (!useSubHeader && customHeader == null)
            {
                _menuOverlay = CreateHeaderContextMenuOverlay();
                outerGrid.Add(_menuOverlay);
            }
            else
            {
                _menuOverlay = null;
            }

            _dialogOverlay = CreateDialogOverlay();
            outerGrid.Add(_dialogOverlay);

            return outerGrid;
        });
    }

    private Grid CreateDialogOverlay()
    {
        var overlay = new Grid
        {
            IsVisible = false,
            BackgroundColor = Color.FromArgb("#99000000"),
            Padding = new Thickness(24),
            ZIndex = 200
        };

        var dismissTap = new TapGestureRecognizer();
        dismissTap.Tapped += (_, _) => DismissActiveDialog();
        overlay.GestureRecognizers.Add(dismissTap);

        _dialogTitleLabel = new Label
        {
            FontFamily = "SpaceGroteskBold",
            FontSize = 18
        };
        _dialogTitleLabel.SetDynamicResource(Label.TextColorProperty, "TextPrimary");

        _dialogMessageLabel = new Label
        {
            FontFamily = "SpaceGroteskRegular",
            FontSize = 13,
            LineBreakMode = LineBreakMode.WordWrap
        };
        _dialogMessageLabel.SetDynamicResource(Label.TextColorProperty, "TextSecondary");

        _dialogEntry = new Entry
        {
            FontFamily = "SpaceGroteskRegular",
            FontSize = 14,
            HeightRequest = 40
        };
        _dialogEntry.SetDynamicResource(Entry.TextColorProperty, "TextPrimary");
        _dialogEntry.SetDynamicResource(Entry.PlaceholderColorProperty, "TextMuted");

        _dialogInputBorder = new Border
        {
            IsVisible = false,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Padding = new Thickness(10, 0),
            Content = _dialogEntry
        };
        _dialogInputBorder.SetDynamicResource(Border.BackgroundColorProperty, "SurfaceCard");
        _dialogInputBorder.SetDynamicResource(Border.StrokeProperty, "BorderDefault");

        _dialogCancelButton = new Button
        {
            Text = "Cancel",
            FontFamily = "SpaceGroteskSemiBold",
            FontSize = 14,
            CornerRadius = 10,
            HeightRequest = 42,
            BorderWidth = 1
        };
        _dialogCancelButton.SetDynamicResource(Button.BackgroundColorProperty, "SurfaceCard");
        _dialogCancelButton.SetDynamicResource(Button.TextColorProperty, "TextPrimary");
        _dialogCancelButton.SetDynamicResource(Button.BorderColorProperty, "BorderDefault");
        _dialogCancelButton.Clicked += (_, _) => DismissActiveDialog();

        _dialogAcceptButton = new Button
        {
            Text = "OK",
            FontFamily = "SpaceGroteskBold",
            FontSize = 14,
            CornerRadius = 10,
            HeightRequest = 42
        };
        _dialogAcceptButton.SetDynamicResource(Button.BackgroundColorProperty, "Primary");
        _dialogAcceptButton.SetDynamicResource(Button.TextColorProperty, "OnPrimary");
        _dialogAcceptButton.Clicked += (_, _) =>
        {
            overlay.IsVisible = false;
            if (_confirmTcs != null)
            {
                var tcs = _confirmTcs;
                _confirmTcs = null;
                tcs.TrySetResult(true);
            }
            else if (_promptTcs != null)
            {
                var tcs = _promptTcs;
                _promptTcs = null;
                tcs.TrySetResult(_dialogEntry?.Text);
            }
        };

        var buttonGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 10
        };
        buttonGrid.Add(_dialogCancelButton, 0, 0);
        buttonGrid.Add(_dialogAcceptButton, 1, 0);

        var card = new Border
        {
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Fill,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(18),
            Shadow = new Shadow
            {
                Brush = Brush.Black,
                Offset = new Point(0, 8),
                Radius = 20,
                Opacity = 0.45f
            },
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children = { _dialogTitleLabel, _dialogMessageLabel, _dialogInputBorder, buttonGrid }
            }
        };
        card.SetDynamicResource(Border.BackgroundColorProperty, "SurfaceElevated");

        // Swallow taps on the card so they don't dismiss via the backdrop
        card.GestureRecognizers.Add(new TapGestureRecognizer());

        overlay.Add(card);
        return overlay;
    }

    private Grid CreateHeaderContextMenuOverlay()
    {
        var overlay = new Grid
        {
            IsVisible = false,
            BackgroundColor = Color.FromArgb("#66000000"),
            ZIndex = 100
        };

        var dismissTap = new TapGestureRecognizer();
        dismissTap.Tapped += (_, _) => overlay.IsVisible = false;
        overlay.GestureRecognizers.Add(dismissTap);

        var settingsLabel = new Label
        {
            Text = "Settings",
            FontFamily = "SpaceGroteskMedium",
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center
        };
        settingsLabel.SetDynamicResource(Label.TextColorProperty, "TextPrimary");

        var settingsItem = new Border
        {
            BackgroundColor = Colors.Transparent,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            Padding = new Thickness(12, 10),
            Content = settingsLabel
        };

        var settingsTap = new TapGestureRecognizer();
        settingsTap.Tapped += async (_, _) =>
        {
            overlay.IsVisible = false;
            if (Shell.Current != null)
                await Shell.Current.GoToAsync("settings");
        };
        settingsItem.GestureRecognizers.Add(settingsTap);

        var menuCard = new Border
        {
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 52, 16, 0),
            MinimumWidthRequest = 160,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(4),
            Shadow = new Shadow
            {
                Brush = Brush.Black,
                Offset = new Point(0, 6),
                Radius = 16,
                Opacity = 0.35f
            },
            Content = new VerticalStackLayout
            {
                Spacing = 2,
                Children = { settingsItem }
            }
        };
        menuCard.SetDynamicResource(Border.BackgroundColorProperty, "SurfaceElevated");

        overlay.Add(menuCard);
        return overlay;
    }

#if WINDOWS
    private EventHandler<ShellNavigatedEventArgs>? _windowsNavigatedHandler;
    private bool _windowsNavAttached;

    private void AttachWindowsNavHandler()
    {
        if (!_windowsNavAttached && _windowsNavigatedHandler != null && Shell.Current != null)
        {
            Shell.Current.Navigated += _windowsNavigatedHandler;
            _windowsNavAttached = true;
            _windowsNavigatedHandler(Shell.Current, null!);
        }
    }

    private void DetachWindowsNavHandler()
    {
        if (_windowsNavAttached && _windowsNavigatedHandler != null && Shell.Current != null)
        {
            Shell.Current.Navigated -= _windowsNavigatedHandler;
            _windowsNavAttached = false;
        }
    }

    private View CreateWindowsBottomTabBar()
    {
        var tabs = new (string Route, string Title, string Glyph)[]
        {
            ("//start", "Start", FitSyntax.Resources.Icons.Flame),
            ("//live", "Live Log", FitSyntax.Resources.Icons.Dumbbell),
            ("//history", "History", FitSyntax.Resources.Icons.History),
            ("//library", "Library", FitSyntax.Resources.Icons.List),
        };

        var barGrid = new Grid
        {
            Padding = new Thickness(0, 8, 0, 10),
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
            }
        };
        barGrid.SetDynamicResource(VisualElement.BackgroundColorProperty, "SurfaceBase");

        var items = new List<(string Route, Label Icon, Label Text)>();

        for (int i = 0; i < tabs.Length; i++)
        {
            var (route, title, glyph) = tabs[i];
            var iconLabel = new Label
            {
                Text = glyph,
                FontFamily = FitSyntax.Resources.Icons.FontFamily,
                FontSize = 22,
                HorizontalOptions = LayoutOptions.Center,
            };
            var textLabel = new Label
            {
                Text = title,
                FontFamily = "SpaceGroteskMedium",
                FontSize = 11,
                HorizontalOptions = LayoutOptions.Center,
            };

            var stack = new VerticalStackLayout
            {
                Spacing = 3,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Center,
                Children = { iconLabel, textLabel }
            };

            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) =>
            {
                if (Shell.Current != null)
                    await Shell.Current.GoToAsync(route);
            };
            stack.GestureRecognizers.Add(tap);

            barGrid.Add(stack, i, 0);
            items.Add((route, iconLabel, textLabel));
        }

        void UpdateSelection()
        {
            var current = Shell.Current?.CurrentState?.Location?.OriginalString ?? "//start";
            foreach (var (route, icon, text) in items)
            {
                var key = route.TrimStart('/');
                var isActive = current.Contains(key, StringComparison.OrdinalIgnoreCase);
                var colorKey = isActive ? "Primary" : "TextSecondary";
                icon.SetDynamicResource(Label.TextColorProperty, colorKey);
                text.SetDynamicResource(Label.TextColorProperty, colorKey);
            }
        }

        UpdateSelection();
        DetachWindowsNavHandler();
        _windowsNavigatedHandler = (_, _) => UpdateSelection();
        AttachWindowsNavHandler();

        var container = new VerticalStackLayout { Spacing = 0 };
        var divider = new BoxView { HeightRequest = 1 };
        divider.SetDynamicResource(BoxView.ColorProperty, "BorderDefault");
        container.Add(divider);
        container.Add(barGrid);
        return container;
    }
#endif
}
