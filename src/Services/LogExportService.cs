using System.Text;
using Microsoft.Extensions.Logging;

namespace FitSyntax.Services;

public class LogExportService : ILogExportService
{
    private readonly ILogger<LogExportService> _logger;

    public string LogDirectory { get; } = Path.Combine(FileSystem.AppDataDirectory, "logs");

    public LogExportService(ILogger<LogExportService> logger)
    {
        _logger = logger;
    }

    public string LogSummaryLabel
    {
        get
        {
            if (!Directory.Exists(LogDirectory))
                return "No logs yet";

            var files = GetLogFiles();
            if (files.Count == 0)
                return "No logs yet";

            long totalBytes = 0;
            foreach (var f in files)
                totalBytes += f.Length;

            var sizeLabel = totalBytes < 1024
                ? $"{totalBytes} B"
                : totalBytes < 1024 * 1024
                    ? $"{totalBytes / 1024.0:F1} KB"
                    : $"{totalBytes / (1024.0 * 1024.0):F2} MB";

            return files.Count == 1
                ? $"1 file · {sizeLabel}"
                : $"{files.Count} files · {sizeLabel}";
        }
    }

    public async Task<LogOperationResult> ExportLogsAsync()
    {
        try
        {
            var files = GetLogFiles();
            if (files.Count == 0)
                return new LogOperationResult(false, "No log files found to export.");

            var sb = new StringBuilder();
            sb.AppendLine($"=== FitSyntax Diagnostic Logs ({DateTime.Now:yyyy-MM-dd HH:mm:ss zzz}) ===");
            sb.AppendLine($"Platform: {DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString} | Model: {DeviceInfo.Current.Model}");
            sb.AppendLine($"App: {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})");
            sb.AppendLine();

            foreach (var file in files)
            {
                sb.AppendLine($"--- {file.Name} ---");
                await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                sb.AppendLine(await reader.ReadToEndAsync());
            }

            var content = sb.ToString();
            var exportFileName = $"fitsyntax-logs-{DateTime.Now:yyyy-MM-dd-HHmm}.txt";

#if WINDOWS
            var picker = new Windows.Storage.Pickers.FileSavePicker
            {
                SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
                SuggestedFileName = Path.GetFileNameWithoutExtension(exportFileName)
            };
            picker.FileTypeChoices.Add("FitSyntax Logs (TXT)", new List<string> { ".txt" });

            var mauiWindow = Application.Current?.Windows.FirstOrDefault();
            if (mauiWindow?.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
            }

            var target = await picker.PickSaveFileAsync();
            if (target is null)
                return new LogOperationResult(false, "Log export cancelled.", Cancelled: true);

            await Windows.Storage.FileIO.WriteTextAsync(target, content);
            PerfLog.LogsExported(_logger, files.Count, content.Length);
            return new LogOperationResult(true, $"Saved logs to {target.Name}.");
#else
            var tempPath = Path.Combine(FileSystem.CacheDirectory, exportFileName);
            await File.WriteAllTextAsync(tempPath, content, Encoding.UTF8);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Export FitSyntax Logs",
                File = new ShareFile(tempPath, "text/plain")
            });

            PerfLog.LogsExported(_logger, files.Count, content.Length);
            return new LogOperationResult(true, $"Logs ready ({exportFileName}). Share or save from the share sheet.");
#endif
        }
        catch (Exception ex)
        {
            return new LogOperationResult(false, $"Log export failed: {ex.Message}");
        }
    }

    public LogOperationResult ClearLogs()
    {
        try
        {
            if (!Directory.Exists(LogDirectory))
                return new LogOperationResult(true, "No logs to clear.");

            int deleted = 0;
            foreach (var file in GetLogFiles())
            {
                try
                {
                    file.Delete();
                    deleted++;
                }
                catch
                {
                    // Active file may be locked on Windows; skip silently
                }
            }

            return new LogOperationResult(true, deleted > 0 ? $"Cleared {deleted} log file(s)." : "Active log file is in use; older logs cleared.");
        }
        catch (Exception ex)
        {
            return new LogOperationResult(false, $"Failed to clear logs: {ex.Message}");
        }
    }

    private List<FileInfo> GetLogFiles()
    {
        if (!Directory.Exists(LogDirectory))
            return [];

        return new DirectoryInfo(LogDirectory)
            .GetFiles("fitsyntax-*.log")
            .OrderBy(f => f.LastWriteTimeUtc)
            .ToList();
    }
}
