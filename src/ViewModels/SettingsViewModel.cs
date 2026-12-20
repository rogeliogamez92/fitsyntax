using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly IBackupService _backupService;
    private readonly ILogExportService _logExportService;
    private readonly IWorkoutStore _workoutStore;

    [ObservableProperty]
    public partial string LastBackupLabel { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; }

    [ObservableProperty]
    public partial bool HasStatusMessage { get; set; }

    [ObservableProperty]
    public partial string WorkoutDataStatusMessage { get; set; }

    [ObservableProperty]
    public partial bool HasWorkoutDataStatusMessage { get; set; }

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

    public SettingsViewModel(
        IBackupService backupService,
        ILogExportService logExportService,
        IWorkoutStore workoutStore)
    {
        _backupService = backupService;
        _logExportService = logExportService;
        _workoutStore = workoutStore;
        LastBackupLabel = _backupService.LastBackupLabel;
        StatusMessage = string.Empty;
        WorkoutDataStatusMessage = string.Empty;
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

        var confirm = await DisplayAlertAsync(
            "Import Backup",
            "This will replace your current routines, history, and exercises with the selected backup file. Continue?",
            "Import",
            "Cancel");

        if (!confirm)
        {
            return;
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
    private async Task DeleteAllSetsAsync()
    {
        if (IsBusy)
            return;

        if (!_workoutStore.HasActiveSession
            || _workoutStore.ActiveExercises.Count == 0
            || _workoutStore.ActiveExercises.All(e => e.Sets.Count == 0))
        {
            WorkoutDataStatusMessage = "No active workout sets to delete.";
            HasWorkoutDataStatusMessage = true;
            return;
        }

        var confirm = await DisplayAlertAsync(
            "Delete All Sets",
            "This will clear all logged sets and progress in the current active workout. Your past workout history will be kept. Continue?",
            "Delete",
            "Cancel");

        if (!confirm)
            return;

        _workoutStore.ClearActiveSession();
        WorkoutDataStatusMessage = "Active workout sets deleted. Past history was kept.";
        HasWorkoutDataStatusMessage = true;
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
