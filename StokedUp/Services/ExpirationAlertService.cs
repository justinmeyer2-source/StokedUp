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
    private readonly IExpirationNotificationService _notificationService;
    public event EventHandler<int>? UnreadAlertCountChanged;
    private readonly SemaphoreSlim _unreadAlertCountLock = new(1, 1);

    private static readonly Dictionary<ExpirationNotificationType, string>
        DeliveryHistoryKeys = new()
            {
                [ExpirationNotificationType.PreferredReminder] =
                    "DeliveredPreferredReminderOccurrences",

                [ExpirationNotificationType.DayBeforeExpiration] =
                    "DeliveredDayBeforeExpirationOccurrences",

                [ExpirationNotificationType.ExpirationDay] =
                    "DeliveredExpirationDayOccurrences",

                [ExpirationNotificationType.DayAfterExpiration] =
                    "DeliveredDayAfterExpirationOccurrences"
            };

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

        DateOnly today = DateOnly.FromDateTime(DateTime.Today);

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
                else if (today >= (schedule.PreferredReminderDate ?? schedule.ExpirationDate))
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

            try
            {
                await SyncSummaryAsync(alerts, notificationsEnabled);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to update expiration notification summary: {ex.Message}");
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

    // Always update the summary while unread alerts exist.
    private async Task SyncSummaryAsync(List<ExpirationAlert> alerts, bool enabled)
    {
        int unreadCount = alerts.Count(alert => !alert.IsRead);

        if (!enabled || unreadCount == 0)
        {
            await _notificationService.CancelNotificationAsync();
            return;
        }

        await _notificationService.ShowOrUpdateNotificationAsync(unreadCount);
    }

    public async Task CheckRemindersAsync(CancellationToken cancellationToken)
    {
        await _unreadAlertCountLock.WaitAsync(cancellationToken);
        try
        {
            bool enabled = await _settingsService.GetSendExpirationNotificationsAsync();
            var items = await _stokpileItemService.GetStokpileItemsAsync();

            if (enabled)
            {
                await SyncRemindersAsync(items, cancellationToken);
            }
            else
            {
                CancelAllActiveReminders();
            }

            int daysBefore = await _settingsService.GetExpirationAlertDaysAsync();

            await CleanupObsoleteExpirationDataAsync(items, daysBefore, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            var alerts = await GetExpirationAlertsAsync();
            await SyncSummaryAsync(alerts, enabled);

            // Schedule changes happen after the current check.
            _notificationService.SetReminderScheduleEnabled(enabled && items.Any(item =>
                item.ExpirationDate.Date >= DateTime.Today.AddDays(-1)));

            UnreadAlertCountChanged?.Invoke(this, alerts.Count(alert => !alert.IsRead));
        }
        finally
        {
            _unreadAlertCountLock.Release();
        }
    }

    private async Task SyncRemindersAsync(List<StokpileItemTable> items, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int daysBefore = await _settingsService.GetExpirationAlertDaysAsync();
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var active = _notificationService.GetActiveReminders();
        var due = new Dictionary<(int Id, ExpirationNotificationType Type), (string Token, string Message)>();
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var schedule = ExpirationNotificationSchedule.Calculate(item.ExpirationDate, daysBefore);
            if (schedule == null)
                continue;

            // Catch up once per item. A later milestone supersedes earlier missed reminders.
            int days = schedule.ExpirationDate.DayNumber - today.DayNumber;
            var type = days switch
            {
                < 0 => ExpirationNotificationType.DayAfterExpiration,
                0 => ExpirationNotificationType.ExpirationDay,
                1 => ExpirationNotificationType.DayBeforeExpiration,
                _ => ExpirationNotificationType.PreferredReminder
            };
            if (schedule.GetDate(type) is not DateOnly date || date > today)
                continue;

            string message = days switch
            {
                < 0 => $"{item.Name} has expired.",
                0 => $"{item.Name} expires today.",
                1 => $"{item.Name} expires tomorrow.",
                _ => $"{item.Name} expires in {days} days."
            };
            due[(item.Id, type)] = (BuildDeliveryToken(item, type, date), message);
        }

        foreach (var key in active.Keys)
        {
            if (!due.ContainsKey(key))
                _notificationService.CancelReminder(key.Id, key.Type);
        }

        foreach (var group in due.GroupBy(entry => entry.Key.Type))
        {
            string historyKey = DeliveryHistoryKeys[group.Key];
            var sent = await ReadDeliveryHistoryAsync(historyKey);
            foreach (var (key, occurrence) in group)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Update visible reminders after a rename, but never recreate dismissed ones.
                if (sent.Contains(occurrence.Token) &&
                    (!active.TryGetValue(key, out var text) || text == occurrence.Message))
                    continue;

                if (await _notificationService.ShowReminderAsync(key.Id, occurrence.Message, key.Type)
                    && sent.Add(occurrence.Token))
                    await SaveDeliveryHistoryAsync(historyKey, sent);
            }
        }
    }

    private async Task<HashSet<string>> ReadDeliveryHistoryAsync(
       string key)
    {
        string? saved = await _database.GetAppSettingAsync(key);

        if (string.IsNullOrWhiteSpace(saved))
            return new HashSet<string>(StringComparer.Ordinal);

        return saved.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
    }

    private Task SaveDeliveryHistoryAsync(string key, HashSet<string> sent)
    {
        string value = string.Join(",", sent.Order(StringComparer.Ordinal));
        return _database.SetAppSettingAsync(key, value);
    }

    // Includes the scheduled occurrence date so changing an item's
    // expiration date creates a different delivery token.
    private static string BuildDeliveryToken(StokpileItemTable item, ExpirationNotificationType type,
        DateOnly scheduledDate)
    {
        DateOnly expirationDate = DateOnly.FromDateTime(item.ExpirationDate);
        return $"{item.Id}:{expirationDate.DayNumber}:{(int)type}:{scheduledDate.DayNumber}";
    }

    private void CancelAllActiveReminders()
    {
        var active = _notificationService.GetActiveReminders();

        foreach (var reminder in active.Keys)
        {
            _notificationService.CancelReminder(reminder.Id, reminder.Type);
        }
    }

    public async Task<bool> RequestNotificationPermissionAsync()
    {
        bool permissionGranted = await _notificationService.RequestPermissionAsync();

        // Save the attempt in SQLite so the app does not ask again
        await _settingsService.SetNotificationPermissionRequestedAsync(true);

        return permissionGranted;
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
        int daysBefore = await _settingsService.GetExpirationAlertDaysAsync();
        var items = await _stokpileItemService.GetStokpileItemsAsync();
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);

        var alerts = new List<ExpirationAlert>();
        var activeNotificationKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in items)
        {
            var schedule = ExpirationNotificationSchedule.Calculate(item.ExpirationDate, daysBefore);

            if (schedule == null)
                continue;

            DateOnly alertStart = schedule.PreferredReminderDate ?? schedule.ExpirationDate;

            if (today < alertStart)
                continue;

            string notificationKey = BuildNotificationKey(item);
            ExpirationAlertState currentState = GetAlertState(schedule, today);

            activeNotificationKeys.Add(notificationKey);
            var notification = await _database.GetExpirationAlertStateAsync(notificationKey);

            bool isRead;

            if (notification == null)
            {
                isRead = false;

                notification = new NotificationTable
                {
                    NotificationKey = notificationKey,
                    Type = "Expiration",
                    DateCreated = DateTime.Now,
                    IsRead = false,
                    StokpileItemId = item.Id,
                    LastKnownAlertState = (int)currentState
                };

                await _database.SaveExpirationAlertStateAsync(notification);
            }
            else
            {
                bool stateChanged =
                    notification.LastKnownAlertState.HasValue &&
                    notification.LastKnownAlertState.Value != (int)currentState;

                // Migrated records have no previous window. Preserve the user's read choice.
                isRead = notification.IsRead && !stateChanged;

                if (stateChanged || !notification.LastKnownAlertState.HasValue)
                {
                    notification.LastKnownAlertState = (int)currentState;
                    notification.IsRead = isRead;

                    await _database.SaveExpirationAlertStateAsync(notification);
                }
            }

            alerts.Add(new ExpirationAlert(
                item,
                notificationKey,
                currentState == ExpirationAlertState.Expired,
                isRead));
        }

        await _database.DeleteInactiveExpirationNotificationsAsync(activeNotificationKeys);

        // Preserve the existing expiration-date and name sorting.
        return alerts
            .OrderBy(alert => alert.Item.ExpirationDate)
            .ThenBy(alert => alert.Item.Name, StringComparer.OrdinalIgnoreCase)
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

        // Retrieve the existing record so LastKnownAlertState is preserved.
        var notification = await _database.GetExpirationAlertStateAsync(notificationKey);

        if (notification == null)
        {
            int daysBefore = await _settingsService.GetExpirationAlertDaysAsync();

            var schedule = ExpirationNotificationSchedule.Calculate(
                alert.Item.ExpirationDate, daysBefore);

            if (schedule == null)
                return;

            ExpirationAlertState currentState = GetAlertState(schedule, DateOnly.FromDateTime(DateTime.Today));

            notification = new NotificationTable
            {
                NotificationKey = notificationKey,
                Type = "Expiration",
                DateCreated = DateTime.Now,
                StokpileItemId = alert.Item.Id,
                LastKnownAlertState = (int)currentState
            };
        }

        notification.IsRead = isRead;
        notification.DateCreated = DateTime.Now;
        await _database.SaveExpirationAlertStateAsync(notification);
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

    public Task RefreshUnreadAlertCountAsync()
    {
        return NotifyUnreadAlertCountChangedAsync();
    }

    public async Task<int> GetUnreadAlertCountAsync()
    {
        var alerts = await GetExpirationAlertsAsync();

        return alerts.Count(alert => !alert.IsRead);
    }

    private static ExpirationAlertState GetAlertState(ExpirationNotificationSchedule schedule, DateOnly today)
    {
        if (schedule.ExpirationDate < today)
            return ExpirationAlertState.Expired;

        return ExpirationAlertState.Approaching;
    }

    // Remove obsolete expiration notification records and delivery-history tokens.
    private async Task CleanupObsoleteExpirationDataAsync(
        List<StokpileItemTable> items,
        int daysBefore,
        CancellationToken cancellationToken)
    {
        var activeNotificationKeys = new HashSet<string>(StringComparer.Ordinal);
        var validDeliveryTokens = new Dictionary<ExpirationNotificationType, HashSet<string>>();
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);

        foreach (var type in Enum.GetValues<ExpirationNotificationType>())
        {
            validDeliveryTokens[type] = new HashSet<string>(StringComparer.Ordinal);
        }

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var schedule = ExpirationNotificationSchedule.Calculate(
                item.ExpirationDate,
                daysBefore);

            if (schedule == null)
                continue;

            DateOnly alertStart = schedule.PreferredReminderDate ?? schedule.ExpirationDate;

            if (today >= alertStart)
            {
                activeNotificationKeys.Add(BuildNotificationKey(item));
            }

            foreach (var type in Enum.GetValues<ExpirationNotificationType>())
            {
                DateOnly? scheduledDate = schedule.GetDate(type);

                if (!scheduledDate.HasValue)
                    continue;

                validDeliveryTokens[type].Add(
                    BuildDeliveryToken(item, type, scheduledDate.Value));
            }
        }

        // Remove database notification records for deleted items or outdated expiration dates.
        await _database.DeleteInactiveExpirationNotificationsAsync(activeNotificationKeys);

        // Remove delivery-history tokens that no longer match a current item and its current reminder schedule.
        foreach (var type in Enum.GetValues<ExpirationNotificationType>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            string historyKey = DeliveryHistoryKeys[type];
            var sent = await ReadDeliveryHistoryAsync(historyKey);
            int originalCount = sent.Count;

            sent.RemoveWhere(token =>
                !validDeliveryTokens[type].Contains(token));

            if (sent.Count != originalCount)
            {
                await SaveDeliveryHistoryAsync(historyKey, sent);
            }
        }
    }

    private static string BuildNotificationKey(StokpileItemTable item)
    {
        return $"{item.Id}:{item.ExpirationDate.Ticks}";
    }
}
