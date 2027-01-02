
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using Xunit;

namespace StokedUp.Tests;

public class StokpileItemTransferTests : IAsyncLifetime
{
    private readonly string _databasePath;
    private readonly LocalDatabase _database;
    private readonly StokpileItemService _stokpileService;
    private readonly ShoppingListItemService _shoppingListService;
    private readonly ItemTransferService _itemTransferService;
    private readonly CategoryService _categoryService;

    public StokpileItemTransferTests()
    {
        _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"{Guid.NewGuid()}.db3");

        _database = new LocalDatabase(_databasePath);
        _stokpileService = new StokpileItemService(_database);
        _shoppingListService = new ShoppingListItemService(_database);
        _itemTransferService = new ItemTransferService(_database);
        _categoryService = new CategoryService(_database);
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
        var input = new StokpileItemInput(
            Name: name,
            QuantityText: "2",
            Unit: "Gallons",
            Category: "Dairy",
            ExpirationDate: DateTime.Today.AddDays(7),
            Notes: "Lactose-free",
            AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var validation = _stokpileService.Validate(input);

        Assert.True(validation.IsValid);

        return await _stokpileService.AddStokpileItemAsync(input, validation.ParsedQuantity);
    }

    // Helper method to create an existing Shopping List item.
    private async Task<ShoppingListItemTable> AddShoppingListItemAsync(
        string name)
    {
        var input = new ShoppingListItemInput(
            Name: name,
            QuantityText: "1",
            Unit: "Gallons",
            Category: "Dairy",
            Notes: "Existing item",
            AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var validation = _shoppingListService.Validate(input);

        Assert.True(validation.IsValid);

        return await _shoppingListService.AddShoppingListItemAsync(input, validation.ParsedQuantity);
    }

    private async Task MarkAsCheckedAsync(ShoppingListItemTable item)
    {
        item.IsChecked = true;
        await _shoppingListService.UpdateShoppingListItemCheckedStatusAsync(item);
    }

    [Fact]
    public async Task AddShoppingListItem_NewItem_IsUnchecked()
    {
        var item = await AddShoppingListItemAsync("Milk");

        Assert.False(item.IsChecked);

        var savedItem = Assert.Single(
            await _shoppingListService.GetShoppingListItemsAsync());

        Assert.False(savedItem.IsChecked);
    }

    [Fact]
    public async Task MoveCheckedShoppingListItems_MovesOnlyCheckedItemsAndPreservesTheirDetails()
    {
        var milk = await AddShoppingListItemAsync("Milk");
        await MarkAsCheckedAsync(milk);

        var chicken = await AddShoppingListItemAsync("Chicken");
        chicken.Quantity = 1.5;
        chicken.Unit = "Pounds";
        chicken.Notes = "Boneless";

        await _shoppingListService.UpdateShoppingListItemAsync(
            chicken,
            new ShoppingListItemInput(
                Name: chicken.Name,
                QuantityText: "1.5",
                Unit: "Pounds",
                Category: chicken.Category,
                Notes: "Boneless",
                AllowedCategories: await _categoryService.GetCategoryNamesAsync()), 1.5);

        await MarkAsCheckedAsync(chicken);

        var uncheckedInput = new ShoppingListItemInput(
            Name: "Oats",
            QuantityText: "1",
            Unit: "Count",
            Category: "Grain",
            Notes: "",
            AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var uncheckedItem = await _shoppingListService.AddShoppingListItemAsync(uncheckedInput, 1);

        var earliestTransferDate = DateTime.Today;

        var transferredIds = await _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync();

        var latestTransferDate = DateTime.Today;

        Assert.Equal(new[] { milk.Id, chicken.Id }.OrderBy(id => id).ToArray(),
            transferredIds.OrderBy(id => id).ToArray());

        Assert.Equal(uncheckedItem.Id,
            Assert.Single(await _shoppingListService.GetShoppingListItemsAsync()).Id);

        Assert.Collection(
            (await _stokpileService.GetStokpileItemsAsync()).OrderBy(item => item.Name),
                item => AssertTransferredItem(
                    chicken, item, 7, earliestTransferDate, latestTransferDate),
                item => AssertTransferredItem(
                    milk, item, 7, earliestTransferDate, latestTransferDate));

        Assert.Empty(await _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync());

        Assert.Equal(2, (await _stokpileService.GetStokpileItemsAsync()).Count);
    }

    [Fact]
    public async Task MoveCheckedShoppingListItems_WhenSecondInsertFails_RollsBackEntireTransfer()
    {
        var first = await AddShoppingListItemAsync("Milk");
        var second = await AddShoppingListItemAsync("Cheese");

        await MarkAsCheckedAsync(first);  
        await MarkAsCheckedAsync(second); 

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
            () => _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync());
        Assert.Contains("Forced failure on second insert", exception.Message);

        Assert.Empty(await _stokpileService.GetStokpileItemsAsync());
        var remaining = (await _shoppingListService.GetShoppingListItemsAsync()).OrderBy(item => item.Id).ToList();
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
        {
            var input = new ShoppingListItemInput(
               Name: "Oats",
               QuantityText: "1",
               Unit: "Count",
               Category: "Grain",
               Notes: "",
               AllowedCategories: await _categoryService.GetCategoryNamesAsync());

            var validation = _shoppingListService.Validate(input);
            Assert.True(validation.IsValid);

            await _shoppingListService.AddShoppingListItemAsync(
                input,
                validation.ParsedQuantity);
        }

        Assert.Empty(await _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync());

        Assert.Equal(existing.Id, Assert.Single(await _stokpileService.GetStokpileItemsAsync()).Id);

        Assert.Equal(hasUncheckedItem ? 1 : 0,
            (await _shoppingListService.GetShoppingListItemsAsync()).Count);
    }

    [Fact]
    public async Task AllCheckedRowsPersistAfterReopeningWithConfiguredCategoryExpirationDays()
    {
        var existing = await AddStokpileItemAsync();
        await _categoryService.AddCategoryAsync("Bulk");
        var category = Assert.Single(await _categoryService.GetCategoryRecordsAsync(), c => c.Name == "Bulk");
        category.DefaultCategoryExpirationDays = 43;
        await _categoryService.UpdateCategoryAsync(category);

        var oatsInput = new ShoppingListItemInput(
             Name: "Oats",
             QuantityText: "0.75",
             Unit: "kg",
             Category: "Bulk",
             Notes: "",
             AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var oatsValidation = _shoppingListService.Validate(oatsInput);
        Assert.True(oatsValidation.IsValid);

        var oatsItem = await _shoppingListService.AddShoppingListItemAsync(
            oatsInput, oatsValidation.ParsedQuantity);

        oatsItem.IsChecked = true;
        await _shoppingListService.UpdateShoppingListItemCheckedStatusAsync(oatsItem);

        var cream = await AddShoppingListItemAsync("Cream");
        await MarkAsCheckedAsync(cream);

        Assert.Equal(2,
            (await _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync()).Count);

        await _database.CloseAsync();

        Assert.Empty(await _shoppingListService.GetShoppingListItemsAsync());

        var items = await _stokpileService.GetStokpileItemsAsync();

        Assert.Equal(3, items.Count);
        Assert.Equal(existing.Name, Assert.Single(items, i => i.Id == existing.Id).Name);

        var oats = Assert.Single(items, i => i.Name == "Oats");

        Assert.Equal(DateTime.Today.AddDays(43), oats.ExpirationDate);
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
        await _categoryService.AddCategoryAsync("Bulk");
        var categories = await _categoryService.GetCategoryRecordsAsync();
        var bulk = Assert.Single(categories, c => c.Name == "Bulk");
        var dairy = Assert.Single(categories, c => c.Name == "Dairy");

        bulk.DefaultCategoryExpirationDays = 47;
        await _categoryService.UpdateCategoryAsync(bulk);

        var riceInput = new ShoppingListItemInput(
            Name: "Rice",
            QuantityText: "1",
            Unit: "Count",
            Category: "Bulk",
            Notes: "",
            AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var riceValidation = _shoppingListService.Validate(riceInput);
        Assert.True(riceValidation.IsValid);

        var rice = await _shoppingListService.AddShoppingListItemAsync(
            riceInput, riceValidation.ParsedQuantity);

        rice.IsChecked = true;
        await _shoppingListService.UpdateShoppingListItemCheckedStatusAsync(rice);

        var milk = await AddShoppingListItemAsync("Milk");
        await MarkAsCheckedAsync(milk);

        await _database.CloseAsync();

        using (var previous = new SQLite.SQLiteConnection(_databasePath))
        {
            previous.Execute("ALTER TABLE Categories DROP COLUMN DefaultCategoryExpirationDays");

            if (version >= 7)
            {
                previous.Execute("""
                    ALTER TABLE Categories
                    ADD COLUMN DefaultCategoryExpiration INTEGER NOT NULL DEFAULT 0
                    """);

                foreach (var category in categories)
                {
                    DateTime configuredDate = DateTime.Today.AddDays(
                        category.DefaultCategoryExpirationDays);

                    previous.Execute(
                        """
                        UPDATE Categories
                        SET DefaultCategoryExpiration = ?
                        WHERE Id = ?
                        """, configuredDate.Ticks, category.Id);
                }
            }

            if (version < 8)
            {
                previous.Execute("ALTER TABLE Categories DROP COLUMN SortOrder");
            }

            previous.Execute($"PRAGMA user_version = {version}");
        }

        var upgraded = await _categoryService.GetCategoryRecordsAsync();

        var managed = Assert.Single(upgraded, c => c.Id == bulk.Id);

        if (version == 6)
        {
            Assert.Equal(14, managed.DefaultCategoryExpirationDays);
        }
        else
        {
            Assert.Equal(47, managed.DefaultCategoryExpirationDays);
        }

        managed.Name = "Dry goods";
        managed.DefaultCategoryExpirationDays = 32;

        await _categoryService.UpdateCategoryAsync(managed);

        upgraded.Remove(managed);
        upgraded.Insert(0, managed);

        await _categoryService.UpdateCategoryOrderAsync(upgraded);

        await _database.CloseAsync();

        Assert.Equal(2, (await _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync()).Count);

        var inventory = await _stokpileService.GetStokpileItemsAsync();

        var transferredRice = Assert.Single(inventory, item => item.Name == "Rice");

        Assert.Equal(bulk.Id, transferredRice.CategoryId);
        Assert.Equal("Dry goods", transferredRice.Category);
        Assert.Equal(DateTime.Today.AddDays(32), transferredRice.ExpirationDate);

        var transferredMilk = Assert.Single(inventory, item => item.Name == "Milk");

        Assert.Equal(dairy.Id, transferredMilk.CategoryId);

        Assert.Equal(
            DateTime.Today.AddDays(dairy.DefaultCategoryExpirationDays),
            transferredMilk.ExpirationDate);

        Assert.Equal(upgraded.Select(c => c.Id),
            (await _categoryService.GetCategoryRecordsAsync()).Select(c => c.Id));

        Assert.Empty(await _shoppingListService.GetShoppingListItemsAsync());
    }

    [Fact]
    public async Task TransferUsesConfiguredCategoryExpirationDays()
    {
        var milk = await AddShoppingListItemAsync("Milk");
        await MarkAsCheckedAsync(milk); 

        var category = Assert.Single(
            await _categoryService.GetCategoryRecordsAsync(),
            c => c.Id == milk.CategoryId);

        category.DefaultCategoryExpirationDays = 1;
        await _categoryService.UpdateCategoryAsync(category);

        await _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync();

        var transferred = Assert.Single(await _stokpileService.GetStokpileItemsAsync());

        Assert.Equal(DateTime.Today.AddDays(1), transferred.ExpirationDate);
    }

    [Fact]
    public async Task FailedSourceDeleteRollsBackDestinationInsert()
    {
        var milk = await AddShoppingListItemAsync("Milk");
        await MarkAsCheckedAsync(milk); 

        using (var connection = new SQLite.SQLiteConnection(_databasePath))
            connection.Execute("CREATE TRIGGER IgnoreDelete BEFORE DELETE ON ShoppingListItems BEGIN SELECT RAISE(IGNORE); END");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync());
        Assert.Empty(await _stokpileService.GetStokpileItemsAsync());
        Assert.Equal(milk.Id, Assert.Single(await _shoppingListService.GetShoppingListItemsAsync()).Id);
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

    [Fact]
    public async Task IgnoredShoppingListInsert_PreservesStokpileItem()
    {
        var item = await AddStokpileItemAsync();
        using (var connection = new SQLite.SQLiteConnection(_databasePath))
            connection.Execute("CREATE TRIGGER IgnoreInsert BEFORE INSERT ON ShoppingListItems BEGIN SELECT RAISE(IGNORE); END");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id));

        Assert.Equal(item.Id, Assert.Single(await _stokpileService.GetStokpileItemsAsync()).Id);
        Assert.Empty(await _shoppingListService.GetShoppingListItemsAsync());
    }

    // STOK-330: Verify successful transfer.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_TransfersSuccessfully()
    {
        var item = await AddStokpileItemAsync();

        bool result = await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _shoppingListService.GetShoppingListItemsAsync();

        Assert.True(result);
        Assert.Single(shoppingList);
        Assert.Equal("Milk", shoppingList[0].Name);
    }

    // STOK-330: Verify the original item is removed.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_RemovesOriginalItem()
    {
        var item = await AddStokpileItemAsync();

        await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var stokpile = await _stokpileService.GetStokpileItemsAsync();

        Assert.Empty(stokpile);
    }

    // STOK-328, STOK-330: Verify transferred information.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_PreservesInformation()
    {
        var item = await AddStokpileItemAsync();

        await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _shoppingListService.GetShoppingListItemsAsync();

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

        await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _shoppingListService.GetShoppingListItemsAsync();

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

        bool result = await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _shoppingListService.GetShoppingListItemsAsync();

        Assert.False(result);
        Assert.Single(shoppingList);
    }

    // STOK-330: Verify duplicate handling removes the original.
    [Fact]
    public async Task MoveStokpileItem_Duplicate_RemovesOriginalItem()
    {
        var item = await AddStokpileItemAsync();

        await AddShoppingListItemAsync("Milk");

        await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var stokpile = await _stokpileService.GetStokpileItemsAsync();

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

        bool result = await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _shoppingListService.GetShoppingListItemsAsync();

        Assert.True(result);
        Assert.Equal(2, shoppingList.Count);
    }

    // STOK-330: Verify existing Shopping List data is unchanged.
    [Fact]
    public async Task MoveStokpileItem_Duplicate_PreservesExistingItem()
    {
        var item = await AddStokpileItemAsync();

        var existingItem = await AddShoppingListItemAsync("Milk");

        await _itemTransferService.MoveStokpileItemToShoppingListAsync(item.Id);

        var shoppingList = await _shoppingListService.GetShoppingListItemsAsync();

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
            () => _itemTransferService.MoveStokpileItemToShoppingListAsync(-1));

        var stokpile = await _stokpileService.GetStokpileItemsAsync();

        var shoppingList = await _shoppingListService.GetShoppingListItemsAsync();

        Assert.Equal(item.Id, Assert.Single(stokpile).Id);
        Assert.Empty(shoppingList);
    }

    // STOK-330: Verify unrelated Stokpile items remain unchanged.
    [Fact]
    public async Task MoveStokpileItem_ValidItem_PreservesOtherItems()
    {
        var milk = await AddStokpileItemAsync("Milk");
        var cheese = await AddStokpileItemAsync("Cheese");

        await _itemTransferService.MoveStokpileItemToShoppingListAsync(milk.Id);

        var stokpile = await _stokpileService.GetStokpileItemsAsync();

        Assert.Equal(cheese.Id, Assert.Single(stokpile).Id);
    }
}
