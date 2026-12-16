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

    private async void OnCategoryDaysChanged(object? sender, EventArgs e)
    {
        if (sender is Picker picker &&
            picker.BindingContext is CategoryTable category &&
            _viewModel.SaveCategoryDaysCommand.CanExecute(category))
        {
            _viewModel.SaveCategoryDaysCommand.Execute(category);
        }
    }
}