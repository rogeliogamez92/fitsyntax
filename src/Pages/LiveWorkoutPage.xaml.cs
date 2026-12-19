using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class LiveWorkoutPage : BasePage
{
    public LiveWorkoutViewModel ViewModel { get; }

    public LiveWorkoutPage(LiveWorkoutViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        BindingContext = viewModel;
    }
}
