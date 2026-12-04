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
    private void OnItemActionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: StokpileItemViewModel item } button)
            return;

        if (ItemActionMenu.IsVisible && ReferenceEquals(_activeMenuItem, item))
        {
            HideActionMenu();
            return;
        }

        if (StokpileItems.Parent is not View container)
            return;

        _activeMenuItem = item;

        Rect buttonBounds = button.GetBoundingBoxRelativeTo(container);
        double containerWidth = container.Width > 0 ? container.Width : Width;
        double containerHeight = container.Height > 0 ? container.Height : Height;

        double menuWidth = ItemActionMenu.WidthRequest > 0 ? ItemActionMenu.WidthRequest : 136;
        double estimatedMenuHeight = ItemActionMenu.Height > 0 ? ItemActionMenu.Height : 92;


        double targetX = Math.Clamp(buttonBounds.Right - menuWidth, 12, Math.Max(12, containerWidth - menuWidth - 12));

        // Open below the ellipsis button when space allows; otherwise open above it
        double targetY = buttonBounds.Bottom + 4;
        if (targetY + estimatedMenuHeight > containerHeight - 12)
        {
            targetY = Math.Max(12, buttonBounds.Top - estimatedMenuHeight - 4);
        }

        ItemActionMenu.TranslationX = targetX;
        ItemActionMenu.TranslationY = targetY;

        ActionMenuBackdrop.IsVisible = true;
        ItemActionMenu.IsVisible = true;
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
        ActionMenuBackdrop.IsVisible = false;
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