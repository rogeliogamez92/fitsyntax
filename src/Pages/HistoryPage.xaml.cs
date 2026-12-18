using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class HistoryPage : BasePage
{
    public HistoryPage(HistoryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
