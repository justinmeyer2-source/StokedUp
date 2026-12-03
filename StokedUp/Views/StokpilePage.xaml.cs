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

    // STOK-225: Load predefined categories when the page opens.
    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (_viewModel.Categories.Count == 0)
        {
            _viewModel.LoadCategories();
        }
    }

    //Make sure sort button is clickable in all areas of border
    private void OnSortBorderTapped(object? sender, TappedEventArgs e)
    {
        if (SortPicker.IsFocused)
            SortPicker.Unfocus();

        SortPicker.Focus();
    }
}