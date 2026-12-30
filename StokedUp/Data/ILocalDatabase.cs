using StokedUp.Models;

namespace StokedUp.Data;

public interface ILocalDatabase
{
    Task<List<StokpileItemTable>> GetStokpileItemsAsync();
    Task<bool> HasStokpileExpirationsFromAsync(DateTime date);
    Task<List<StokpileItemTable>> GetStokpileItemsExpiringThroughAsync(DateTime throughDate);
    Task<List<StokpileItemTable>> FindMatchingStokpileItemsAsync(string name);
    Task AddStokpileItemAsync(StokpileItemTable item);
    Task UpdateStokpileItemAsync(StokpileItemTable item);
    Task DeleteStokpileItemAsync(int id);

    Task<List<ShoppingListItemTable>> GetShoppingListItemsAsync();
    Task AddShoppingListItemAsync(ShoppingListItemTable item);
    Task UpdateShoppingListItemAsync(ShoppingListItemTable item);
    Task DeleteShoppingListItemAsync(int id);

    Task<List<string>> GetCategoriesAsync();
    Task<List<CategoryTable>> GetCategoryRecordsAsync();
    Task<(string Name, bool WasCreated)> GetOrAddCategoryAsync(string name, int defaultCategoryExpirationDays);
    Task UpdateCategoryAsync(CategoryTable category);

    Task<List<string>> GetReadNotificationKeysAsync();
    Task SetNotificationReadStatusAsync(NotificationTable notification);
    Task DeleteInactiveExpirationNotificationsAsync(IReadOnlyCollection<string> activeNotificationKeys);

    Task<NotificationTable?> GetExpirationAlertStateAsync(string notificationKey);
    Task SaveExpirationAlertStateAsync(NotificationTable notification);

    Task<string?> GetAppSettingAsync(string key);
    Task SetAppSettingAsync(string key, string value);

    // The callback must finish synchronously and cannot retain the transaction.
    Task<T> RunInTransactionAsync<T>(Func<ILocalTransaction, T> operation);
}
