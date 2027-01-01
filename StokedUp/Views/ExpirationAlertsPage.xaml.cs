using StokedUp.ViewModels;

namespace StokedUp.Views;

public partial class ExpirationAlertsPage : ContentPage
{
    private readonly ExpirationAlertsPageViewModel _viewModel;

    public ExpirationAlertsPage(ExpirationAlertsPageViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.SetVisible(true);
    }

    protected override void OnDisappearing()
    {
        _viewModel.SetVisible(false);
        base.OnDisappearing();
    }
}
