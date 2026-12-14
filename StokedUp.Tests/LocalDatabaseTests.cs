using SQLite;
using StokedUp.Data;
using StokedUp.Models;

namespace StokedUp.Tests;

public class LocalDatabaseTests : IAsyncLifetime
{
    private readonly string _path;
    private readonly LocalDatabase _database;

    public LocalDatabaseTests()
    {
        _path = Path.Combine(Path.GetTempPath(), $"stokedup-db-{Guid.NewGuid():N}.db3");
        _database = new LocalDatabase(_path);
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
        var name = await _database.AddCategoryAsync("  Spices  ");

        Assert.Equal("Spices", name);

        var categories = await _database.GetCategoriesAsync();
        Assert.Contains("Spices", categories);
    }

    [Fact]
    public async Task AddCategoryAsync_Duplicate_IsIdempotent()
    {
        var first = await _database.AddCategoryAsync("Herbs");
        var second = await _database.AddCategoryAsync("  herbs  ");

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
}