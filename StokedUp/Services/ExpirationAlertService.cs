using StokedUp.Data;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using StokedUp.Models;

namespace StokedUp.Services;

public sealed class ExpirationAlertService : IExpirationAlertService
{
    private readonly ILocalDatabase _database;
    private readonly IStokpileItemService _stokpileItemService;
    private readonly ISettingsService _settingsService;
    public event EventHandler<int>? UnreadAlertCountChanged;
    private readonly IExpirationNotificationService _notificationService;
    private readonly SemaphoreSlim _unreadAlertCountLock = new(1, 1);

    public ExpirationAlertService(ILocalDatabase database,
        IStokpileItemService stokpileItemService,
        ISettingsService settingsService, IExpirationNotificationService notificationService)
    {
        _database = database;
        _stokpileItemService = stokpileItemService;
        _settingsService = settingsService;
        _notificationService = notificationService;
    }

    public async Task<IReadOnlyDictionary<int, ExpirationStatus>>
        GetExpirationStatusesAsync(IReadOnlyCollection<StokpileItemTable> items)
    {
        int daysBefore = await _settingsService.GetExpirationAlertDaysAsync();

        DateTime today = DateTime.Today;
        DateTime approachingCutoff = today.AddDays(daysBefore);

        var statuses = new Dictionary<int, ExpirationStatus>();

        foreach (var item in items)
        {
            ExpirationStatus status = ExpirationStatus.Normal;

            if (item.ExpirationDate != default &&
                item.ExpirationDate != DateTime.MinValue)
            {
                DateTime expirationDate = item.ExpirationDate.Date;

                if (expirationDate < today)
                {
                    status = ExpirationStatus.Overdue;
                }
                else if (expirationDate <= approachingCutoff)
                {
                    status = ExpirationStatus.Approaching;
                }
            }
            statuses[item.Id] = status;
        }

        return statuses;
    }

    private async Task NotifyUnreadAlertCountChangedAsync()
    {
        await _unreadAlertCountLock.WaitAsync();

        try
        {
            int count = await GetUnreadAlertCountAsync();

            bool notificationsEnabled =
                await _settingsService.GetSendExpirationNotificationsAsync();

            try
            {
                if (notificationsEnabled && count > 0)
                {
                    await _notificationService.ShowOrUpdateNotificationAsync(count);
                }
                else
                {
                    await _notificationService.CancelNotificationAsync();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to update expiration notification: {ex.Message}");
            }
            UnreadAlertCountChanged?.Invoke(this, count);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Unable to update unread expiration alert count: {ex.Message}");
        }
        finally
        {
            _unreadAlertCountLock.Release();
        }
    }

    public Task<bool> RequestNotificationPermissionAsync()
    {
        return _notificationService.RequestPermissionAsync();
    }

    // STOK-299: Retrieve the current Android notification status.
    public Task<bool> AreNotificationsEnabledAsync()
    {
        return _notificationService.AreNotificationsEnabledAsync();
    }

    // STOK-299: Open the Android notification settings.
    public Task OpenNotificationSettingsAsync()
    {
        return _notificationService.OpenNotificationSettingsAsync();
    }

    public async Task<List<ExpirationAlert>> GetExpirationAlertsAsync()
    {
        var items = await _stokpileItemService.GetStokpileItemsAsync();

        var readKeys = new HashSet<string>(
             await _database.GetReadNotificationKeysAsync(),
            StringComparer.Ordinal);

        int daysBefore = await _settingsService.GetExpirationAlertDaysAsync();

        DateTime today = DateTime.Today;
        DateTime approachingCutoff = today.AddDays(daysBefore);

        var alerts = new List<ExpirationAlert>();

        foreach (var item in items)
        {
            // Skip items with no meaningful expiration.
            if (item.ExpirationDate == default ||
                item.ExpirationDate == DateTime.MinValue)
            {
                continue;
            }

            DateTime expirationDate = item.ExpirationDate.Date;

            bool isExpired = expirationDate < today;

            // Include expired items and items approaching expiration.
            if (!isExpired && expirationDate > approachingCutoff)
                continue;

            string notificationKey = BuildNotificationKey(item);

            alerts.Add(new ExpirationAlert(
                item,
                notificationKey,
                isExpired,
                readKeys.Contains(notificationKey)));
        }

        // Preserve the existing expiration-date and name sorting.
        return alerts
            .OrderBy(alert => alert.Item.ExpirationDate)
            .ThenBy(
                alert => alert.Item.Name,
                StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task SetAlertReadStatusAsync(string notificationKey, bool isRead)
    {
        if (string.IsNullOrWhiteSpace(notificationKey))
            return;

        var alerts = await GetExpirationAlertsAsync();

        var alert = alerts.FirstOrDefault(
           item => item.NotificationKey == notificationKey);

        if (alert == null)
            return;

        await _database.SetNotificationReadStatusAsync(
            new NotificationTable
            {
                NotificationKey = notificationKey,
                Type = "Expiration",
                DateCreated = DateTime.Now,
                IsRead = isRead,
                StokpileItemId = alert.Item.Id
            });

        await NotifyUnreadAlertCountChangedAsync();
    }

    public async Task MarkAllAlertsAsReadAsync()
    {
        var alerts = await GetExpirationAlertsAsync();

        foreach (var alert in alerts.Where(alert => !alert.IsRead))
        {
            await _database.SetNotificationReadStatusAsync(
                new NotificationTable
                {
                    NotificationKey = alert.NotificationKey,
                    Type = "Expiration",
                    DateCreated = DateTime.Now,
                    IsRead = true,
                    StokpileItemId = alert.Item.Id
                });
        }

        await NotifyUnreadAlertCountChangedAsync();
    }

    public async Task RefreshUnreadAlertCountAsync()
    {
        await NotifyUnreadAlertCountChangedAsync();
    }

    public async Task<int> GetUnreadAlertCountAsync()
    {
        var alerts = await GetExpirationAlertsAsync();

        return alerts.Count(alert => !alert.IsRead);
    }

    private static string BuildNotificationKey(StokpileItemTable item)
    {
        return $"{item.Id}:{item.ExpirationDate.Ticks}";
    }
}