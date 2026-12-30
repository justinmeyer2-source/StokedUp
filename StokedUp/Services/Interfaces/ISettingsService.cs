namespace StokedUp.Services.Interfaces;

public interface ISettingsService
{
    IReadOnlyList<int> ExpirationAlertDayValues { get; }
    IReadOnlyList<string> ExpirationAlertOptions { get; }

    Task InitializeAsync();

    Task<int> GetExpirationAlertDaysBeforeAsync();
    Task SetExpirationAlertDaysBeforeAsync(int days);

    string FormatExpirationAlertOption(int days);
    int ParseExpirationAlertDaysBefore(string? option);

    Task<bool> GetSendExpirationNotificationsAsync();
    Task SetSendExpirationNotificationsAsync(bool enabled);

    Task<bool> GetNotificationPermissionRequestedAsync();
    Task SetNotificationPermissionRequestedAsync(bool requested);

    Task<string> GetAppThemeAsync();
    Task SetAppThemeAsync(string theme);
}
