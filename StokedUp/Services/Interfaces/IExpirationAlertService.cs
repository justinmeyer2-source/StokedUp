using System;
using System.Collections.Generic;
using System.Text;
using StokedUp.Services.Contracts;

namespace StokedUp.Services.Interfaces
{
    public interface IExpirationAlertService
    {
        event EventHandler<int>? UnreadAlertCountChanged;

        Task<List<ExpirationAlert>> GetExpirationAlertsAsync();

        Task SetAlertReadStatusAsync(string notificationKey, bool isRead);

        Task MarkAllAlertsAsReadAsync();

        Task RefreshUnreadAlertCountAsync();

        Task<int> GetUnreadAlertCountAsync();

        Task<bool> RequestNotificationPermissionAsync();
    }
}
