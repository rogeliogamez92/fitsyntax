using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly IBackupService _backupService;

    [ObservableProperty]
    public partial string LastBackupLabel { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; }

    [ObservableProperty]
    public partial bool HasStatusMessage { get; set; }

    public SettingsViewModel(IBackupService backupService)
    {
        _backupService = backupService;
        LastBackupLabel = _backupService.LastBackupLabel;
        StatusMessage = string.Empty;
    }

    [RelayCommand]
    private async Task ExportBackupAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _backupService.ExportBackupAsync();
            LastBackupLabel = _backupService.LastBackupLabel;

            if (!result.Cancelled)
            {
                StatusMessage = result.Message;
                HasStatusMessage = true;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ImportBackupAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (Shell.Current is not null)
        {
            var confirm = await Shell.Current.DisplayAlertAsync(
                "Import Backup",
                "This will replace your current routines, history, and exercises with the selected backup file. Continue?",
                "Import",
                "Cancel");

            if (!confirm)
            {
                return;
            }
        }

        IsBusy = true;
        try
        {
            var result = await _backupService.ImportBackupAsync();
            if (!result.Cancelled)
            {
                StatusMessage = result.Message;
                HasStatusMessage = true;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}
