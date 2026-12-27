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
        _viewModel.RefreshExpirationAlertSettings();
    }

    private void OnAlertItemMarkReadClicked(object? sender, EventArgs e)
    {
        if (sender is ImageButton { BindingContext: ExpirationAlertItemViewModel item } && !item.IsRead)
        {
            item.IsRead = true; // Triggers Source swap + IsEnabled="False"
        }
    }
}