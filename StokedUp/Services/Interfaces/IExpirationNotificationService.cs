
namespace StokedUp.Services.Interfaces;

public interface IExpirationNotificationService
{
    Task<bool> RequestPermissionAsync();

    // STOK-299: Check Android system notification settings.
    Task<bool> AreNotificationsEnabledAsync();

    // STOK-299: Open Android notification settings.
    Task OpenNotificationSettingsAsync();

    Task ShowOrUpdateNotificationAsync(int unreadCount);

    Task CancelNotificationAsync();
}
