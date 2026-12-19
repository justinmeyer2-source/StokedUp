
using StokedUp.Data;
using StokedUp.Models;
using Xunit;

namespace StokedUp.Tests;

public class StokpileItemTransferTests : IAsyncLifetime
{
    private readonly string _databasePath;
    private readonly LocalDatabase _database;

    public StokpileItemTransferTests()
    {
        _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"{Guid.NewGuid()}.db3");

        _database = new LocalDatabase(_databasePath);
    }

    public Task InitializeAsync()
    {
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _database.CloseAsync();

        if (File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }

    // Helper method to create a Stokpile item.
    private async Task<StokpileItemTable> AddStokpileItemAsync(
        string name = "Milk")
    {
        var item = new StokpileItemTable
        {
            Name = name,
            Quantity = 2,
            Unit = "Gallons",
            Category = "Dairy",
            Notes = "Lactose-free",
            ExpirationDate = DateTime.Today.AddDays(7)
        };

        await _database.AddStokpileItemAsync(item);

        return item;
    }

    // Helper method to create an existing Shopping List item.
    private async Task<ShoppingListItemTable> AddShoppingListItemAsync(
        string name)
    {
        var item = new ShoppingListItemTable
        {
            Name = name,
            Quantity = 1,
            Unit = "Gallons",
            Category = "Dairy",
            Notes = "Existing item",
            IsChecked = true
        };

        await _database.AddShoppingListItemAsync(item);

        return item;
    }

    [Fact]
    public async Task MoveCheckedShoppingListItems_MovesOnlyCheckedItemsAndPreservesTheirDetails()
    {
        var milk = await AddShoppingListItemAsync("Milk");
        var chicken = new ShoppingListItemTable
        {
            Name = "Chicken",
            Quantity = 1.5,
            Unit = "Pounds",
            Category = "Meat",
            Notes = "Boneless",
            IsChecked = true
        };
        await _database.AddShoppingListItemAsync(chicken);
        var uncheckedItem = new ShoppingListItemTable { Name = "Oats", Category = "Grain" };
        await _database.AddShoppingListItemAsync(uncheckedItem);

        var earliestTransferDate = DateTime.Today;
        var transferredIds = await _database.MoveCheckedShoppingListItemsToStokpileAsync();
        var latestTransferDate = DateTime.Today;

        Assert.Equal(new[] { milk.Id, chicken.Id }, transferredIds.OrderBy(id => id).ToArray());
        Assert.Equal(uncheckedItem.Id, Assert.Single(await _database.GetShoppingListItemsAsync()).Id);
        Assert.Collection((await _database.GetStokpileItemsAsync()).OrderBy(item => item.Name),
            item => AssertTransferredItem(chicken, item, 3, earliestTransferDate, latestTransferDate),
            item => AssertTransferredItem(milk, item, 7, earliestTransferDate, latestTransferDate));

        Assert.Empty(await _database.MoveCheckedShoppingListItemsToStokpileAsync());
        Assert.Equal(2, (await _database.GetStokpileItemsAsync()).Count);
    }

    [Fact]
    public async Task MoveCheckedShoppingListItems_WhenSecondInsertFails_RollsBackEntireTransfer()
    {
        var first = await AddShoppingListItemAsync("Milk");
        var second = await AddShoppingListItemAsync("Cheese");

        using (var connection = new SQLite.SQLiteConnection(_databasePath))
        {
            connection.Execute("""
                CREATE TRIGGER FailSecondStokpileInsert
                BEFORE INSERT ON StokpileItems
                WHEN EXISTS (SELECT 1 FROM StokpileItems)
                BEGIN
                    SELECT RAISE(ABORT, 'Forced failure on second insert');
                END
                """);
        }

        var exception = await Assert.ThrowsAsync<SQLite.SQLiteException>(
            () => _database.MoveCheckedShoppingListItemsToStokpileAsync());
        Assert.Contains("Forced failure on second insert", exception.Message);

        Assert.Empty(await _database.GetStokpileItemsAsync());
        var remaining = (await _database.GetShoppingListItemsAsync()).OrderBy(item => item.Id).ToList();
        Assert.Equal(new[] { first.Id, second.Id }, remaining.Select(item => item.Id).ToArray());
        Assert.All(remaining, item => Assert.True(item.IsChecked));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoCheckedRowsLeaveBothTablesUnchanged(bool hasUncheckedItem)
    {
        var existing = await AddStokpileItemAsync();
        if (hasUncheckedItem)
            await _database.AddShoppingListItemAsync(new() { Name = "Oats", Category = "Grain", Quantity = 1 });

        Assert.Empty(await _database.MoveCheckedShoppingListItemsToStokpileAsync());
        Assert.Equal(existing.Id, Assert.Single(await _database.GetStokpileItemsAsync()).Id);
        Assert.Equal(hasUncheckedItem ? 1 : 0, (await _database.GetShoppingListItemsAsync()).Count);
    }

    [Fact]
    public async Task AllCheckedRowsPersistAfterReopeningWithConfiguredCategoryDate()
    {
        var existing = await AddStokpileItemAsync();
        await _database.AddCategoryAsync("Bulk");
        var category = Assert.Single(await _database.GetCategoryRecordsAsync(), c => c.Name == "Bulk");
        category.DefaultCategoryExpiration = DateTime.Today.AddDays(43);
        await _database.UpdateCategoryAsync(category);
        await _database.AddShoppingListItemAsync(new()
        {
            Name = "Oats", Quantity = 0.75, Unit = "kg", Notes = "", Category = "Bulk", IsChecked = true
        });
        await AddShoppingListItemAsync("Cream");
        Assert.Equal(2, (await _database.MoveCheckedShoppingListItemsToStokpileAsync()).Count);
        await _database.CloseAsync();

        Assert.Empty(await _database.GetShoppingListItemsAsync());
        var items = await _database.GetStokpileItemsAsync();
        Assert.Equal(3, items.Count);
        Assert.Equal(existing.Name, Assert.Single(items, i => i.Id == existing.Id).Name);
        var oats = Assert.Single(items, i => i.Name == "Oats");
        Assert.Equal(category.DefaultCategoryExpiration, oats.ExpirationDate);
        Assert.Equal(0.75, oats.Quantity);
        Assert.Equal("kg", oats.Unit);
        Assert.Equal("", oats.Notes);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public async Task ManagedCategoriesKeepTheirIdentityAndExpirationThroughUpgradeAndTransfer(int version)
    {
        await _database.AddCategoryAsync("Bulk");
        var categories = await _database.GetCategoryRecordsAsync();
        var bulk = Assert.Single(categories, c => c.Name == "Bulk");
        var dairy = Assert.Single(categories, c => c.Name == "Dairy");
        var configuredDate = DateTime.Today.AddDays(47);
        bulk.DefaultCategoryExpiration = configuredDate;
        await _database.UpdateCategoryAsync(bulk);
        await _database.AddShoppingListItemAsync(new()
        {
            Name = "Rice", Category = "Bulk", Quantity = 1, IsChecked = true
        });
        await AddShoppingListItemAsync("Milk");
        await _database.CloseAsync();

        using (var previous = new SQLite.SQLiteConnection(_databasePath))
        {
            if (version < 8)
                previous.Execute("ALTER TABLE Categories DROP COLUMN SortOrder");
            if (version < 7)
                previous.Execute("ALTER TABLE Categories DROP COLUMN DefaultCategoryExpiration");
            previous.Execute($"PRAGMA user_version = {version}");
        }

        var earliest = DateTime.Today;
        var upgraded = await _database.GetCategoryRecordsAsync();
        var managed = Assert.Single(upgraded, c => c.Id == bulk.Id);
        if (version == 6)
            Assert.InRange(managed.DefaultCategoryExpiration, earliest.AddDays(14), DateTime.Today.AddDays(14));
        else
            Assert.Equal(configuredDate, managed.DefaultCategoryExpiration);

        // Manage Categories can rename, reorder and edit dates after groceries were checked.
        managed.Name = "Dry goods";
        managed.DefaultCategoryExpiration = DateTime.Today.AddDays(32);
        await _database.UpdateCategoryAsync(managed);
        upgraded.Remove(managed);
        upgraded.Insert(0, managed);
        await _database.UpdateCategoryOrderAsync(upgraded);
        await _database.CloseAsync();

        Assert.Equal(2, (await _database.MoveCheckedShoppingListItemsToStokpileAsync()).Count);
        var inventory = await _database.GetStokpileItemsAsync();
        var rice = Assert.Single(inventory, item => item.Name == "Rice");
        Assert.Equal(bulk.Id, rice.CategoryId);
        Assert.Equal("Dry goods", rice.Category);
        Assert.Equal(managed.DefaultCategoryExpiration, rice.ExpirationDate);
        var milk = Assert.Single(inventory, item => item.Name == "Milk");
        Assert.Equal(dairy.Id, milk.CategoryId);
        Assert.Equal(upgraded.Single(c => c.Id == dairy.Id).DefaultCategoryExpiration, milk.ExpirationDate);
        Assert.Equal(upgraded.Select(c => c.Id), (await _database.GetCategoryRecordsAsync()).Select(c => c.Id));
        Assert.Empty(await _database.GetShoppingListItemsAsync());
    }

    [Fact]
    public async Task TransferUsesStoredCalendarDateEvenAfterItHasPassed()
    {
        var milk = await AddShoppingListItemAsync("Milk");
        var past = DateTime.Today.AddDays(-1);
        using (var connection = new SQLite.SQLiteConnection(_databasePath))
            connection.Execute("UPDATE Categories SET DefaultCategoryExpiration = ? WHERE Id = ?", past.Ticks, milk.CategoryId);

        await _database.MoveCheckedShoppingListItemsToStokpileAsync();
        Assert.Equal(past, Assert.Single(await _database.GetStokpileItemsAsync()).ExpirationDate);
    }

    [Fact]
    public async Task FailedSourceDeleteRollsBackDestinationInsert()
    {
        var milk = await AddShoppingListItemAsync("Milk");
        using (var connection = new SQLite.SQLiteConnection(_databasePath))
            connection.Execute("CREATE TRIGGER IgnoreDelete BEFORE DELETE ON ShoppingListItems BEGIN SELECT RAISE(IGNORE); END");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _database.MoveCheckedShoppingListItemsToStokpileAsync());
        Assert.Empty(await _database.GetStokpileItemsAsync());
        Assert.Equal(milk.Id, Assert.Single(await _database.GetShoppingListItemsAsync()).Id);
    }

    private static void AssertTransferredItem(
        ShoppingListItemTable source,
        StokpileItemTable destination,
        int expirationDays,
        DateTime earliestTransferDate,
        DateTime latestTransferDate)
    {
        Assert.Equal(source.Name, destination.Name);
        Assert.Equal(source.Quantity, destination.Quantity);
        Assert.Equal(source.Unit, destination.Unit);
        Assert.Equal(source.CategoryId, destination.CategoryId);
        Assert.Equal(source.Category, destination.Category);
        Assert.Equal(source.Notes, destination.Notes);
        Assert.InRange(destination.ExpirationDate,
            earliestTransferDate.AddDays(expirationDays), latestTransferDate.AddDays(expirationDays));
    }

    // STOK-330: Verify successful transfer.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_TransfersSuccessfully()
    {
        var item = await AddStokpileItemAsync();

        bool result = await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _database
            .GetShoppingListItemsAsync();

        Assert.True(result);
        Assert.Single(shoppingList);
        Assert.Equal("Milk", shoppingList[0].Name);
    }

    // STOK-330: Verify the original item is removed.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_RemovesOriginalItem()
    {
        var item = await AddStokpileItemAsync();

        await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var stokpile = await _database.GetStokpileItemsAsync();

        Assert.Empty(stokpile);
    }

    // STOK-328, STOK-330: Verify transferred information.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_PreservesInformation()
    {
        var item = await AddStokpileItemAsync();

        await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _database
            .GetShoppingListItemsAsync();

        var transferredItem = Assert.Single(shoppingList);

        Assert.Equal(item.Name, transferredItem.Name);
        Assert.Equal(item.Quantity, transferredItem.Quantity);
        Assert.Equal(item.Unit, transferredItem.Unit);
        Assert.Equal(item.CategoryId, transferredItem.CategoryId);
        Assert.Equal(item.Category, transferredItem.Category);
        Assert.Equal(item.Notes, transferredItem.Notes);
    }

    // STOK-330: Verify new Shopping List items are unchecked.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_IsUnchecked()
    {
        var item = await AddStokpileItemAsync();

        await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _database
            .GetShoppingListItemsAsync();

        var transferredItem = Assert.Single(shoppingList);

        Assert.False(transferredItem.IsChecked);
    }

    // STOK-331, STOK-330: Verify duplicate prevention.
    [Theory]
    [InlineData("Milk")]
    [InlineData("MILK")]
    [InlineData("milk")]
    [InlineData(" Milk")]
    [InlineData("Milk ")]
    [InlineData("  Milk  ")]
    public async Task MoveStokpileItem_Duplicate_DoesNotCreateNewItem(
        string existingName)
    {
        var item = await AddStokpileItemAsync();

        await AddShoppingListItemAsync(existingName);

        bool result = await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _database
            .GetShoppingListItemsAsync();

        Assert.False(result);
        Assert.Single(shoppingList);
    }

    // STOK-330: Verify duplicate handling removes the original.
    [Fact]
    public async Task MoveStokpileItem_Duplicate_RemovesOriginalItem()
    {
        var item = await AddStokpileItemAsync();

        await AddShoppingListItemAsync("Milk");

        await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var stokpile = await _database.GetStokpileItemsAsync();

        Assert.Empty(stokpile);
    }

    // STOK-331, STOK-330: Verify partial names are not duplicates.
    [Theory]
    [InlineData("Almond Milk")]
    [InlineData("Chocolate Milk")]
    [InlineData("One gallon of milk")]
    [InlineData("Milkshake")]
    public async Task MoveStokpileItem_PartialMatch_AllowsTransfer(
        string existingName)
    {
        var item = await AddStokpileItemAsync();

        await AddShoppingListItemAsync(existingName);

        bool result = await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _database
            .GetShoppingListItemsAsync();

        Assert.True(result);
        Assert.Equal(2, shoppingList.Count);
    }

    // STOK-330: Verify existing Shopping List data is unchanged.
    [Fact]
    public async Task MoveStokpileItem_Duplicate_PreservesExistingItem()
    {
        var item = await AddStokpileItemAsync();

        var existingItem = await AddShoppingListItemAsync("Milk");

        await _database
            .MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _database
            .GetShoppingListItemsAsync();

        var remainingItem = Assert.Single(shoppingList);

        Assert.Equal(existingItem.Id, remainingItem.Id);
        Assert.Equal(existingItem.Name, remainingItem.Name);
        Assert.Equal(existingItem.Quantity, remainingItem.Quantity);
        Assert.Equal(existingItem.Unit, remainingItem.Unit);
        Assert.Equal(existingItem.CategoryId, remainingItem.CategoryId);
        Assert.Equal(existingItem.Notes, remainingItem.Notes);
        Assert.Equal(existingItem.IsChecked, remainingItem.IsChecked);
    }

    // STOK-330: Verify an invalid ID does not modify either list.
    [Fact]
    public async Task MoveStokpileItem_InvalidId_ThrowsException()
    {
        var item = await AddStokpileItemAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _database.MoveStokpileItemToShoppingListAsync(-1));

        var stokpile = await _database.GetStokpileItemsAsync();

        var shoppingList = await _database
            .GetShoppingListItemsAsync();

        Assert.Equal(item.Id, Assert.Single(stokpile).Id);
        Assert.Empty(shoppingList);
    }

    // STOK-330: Verify unrelated Stokpile items remain unchanged.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_PreservesOtherItems()
    {
        var milk = await AddStokpileItemAsync("Milk");
        var cheese = await AddStokpileItemAsync("Cheese");

        await _database
            .MoveStokpileItemToShoppingListAsync(milk.Id);

        var stokpile = await _database.GetStokpileItemsAsync();

        Assert.Equal(cheese.Id, Assert.Single(stokpile).Id);
    }
}
