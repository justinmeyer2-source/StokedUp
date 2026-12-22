namespace StokedUp.Services;

public interface ISettingsService
{
    IReadOnlyList<int> ExpirationAlertDayValues { get; }
    IReadOnlyList<string> ExpirationAlertOptions { get; }
    int ExpirationAlertDays { get; set; }
    bool SendExpirationNotifications { get; set; }
    bool FullScreen { get; set; }

    string FormatExpirationAlertOption(int days);
    int ParseExpirationAlertDays(string? option);
}
