using StokedUp.ViewModels;
using StokedUp.Models;
using Microsoft.Extensions.DependencyInjection;

namespace StokedUp.Views;

public partial class StokpilePage : ContentPage
{
    private readonly StokpilePageViewModel _viewModel;
    private readonly Thickness _headerPadding;
    private readonly Thickness _categoryPadding;

    public StokpilePage()
    {
        InitializeComponent();
        _headerPadding = StokpileHeader.Padding;
        _categoryPadding = CategoryStrip.Padding;

        NavigationPage.SetHasNavigationBar(this, false);

        _viewModel = IPlatformApplication.Current!
            .Services.GetRequiredService<StokpilePageViewModel>();

        BindingContext = _viewModel;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        bool useCompactLayout = width > height && height < 400;

        if (HeaderAddButton.IsVisible == useCompactLayout)
            return;

        HeaderAddButton.IsVisible = useCompactLayout;
        FloatingAddButton.IsVisible = !useCompactLayout;
        HeaderLogo.IsVisible = !useCompactLayout;
        StokpileHeader.Padding = useCompactLayout ? new Thickness(12, 2) : _headerPadding;
        CategoryStrip.Padding = useCompactLayout ? new Thickness(12, 2) : _categoryPadding;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadItemsAsync();
    }

    //dipslays edit/delete action sheet for selected item
    private async void OnItemActionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: StokpileItemViewModel item })
            return;

        const string edit = "Edit";
        const string delete = "Delete";
        string? action = await DisplayActionSheetAsync(item.Item.Name, "Cancel", null, edit, delete);
        var command = action switch
        {
            edit => _viewModel.EditStokpileItemCommand,
            delete => _viewModel.DeleteStokpileItemCommand,
            _ => null
        };

        if (command?.CanExecute(item) == true)
            command.Execute(item);
    }

    //Make sure sort button is clickable in all areas of border
    private void OnSortBorderTapped(object? sender, TappedEventArgs e)
    {
        if (SortPicker.IsFocused)
            SortPicker.Unfocus();

        SortPicker.Focus();
    }
}