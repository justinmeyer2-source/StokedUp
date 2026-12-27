using SQLite;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;

namespace StokedUp.Tests;

public class LocalDatabaseTests : IAsyncLifetime
{
    private readonly string _path;
    private readonly LocalDatabase _database;

    private readonly CategoryService _categories;

    private async Task<string> AddCategoryAsync(string name) =>
        (await _categories.AddCategoryAsync(name)).Name;

    public LocalDatabaseTests()
    {
        _path = Path.Combine(Path.GetTempPath(), $"stokedup-db-{Guid.NewGuid():N}.db3");
        _database = new LocalDatabase(_path);
        _categories = new CategoryService(_database);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _database.CloseAsync();
        if (File.Exists(_path))
            File.Delete(_path);
    }

    [Fact]
    public async Task GetCategoriesAsync_ReturnsDefaultCategories()
    {
        var categories = await _database.GetCategoriesAsync();

        Assert.Contains("Fresh Produce", categories);
        Assert.Contains("Dairy", categories);
        Assert.Contains("Meat", categories);
        Assert.Contains("Miscellaneous", categories);
        Assert.True(categories.Count >= 12);
    }

    [Fact]
    public async Task AddCategoryAsync_TrimsAndReturnsCanonicalName()
    {
        var name = await AddCategoryAsync("  Spices  ");

        Assert.Equal("Spices", name);

        var categories = await _database.GetCategoriesAsync();
        Assert.Contains("Spices", categories);
    }

    [Fact]
    public async Task AddCategoryAsync_Duplicate_IsIdempotent()
    {
        var first = await AddCategoryAsync("Herbs");
        var second = await AddCategoryAsync("  herbs  ");

        Assert.Equal(first, second);

        var matches = (await _database.GetCategoriesAsync())
            .Where(c => c.Equals("Herbs", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.Single(matches);
    }

    [Fact]
    public async Task AddAndGetStokpileItems_RoundTripsCorrectly()
    {
        var item = new StokpileItemTable
        {
            Name = "Greek Yogurt",
            Quantity = 2,
            Unit = "tubs",
            Category = "Dairy",
            ExpirationDate = new DateTime(2026, 12, 20),
            Notes = "Plain"
        };

        await _database.AddStokpileItemAsync(item);
        Assert.True(item.Id > 0);

        var loaded = await _database.GetStokpileItemsAsync();
        var saved = Assert.Single(loaded);

        Assert.Equal(item.Id, saved.Id);
        Assert.Equal("Greek Yogurt", saved.Name);
        Assert.Equal(2, saved.Quantity);
        Assert.Equal("tubs", saved.Unit);
        Assert.Equal("Dairy", saved.Category);
        Assert.Equal(new DateTime(2026, 12, 20), saved.ExpirationDate);
        Assert.Equal("Plain", saved.Notes);
        Assert.True(saved.CategoryId > 0);
    }

    [Fact]
    public async Task DeleteStokpileItemAsync_RemovesOnlyTarget()
    {
        var a = new StokpileItemTable
        {
            Name = "Milk",
            Quantity = 1,
            Unit = "gal",
            Category = "Dairy",
            ExpirationDate = DateTime.Today.AddDays(5)
        };
        var b = new StokpileItemTable
        {
            Name = "Eggs",
            Quantity = 12,
            Unit = "count",
            Category = "Dairy",
            ExpirationDate = DateTime.Today.AddDays(10)
        };

        await _database.AddStokpileItemAsync(a);
        await _database.AddStokpileItemAsync(b);

        await _database.DeleteStokpileItemAsync(a.Id);

        var remaining = await _database.GetStokpileItemsAsync();
        var only = Assert.Single(remaining);
        Assert.Equal(b.Id, only.Id);
        Assert.Equal("Eggs", only.Name);
    }

    [Fact]
    public async Task AddStokpileItemAsync_EmptyCategory_Throws()
    {
        var item = new StokpileItemTable
        {
            Name = "Mystery",
            Quantity = 1,
            Category = "   ",
            ExpirationDate = DateTime.Today.AddDays(3)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _database.AddStokpileItemAsync(item));
    }

    [Fact]
    public async Task AddAndGetShoppingListItems_RoundTripsCorrectly()
    {
        var item = new ShoppingListItemTable
        {
            Name = "Non-Fat Yogurt",
            Quantity = 1,
            Unit = "tub",
            Category = "Dairy",
            Notes = "Plain",
            IsChecked = false
        };

        await _database.AddShoppingListItemAsync(item);
        Assert.True(item.Id > 0);

        var loaded = await _database.GetShoppingListItemsAsync();
        var saved = Assert.Single(loaded);

        Assert.Equal(item.Id, saved.Id);
        Assert.Equal("Non-Fat Yogurt", saved.Name);
        Assert.Equal(1, saved.Quantity);
        Assert.Equal("tub", saved.Unit);
        Assert.Equal("Dairy", saved.Category);
        Assert.Equal("Plain", saved.Notes);
        Assert.False(saved.IsChecked);
        Assert.True(saved.CategoryId > 0);
    }

    [Fact]
    public async Task DeleteShoppingListItemAsync_RemovesOnlyTarget()
    {
        var a = new ShoppingListItemTable
        {
            Name = "Bread",
            Quantity = 1,
            Unit = "loaf",
            Category = "Grain",
        };
        var b = new ShoppingListItemTable
        {
            Name = "Cheese",
            Quantity = 12,
            Unit = "oz",
            Category = "Dairy",
        };

        await _database.AddShoppingListItemAsync(a);
        await _database.AddShoppingListItemAsync(b);

        await _database.DeleteShoppingListItemAsync(a.Id);

        var remaining = await _database.GetShoppingListItemsAsync();
        var only = Assert.Single(remaining);
        Assert.Equal(b.Id, only.Id);
        Assert.Equal("Cheese", only.Name);
    }

    [Fact]
    public async Task AddShoppingListItemAsync_EmptyCategory_Throws()
    {
        var item = new ShoppingListItemTable
        {
            Name = "Mystery Item",
            Quantity = 1,
            Category = "   ",
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _database.AddShoppingListItemAsync(item));
    }

    [Fact]
    public async Task AddCategoryAsync_NewCategory_SetsDefaultExpirationDays()
    {
        var name = await AddCategoryAsync("Bakery");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == name);

        Assert.Equal(14, category.DefaultCategoryExpirationDays);

        // Verify the calculated display date.
        Assert.Equal(
            DateTime.Today.AddDays(14),
            category.DefaultCategoryExpirationDate.Date);
    }

    [Fact]
    public async Task AddCategoryAsync_BlankName_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => AddCategoryAsync("   "));
    }

    [Fact]
    public async Task AddCategoryAsync_DuplicateWithDifferentCase_ReturnsExistingName()
    {
        await AddCategoryAsync("Bakery");

        var result = await AddCategoryAsync("  BAKERY  ");

        Assert.Equal("Bakery", result);

        var categories = await _database.GetCategoriesAsync();

        Assert.Single(categories, c => c.Equals("Bakery", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetCategoryRecordsAsync_ReturnsCategoriesInSortOrder()
    {
        await AddCategoryAsync("Bakery");
        await AddCategoryAsync("Seafood");
        await AddCategoryAsync("Snacks");

        var categories = await _database.GetCategoryRecordsAsync();

        Assert.Equal(categories.OrderBy(c => c.SortOrder).Select(c => c.Id), categories.Select(c => c.Id));
    }

    [Fact]
    public async Task GetCategoriesAsync_ReturnsNamesInCategoryRecordOrder()
    {
        var records = await _database.GetCategoryRecordsAsync();

        var names = await _database.GetCategoriesAsync();

        Assert.Equal(records.Select(c => c.Name), names);
    }

    [Fact]
    public async Task UpdateCategoryAsync_RenamesCategory()
    {
        await AddCategoryAsync("Bakery");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        category.Name = "Baked Goods";

        await _categories.UpdateCategoryAsync(category);

        var updated = await _database.GetCategoryRecordsAsync();

        Assert.Contains(updated, c => c.Id == category.Id && c.Name == "Baked Goods");
        Assert.DoesNotContain(updated, c => c.Name == "Bakery");
    }

    [Fact]
    public async Task UpdateCategoryAsync_TrimsNameAndUpdatesNameKey()
    {
        await AddCategoryAsync("Bakery");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        category.Name = "  Baked Goods  ";

        await _categories.UpdateCategoryAsync(category);

        var updated = (await _database.GetCategoryRecordsAsync())
            .Single(c => c.Id == category.Id);

        Assert.Equal("Baked Goods", updated.Name);
        Assert.Equal("BAKED GOODS", updated.NameKey);
    }

    [Fact]
    public async Task UpdateCategoryAsync_UpdatesDefaultExpirationDays()
    {
        await AddCategoryAsync("Bakery");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        category.DefaultCategoryExpirationDays = 30;

        await _categories.UpdateCategoryAsync(category);

        var updated = (await _database.GetCategoryRecordsAsync())
            .Single(c => c.Id == category.Id);

        Assert.Equal(30, updated.DefaultCategoryExpirationDays);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task UpdateCategoryAsync_InvalidExpirationDays_Throws(int expirationDays)
    {
        await AddCategoryAsync("Bakery");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        category.DefaultCategoryExpirationDays = expirationDays;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _categories.UpdateCategoryAsync(category));
    }

    [Fact]
    public async Task UpdateCategoryAsync_NonexistentCategory_Throws()
    {
        var category = new CategoryTable
        {
            Id = -1,
            Name = "Bakery",
            NameKey = "BAKERY",
            DefaultCategoryExpirationDays = 14
        };

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _categories.UpdateCategoryAsync(category));
    }

    [Fact]
    public async Task UpdateCategoryAsync_BlankName_Throws()
    {
        await AddCategoryAsync("Bakery");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        category.Name = "   ";

        await Assert.ThrowsAsync<ArgumentException>(
            () => _categories.UpdateCategoryAsync(category));
    }

    [Fact]
    public async Task DeleteCategoryAsync_UnusedCategory_DeletesCategory()
    {
        await AddCategoryAsync("Bakery");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        await _categories.DeleteCategoryAsync(category.Id);

        var remaining = await _database.GetCategoryRecordsAsync();

        Assert.DoesNotContain(remaining, c => c.Id == category.Id);
    }

    [Fact]
    public async Task DeleteCategoryAsync_CategoryUsedByStokpileItem_DoesNotDelete()
    {
        await AddCategoryAsync("Bakery");

        var item = new StokpileItemTable
        {
            Name = "Bread",
            Quantity = 1,
            Unit = "loaf",
            Category = "Bakery",
            ExpirationDate = DateTime.Today.AddDays(5)
        };

        await _database.AddStokpileItemAsync(item);

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        await _categories.DeleteCategoryAsync(category.Id);

        var remaining = await _database.GetCategoryRecordsAsync();

        Assert.Contains(remaining, c => c.Id == category.Id);
    }

    [Fact]
    public async Task DeleteCategoryAsync_CategoryUsedByShoppingListItem_DoesNotDelete()
    {
        await AddCategoryAsync("Bakery");

        var item = new ShoppingListItemTable
        {
            Name = "Bread",
            Quantity = 1,
            Unit = "loaf",
            Category = "Bakery"
        };

        await _database.AddShoppingListItemAsync(item);

        var categories = await _database.GetCategoryRecordsAsync();
        var category = Assert.Single(categories, c => c.Name == "Bakery");

        await _categories.DeleteCategoryAsync(category.Id);

        var remaining = await _database.GetCategoryRecordsAsync();

        Assert.Contains(remaining, c => c.Id == category.Id);
    }

    [Fact]
    public async Task DeleteCategoryAsync_NonexistentCategory_ReturnsFalse()
    {
        var result = await _categories.DeleteCategoryAsync(-1);
        Assert.False(result);
    }

    [Fact]
    public async Task DeleteCategoryAsync_CompactsSortOrder()
    {
        await AddCategoryAsync("Bakery");
        await AddCategoryAsync("Seafood");
        await AddCategoryAsync("Snacks");

        var categories = await _database.GetCategoryRecordsAsync();
        var category = categories.Single(c => c.Name == "Seafood");

        var deleted = await _categories.DeleteCategoryAsync(category.Id);

        Assert.True(deleted);

        var remaining = await _database.GetCategoryRecordsAsync();

        Assert.Equal(Enumerable.Range(0, remaining.Count), remaining.Select(c => c.SortOrder));
    }

    [Fact]
    public async Task UpdateCategoryOrderAsync_SavesNewOrder()
    {
        await AddCategoryAsync("Bakery");
        await AddCategoryAsync("Seafood");
        await AddCategoryAsync("Snacks");

        var categories = await _database.GetCategoryRecordsAsync();

        var reordered = categories
            .OrderByDescending(c => c.Id)
            .ToList();

        await _categories.UpdateCategoryOrderAsync(reordered);

        var saved = await _database.GetCategoryRecordsAsync();

        Assert.Equal(reordered.Select(c => c.Id), saved.Select(c => c.Id));
    }

    [Fact]
    public async Task UpdateCategoryOrderAsync_UpdatesSortOrderValues()
    {
        await AddCategoryAsync("Bakery");
        await AddCategoryAsync("Seafood");

        var categories = await _database.GetCategoryRecordsAsync();
        var reordered = categories.AsEnumerable().Reverse().ToList();

        await _categories.UpdateCategoryOrderAsync(reordered);

        for (int i = 0; i < reordered.Count; i++)
        {
            Assert.Equal(i, reordered[i].SortOrder);
        }
    }

    [Fact]
    public async Task UpdateCategoryOrderAsync_NullList_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _categories.UpdateCategoryOrderAsync(null!));
    }
}
