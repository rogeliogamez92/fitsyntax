using FitSyntax.Pages.Base;
using FitSyntax.ViewModels;

namespace FitSyntax.Pages;

public partial class SettingsPage : BasePage
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
