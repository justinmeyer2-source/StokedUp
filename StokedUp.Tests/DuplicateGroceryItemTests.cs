
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;

namespace StokedUp.Tests;

public class DuplicateGroceryItemTests : IAsyncLifetime
{
    private readonly string _tempDbPath;
    private readonly LocalDatabase _database;
    private readonly ItemDuplicateService _duplicates;
    private readonly StokpileItemService _stokpileService;
    private readonly CategoryService _categoryService;

    public DuplicateGroceryItemTests()
    {
        _tempDbPath = Path.Combine(
            Path.GetTempPath(),
            $"stokedup_duplicate_test_{Guid.NewGuid():N}.db3");

        _database = new LocalDatabase(_tempDbPath);
        _duplicates = new ItemDuplicateService(_database);
        _stokpileService = new StokpileItemService(_database);
        _categoryService = new CategoryService(_database);
    }

    [Fact]
    public async Task UnchangedName_SkipsWarningEvenWhenAnotherItemMatches()
    {
        await AddStokpileItemAsync("Milk");
        Assert.Empty(await _duplicates.FindMatchingStokpileItemsAsync(" MILK ", "Milk"));
    }

    [Fact]
    public async Task Rename_ExcludesOnlyTheEditedStokpileRow()
    {
        var first = await AddStokpileItemAsync("Milk");
        var second = await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync("milk", "Bread", first.Id);
        Assert.Equal(second.Id, Assert.Single(matches).Id);
        Assert.Equal(2, (await _duplicates.FindMatchingStokpileItemsAsync("milk", "Bread")).Count);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _database.CloseAsync();

        if (File.Exists(_tempDbPath))
        {
            File.Delete(_tempDbPath);
        }
    }

    private async Task<StokpileItemTable> AddStokpileItemAsync(string name)
    {
        var input = new StokpileItemInput(
            Name: name,
            QuantityText: "1",
            Unit: "count",
            Category: "Dairy",
            ExpirationDate: DateTime.Today.AddDays(7),
            Notes: string.Empty,
            AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var validation = _stokpileService.Validate(input);

        Assert.True(validation.IsValid);

        return await _stokpileService.AddStokpileItemAsync(input, validation.ParsedQuantity);
    }


    // STOK-277: Verify that an exact grocery item name is detected.
    [Fact]
    public async Task FindMatchingStokpileItemsAsync_ExactName_ReturnsMatch()
    {

        var existing = await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync("Milk");

        var match = Assert.Single(matches);

        Assert.Equal(existing.Id, match.Id);
        Assert.Equal("Milk", match.Name);
    }

    // STOK-277: Verify that matching ignores capitalization.
    [Theory]
    [InlineData("MILK")]
    [InlineData("milk")]
    [InlineData("MiLk")]
    public async Task FindMatchingStokpileItemsAsync_DifferentCase_ReturnsMatch(
        string enteredName)
    {
        await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync(enteredName);

        var match = Assert.Single(matches);

        Assert.Equal("Milk", match.Name);
    }

    // STOK-277: Verify that surrounding spaces are ignored.
    [Theory]
    [InlineData(" Milk", "Milk")]
    [InlineData("Milk ", "Milk")]
    [InlineData("  Milk  ", "Milk")]
    [InlineData("Milk", "  Milk  ")]
    public async Task FindMatchingStokpileItemsAsync_SurroundingSpaces_ReturnsMatch(
        string enteredName,
        string storedName)
    {
        var existing = await AddStokpileItemAsync(storedName);

        var matches = await _duplicates.FindMatchingStokpileItemsAsync(enteredName);

        var match = Assert.Single(matches);

        Assert.Equal(existing.Id, match.Id);
    }

    // STOK-277: Verify that unrelated grocery items are not detected.
    [Fact]
    public async Task FindMatchingStokpileItemsAsync_DifferentName_ReturnsEmpty()
    {
        await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync("Bread");

        Assert.Empty(matches);
    }

    // STOK-277: Verify that duplicate detection requires exact names.
    [Theory]
    [InlineData("Almond Milk")]
    [InlineData("Chocolate Milk")]
    [InlineData("One gallon of milk")]
    [InlineData("Milkshake")]
    public async Task FindMatchingStokpileItemsAsync_PartialName_ReturnsEmpty(
        string enteredName)
    {
        await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync(enteredName);

        Assert.Empty(matches);
    }

    // STOK-277: Verify that invalid item names return no matches.
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public async Task FindMatchingStokpileItemsAsync_EmptyName_ReturnsEmpty(
        string enteredName)
    {
        await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync(enteredName);

        Assert.Empty(matches);
    }

    // STOK-277: Verify that all matching grocery items are returned.
    [Fact]
    public async Task FindMatchingStokpileItemsAsync_MultipleMatches_ReturnsAll()
    {
        var first = await AddStokpileItemAsync("Milk");
        var second = await AddStokpileItemAsync("MILK");

        await AddStokpileItemAsync("Eggs");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync("milk");

        Assert.Equal(2, matches.Count);

        Assert.Contains(matches, item => item.Id == first.Id);
        Assert.Contains(matches, item => item.Id == second.Id);
    }

    // STOK-277: Verify that names containing apostrophes are handled.
    [Fact]
    public async Task FindMatchingStokpileItemsAsync_Apostrophe_ReturnsMatch()
    {
        var existing = await AddStokpileItemAsync("Cow's Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync("Cow's Milk");

        var match = Assert.Single(matches);

        Assert.Equal(existing.Id, match.Id);
        Assert.Equal("Cow's Milk", match.Name);
    }

    // STOK-277: Verify that an empty Stokpile returns no matches.
    [Fact]
    public async Task FindMatchingStokpileItemsAsync_EmptyStokpile_ReturnsEmpty()
    {
        var matches = await _duplicates.FindMatchingStokpileItemsAsync("Milk");

        Assert.Empty(matches);
    }

    // STOK-277: Verify that the Shopping List service returns duplicates.
    [Fact]
    public async Task DuplicateService_DuplicateExists_ReturnsMatch()
    {
        var existing = await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync("milk");

        var match = Assert.Single(matches);

        Assert.Equal(existing.Id, match.Id);
        Assert.Equal("Milk", match.Name);
    }

    // STOK-277: Verify that the Shopping List service handles no matches.
    [Fact]
    public async Task DuplicateService_NoDuplicate_ReturnsEmpty()
    {
        await AddStokpileItemAsync("Milk");

        var matches = await _duplicates.FindMatchingStokpileItemsAsync("Bread");

        Assert.Empty(matches);
    }

    [Fact]
    public async Task AddStokpileItemAsync_DuplicateName_AllowsAddingItem()
    {
        await AddStokpileItemAsync("Milk");
        var stokpileService = new StokpileItemService(_database);

        var input = new StokpileItemInput(
           Name: "Milk",
           QuantityText: "2",
           Unit: "gallon",
           Category: "Dairy",
           ExpirationDate: DateTime.Today.AddDays(10),
           Notes: string.Empty,
           AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var validation = _stokpileService.Validate(input);

        Assert.True(validation.IsValid);

        await _stokpileService.AddStokpileItemAsync(input, validation.ParsedQuantity);

        var items = await _stokpileService.GetStokpileItemsAsync();

        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.Equal("Milk", item.Name));
    }
}
