using StokedUp.Models;
using StokedUp.ViewModels;
using Microsoft.Maui.ApplicationModel.DataTransfer;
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
        if (sender is not Label label || label.BindingContext is not CategoryTable category)
            return;

        e.Data.Properties["CategoryId"] = category.Id;
    }

    // Allow categories to be dropped onto this category.
    private void OnCategoryDragOver(object? sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Move;
    }

    // Move the dragged category to the drop position.
    private async void OnCategoryDrop(object? sender, DropEventArgs e)
    {
        if (sender is not Border border || border.BindingContext is not CategoryTable targetCategory)
            return;

        if (!e.Data.Properties.TryGetValue("CategoryId", out object? value) ||
            value is not int draggedCategoryId)
            return;

        if (draggedCategoryId == targetCategory.Id)
            return;

        await _viewModel.ReorderCategoryAsync(draggedCategoryId, targetCategory.Id);
    }
}