using AndroidX.Lifecycle;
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
        if (!e.Value) return;   //only react upon item being checked

        if (sender is CheckBox cb && cb.BindingContext is ExpirationAlertItemViewModel vm)
        {
            //Call whatever method/command marks it as permanently read
            //vm.MarkAsReadCommand?.Execute(null);
        }
    }
}