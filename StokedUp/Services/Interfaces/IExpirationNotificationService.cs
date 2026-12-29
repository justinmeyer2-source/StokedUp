
using StokedUp.Services.Contracts;

namespace StokedUp.Services.Interfaces;

public interface IExpirationNotificationService
{
    Task<bool> RequestPermissionAsync();
    void SetReminderScheduleEnabled(bool enabled);
    IReadOnlyDictionary<(int Id, ExpirationNotificationType Type), string> GetActiveReminders();
    void CancelReminder(int itemId, ExpirationNotificationType type);
    Task<bool> ShowReminderAsync(int itemId, string message, ExpirationNotificationType type);

    // STOK-299: Check Android system notification settings.
    Task<bool> AreNotificationsEnabledAsync();

    // STOK-299: Open Android notification settings.
    Task OpenNotificationSettingsAsync();

    Task<bool> ShowOrUpdateNotificationAsync(int unreadCount);

    Task CancelNotificationAsync();
}
