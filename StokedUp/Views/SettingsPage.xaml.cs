using StokedUp.Models;
using StokedUp.ViewModels;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.ApplicationModel.DataTransfer;
namespace StokedUp.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsPageViewModel _viewModel;

    private const double EdgeSize = 70;
    private const double ScrollSpeed = 8;


    private int _draggedCategoryId;
    private int _draggedIndex;

    private double _dragPositionY;

    private bool _isDragging;
    private bool _isAutoScrolling;

    public SettingsPage(SettingsPageViewModel viewModel)
    {
        InitializeComponent();

        NavigationPage.SetHasNavigationBar(this, false);

        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (Window is not null)
        {
            Window.Resumed -= OnWindowResumed;
            Window.Resumed += OnWindowResumed;
        }

        await _viewModel.InitializeSettingsAsync();

        _viewModel.RefreshCategoryExpirationDates();
    }

    // STOK-299: Remove the resume event subscription
    // when navigating away from Settings.
    protected override void OnDisappearing()
    {
        if (Window is not null)
        {
            Window.Resumed -= OnWindowResumed;
        }

        base.OnDisappearing();
    }

    // STOK-299: Update the displayed notification permission
    // after returning from Android system settings.
    private async void OnWindowResumed(object? sender, EventArgs e)
    {
        await _viewModel.RefreshNotificationPermissionAsync();
    }

    // STOK-419: Save changes to a category's default expiration date.
    private async void OnCategoryExpirationDateSelected(object? sender, DateChangedEventArgs e)
    {
        if (_isDragging || e.OldDate == e.NewDate || e.NewDate is not DateTime selectedDate ||
            sender is not DatePicker datePicker ||
            datePicker.BindingContext is not CategoryTable category)
            return;

        await _viewModel.SaveCategoryExpirationAsync(category, selectedDate);
    }

    // STOK-421: Identify the category being dragged and begin automatic scrolling.
    private void OnCategoryDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is not Label label ||
            label.BindingContext is not CategoryTable category)
            return;

        _draggedCategoryId = category.Id;
        _draggedIndex = _viewModel.Categories.IndexOf(category);

        if (_draggedIndex < 0)
            return;

        _isDragging = true;
        _isAutoScrolling = true;

        _ = StartAutoScrollAsync();
    }

    // STOK-421: Determine the new category position during drag-and-drop.
    private void OnCategoryDragOver(object? sender, DragEventArgs e)
    {
        if (!_isDragging || sender is not Border targetBorder ||
            targetBorder.BindingContext is not CategoryTable targetCategory)
            return;

        e.AcceptedOperation = DataPackageOperation.Move;

        Point? scrollPosition = e.GetPosition(CategoryScrollView);

        if (scrollPosition != null)
            _dragPositionY = scrollPosition.Value.Y;

        int targetIndex = _viewModel.Categories.IndexOf(targetCategory);

        if (targetIndex < 0 || targetIndex == _draggedIndex)
            return;

        Point? targetPosition = e.GetPosition(targetBorder);

        if (targetPosition == null)
            return;

        int newIndex = targetPosition.Value.Y < targetBorder.Height / 2
            ? targetIndex
            : targetIndex + 1;

        if (_draggedIndex < newIndex)
            newIndex--;

        newIndex = Math.Clamp(newIndex, 0, _viewModel.Categories.Count - 1);

        if (newIndex == _draggedIndex)
            return;

        _viewModel.Categories.Move(_draggedIndex, newIndex);

        _draggedIndex = newIndex;
    }

    // STOK-421: Save the new category order when category is dropped.
    private async void OnCategoryDrop(object? sender, DropEventArgs e)
    {
        if (!_isDragging)
            return;

        try
        {
                await _viewModel.SaveCategoryOrderAsync();
        }
        finally
        {
            StopDragging();
        }
    }

    private async Task StartAutoScrollAsync()
    {
        while (_isDragging && _isAutoScrolling)
        {
            double currentScroll = CategoryScrollView.ScrollY;

            double maximumScroll = Math.Max(0, CategoryScrollView.ContentSize.Height - CategoryScrollView.Height);

            double newScroll = currentScroll;

            if (_dragPositionY < EdgeSize)
            {
                newScroll = Math.Max(0, currentScroll - ScrollSpeed);
            }
            else if (_dragPositionY > CategoryScrollView.Height - EdgeSize)
            {
                newScroll = Math.Min(maximumScroll, currentScroll + ScrollSpeed);
            }

            if (newScroll != currentScroll)
            {
                await CategoryScrollView.ScrollToAsync(0, newScroll, false);
            }

            await Task.Delay(16);
        }
    }
    // Finish dragging and reset all category positions.
    private void StopDragging()
    {
        _isDragging = false;
        _isAutoScrolling = false;
    }
}
