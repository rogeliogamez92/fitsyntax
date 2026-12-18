using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class ExercisePickerPage : BasePage
{
    public ExercisePickerPage(ExercisePickerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
