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
        ["Chest", "Back", "Legs", "Shoulders", "Biceps", "Triceps", "Kettlebell"];

    [ObservableProperty]
    public partial string? SelectedCategory { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; }

    [ObservableProperty]
    public partial string TotalCountLabel { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<TItem> FilteredItems { get; set; }

    protected SearchableCatalogViewModel()
    {
        _isInitializing = true;
        SelectedCategory = null;
        SearchQuery = string.Empty;
        TotalCountLabel = string.Empty;
        FilteredItems = Array.Empty<TItem>();
        _isInitializing = false;
    }

    protected abstract IEnumerable<TItem> GetSourceItems();

    partial void OnSelectedCategoryChanged(string? value)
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
        var category = SelectedCategory;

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
            PerfLog.CatalogFiltered(logger, GetType().Name, sw.Elapsed.TotalMilliseconds, query, category ?? "All", list.Count);
        }
    }

    protected virtual bool MatchesCategory(TItem item, string? filterCategory)
    {
        if (string.IsNullOrWhiteSpace(filterCategory))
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

        if (itemCategory.Equals("Arms", StringComparison.OrdinalIgnoreCase) &&
            (filterCategory.Equals("Biceps", StringComparison.OrdinalIgnoreCase) ||
             filterCategory.Equals("Triceps", StringComparison.OrdinalIgnoreCase)))
            return true;

        return false;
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
