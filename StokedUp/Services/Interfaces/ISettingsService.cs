namespace StokedUp.Services;

public interface ISettingsService
{
    IReadOnlyList<int> ExpirationAlertDayValues { get; }
    IReadOnlyList<string> ExpirationAlertOptions { get; }
    IReadOnlyCollection<string> GetReadExpirationAlertKeys();
    int ExpirationAlertDays { get; set; }
    bool SendExpirationNotifications { get; set; }

    string FormatExpirationAlertOption(int days);
    int ParseExpirationAlertDays(string? option);
    void SaveReadExpirationAlertKeys(IEnumerable<string> keys);
}
