using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class RoutineDetailPage : BasePage
{
    public RoutineDetailViewModel ViewModel { get; }

    public RoutineDetailPage(RoutineDetailViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        BindingContext = viewModel;
    }
}
