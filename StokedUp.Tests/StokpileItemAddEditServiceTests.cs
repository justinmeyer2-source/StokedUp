using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;

namespace StokedUp.Tests;

public class StokpileItemAddEditServiceTests : IAsyncLifetime
{
    private readonly string _tempDbPath;
    private readonly LocalDatabase _database;
    private readonly StokpileItemService _stokpileService;
    private readonly CategoryService _categoryService;
    private static readonly string[] AllowedCategories =
    [
        "Fresh Produce",
        "Dairy",
        "Meat",
        "Canned",
        "Frozen",
        "Drink",
        "Grain",
        "Sweets",
        "Oil",
        "Nut",
        "Condiment",
        "Miscellaneous"
    ];

    public StokpileItemAddEditServiceTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"stokedup_test_{Guid.NewGuid():N}.db3");
        _database = new LocalDatabase(_tempDbPath);
        _stokpileService = new StokpileItemService(_database);
        _categoryService = new CategoryService(_database);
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
    private static StokpileItemInput CreateValidInput(
        string name = "Whole Milk",
        string quantityText = "2",
        string unit = "gallon",
        string? category = "Dairy",
        DateTime? expirationDate = null,
        string notes = "Keep refrigerated")
    {
        return new StokpileItemInput(
            Name: name,
            QuantityText: quantityText,
            Unit: unit,
            Category: category,
            ExpirationDate: expirationDate ?? new DateTime(2026, 12, 10),
            Notes: notes,
            AllowedCategories: AllowedCategories);
    }

    // STOK-195, STOK-187: Verifies all inputs are valid
    [Fact]
    public void Validate_ValidInput_SucceedsAndParsesQuantity()
    {
        var today = new DateTime(2026, 12, 1);
        var input = CreateValidInput(
            name: "Organic Eggs",
            quantityText: "12",
            unit: "count",
            notes: "Brown eggs");

        StokpileValidationResult result = _stokpileService.Validate(input, today);

        Assert.True(result.IsValid);
        Assert.Equal(string.Empty, result.ErrorMessage);
        Assert.Equal(12, result.ParsedQuantity);
    }

    // STOK-195, STOK-187: Verify lacking item name results in error
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_MissingName_Fails(string invalidName)
    {
        var result = _stokpileService.Validate(
            CreateValidInput(name: invalidName),
            new DateTime(2026, 12, 1));

        Assert.False(result.IsValid);
        Assert.Equal("Please enter an item name.", result.ErrorMessage);
    }

    // STOK-195, STOK-187: Verify invalid quantity results in error
    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("abc")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void Validate_InvalidQuantity_Fails(string invalidQuantity)
    {
        var result = _stokpileService.Validate(
            CreateValidInput(quantityText: invalidQuantity),
            new DateTime(2026, 12, 1));

        Assert.False(result.IsValid);
        Assert.Equal("Quantity must be a valid number greater than 0.", result.ErrorMessage);
    }

    // STOK-195, STOK-187: Verify quantity field can use decimals
    [Theory]
    [InlineData("2.5", 2.5)]
    [InlineData("  3  ", 3)]
    [InlineData("10.0", 10)]
    public void Validate_ValidDecimalQuantity_ParsesCorrectly(string text, double expected)
    {
        var result = _stokpileService.Validate(
            CreateValidInput(quantityText: text),
            new DateTime(2026, 12, 1));

        Assert.True(result.IsValid);
        Assert.Equal(expected, result.ParsedQuantity);
    }

    // STOK-195, STOK-187: Verify that any date before current one results in error
    [Fact]
    public void Validate_PastExpirationDate_Fails()
    {
        var today = new DateTime(2026, 12, 1);
        var input = CreateValidInput(expirationDate: new DateTime(2026, 11, 30));

        StokpileValidationResult result = _stokpileService.Validate(input, today);

        Assert.False(result.IsValid);
        Assert.Equal("Expiration date cannot be in the past.", result.ErrorMessage);
    }

    // STOK-195, STOK-187: Verify that the current date is allowed
    [Fact]
    public void Validate_TodayExpirationDate_Succeeds()
    {
        var today = new DateTime(2026, 12, 6);
        var result = _stokpileService.Validate(
            CreateValidInput(expirationDate: today),
            today);

        Assert.True(result.IsValid);
        Assert.Equal(StokpileValidationField.None, result.ErrorField);
    }

    // STOK-195, STOK-187: Verify that the item name cannot exceed 100 characters
    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void Validate_ItemNameLength_Enforces100CharacterLimit(int length, bool expectedValid)
    {
        var today = new DateTime(2026, 12, 1);
        string name = new string('A', length);
        var input = CreateValidInput(name: name);

        StokpileValidationResult result = _stokpileService.Validate(input, today);

        Assert.Equal(expectedValid, result.IsValid);

        if (!expectedValid)
        {
            Assert.Equal("Item name cannot exceed 100 characters.", result.ErrorMessage);
        }
        else
        {
            Assert.Equal(string.Empty, result.ErrorMessage);
        }
    }

    // STOK-195, STOK-187: Verify that the unit field only allows letters, spaces, periods, commas, and slashes
    [Theory]
    [InlineData("", true)]
    [InlineData("fl. oz./bottle", true)]
    [InlineData("  kilograms  ", true)]
    [InlineData("kg2", false)]
    [InlineData("lb@", false)]
    public void Validate_Unit_EnforcesAllowedCharacters(string unit, bool expectedValid)
    {
        var input = CreateValidInput(unit: unit);

        var result = _stokpileService.Validate(input, new DateTime(2026, 12, 1));

        Assert.Equal(expectedValid, result.IsValid);
        if (!expectedValid)
        {
            Assert.Equal(StokpileValidationField.Unit, result.ErrorField);
            Assert.Equal("Unit can only contain letters, spaces, periods, commas, and slashes.", result.ErrorMessage);
        }
    }

    // STOK-195, STOK-187: Verify that the unit field cannot exceed 15 characters

    [Theory]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public void Validate_Unit_DoesNotExceed15Characters(int length, bool expectedValid)
    {
        var today = new DateTime(2026, 12, 1);
        string unit = new string('a', length);
        var input = CreateValidInput(unit: unit);

        StokpileValidationResult result = _stokpileService.Validate(input, today);

        Assert.Equal(expectedValid, result.IsValid);

        if (!expectedValid)
        {
            Assert.Equal(StokpileValidationField.Unit, result.ErrorField);
            Assert.Equal("Unit cannot exceed 15 characters.", result.ErrorMessage);
        }
        else
        {
            Assert.Equal(string.Empty, result.ErrorMessage);
            Assert.Equal(StokpileValidationField.None, result.ErrorField);
        }
    }

    // STOK-195, STOK-187: Verify that notes field cannot exceed 500 characters
    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void Validate_NotesLength_Enforces500CharacterLimit(int length, bool expectedValid)
    {
        var today = new DateTime(2026, 12, 1);
        string notes = new('n', length);
        var input = CreateValidInput(notes: notes);

        StokpileValidationResult result = _stokpileService.Validate(input, today);

        Assert.Equal(expectedValid, result.IsValid);

        if (!expectedValid)
        {
            Assert.Equal("Notes cannot exceed 500 characters.", result.ErrorMessage);
        }
        else
        {
            Assert.Equal(string.Empty, result.ErrorMessage);
        }
    }

    // STOK-195, STOK-187: Verify that no category selected results in error
    [Fact]
    public void Validate_MissingCategory_FailsWithCategoryField()
    {
        var result = _stokpileService.Validate(
            CreateValidInput(category: null),
            new DateTime(2026, 12, 1));

        Assert.False(result.IsValid);
        Assert.Equal(StokpileValidationField.Category, result.ErrorField);
        Assert.Equal("Please select a valid category.", result.ErrorMessage);
    }

    // STOK-195, STOK-187: Verify that adding an item to the Stokpile is saved to SQLite database and saved
    [Fact]
    public async Task AddStokpileItemAsync_SavesAndPersistsInDatabase()
    {
        var input = new StokpileItemInput(
            Name: "Chicken Breast",
            QuantityText: "2.5",
            Unit: "lbs",
            Category: "Frozen",
            ExpirationDate: new DateTime(2026, 12, 8),
            Notes: "",
            AllowedCategories: await _categoryService.GetCategoryNamesAsync());

        var today = new DateTime(2026, 12, 1);

        StokpileValidationResult validation = _stokpileService.Validate(input, today);
        Assert.True(validation.IsValid);

        StokpileItemTable added = await _stokpileService.AddStokpileItemAsync(
            input,
            validation.ParsedQuantity);

        Assert.True(added.Id > 0);
        Assert.Equal("Chicken Breast", added.Name);
        Assert.Equal(2.5, added.Quantity);
        Assert.Equal("lbs", added.Unit);
        Assert.Equal("Frozen", added.Category);
        Assert.Equal(new DateTime(2026, 12, 8), added.ExpirationDate);
        Assert.Equal("", added.Notes);

        List<StokpileItemTable> savedItems =
            await _stokpileService.GetStokpileItemsAsync();

        StokpileItemTable persisted = Assert.Single(savedItems);

        Assert.Equal(added.Id, persisted.Id);
        Assert.Equal("Chicken Breast", persisted.Name);
        Assert.Equal(2.5, persisted.Quantity);
    }

    // STOK-195, STOK-187: Verify that editing an existing item in the Stokpile saves changes to SQLite database
    [Fact]
    public async Task UpdateStokpileItemAsync_UpdatesExistingRecordAndPersistsInDatabase()
    {
        var allowedCategories = await _categoryService.GetCategoryNamesAsync();

        var today = new DateTime(2026, 12, 1);

        var existingInput = new StokpileItemInput(
            Name: "Apples",
            QuantityText: "4",
            Unit: "",
            Category: "Fresh Produce",
            ExpirationDate: new DateTime(2026, 12, 12),
            Notes: "",
            AllowedCategories: allowedCategories);

        var existingValidation = _stokpileService.Validate(existingInput, today);
        Assert.True(existingValidation.IsValid);

        StokpileItemTable existing = await _stokpileService.AddStokpileItemAsync(
            existingInput, existingValidation.ParsedQuantity);

        DateTime originalDateAdded = existing.DateAdded;

        var newerItemInput = new StokpileItemInput(
            Name: "Newer item",
            QuantityText: "1",
            Unit: "",
            Category: "Fresh Produce",
            ExpirationDate: new DateTime(2026, 12, 15),
            Notes: "",
            AllowedCategories: allowedCategories);

        var newerItemValidation = _stokpileService.Validate(newerItemInput, today);
        Assert.True(newerItemValidation.IsValid);

        StokpileItemTable newerItem = await _stokpileService.AddStokpileItemAsync(
            newerItemInput, newerItemValidation.ParsedQuantity);

        var updatedInput = new StokpileItemInput(
            Name: "Honeycrisp Apples",
            QuantityText: "6",
            Unit: "lbs",
            Category: "Fresh Produce",
            ExpirationDate: new DateTime(2026, 12, 18),
            Notes: "Crisper drawer",
            AllowedCategories: allowedCategories);

        StokpileValidationResult validation = _stokpileService.Validate(updatedInput, today);
        Assert.True(validation.IsValid);

        StokpileItemTable updated = await _stokpileService.UpdateStokpileItemAsync(
            existing, updatedInput, validation.ParsedQuantity);

        Assert.Same(existing, updated);
        Assert.Equal(existing.Id, updated.Id);
        Assert.Equal("Honeycrisp Apples", updated.Name);
        Assert.Equal(6, updated.Quantity);
        Assert.Equal("lbs", updated.Unit);
        Assert.Equal("Crisper drawer", updated.Notes);

        List<StokpileItemTable> savedItems = await _stokpileService.GetStokpileItemsAsync();

        StokpileItemTable persisted = Assert.Single(savedItems, item => item.Id == existing.Id);

        Assert.Equal(originalDateAdded, persisted.DateAdded);

        var recentlyAdded = StokpileSortService.SortByRecentlyAdded(
            savedItems, item => item.DateAdded, item => item.Id);

        Assert.Equal(new[] { newerItem.Id, existing.Id }, recentlyAdded.Select(item => item.Id));

        Assert.Equal("Honeycrisp Apples", persisted.Name);
        Assert.Equal(6, persisted.Quantity);
        Assert.Equal("lbs", persisted.Unit);
        Assert.Equal("Crisper drawer", persisted.Notes);
        Assert.Equal(new DateTime(2026, 12, 18), persisted.ExpirationDate);
    }

    // STOK-195, STOK-187: Verify that editing a nonexistent item in the Stokpile fails cleanly and do not change in-memory object
    [Fact]
    public async Task UpdateStokpileItemAsync_MissingRowLeavesExistingItemUnchanged()
    {
        var allowedCategories = await _categoryService.GetCategoryNamesAsync();

        var today = new DateTime(2026, 12, 1);
        var originalDate = new DateTime(2026, 12, 12);

        var existingInput = new StokpileItemInput(
            Name: "Apples",
            QuantityText: "4",
            Unit: "lbs",
            Category: "Fresh Produce",
            ExpirationDate: originalDate,
            Notes: "Crisp drawer",
            AllowedCategories: allowedCategories);

        var validation = _stokpileService.Validate(existingInput, today);
        Assert.True(validation.IsValid);

        StokpileItemTable existing = await _stokpileService.AddStokpileItemAsync(
            existingInput, validation.ParsedQuantity);

        var originalCategoryId = existing.CategoryId;

        await _stokpileService.DeleteStokpileItemAsync(existing.Id);

        var updatedInput = new StokpileItemInput(
            Name: "Frozen Apples",
            QuantityText: "6",
            Unit: "bag",
            Category: "Frozen",
            ExpirationDate: originalDate.AddDays(6),
            Notes: "Freezer",
            AllowedCategories: allowedCategories);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _stokpileService.UpdateStokpileItemAsync(
                existing, updatedInput, 6));

        Assert.Equal("Apples", existing.Name);
        Assert.Equal(4, existing.Quantity);
        Assert.Equal("lbs", existing.Unit);
        Assert.Equal(originalCategoryId, existing.CategoryId);
        Assert.Equal("Fresh Produce", existing.Category);
        Assert.Equal(originalDate, existing.ExpirationDate);
        Assert.Equal("Crisp drawer", existing.Notes);

        Assert.Empty(await _stokpileService.GetStokpileItemsAsync());
    }

    // STOK-195, STOK-187: Verify that deleting an existing item in the Stokpile removes the correct record from SQLite database
    [Fact]
    public async Task DeleteStokpileItemAsync_RemovesRecordFromDatabase()
    {
        var allowedCategories = await _categoryService.GetCategoryNamesAsync();

        var firstInput = new StokpileItemInput(
            Name: "Milk",
            QuantityText: "1",
            Unit: "",
            Category: "Dairy",
            ExpirationDate: new DateTime(2026, 12, 10),
            Notes: "",
            AllowedCategories: allowedCategories);

        var firstValidation = _stokpileService.Validate(
            firstInput, new DateTime(2026, 12, 1));

        Assert.True(firstValidation.IsValid);

        StokpileItemTable item1 = await _stokpileService.AddStokpileItemAsync(
            firstInput, firstValidation.ParsedQuantity);

        var secondInput = new StokpileItemInput(
            Name: "Bread",
            QuantityText: "2",
            Unit: "",
            Category: "Grain",
            ExpirationDate: new DateTime(2026, 12, 10),
            Notes: "",
            AllowedCategories: allowedCategories);

        var secondValidation = _stokpileService.Validate(
            secondInput, new DateTime(2026, 12, 1));

        Assert.True(secondValidation.IsValid);

        StokpileItemTable item2 = await _stokpileService.AddStokpileItemAsync(
            secondInput, secondValidation.ParsedQuantity);

        await _stokpileService.DeleteStokpileItemAsync(item1.Id);

        List<StokpileItemTable> remaining = await _stokpileService.GetStokpileItemsAsync();

        StokpileItemTable onlyLeft = Assert.Single(remaining);

        Assert.Equal(item2.Id, onlyLeft.Id);
        Assert.Equal("Bread", onlyLeft.Name);
        Assert.Equal("Grain", onlyLeft.Category);
    }
}
