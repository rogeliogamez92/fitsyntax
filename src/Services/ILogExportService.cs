namespace FitSyntax.Services;

public record LogOperationResult(bool Success, string Message, bool Cancelled = false);

public interface ILogExportService
{
    string LogDirectory { get; }
    string LogSummaryLabel { get; }
    Task<LogOperationResult> ExportLogsAsync();
    LogOperationResult ClearLogs();
}
