using AndroidX.Lifecycle;
using StokedUp.Services;
using StokedUp.ViewModels;

namespace StokedUp.Views;

public partial class ExpirationAlertsPage : ContentPage
{
    public ExpirationAlertsPage(MainPagesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}