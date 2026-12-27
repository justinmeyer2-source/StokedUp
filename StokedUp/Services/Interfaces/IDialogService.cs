namespace StokedUp.Services.Interfaces;

public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
    Task AlertAsync(string title, string message);
    Task<string?> PromptAsync(string title, string message, string initialValue = "");

    // Display a temporary, non-blocking success notification.
    Task ShowSuccessAsync(string message);
}
