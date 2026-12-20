using System.Text;

namespace FitSyntax.Services;

public class BackupService : IBackupService
{
    private const string LastBackupPrefKey = "fitsyntax_last_backup_utc";
    private readonly IWorkoutStore _store;

    public BackupService(IWorkoutStore store)
    {
        _store = store;
    }

    public string LastBackupLabel
    {
        get
        {
            var raw = Preferences.Default.Get(LastBackupPrefKey, string.Empty);
            if (DateTime.TryParse(raw, null, System.Globalization.DateTimeStyles.RoundtripKind, out var utc))
            {
                return utc.ToLocalTime().ToString("MMM d, yyyy · h:mm tt");
            }

            return "Never";
        }
    }

    public async Task<BackupOperationResult> ExportBackupAsync()
    {
        try
        {
            var json = _store.ExportBackupJson();
            var fileName = $"fitsyntax-backup-{DateTime.Now:yyyy-MM-dd}.json";

#if WINDOWS
            var picker = new Windows.Storage.Pickers.FileSavePicker
            {
                SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
                SuggestedFileName = Path.GetFileNameWithoutExtension(fileName)
            };
            picker.FileTypeChoices.Add("FitSyntax Backup (JSON)", new List<string> { ".json" });

            var mauiWindow = Application.Current?.Windows.FirstOrDefault();
            if (mauiWindow?.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
            }

            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                return new BackupOperationResult(false, "Export cancelled.", Cancelled: true);
            }

            await Windows.Storage.FileIO.WriteTextAsync(file, json);
            RecordBackupTimestamp();
            return new BackupOperationResult(true, $"Saved backup to {file.Name}.");
#else
            DeleteOldCachedExports();
            var tempPath = Path.Combine(FileSystem.CacheDirectory, fileName);
            await File.WriteAllTextAsync(tempPath, json, Encoding.UTF8);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Export FitSyntax Backup",
                File = new ShareFile(tempPath, "application/json")
            });

            RecordBackupTimestamp();
            return new BackupOperationResult(true, $"Backup ready ({fileName}). Save to Drive or local storage from the share sheet.");
#endif
        }
        catch (Exception ex)
        {
            return new BackupOperationResult(false, $"Export failed: {ex.Message}");
        }
    }

    public async Task<BackupOperationResult> ImportBackupAsync()
    {
        try
        {
            var customFileType = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.Android, new[] { "application/json", "text/plain", "*/*" } },
                { DevicePlatform.WinUI, new[] { ".json" } }
            });

            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select FitSyntax Backup (.json)",
                FileTypes = customFileType
            });

            if (result is null)
            {
                return new BackupOperationResult(false, "Import cancelled.", Cancelled: true);
            }

            await using var stream = await result.OpenReadAsync();
            if (stream.CanSeek && stream.Length > WorkoutStore.MaxDataSizeBytes)
            {
                return new BackupOperationResult(false, "Backup file exceeds the 10 MB size limit.");
            }

            var bytes = await ReadUpToLimitAsync(stream, WorkoutStore.MaxDataSizeBytes);
            if (bytes is null)
            {
                return new BackupOperationResult(false, "Backup file exceeds the 10 MB size limit.");
            }

            var json = Encoding.UTF8.GetString(bytes);

            if (!_store.TryImportBackupJson(json, out var error))
            {
                return new BackupOperationResult(false, error ?? "Invalid backup file.");
            }

            return new BackupOperationResult(true, $"Restored backup from {result.FileName}.");
        }
        catch (Exception ex)
        {
            return new BackupOperationResult(false, $"Import failed: {ex.Message}");
        }
    }

    private static async Task<byte[]?> ReadUpToLimitAsync(Stream stream, int maxBytes)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        int totalRead = 0;

        while (true)
        {
            int read = await stream.ReadAsync(buffer);
            if (read == 0)
                return ms.ToArray();

            totalRead += read;
            if (totalRead > maxBytes)
                return null;

            ms.Write(buffer, 0, read);
        }
    }

#if !WINDOWS
    private static void DeleteOldCachedExports()
    {
        try
        {
            var cacheDir = new DirectoryInfo(FileSystem.CacheDirectory);
            if (!cacheDir.Exists)
                return;

            foreach (var oldFile in cacheDir.GetFiles("fitsyntax-backup-*.json"))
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

    private static void RecordBackupTimestamp()
    {
        Preferences.Default.Set(LastBackupPrefKey, DateTime.UtcNow.ToString("O"));
    }
}
