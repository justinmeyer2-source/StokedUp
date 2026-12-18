using StokedUp.Models;
using StokedUp.ViewModels;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using static Android.App.Assist.AssistStructure;

namespace StokedUp.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsPageViewModel _viewModel;

    private const double EdgeSize = 70;
    private const double ScrollSpeed = 8;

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

    private async void OnCategoryExpirationDateSelected(object? sender, DateChangedEventArgs e)
    {
        if (sender is not DatePicker datePicker ||
            datePicker.BindingContext is not CategoryTable category)
            return;

        await _viewModel.SaveCategoryExpirationAsync(category);
    }

    // Store the category being dragged.
    private void OnCategoryDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is not Border border ||
         border.BindingContext is not CategoryTable category)
            return;

        e.Data.Properties["CategoryId"] = category.Id;

        border.Opacity = 0.5;
        _isDragging = true;
        _isAutoScrolling = true;

        StartAutoScroll();
    }

    // Allow categories to be dropped onto this category.
    private void OnCategoryDragOver(object? sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Move;

        Point? position = e.GetPosition(CategoryScrollView);

        if (position == null)
            return;

        _dragPositionY = position.Value.Y;
    }

    // Move the dragged category to the drop position.
    private async void OnCategoryDrop(object? sender, DropEventArgs e)
    {
        try
        {
            if (sender is not Border border ||
                border.BindingContext is not CategoryTable targetCategory)
                return;

            if (!e.Data.Properties.TryGetValue("CategoryId", out object? value) ||
                value is not int draggedCategoryId)
                return;

            if (draggedCategoryId == targetCategory.Id)
                return;

            await _viewModel.ReorderCategoryAsync(draggedCategoryId, targetCategory.Id);
        }
        finally
        {
            StopAutoScroll();
        }
    }

    private void OnCategoryDragCompleted(object? sender, DropCompletedEventArgs e)
    {
        if (sender is Border border)
            border.Opacity = 1.0;

        StopAutoScroll();
    }

    private async void StartAutoScroll()
    {
        while (_isDragging && _isAutoScrolling)
        {
            double currentScroll = CategoryScrollView.ScrollY;

            double maximumScroll = Math.Max(
                0,
                CategoryScrollView.ContentSize.Height - CategoryScrollView.Height);

            double newScroll = currentScroll;

            if (_dragPositionY < EdgeSize)
            {
                newScroll = Math.Max(
                    0,
                    currentScroll - ScrollSpeed);
            }
            else if (_dragPositionY > CategoryScrollView.Height - EdgeSize)
            {
                newScroll = Math.Min(maximumScroll, currentScroll + ScrollSpeed);
            }

            if (newScroll != currentScroll)
            {
                await CategoryScrollView.ScrollToAsync(
                    0,
                    newScroll,
                    false);
            }

            await Task.Delay(16);
        }
    }
    private void StopAutoScroll()
    {
        _isDragging = false;
        _isAutoScrolling = false;
    }
}