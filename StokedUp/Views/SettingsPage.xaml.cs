using AndroidX.Lifecycle;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.ViewModels;
using static Android.App.Assist.AssistStructure;

namespace StokedUp.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsPageViewModel _viewModel;

    public SettingsPage(SettingsPageViewModel viewModel)
    {
        InitializeComponent();

        NavigationPage.SetHasNavigationBar(this, false);

        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    private async void OnCategoryExpirationDateSelected(
    object? sender,
    DateChangedEventArgs e)
    {
        if (sender is not DatePicker datePicker ||
            datePicker.BindingContext is not CategoryTable category)
            return;

        await _viewModel.SaveCategoryExpirationAsync(category);
    }
}