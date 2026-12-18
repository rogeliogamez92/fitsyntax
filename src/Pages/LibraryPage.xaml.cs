using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class LibraryPage : BasePage
{
    public LibraryPage(LibraryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
