using StokedUp.Controls;
using Microsoft.Maui.ApplicationModel;

namespace StokedUp.Services;

public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
    Task AlertAsync(string title, string message);
    Task<string?> PromptAsync(string title, string message, string initialValue = "");

    // Display a temporary, non-blocking success notification.
    Task ShowSuccessAsync(string message);
}

internal sealed class MauiDialogService : IDialogService
{
    private static Page? GetCurrentPage()
    {
        var page = Application.Current?.Windows.FirstOrDefault()?.Page;
        return page is NavigationPage navigationPage ? navigationPage.CurrentPage : page;
    }

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
        GetCurrentPage()?.DisplayAlertAsync(title, message, accept, cancel) ?? Task.FromResult(false);

    public Task AlertAsync(string title, string message) =>
        GetCurrentPage()?.DisplayAlertAsync(title, message, "OK") ?? Task.CompletedTask;

    public async Task<string?> PromptAsync(string title, string message, string initialValue = "")
    {
        var page = GetCurrentPage();
        return page == null ? null : await page.DisplayPromptAsync(title, message, initialValue: initialValue);
    }

    // Display a temporary success notification above the navigation bar.
    public Task ShowSuccessAsync(string message)
    {
        return MainThread.InvokeOnMainThreadAsync(() =>
        {
            // Locate the currently displayed page.
            if (GetCurrentPage() is not ContentPage page ||
                page.Content is not Grid grid)
            {
                return;
            }

            // Locate the bottom navigation bar.
            var navigationBar = grid.Children
                .OfType<StokedUp.Controls.NavigationBar>()
                .FirstOrDefault();

            if (navigationBar == null)
            {
                return;
            }

            // Remove any previous success notifications.
            foreach (var existing in grid.Children
                .OfType<SuccessNotification>().ToList())
            {
                grid.Children.Remove(existing);
            }

            // Create the new notification.
            var notification = new SuccessNotification(message);

            // Position it in the row above the navigation bar.
            int notificationRow = Math.Max(
                0, Grid.GetRow(navigationBar) - 1);

            Grid.SetRow(notification, notificationRow);

            grid.Children.Add(notification);

            // Automatically remove the notification after three seconds.
            grid.Dispatcher.DispatchDelayed(
                TimeSpan.FromSeconds(3),
                () =>
                {
                    grid.Children.Remove(notification);
                });
        });
    }
}
