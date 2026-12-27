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

    private void OnAlertItemCheckedChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (sender is not CheckBox cb ||
        cb.BindingContext is not ExpirationAlertItemViewModel vm)
        {
            return;
        }

        //Already read item: keeps UI checked and ignore any more user interaction
        if (vm.IsRead)
        {
            if (!cb.IsChecked)
                cb.IsChecked = true;
            return;
        }

        //Newly checked: also persists mark read
        if (e.Value)
            vm.MarkAsReadCommand?.Execute(null);
    }
}