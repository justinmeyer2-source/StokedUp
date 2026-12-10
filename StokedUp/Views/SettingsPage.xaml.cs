using AndroidX.Lifecycle;
using StokedUp.Services;
using StokedUp.ViewModels;

namespace StokedUp.Views;

public partial class SettingsPage : ContentPage
{
    public SettingsPage(MainPagesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}