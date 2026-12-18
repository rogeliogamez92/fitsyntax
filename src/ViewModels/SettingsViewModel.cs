using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly IBackupService _backupService;
    private readonly ILogExportService _logExportService;

    [ObservableProperty]
    public partial string LastBackupLabel { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; }

    [ObservableProperty]
    public partial bool HasStatusMessage { get; set; }

    [ObservableProperty]
    public partial string LogSummaryLabel { get; set; }

    [ObservableProperty]
    public partial string LogStatusMessage { get; set; }

    [ObservableProperty]
    public partial bool HasLogStatusMessage { get; set; }

    public string LogLevelModeLabel =>
#if DEBUG
        "Debug (verbose)";
#else
        "Info+ (release)";
#endif

    public SettingsViewModel(IBackupService backupService, ILogExportService logExportService)
    {
        _backupService = backupService;
        _logExportService = logExportService;
        LastBackupLabel = _backupService.LastBackupLabel;
        StatusMessage = string.Empty;
        LogSummaryLabel = _logExportService.LogSummaryLabel;
        LogStatusMessage = string.Empty;
    }

    public override void OnAppearing()
    {
        LogSummaryLabel = _logExportService.LogSummaryLabel;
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

    [RelayCommand]
    private async Task ExportLogsAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            var result = await _logExportService.ExportLogsAsync();
            LogSummaryLabel = _logExportService.LogSummaryLabel;
            if (!result.Cancelled)
            {
                LogStatusMessage = result.Message;
                HasLogStatusMessage = true;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ClearLogs()
    {
        if (IsBusy)
            return;

        var result = _logExportService.ClearLogs();
        LogSummaryLabel = _logExportService.LogSummaryLabel;
        LogStatusMessage = result.Message;
        HasLogStatusMessage = true;
    }
}
