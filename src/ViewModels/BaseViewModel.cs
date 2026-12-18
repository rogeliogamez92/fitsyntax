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
        if (Shell.Current?.CurrentPage is FitSyntax.Pages.Base.BasePage basePage)
            return basePage.ShowPromptDialogAsync(title, message, accept, cancel, placeholder);

        return Task.FromResult<string?>(null);
    }

    protected static Task<bool> DisplayAlertAsync(string title, string message, string accept, string cancel)
    {
        if (Shell.Current?.CurrentPage is FitSyntax.Pages.Base.BasePage basePage)
            return basePage.ShowConfirmDialogAsync(title, message, accept, cancel);

        return Task.FromResult(false);
    }
}
