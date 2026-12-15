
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