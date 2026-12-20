using StokedUp.ViewModels;

namespace StokedUp.Views;

public partial class ShoppingListPage : ContentPage
{
    private readonly ShoppingListPageViewModel _viewModel;
    private readonly Thickness _headerPadding;

    private ShoppingListItemViewModel? _activeMenuItem;

    public ShoppingListPage(ShoppingListPageViewModel viewModel)
    {
        InitializeComponent();

        _headerPadding = ShoppingListHeader.Padding;

        NavigationPage.SetHasNavigationBar(this, false);

        _viewModel = viewModel;
        BindingContext = _viewModel;

        // Hide the action menu when the list is scrolled
        ShoppingListItems.Scrolled += (_, _) => HideActionMenu();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        // Optional compact layout for very short landscape heights
        bool useCompactLayout = width > height && height < 400;

        if (HeaderAddButton?.IsVisible == useCompactLayout)
            return;

        if (HeaderAddButton != null)
            HeaderAddButton.IsVisible = useCompactLayout;

        if (FloatingAddButton != null)
            FloatingAddButton.IsVisible = !useCompactLayout;

        ShoppingListHeader.Padding = useCompactLayout
            ? new Thickness(12, 2)
            : _headerPadding;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        HideActionMenu();
        await _viewModel.LoadShoppingListItemsAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        HideActionMenu();
    }

    private void OnItemCheckBoxChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (sender is not CheckBox checkBox ||
           checkBox.BindingContext is not ShoppingListItemViewModel itemViewModel)
            return;

        // Avoid re-triggering when LoadItemsAsync populates IsChecked initially
        if (itemViewModel.Item.IsChecked == e.Value)
            return;

        if (_viewModel.ToggleCheckedCommand.CanExecute(itemViewModel))
            _viewModel.ToggleCheckedCommand.Execute(itemViewModel);
    }

    // ===== Action Menu (Edit / Delete) =====

    private async void OnItemActionsTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not View trigger ||
            trigger.BindingContext is not ShoppingListItemViewModel item)
            return;

        // Toggle off if the same item is tapped again
        if (ItemActionMenu.IsVisible && ReferenceEquals(_activeMenuItem, item))
        {
            HideActionMenu();
            return;
        }

        if (ShoppingListItems.Parent is not View container)
            return;

        _activeMenuItem = item;

        Point? relativePoint = e.GetPosition(container);
        if (relativePoint is null)
            return;

        ItemActionMenu.Opacity = 0;
        ItemActionMenu.IsVisible = true;
        ActionMenuBackdrop.IsVisible = true;

        await Task.Yield();

        double menuWidth = ItemActionMenu.Width > 0 ? ItemActionMenu.Width : 136;
        double menuHeight = ItemActionMenu.Height > 0 ? ItemActionMenu.Height : 92;

        double targetX = Math.Clamp(
            relativePoint.Value.X - menuWidth + 12,
            8,
            Math.Max(8, container.Width - menuWidth - 8));

        double targetY = relativePoint.Value.Y + 20;

        // Place above the ellipsis when near the bottom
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
        var item = _activeMenuItem;
        HideActionMenu();

        if (item != null && _viewModel.EditShoppingListItemCommand.CanExecute(item))
        {
            _viewModel.EditShoppingListItemCommand.Execute(item);
        }
    }

    private void OnDeleteMenuItemClicked(object? sender, EventArgs e)
    {
        var item = _activeMenuItem;
        HideActionMenu();

        if (item != null && _viewModel.DeleteShoppingListItemCommand.CanExecute(item))
        {
            _viewModel.DeleteShoppingListItemCommand.Execute(item);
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
}
