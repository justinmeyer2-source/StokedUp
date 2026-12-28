using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using StokedUp.Models;

namespace StokedUp.Services;

public sealed class ExpirationAlertService : IExpirationAlertService
{
    private readonly IStokpileItemService _stokpileItemService;
    private readonly ISettingsService _settingsService;
    public event EventHandler<int>? UnreadAlertCountChanged;

    public ExpirationAlertService(IStokpileItemService stokpileItemService, ISettingsService settingsService)
    {
        _stokpileItemService = stokpileItemService;
        _settingsService = settingsService;
    }

    private async Task NotifyUnreadAlertCountChangedAsync()
    {
        int count = await GetUnreadAlertCountAsync();

        UnreadAlertCountChanged?.Invoke(this, count);
    }

    public async Task<List<ExpirationAlert>> GetExpirationAlertsAsync()
    {
        var items = await _stokpileItemService.GetStokpileItemsAsync();

        var readKeys = new HashSet<string>(
            _settingsService.GetReadExpirationAlertKeys(),
            StringComparer.Ordinal);

        int daysBefore = _settingsService.ExpirationAlertDays;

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

            string alertKey = BuildAlertKey(item);

            alerts.Add(new ExpirationAlert(
                item,
                alertKey,
                isExpired,
                readKeys.Contains(alertKey)));
        }

        // Preserve the existing expiration-date and name sorting.
        return alerts
            .OrderBy(alert => alert.Item.ExpirationDate)
            .ThenBy(
                alert => alert.Item.Name,
                StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task SetAlertReadStatusAsync(string alertKey, bool isRead)
    {
        if (string.IsNullOrWhiteSpace(alertKey))
            return;

        var readKeys = new HashSet<string>(
            _settingsService.GetReadExpirationAlertKeys(),
            StringComparer.Ordinal);

        bool changed = isRead
            ? readKeys.Add(alertKey)
            : readKeys.Remove(alertKey);

        if (changed)
        {
            _settingsService.SaveReadExpirationAlertKeys(readKeys);
            await NotifyUnreadAlertCountChangedAsync();
        }
    }

    public async Task MarkAllAlertsAsReadAsync()
    {
        var alerts = await GetExpirationAlertsAsync();

        var readKeys = new HashSet<string>(
            _settingsService.GetReadExpirationAlertKeys(),
            StringComparer.Ordinal);

        foreach (var alert in alerts)
        {
            readKeys.Add(alert.AlertKey);
        }

        _settingsService.SaveReadExpirationAlertKeys(readKeys);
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

    private static string BuildAlertKey(StokpileItemTable item)
    {
        return $"{item.Id}:{item.ExpirationDate.Ticks}";
    }
}