using System.Text;
using Microsoft.Extensions.Logging;

namespace FitSyntax.Services;

public class LogExportService : ILogExportService
{
    private const int MaxExportBytes = 10 * 1024 * 1024;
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

            var content = await BuildExportContentAsync(files);
            var exportFileName = $"fitsyntax-logs-{DateTime.Now:yyyy-MM-dd-HHmm}.log";

#if WINDOWS
            var picker = new Windows.Storage.Pickers.FileSavePicker
            {
                SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
                SuggestedFileName = Path.GetFileNameWithoutExtension(exportFileName)
            };
            picker.FileTypeChoices.Add("FitSyntax Logs (LOG)", new List<string> { ".log" });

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
            DeleteOldCachedExports();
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

    private static async Task<string> BuildExportContentAsync(List<FileInfo> files)
    {
        var header = new StringBuilder()
            .AppendLine($"=== FitSyntax Diagnostic Logs ({DateTime.Now:yyyy-MM-dd HH:mm:ss zzz}) ===")
            .AppendLine($"Platform: {DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString} | Model: {DeviceInfo.Current.Model}")
            .AppendLine($"App: {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})")
            .AppendLine()
            .ToString();

        var truncationNotice = "[... older log entries truncated to stay within 10 MB limit ...]" + Environment.NewLine;
        var headerBytes = Encoding.UTF8.GetByteCount(header);
        var remaining = MaxExportBytes - headerBytes;

        var segments = new List<(string SectionHeader, byte[] Body)>();
        var truncated = false;

        for (int i = files.Count - 1; i >= 0 && remaining > 0; i--)
        {
            var file = files[i];
            var sectionHeader = $"--- {file.Name} ---{Environment.NewLine}";
            var framingBytes = Encoding.UTF8.GetByteCount(sectionHeader) + Encoding.UTF8.GetByteCount(Environment.NewLine);
            if (remaining <= framingBytes)
            {
                truncated = true;
                break;
            }

            var bodyBudget = remaining - framingBytes;
            byte[] bodyBytes;
            await using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var length = stream.Length;
                if (length <= bodyBudget)
                {
                    bodyBytes = new byte[length];
                    await ReadExactlyUpToAsync(stream, bodyBytes);
                }
                else
                {
                    truncated = true;
                    var noticeBytes = Encoding.UTF8.GetByteCount(truncationNotice);
                    var sliceSize = Math.Max(0, bodyBudget - noticeBytes);
                    stream.Seek(length - sliceSize, SeekOrigin.Begin);
                    bodyBytes = new byte[sliceSize];
                    await ReadExactlyUpToAsync(stream, bodyBytes);
                    bodyBytes = TrimLeadingUtf8ContinuationBytes(bodyBytes);
                    segments.Add((sectionHeader, bodyBytes));
                    break;
                }
            }

            segments.Add((sectionHeader, bodyBytes));
            remaining -= framingBytes + bodyBytes.Length;
        }

        segments.Reverse();

        var sb = new StringBuilder();
        sb.Append(header);
        if (truncated)
        {
            sb.Append(truncationNotice);
        }

        foreach (var (sectionHeader, body) in segments)
        {
            sb.Append(sectionHeader);
            sb.AppendLine(Encoding.UTF8.GetString(body));
        }

        return sb.ToString();
    }

    private static async Task ReadExactlyUpToAsync(Stream stream, byte[] buffer)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset));
            if (read == 0)
                break;
            offset += read;
        }
    }

    private static byte[] TrimLeadingUtf8ContinuationBytes(byte[] bytes)
    {
        int start = 0;
        while (start < bytes.Length && (bytes[start] & 0xC0) == 0x80)
        {
            start++;
        }

        return start == 0 ? bytes : bytes[start..];
    }

#if !WINDOWS
    private static void DeleteOldCachedExports()
    {
        try
        {
            var cacheDir = new DirectoryInfo(FileSystem.CacheDirectory);
            if (!cacheDir.Exists)
                return;

            foreach (var oldFile in cacheDir.GetFiles("fitsyntax-logs-*.log")
                         .Concat(cacheDir.GetFiles("fitsyntax-logs-*.txt")))
            {
                try
                {
                    oldFile.Delete();
                }
                catch
                {
                    // Ignore locked or stale cache files
                }
            }
        }
        catch
        {
            // Best-effort cleanup
        }
    }
#endif

    private List<FileInfo> GetLogFiles()
    {
        if (!Directory.Exists(LogDirectory))
            return [];

        return new DirectoryInfo(LogDirectory)
            .GetFiles("fitsyntax*.log")
            .OrderBy(f => f.LastWriteTimeUtc)
            .ToList();
    }
}
