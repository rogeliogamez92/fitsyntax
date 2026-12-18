namespace FitSyntax.Controls;

public partial class AppHeaderBar : ContentView
{
    public static readonly BindableProperty ShowDateProperty =
        BindableProperty.Create(nameof(ShowDate), typeof(bool), typeof(AppHeaderBar), false);

    public static readonly BindableProperty DateTextProperty =
        BindableProperty.Create(nameof(DateText), typeof(string), typeof(AppHeaderBar), DateTime.Today.ToString("dddd, MMM d"));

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

    public AppHeaderBar()
    {
        InitializeComponent();
    }

    private async void OnMenuTapped(object? sender, TappedEventArgs e)
    {
        if (Shell.Current is null)
        {
            return;
        }

        var choice = await Shell.Current.DisplayActionSheetAsync(null, "Cancel", null, "Settings");
        if (choice == "Settings")
        {
            await Shell.Current.GoToAsync("settings");
        }
    }
}
