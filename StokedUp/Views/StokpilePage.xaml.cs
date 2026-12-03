using StokedUp.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace StokedUp.Views;

public partial class StokpilePage : ContentPage
{
    private readonly StokpilePageViewModel _viewModel;

    public StokpilePage()
    {
        InitializeComponent();

        NavigationPage.SetHasNavigationBar(this, false);

        _viewModel = IPlatformApplication.Current!
            .Services.GetRequiredService<StokpilePageViewModel>();

        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadItemsAsync();
    }

    //Make sure sort button is clickable in all areas of border
    private void OnSortBorderTapped(object? sender, TappedEventArgs e)
    {
        if (SortPicker.IsFocused)
            SortPicker.Unfocus();

        SortPicker.Focus();
    }
}