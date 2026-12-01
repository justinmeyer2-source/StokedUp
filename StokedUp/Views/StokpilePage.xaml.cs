
using StokedUp.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace StokedUp.Views;

public partial class StokpilePage : ContentPage
{
    private readonly StokpilePageViewModel _viewModel;

    public StokpilePage()
    {
        InitializeComponent();
        HideShellNavBar();

        Shell.SetNavBarIsVisible(this, false);
        Shell.SetNavBarHasShadow(this, false);

        _viewModel = IPlatformApplication.Current!
            .Services.GetRequiredService<StokpilePageViewModel>();

        BindingContext = _viewModel;
    }

    // STOK-225: Load predefined categories when the page opens.
    protected override void OnAppearing()
    {
        base.OnAppearing();
        HideShellNavBar();

        if (_viewModel.Categories.Count == 0)
        {
            _viewModel.LoadCategories();
        }
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        
        HideShellNavBar();
    }

    private void HideShellNavBar()
    {
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetNavBarHasShadow(this, false);

#if ANDROID
        // Extra force on Android
        if (Shell.Current != null)
        {
            Shell.SetNavBarIsVisible(Shell.Current, false);
        }
#endif
    }

    //Make sure sort button is clickable in all areas of border
    private void OnSortBorderTapped(object? sender, TappedEventArgs e)
    {
        if (SortPicker.IsFocused)
            SortPicker.Unfocus();

        SortPicker.Focus();
    }
}

