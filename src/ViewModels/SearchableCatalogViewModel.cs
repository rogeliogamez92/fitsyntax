using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FitSyntax.Models;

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

    public ObservableCollection<TItem> FilteredItems { get; } = new();

    protected SearchableCatalogViewModel()
    {
        _isInitializing = true;
        SelectedCategory = "All";
        SearchQuery = string.Empty;
        TotalCountLabel = string.Empty;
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
        var query = SearchQuery?.Trim() ?? string.Empty;
        var category = SelectedCategory ?? "All";

        var list = GetSourceItems()
            .Where(item =>
                (category == "All" || item.Category.Equals(category, StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrEmpty(query) ||
                 item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 item.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        FilteredItems.Clear();
        foreach (var item in list)
            FilteredItems.Add(item);

        TotalCountLabel = $"{list.Count} total";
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
