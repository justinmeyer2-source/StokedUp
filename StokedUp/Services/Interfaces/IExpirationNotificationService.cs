
using StokedUp.Services.Contracts;

namespace StokedUp.Services.Interfaces;

public interface IExpirationNotificationService
{
    Task<bool> RequestPermissionAsync();
    void SetReminderScheduleEnabled(bool enabled);
    IReadOnlyDictionary<(int Id, ExpirationNotificationType Type), string> GetActiveReminders();
    void CancelReminder(int itemId, ExpirationNotificationType type);
    Task<bool> ShowReminderAsync(int itemId, string message, ExpirationNotificationType type);

    Task<bool> ShowOrUpdateNotificationAsync(int unreadCount);

    Task CancelNotificationAsync();
}
