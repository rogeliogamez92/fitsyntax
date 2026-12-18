using Microsoft.Extensions.Logging;

namespace FitSyntax.Services;

/// <summary>
/// Source-generated high-performance log messages.
/// Debug messages short-circuit with zero allocation in Release (Information+).
/// </summary>
internal static partial class PerfLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "App started (mode={BuildMode}, platform={Platform})")]
    public static partial void AppStarted(ILogger logger, string buildMode, string platform);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Store loaded in {ElapsedMs:F2}ms (source={Source}, exercises={ExerciseCount}, history={HistoryCount})")]
    public static partial void StoreLoaded(ILogger logger, double elapsedMs, string source, int exerciseCount, int historyCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Store saved in {ElapsedMs:F2}ms ({ByteCount} bytes)")]
    public static partial void StoreSaved(ILogger logger, double elapsedMs, int byteCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Store persistence failed during {Operation}")]
    public static partial void StorePersistenceFailed(ILogger logger, string operation, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Workout finished: {RoutineTitle} ({ExerciseCount} exercises)")]
    public static partial void WorkoutFinished(ILogger logger, string routineTitle, int exerciseCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "BasePage template built for {PageType} (subHeader={UseSubHeader}, scroll={UseScroll})")]
    public static partial void PageTemplateBuilt(ILogger logger, string pageType, bool useSubHeader, bool useScroll);

    [LoggerMessage(Level = LogLevel.Debug, Message = "History rebuilt in {ElapsedMs:F2}ms (groups={GroupCount}, calendarDays={DayCount})")]
    public static partial void HistoryRebuilt(ILogger logger, double elapsedMs, int groupCount, int dayCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Catalog filtered ({CatalogType}) in {ElapsedMs:F2}ms (query='{Query}', category='{Category}', matches={MatchCount})")]
    public static partial void CatalogFiltered(ILogger logger, string catalogType, double elapsedMs, string query, string category, int matchCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Logs exported ({FileCount} file(s), {CharCount} chars)")]
    public static partial void LogsExported(ILogger logger, int fileCount, int charCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception in {Source}")]
    public static partial void UnhandledException(ILogger logger, string source, Exception ex);
}
