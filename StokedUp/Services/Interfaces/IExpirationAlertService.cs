using StokedUp.Models;
using StokedUp.Services.Contracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace StokedUp.Services.Interfaces
{
    public interface IExpirationAlertService
    {
        event EventHandler<int>? UnreadAlertCountChanged;

        Task<List<ExpirationAlert>> GetExpirationAlertsAsync();

        Task<IReadOnlyDictionary<int, ExpirationStatus>> GetExpirationStatusesAsync(
            IReadOnlyCollection<StokpileItemTable> items);

        Task SetAlertReadStatusAsync(string notificationKey, bool isRead);

        Task MarkAllAlertsAsReadAsync();

        Task RefreshUnreadAlertCountAsync();

        Task<int> GetUnreadAlertCountAsync();

        Task CheckRemindersAsync(CancellationToken cancellationToken);

        Task<bool> RequestNotificationPermissionAsync();

        Task<bool> AreNotificationsEnabledAsync();

        Task OpenNotificationSettingsAsync();
    }
}
