using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FitSyntax.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    public partial bool IsBusy { get; set; }

    public bool IsNotBusy => !IsBusy;

    protected BaseViewModel()
    {
        Title = string.Empty;
    }

    public virtual void OnAppearing() { }

    public virtual void OnDisappearing() { }

    [RelayCommand]
    protected virtual async Task GoBackAsync()
    {
        if (Shell.Current != null)
            await Shell.Current.GoToAsync("..");
    }

    protected static Task NavigateToAsync(string route)
    {
        return Shell.Current != null ? Shell.Current.GoToAsync(route) : Task.CompletedTask;
    }

    protected static Task<string?> DisplayPromptAsync(string title, string message, string accept = "OK", string cancel = "Cancel", string? placeholder = null)
    {
        var page = Shell.Current?.CurrentPage;
        if (page == null)
            return Task.FromResult<string?>(null);

        return page.DisplayPromptAsync(title, message, accept, cancel, placeholder)!;
    }

    protected static Task<bool> DisplayAlertAsync(string title, string message, string accept, string cancel)
    {
        var page = Shell.Current?.CurrentPage;
        if (page == null)
            return Task.FromResult(false);

        return page.DisplayAlertAsync(title, message, accept, cancel);
    }

    protected static Task<string?> DisplayActionSheetAsync(string title, string cancel, string? destruction, params string[] buttons)
    {
        var page = Shell.Current?.CurrentPage;
        if (page == null)
            return Task.FromResult<string?>(null);

        return page.DisplayActionSheetAsync(title, cancel, destruction, buttons)!;
    }
}
