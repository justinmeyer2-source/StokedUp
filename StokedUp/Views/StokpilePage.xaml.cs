using StokedUp.ViewModels;

namespace StokedUp.Views;

public partial class StokpilePage : ContentPage
{
    private readonly StokpilePageViewModel _viewModel;
    private readonly Thickness _headerPadding;
    private readonly Thickness _categoryPadding;

    private StokpileItemViewModel? _activeMenuItem;

    public StokpilePage()
    {
        InitializeComponent();
        _headerPadding = StokpileHeader.Padding;
        _categoryPadding = CategoryStrip.Padding;

        NavigationPage.SetHasNavigationBar(this, false);

        _viewModel = IPlatformApplication.Current!
            .Services.GetRequiredService<StokpilePageViewModel>();

        BindingContext = _viewModel;

        StokpileItems.Scrolled += (_, _) => HideActionMenu();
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
        HideActionMenu();
        await _viewModel.LoadItemsAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        HideActionMenu();
    }

    //dipslays edit/delete submenu for selected item
    private async void OnItemActionsTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not View trigger || trigger.BindingContext is not StokpileItemViewModel item)
            return;

        // Toggle off if the same item is tapped again
        if (ItemActionMenu.IsVisible && ReferenceEquals(_activeMenuItem, item))
        {
            HideActionMenu();
            return;
        }

        if (StokpileItems.Parent is not View container)
            return;

        _activeMenuItem = item;

        // Get the true location of the tap relative to the overlay container
        Point? relativePoint = e.GetPosition(container);
        if (relativePoint is null)
            return;

        // Put the menu into the visual tree so it can be measured
        ItemActionMenu.Opacity = 0;
        ItemActionMenu.IsVisible = true;
        ActionMenuBackdrop.IsVisible = true;

        // One layout pass so Width/Height are valid
        await Task.Yield();

        double menuWidth = ItemActionMenu.Width > 0 ? ItemActionMenu.Width : 136;
        double menuHeight = ItemActionMenu.Height > 0 ? ItemActionMenu.Height : 92;

        // Position the menu just under the ellipsis, right-aligned to the tap point
        double targetX = Math.Clamp(
            relativePoint.Value.X - menuWidth + 12,   // slight offset so it sits under the dots
            8,
            Math.Max(8, container.Width - menuWidth - 8));

        double targetY = relativePoint.Value.Y + 20;  // just below the ellipsis

        // Flip above the ellipsis when near the bottom of the list area
        if (targetY + menuHeight > container.Height - 8)
        {
            targetY = Math.Max(8, relativePoint.Value.Y - menuHeight - 8);
        }

        ItemActionMenu.TranslationX = targetX;
        ItemActionMenu.TranslationY = targetY;
        ItemActionMenu.Opacity = 1;
    }

    private void OnActionMenuBackdropTapped(object? sender, TappedEventArgs e)
    {
        HideActionMenu();
    }

    private void OnEditMenuItemClicked(object? sender, EventArgs e)
    {
        StokpileItemViewModel? item = _activeMenuItem;
        HideActionMenu();

        if (item != null && _viewModel.EditStokpileItemCommand.CanExecute(item))
        {
            _viewModel.EditStokpileItemCommand.Execute(item);
        }
    }

    private void OnDeleteMenuItemClicked(object? sender, EventArgs e)
    {
        StokpileItemViewModel? item = _activeMenuItem;
        HideActionMenu();

        if (item != null && _viewModel.DeleteStokpileItemCommand.CanExecute(item))
        {
            _viewModel.DeleteStokpileItemCommand.Execute(item);
        }
    }

    private void HideActionMenu()
    {
        _activeMenuItem = null;
        ItemActionMenu.IsVisible = false;
        ItemActionMenu.Opacity = 1;
        ActionMenuBackdrop.IsVisible = false;
        ItemActionMenu.TranslationX = 0;
        ItemActionMenu.TranslationY = 0;
    }

    //Make sure sort button is clickable in all areas of border
    private void OnSortBorderTapped(object? sender, TappedEventArgs e)
    {
        if (SortPicker.IsFocused)
            SortPicker.Unfocus();

        SortPicker.Focus();
    }
}

internal static class VisualElementExtensions
{
    public static Rect GetBoundingBoxRelativeTo(this VisualElement element, VisualElement ancestor)
    {
        double x = 0;
        double y = 0;
        Element? current = element;

        while (current is VisualElement ve && !ReferenceEquals(current, ancestor))
        {
            x += ve.X + ve.TranslationX;
            y += ve.Y + ve.TranslationY;
            current = ve.Parent;
        }

        return new Rect(x, y, element.Width, element.Height);
    }
}