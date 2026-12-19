using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class ExerciseHistoryPage : BasePage
{
    public ExerciseHistoryViewModel ViewModel { get; }

    public ExerciseHistoryPage(ExerciseHistoryViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        BindingContext = viewModel;
    }
}
