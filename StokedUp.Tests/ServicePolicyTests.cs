using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;

namespace StokedUp.Tests;

public class ServicePolicyTests
{
    private readonly FakeDatabase _db = new();

    [Fact]
    public async Task CategoryCreation_TrimsNameAndRequestsFourteenDays()
    {
        var result = await new CategoryService(_db).AddCategoryAsync("  Bakery  ");
        Assert.Equal("Bakery", result.Name);
        Assert.True(result.WasCreated);
        Assert.Equal("Bakery", _db.CategoryName);
        Assert.Equal(14, _db.ExpirationDays);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvalidExpirationDays_IsRejectedBeforeWriting(int expirationDays)
    {
        var category = new CategoryTable { Name = "Dairy", DefaultCategoryExpirationDays = expirationDays };
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new CategoryService(_db).UpdateCategoryAsync(category));
        Assert.Equal(0, _db.Updates);
    }

    [Theory]
    [InlineData("  milk  ", "Milk")]
    [InlineData("  ", null)]
    public async Task BlankOrUnchangedName_SkipsLookup(string name, string? original)
    {
        var result = await new ItemDuplicateService(_db).FindMatchingStokpileItemsAsync(name, original);
        Assert.Empty(result);
        Assert.Equal(0, _db.Lookups);
    }

    [Fact]
    public async Task ChangedName_PerformsDuplicateLookup()
    {
        var result = await new ItemDuplicateService(_db)
            .FindMatchingStokpileItemsAsync("Oat Milk", "Whole Milk");

        Assert.Empty(result);
        Assert.Equal(1, _db.Lookups);
    }

    [Fact]
    public async Task ReferencedCategory_IsNeverDeleted()
    {
        _db.Referenced = true;
        Assert.False(await new CategoryService(_db).DeleteCategoryAsync(8));
        Assert.Empty(_db.DeletedCategories);
        Assert.Empty(_db.Order);
    }

    [Fact]
    public async Task CategoryDeletion_CompactsRemainingOrderInSameTransaction()
    {
        Assert.True(await new CategoryService(_db).DeleteCategoryAsync(8));
        Assert.Equal(8, Assert.Single(_db.DeletedCategories));
        Assert.Equal(new[] { (12, 0), (3, 1) }, _db.Order);
        Assert.Equal(1, _db.Transactions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Transfer_PreservesExistingShoppingEntryAndRemovesSource(bool exists)
    {
        _db.Exists = exists;
        var transferred = await new ItemTransferService(_db).MoveStokpileItemToShoppingListAsync(9);
        Assert.Equal(!exists, transferred);
        Assert.Equal(exists ? 0 : 1, _db.Inserts);
        Assert.Equal(9, Assert.Single(_db.DeletedItems));
        Assert.Equal(1, _db.Transactions);
    }

    [Fact]
    public async Task FailedInsert_DoesNotRequestSourceDeletion()
    {
        _db.InsertSucceeds = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ItemTransferService(_db).MoveStokpileItemToShoppingListAsync(9));
        Assert.Equal(1, _db.Inserts);
        Assert.Empty(_db.DeletedItems);
    }

    private sealed class FakeDatabase : ILocalDatabase, ILocalTransaction
    {
        public string? CategoryName;
        public int ExpirationDays;
        public int Updates, Lookups, Transactions, Inserts;
        public bool Referenced, Exists;
        public bool InsertSucceeds = true;
        public List<int> DeletedCategories { get; } = [];
        public List<int> DeletedItems { get; } = [];
        public List<(int, int)> Order { get; } = [];

        public Task<List<StokpileItemTable>> GetStokpileItemsAsync() => throw new NotSupportedException();
        public Task<bool> HasStokpileExpirationsFromAsync(DateTime date) => throw new NotSupportedException();
        public Task<List<StokpileItemTable>> GetStokpileItemsExpiringThroughAsync(DateTime throughDate) => throw new NotSupportedException();
        public Task<List<StokpileItemTable>> FindMatchingStokpileItemsAsync(string name) { Lookups++; return Task.FromResult(new List<StokpileItemTable>()); }
        public Task AddStokpileItemAsync(StokpileItemTable item) => throw new NotSupportedException();
        public Task UpdateStokpileItemAsync(StokpileItemTable item) => throw new NotSupportedException();
        public Task DeleteStokpileItemAsync(int id) => throw new NotSupportedException();
        public Task<List<ShoppingListItemTable>> GetShoppingListItemsAsync() => throw new NotSupportedException();
        public Task AddShoppingListItemAsync(ShoppingListItemTable item) => throw new NotSupportedException();
        public Task UpdateShoppingListItemAsync(ShoppingListItemTable item) => throw new NotSupportedException();
        public Task DeleteShoppingListItemAsync(int id) => throw new NotSupportedException();
        public Task<List<string>> GetCategoriesAsync() => throw new NotSupportedException();
        public Task<List<CategoryTable>> GetCategoryRecordsAsync() => throw new NotSupportedException();
        public Task<(string Name, bool WasCreated)> GetOrAddCategoryAsync(string name, int defaultCategoryExpirationDays)
        {
            CategoryName = name;
            ExpirationDays = defaultCategoryExpirationDays;
            return Task.FromResult((name, true));
        }
        public Task UpdateCategoryAsync(CategoryTable category) { Updates++; return Task.CompletedTask; }
        public Task<T> RunInTransactionAsync<T>(Func<ILocalTransaction, T> operation) { Transactions++; return Task.FromResult(operation(this)); }
        public StokpileItemTable? FindStokpileItem(int id) => new() { Id = id, Name = "Milk" };
        public bool ShoppingListNameExists(string name) => Exists;
        public List<ShoppingListItemTable> GetCheckedShoppingListItems() => throw new NotSupportedException();
        public Dictionary<int, int> GetCategoryExpirationDays() => throw new NotSupportedException();
        public bool InsertShoppingListItem(ShoppingListItemTable item) { Inserts++; return InsertSucceeds; }
        public bool InsertStokpileItem(StokpileItemTable item) => throw new NotSupportedException();
        public bool DeleteShoppingListItem(int id) => throw new NotSupportedException();
        public bool DeleteStokpileItem(int id) { DeletedItems.Add(id); return true; }
        public bool CategoryIsReferenced(int id) => Referenced;
        public bool DeleteCategory(int id) { DeletedCategories.Add(id); return true; }
        public List<int> GetOrderedCategoryIds() => [12, 3];
        public void SetCategoryOrder(int id, int order) => Order.Add((id, order));
        public Task<string?> GetAppSettingAsync(string key) => throw new NotSupportedException();
        public Task SetAppSettingAsync(string key, string value) => throw new NotSupportedException();
        public Task<List<string>> GetReadNotificationKeysAsync() => throw new NotSupportedException();
        public Task DeleteInactiveExpirationNotificationsAsync(IReadOnlyCollection<string> keys) => throw new NotSupportedException();
        public Task<NotificationTable?> GetExpirationAlertStateAsync(string key) => throw new NotSupportedException();
        public Task SaveExpirationAlertStateAsync(NotificationTable notification) => throw new NotSupportedException();
        public Task SetNotificationReadStatusAsync(NotificationTable notification) => throw new NotSupportedException();
    }
}
