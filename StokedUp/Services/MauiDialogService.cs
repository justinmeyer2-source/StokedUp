namespace StokedUp.Services;

public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
    Task AlertAsync(string title, string message);
    Task<string?> PromptAsync(string title, string message, string initialValue = "");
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
}
