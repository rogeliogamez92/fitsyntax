namespace FitSyntax.Services;

public record BackupOperationResult(bool Success, string Message, bool Cancelled = false);

public interface IBackupService
{
    string LastBackupLabel { get; }
    Task<BackupOperationResult> ExportBackupAsync();
    Task<BackupOperationResult> ImportBackupAsync();
}
