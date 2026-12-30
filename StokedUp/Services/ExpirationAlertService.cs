using StokedUp.Data;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using StokedUp.Models;
using StokedUp.Constants;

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
        int daysBefore = await _settingsService.GetExpirationAlertDaysBeforeAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);

        var statuses = new Dictionary<int, ExpirationStatus>();

        foreach (var item in items)
        {
            ExpirationStatus status = ExpirationStatus.Normal;

            var schedule = ExpirationNotificationSchedule.Calculate(item.ExpirationDate, daysBefore);
            if (schedule != null)
            {
                if (schedule.ExpirationDate < today)
                {
                    status = ExpirationStatus.Overdue;
                }
                else if (today >= (schedule.ReminderDate ?? schedule.ExpirationDate))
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
            var alerts = await GetExpirationAlertsAsync();
            int count = alerts.Count(alert => !alert.IsRead);

            bool notificationsEnabled = await _settingsService.GetSendExpirationNotificationsAsync();
            await UpdateReminderScheduleAsync(notificationsEnabled);

            try
            {
                await SyncRemindersAsync(alerts, notificationsEnabled, CancellationToken.None);
                await SyncSummaryAsync(alerts, notificationsEnabled);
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

    private async Task SyncSummaryAsync(List<ExpirationAlert> alerts, bool enabled)
    {
        var unread = alerts.Where(alert => !alert.IsRead).ToArray();

        if (!enabled || unread.Length == 0)
        {
            await _notificationService.CancelNotificationAsync();
            return;
        }

        await _notificationService.ShowOrUpdateNotificationAsync(unread.Length);
    }

    private async Task UpdateReminderScheduleAsync(bool enabled)
    {
        try
        {
            // The alert list excludes future items outside the current reminder window.
            bool needed = enabled && await _database.HasStokpileExpirationsFromAsync(DateTime.Today);
            _notificationService.SetReminderScheduleEnabled(needed);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Unable to schedule expiration reminders: {ex.Message}");
        }
    }

    public async Task CheckRemindersAsync(CancellationToken cancellationToken)
    {
        await _unreadAlertCountLock.WaitAsync(cancellationToken);
        try
        {
            var alerts = await GetExpirationAlertsAsync();
            bool enabled = await _settingsService.GetSendExpirationNotificationsAsync();
            await SyncRemindersAsync(alerts, enabled, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await SyncSummaryAsync(alerts, enabled);
            // Cancelling the last scheduled job can stop this run, so do it last.
            await UpdateReminderScheduleAsync(enabled);
        }
        finally
        {
            _unreadAlertCountLock.Release();
        }
    }

    private async Task SyncRemindersAsync(List<ExpirationAlert> alerts, bool enabled, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var active = _notificationService.GetActiveReminders();
        var unreadDue = alerts.Where(alert => !alert.IsRead && alert.DueNotification.HasValue)
            .Select(alert => (alert.Item.Id, alert.DueNotification!.Value)).ToHashSet();

        foreach (var reminder in active.Keys)
        {
            if (!enabled || !unreadDue.Contains(reminder))
                _notificationService.CancelReminder(reminder.Id, reminder.Type);
        }
        foreach (var type in Enum.GetValues<ExpirationNotificationType>())
        {
            var group = alerts.Where(a => a.DueNotification == type).ToList();
            await DeliverReminderGroupAsync(group, type, enabled, cancellationToken);
        }
    }

    private async Task DeliverReminderGroupAsync(List<ExpirationAlert> due, ExpirationNotificationType type,
                                                    bool enabled,
                                                    CancellationToken cancellationToken)
    {
        string key = type == ExpirationNotificationType.ExpirationDay
           ? AppSettingKeys.DeliveredExpirationDayReminders
           : AppSettingKeys.DeliveredApproachingReminders;

        var saved = await _database.GetAppSettingAsync(key);

        var sent = string.IsNullOrWhiteSpace(saved)
          ? new HashSet<string>()
          : saved.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        if (!enabled)
            return;

        foreach (var alert in due)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (alert.IsRead)
                continue;

            var item = alert.Item;
            var expiration = DateOnly.FromDateTime(item.ExpirationDate);
            var today = DateOnly.FromDateTime(DateTime.Today);
            int days = expiration.DayNumber - today.DayNumber;
            string baseToken = $"{item.Id}:{expiration.DayNumber}";

            string token = type == ExpirationNotificationType.Approaching
                ? $"{baseToken}:preferred"
                : days switch
                {
                    1 => $"{baseToken}:tomorrow",
                    0 => $"{baseToken}:today",
                    -2 => $"{baseToken}:overdue",
                    _ => baseToken
                };

            if (sent.Contains(token))
                continue;

            string message = days switch
            {
                1 => $"{item.Name} expires tomorrow.",
                0 => $"{item.Name} expires today.",
                -2 => $"{item.Name} has expired.",
                _ => $"{item.Name} expires in {days} days."
            };

            if (await _notificationService.ShowReminderAsync(item.Id, message, type))
            {
                sent.Add(token);

                await _database.SetAppSettingAsync(
                    key,
                    string.Join(",", sent));
            }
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
        int daysBefore = await _settingsService.GetExpirationAlertDaysBeforeAsync();
        DateTime today = DateTime.Today;
        var items = await _stokpileItemService.GetStokpileItemsExpiringThroughAsync(today.AddDays(daysBefore));
        var localDay = DateOnly.FromDateTime(today);

        var readKeys = new HashSet<string>(
             await _database.GetReadNotificationKeysAsync(),
            StringComparer.Ordinal);

        var alerts = new List<ExpirationAlert>();

        foreach (var item in items)
        {
            var schedule = ExpirationNotificationSchedule.Calculate(item.ExpirationDate, daysBefore);
            if (schedule == null)
                continue;

            string notificationKey = BuildNotificationKey(item);

            var dueNotification = schedule.DueOn(localDay);

            alerts.Add(new ExpirationAlert(
                item,
                notificationKey,
                schedule.ExpirationDate < localDay,
                readKeys.Contains(notificationKey),
               dueNotification));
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
