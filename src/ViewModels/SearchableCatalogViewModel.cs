using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using FitSyntax.Models;
using FitSyntax.Services;
using Microsoft.Extensions.Logging;

namespace FitSyntax.ViewModels;

public abstract partial class SearchableCatalogViewModel<TItem> : BaseViewModel, IDisposable
    where TItem : CatalogItem
{
    private CancellationTokenSource? _searchCts;
    private readonly bool _isInitializing;

    public IReadOnlyList<string> Categories { get; } =
        ["All", "Push", "Pull", "Legs", "Shoulders", "Upper", "Arms", "Cardio"];

    [ObservableProperty]
    public partial string SelectedCategory { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; }

    [ObservableProperty]
    public partial string TotalCountLabel { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<TItem> FilteredItems { get; set; }

    protected SearchableCatalogViewModel()
    {
        _isInitializing = true;
        SelectedCategory = "All";
        SearchQuery = string.Empty;
        TotalCountLabel = string.Empty;
        FilteredItems = Array.Empty<TItem>();
        _isInitializing = false;
    }

    protected abstract IEnumerable<TItem> GetSourceItems();

    partial void OnSelectedCategoryChanged(string value)
    {
        if (_isInitializing) return;
        RefreshFilteredItems();
    }

    partial void OnSearchQueryChanged(string value)
    {
        if (_isInitializing) return;
        DebounceSearch();
    }

    protected void RefreshFilteredItems()
    {
        var sw = Stopwatch.StartNew();
        var query = SearchQuery?.Trim() ?? string.Empty;
        var category = SelectedCategory ?? "All";

        var list = GetSourceItems()
            .Where(item =>
                MatchesCategory(item, category) &&
                (string.IsNullOrEmpty(query) ||
                 item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 item.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        // Single batch assignment avoids N+1 CollectionChanged notifications on RecyclerView
        FilteredItems = list;
        TotalCountLabel = $"{list.Count} total";
        sw.Stop();

        if (IPlatformApplication.Current?.Services.GetService<ILogger<SearchableCatalogViewModel<TItem>>>() is { } logger)
        {
            PerfLog.CatalogFiltered(logger, GetType().Name, sw.Elapsed.TotalMilliseconds, query, category, list.Count);
        }
    }

    protected virtual bool MatchesCategory(TItem item, string filterCategory)
    {
        if (filterCategory.Equals("All", StringComparison.OrdinalIgnoreCase))
            return true;

        if (CategoryMatchesFilter(item.Category, filterCategory))
            return true;

        if (item is Routine routine)
        {
            IEnumerable<string> exerciseCategories = routine.ExerciseCategories.Count > 0
                ? routine.ExerciseCategories
                : WorkoutSeedData.GetExerciseCategoriesForRoutine(routine.Name);

            return exerciseCategories.Any(cat => CategoryMatchesFilter(cat, filterCategory));
        }

        return false;
    }

    private static bool CategoryMatchesFilter(string itemCategory, string filterCategory)
    {
        if (string.IsNullOrWhiteSpace(itemCategory))
            return false;

        if (itemCategory.Equals(filterCategory, StringComparison.OrdinalIgnoreCase))
            return true;

        return filterCategory.ToLowerInvariant() switch
        {
            "push" => itemCategory.Equals("Chest", StringComparison.OrdinalIgnoreCase)
                   || itemCategory.Equals("Triceps", StringComparison.OrdinalIgnoreCase)
                   || itemCategory.Equals("Shoulders", StringComparison.OrdinalIgnoreCase),
            "pull" => itemCategory.Equals("Back", StringComparison.OrdinalIgnoreCase)
                   || itemCategory.Equals("Biceps", StringComparison.OrdinalIgnoreCase),
            "arms" => itemCategory.Equals("Triceps", StringComparison.OrdinalIgnoreCase)
                   || itemCategory.Equals("Biceps", StringComparison.OrdinalIgnoreCase),
            "upper" => itemCategory.Equals("Chest", StringComparison.OrdinalIgnoreCase)
                    || itemCategory.Equals("Back", StringComparison.OrdinalIgnoreCase)
                    || itemCategory.Equals("Shoulders", StringComparison.OrdinalIgnoreCase)
                    || itemCategory.Equals("Triceps", StringComparison.OrdinalIgnoreCase)
                    || itemCategory.Equals("Biceps", StringComparison.OrdinalIgnoreCase)
                    || itemCategory.Equals("Arms", StringComparison.OrdinalIgnoreCase)
                    || itemCategory.Equals("Push", StringComparison.OrdinalIgnoreCase)
                    || itemCategory.Equals("Pull", StringComparison.OrdinalIgnoreCase),
            "cardio" => itemCategory.Equals("Kettlebell", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private void DebounceSearch()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(150, token);
                if (!token.IsCancellationRequested)
                {
                    MainThread.BeginInvokeOnMainThread(RefreshFilteredItems);
                }
            }
            catch (TaskCanceledException)
            {
            }
        }, token);
    }

    public override void OnDisappearing()
    {
        CancelPendingSearch();
    }

    private void CancelPendingSearch()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = null;
    }

    public virtual void Dispose()
    {
        CancelPendingSearch();
    }
}
