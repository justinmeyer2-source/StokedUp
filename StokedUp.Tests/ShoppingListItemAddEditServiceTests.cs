using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;

namespace StokedUp.Tests;

public class ShoppingListItemAddEditServiceTests : IAsyncLifetime
{
    private readonly string _tempDbPath;
    private readonly LocalDatabase _database;
    private readonly ShoppingListItemService _shoppingListService;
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

    public ShoppingListItemAddEditServiceTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"stokedup_test_{Guid.NewGuid():N}.db3");
        _database = new LocalDatabase(_tempDbPath);
        _shoppingListService = new ShoppingListItemService(_database);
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
    private static ShoppingListItemInput CreateValidInput(
        string name = "Whole Milk",
        string quantityText = "2",
        string unit = "gallon",
        string? category = "Dairy",
        string notes = "Keep refrigerated")
        {
            return new ShoppingListItemInput(
                Name: name,
                QuantityText: quantityText,
                Unit: unit,
                Category: category,
                Notes: notes,
                AllowedCategories: AllowedCategories);
        }

        // STOK-245, STOK-250: Verifies all inputs are valid
        [Fact]
        public void Validate_ValidInput_SucceedsAndParsesQuantity()
        {
            var input = CreateValidInput(
                name: "Organic Eggs",
                quantityText: "12",
                unit: "count",
                notes: "Brown eggs");

            ShoppingListValidationResult result = _shoppingListService.Validate(input);

            Assert.True(result.IsValid);
            Assert.Equal(string.Empty, result.ErrorMessage);
            Assert.Equal(12, result.ParsedQuantity);
            Assert.Equal(ShoppingListValidationField.None, result.ErrorField);
    }

        // STOK-245, STOK-250: Verify lacking item name results in error
        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_MissingName_Fails(string invalidName)
        {
            var result = _shoppingListService.Validate(
                CreateValidInput(name: invalidName));

            Assert.False(result.IsValid);
            Assert.Equal("Please enter an item name.", result.ErrorMessage);
        }

        // STOK-245, STOK-250: Verify invalid quantity results in error
        [Theory]
        [InlineData("0")]
        [InlineData("-3")]
        [InlineData("abc")]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        public void Validate_InvalidQuantity_Fails(string invalidQuantity)
        {
            var result = _shoppingListService.Validate(
                CreateValidInput(quantityText: invalidQuantity));

            Assert.False(result.IsValid);
            Assert.Equal("Quantity must be a valid number greater than 0.", result.ErrorMessage);
        }

        // STOK-245, STOK-250: Verify quantity field can use decimals
        [Theory]
        [InlineData("2.5", 2.5)]
        [InlineData("  3  ", 3)]
        [InlineData("10.0", 10)]
        public void Validate_ValidDecimalQuantity_ParsesCorrectly(string text, double expected)
        {
            var result = _shoppingListService.Validate(
                CreateValidInput(quantityText: text));

            Assert.True(result.IsValid);
            Assert.Equal(expected, result.ParsedQuantity);
        }

        // STOK-245, STOK-250: Verify that the item name cannot exceed 100 characters
        [Theory]
        [InlineData(100, true)]
        [InlineData(101, false)]
        public void Validate_ItemNameLength_Enforces100CharacterLimit(int length, bool expectedValid)
        {
            string name = new string('A', length);
            var input = CreateValidInput(name: name);

            ShoppingListValidationResult result = _shoppingListService.Validate(input);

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

        // STOK-245, STOK-250: Verify that the unit field only allows letters, spaces, periods, commas, and slashes
        [Theory]
        [InlineData("", true)]
        [InlineData("fl. oz./bottle", true)]
        [InlineData("  kilograms  ", true)]
        [InlineData("kg2", false)]
        [InlineData("lb@", false)]
        public void Validate_Unit_EnforcesAllowedCharacters(string unit, bool expectedValid)
        {
            var input = CreateValidInput(unit: unit);

            var result = _shoppingListService.Validate(input);

            Assert.Equal(expectedValid, result.IsValid);
            if (!expectedValid)
            {
                Assert.Equal(ShoppingListValidationField.Unit, result.ErrorField);
                Assert.Equal("Unit can only contain letters, spaces, periods, commas, and slashes.", result.ErrorMessage);
            }
        }

        // STOK-245, STOK-250: Verify that the unit field cannot exceed 15 characters

        [Theory]
        [InlineData(15, true)]
        [InlineData(16, false)]
        public void Validate_Unit_DoesNotExceed15Characters(int length, bool expectedValid)
        {
            string unit = new string('a', length);
            var input = CreateValidInput(unit: unit);

            ShoppingListValidationResult result = _shoppingListService.Validate(input);

            Assert.Equal(expectedValid, result.IsValid);

            if (!expectedValid)
            {
                Assert.Equal(ShoppingListValidationField.Unit, result.ErrorField);
                Assert.Equal("Unit cannot exceed 15 characters.", result.ErrorMessage);
            }
            else
            {
                Assert.Equal(string.Empty, result.ErrorMessage);
                Assert.Equal(ShoppingListValidationField.None, result.ErrorField);
            }
        }

        // STOK-245, STOK-250: Verify that notes field cannot exceed 500 characters
        [Theory]
        [InlineData(500, true)]
        [InlineData(501, false)]
        public void Validate_NotesLength_Enforces500CharacterLimit(int length, bool expectedValid)
        {
            string notes = new('n', length);
            var input = CreateValidInput(notes: notes);

            ShoppingListValidationResult result = _shoppingListService.Validate(input);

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

        // STOK-245, STOK-250: Verify that no category selected results in error
        [Fact]
        public void Validate_MissingCategory_FailsWithCategoryField()
        {
            var result = _shoppingListService.Validate(
                CreateValidInput(category: null));

            Assert.False(result.IsValid);
            Assert.Equal(ShoppingListValidationField.Category, result.ErrorField);
            Assert.Equal("Please select a valid category.", result.ErrorMessage);
        }

    // STOK-245: Verify that adding an item to the Shopping List is saved to SQLite database and saved
    [Fact]
    public async Task AddShoppingListItemAsync_SavesAndPersistsInDatabase()
    {
        var input = CreateValidInput(
            name: "Chicken Breast",
            quantityText: "2.5",
            unit: "lbs",
            category: "Frozen",
            notes: "");

        ShoppingListValidationResult validation = _shoppingListService.Validate(input);
            Assert.True(validation.IsValid);

            ShoppingListItemTable added = await _shoppingListService.AddShoppingListItemAsync(input, validation.ParsedQuantity);

            Assert.True(added.Id > 0);
            Assert.Equal("Chicken Breast", added.Name);
            Assert.Equal(2.5, added.Quantity);
            Assert.Equal("lbs", added.Unit);
            Assert.Equal("Frozen", added.Category);
            Assert.Equal("", added.Notes);

            // Verify persistence in SQLite
            List<ShoppingListItemTable> savedItems = await _shoppingListService.GetShoppingListItemsAsync();
            ShoppingListItemTable persisted = Assert.Single(savedItems);
            Assert.Equal(added.Id, persisted.Id);
            Assert.Equal("Chicken Breast", persisted.Name);
            Assert.Equal(2.5, persisted.Quantity);
        }

    // STOK-245, STOK-250: Verify that editing an existing item in the Shopping List saves changes to SQLite database
    [Fact]
    public async Task UpdateShoppingListItemAsync_UpdatesExistingRecordAndPersistsInDatabase()
    {
        var allowedCategories = await _categoryService.GetCategoryNamesAsync();

        var existingInput = new ShoppingListItemInput(
           Name: "Apples",
           QuantityText: "4",
           Unit: "",
           Category: "Fresh Produce",
           Notes: "",
           AllowedCategories: allowedCategories);

        var existingValidation = _shoppingListService.Validate(existingInput);
        Assert.True(existingValidation.IsValid);

        ShoppingListItemTable existing = await _shoppingListService.AddShoppingListItemAsync(
                existingInput, existingValidation.ParsedQuantity);

        var newerItemInput = new ShoppingListItemInput(
            Name: "Newer item",
            QuantityText: "1",
            Unit: "",
            Category: "Fresh Produce",
            Notes: "",
            AllowedCategories: allowedCategories);

        var newerItemValidation = _shoppingListService.Validate(newerItemInput);
        Assert.True(newerItemValidation.IsValid);

        ShoppingListItemTable newerItem = await _shoppingListService.AddShoppingListItemAsync(
                newerItemInput, newerItemValidation.ParsedQuantity);

        var updatedInput = new ShoppingListItemInput(
            Name: "Honeycrisp Apples",
            QuantityText: "6",
            Unit: "lbs",
            Category: "Fresh Produce",
            Notes: "Crisper drawer",
            AllowedCategories: allowedCategories);

        ShoppingListValidationResult validation = _shoppingListService.Validate(updatedInput);

        Assert.True(validation.IsValid);

        ShoppingListItemTable updated = await _shoppingListService.UpdateShoppingListItemAsync(
                existing, updatedInput, validation.ParsedQuantity);

        Assert.Same(existing, updated);
        Assert.Equal(existing.Id, updated.Id);
        Assert.Equal("Honeycrisp Apples", updated.Name);
        Assert.Equal(6, updated.Quantity);
        Assert.Equal("lbs", updated.Unit);
        Assert.Equal("Crisper drawer", updated.Notes);

        List<ShoppingListItemTable> savedItems = await _shoppingListService.GetShoppingListItemsAsync();

        ShoppingListItemTable persisted = Assert.Single(savedItems, item => item.Id == existing.Id);

        Assert.Equal("Honeycrisp Apples", persisted.Name);
        Assert.Equal(6, persisted.Quantity);
        Assert.Equal("lbs", persisted.Unit);
        Assert.Equal("Crisper drawer", persisted.Notes);

        ShoppingListItemTable unchanged = Assert.Single(savedItems, item => item.Id == newerItem.Id);

        Assert.Equal("Newer item", unchanged.Name);
    }

    // STOK-245, STOK-250: Verify that editing a nonexistent item in the Shopping List fails cleanly and do not change in-memory object
    [Fact]
    public async Task UpdateShoppingListItemAsync_MissingRowLeavesExistingItemUnchanged()
    {
        var allowedCategories = await _categoryService.GetCategoryNamesAsync();

        var existingInput = new ShoppingListItemInput(
           Name: "Apples",
           QuantityText: "4",
           Unit: "lbs",
           Category: "Fresh Produce",
           Notes: "Crisp drawer",
           AllowedCategories: allowedCategories);

        var validation = _shoppingListService.Validate(existingInput);
        Assert.True(validation.IsValid);

        ShoppingListItemTable existing =
            await _shoppingListService.AddShoppingListItemAsync(existingInput, validation.ParsedQuantity);

        var originalCategoryId = existing.CategoryId;

        await _shoppingListService.DeleteShoppingListItemAsync(existing.Id);

        var updatedInput = new ShoppingListItemInput(
            Name: "Frozen Apples",
            QuantityText: "6",
            Unit: "bag",
            Category: "Frozen",
            Notes: "Freezer",
            AllowedCategories: allowedCategories);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _shoppingListService.UpdateShoppingListItemAsync(
                existing,
                updatedInput,
                6));

        Assert.Equal("Apples", existing.Name);
        Assert.Equal(4, existing.Quantity);
        Assert.Equal("lbs", existing.Unit);
        Assert.Equal(originalCategoryId, existing.CategoryId);
        Assert.Equal("Fresh Produce", existing.Category);
        Assert.Equal("Crisp drawer", existing.Notes);

        Assert.Empty(await _shoppingListService.GetShoppingListItemsAsync());
    }

    // STOK-245, STOK-250: Verify that deleting an existing item in the Shopping List removes the correct record from SQLite database
    [Fact]
    public async Task DeleteShoppingListItemAsync_RemovesRecordFromDatabase()
    {
        var allowedCategories = await _categoryService.GetCategoryNamesAsync();

        var firstInput = new ShoppingListItemInput(
            Name: "Milk",
            QuantityText: "1",
            Unit: "",
            Category: "Dairy",
            Notes: "",
            AllowedCategories: allowedCategories);

        var firstValidation = _shoppingListService.Validate(firstInput);
        Assert.True(firstValidation.IsValid);

        ShoppingListItemTable item1 = await _shoppingListService.AddShoppingListItemAsync(
                firstInput, firstValidation.ParsedQuantity);

        var secondInput = new ShoppingListItemInput(
            Name: "Bread",
            QuantityText: "2",
            Unit: "",
            Category: "Grain",
            Notes: "",
            AllowedCategories: allowedCategories);

        var secondValidation = _shoppingListService.Validate(secondInput);
        Assert.True(secondValidation.IsValid);

        ShoppingListItemTable item2 =
            await _shoppingListService.AddShoppingListItemAsync(
                secondInput,
                secondValidation.ParsedQuantity);

        await _shoppingListService.DeleteShoppingListItemAsync(item1.Id);

        List<ShoppingListItemTable> remaining =
            await _shoppingListService.GetShoppingListItemsAsync();

        ShoppingListItemTable onlyLeft = Assert.Single(remaining);

        Assert.Equal(item2.Id, onlyLeft.Id);
        Assert.Equal("Bread", onlyLeft.Name);
        Assert.Equal("Grain", onlyLeft.Category);
    }
}