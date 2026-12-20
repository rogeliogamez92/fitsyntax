using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class ExerciseFocusPage : BasePage
{
    public ExerciseFocusViewModel ViewModel { get; }

    public ExerciseFocusPage(ExerciseFocusViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        BindingContext = viewModel;
    }

    private void OnBackgroundTapped(object? sender, TappedEventArgs e)
    {
        WeightStepper.UnfocusInput();
        RepsStepper.UnfocusInput();
    }
}
