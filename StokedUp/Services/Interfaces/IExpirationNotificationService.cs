
namespace StokedUp.Services.Interfaces;

public interface IExpirationNotificationService
{
    Task<bool> RequestPermissionAsync();

    Task ShowOrUpdateNotificationAsync(int unreadCount);

    Task CancelNotificationAsync();
}
