using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class WorkoutHistoryDetailPage : BasePage
{
    public WorkoutHistoryDetailViewModel ViewModel { get; }

    public WorkoutHistoryDetailPage(WorkoutHistoryDetailViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        BindingContext = viewModel;
    }
}
