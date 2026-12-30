using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services.Interfaces;

namespace StokedUp.Services;


public class ShoppingListItemService : IShoppingListItemService
{
    private readonly ILocalDatabase _database;


    public ShoppingListItemService(ILocalDatabase database)
    {
        _database = database;
    }

    public ShoppingListValidationResult Validate(ShoppingListItemInput input)
    {
        string trimmedName = input.Name?.Trim() ?? string.Empty;
        string trimmedUnit = (input.Unit ?? string.Empty).Trim();
        string notes = input.Notes ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedName))
            return ShoppingListValidationResult.Fail(
                "Please enter an item name.",
                ShoppingListValidationField.Name);

        if (trimmedName.Length > 100)
            return ShoppingListValidationResult.Fail(
                "Item name cannot exceed 100 characters.",
                ShoppingListValidationField.Name);

        if (!double.TryParse(input.QuantityText, out double quantity) ||
            double.IsNaN(quantity) ||
            double.IsInfinity(quantity) ||
            quantity <= 0)
        {
            return ShoppingListValidationResult.Fail(
                "Quantity must be a valid number greater than 0.",
                ShoppingListValidationField.Quantity);
        }

        if (trimmedUnit.Any(c => !char.IsLetter(c) && c != '.' && c != '/' && c != ',' && c != ' '))
            return ShoppingListValidationResult.Fail(
                "Unit can only contain letters, spaces, periods, commas, and slashes.",
                ShoppingListValidationField.Unit);

        if (trimmedUnit.Length > 15)
            return ShoppingListValidationResult.Fail(
                "Unit cannot exceed 15 characters.",
                ShoppingListValidationField.Unit);

        if (string.IsNullOrWhiteSpace(input.Category) ||
            !input.AllowedCategories.Contains(input.Category))
        {
            return ShoppingListValidationResult.Fail(
                "Please select a valid category.",
                ShoppingListValidationField.Category);
        }

        if (notes.Trim().Length > 500)
            return ShoppingListValidationResult.Fail(
                "Notes cannot exceed 500 characters.",
                ShoppingListValidationField.Notes);

        return ShoppingListValidationResult.Success(quantity);
    }

    //STOK-172: Add Grocery Items to Shopping List
    public async Task<ShoppingListItemTable> AddShoppingListItemAsync(ShoppingListItemInput input, double parsedQuantity)
    {
        var newItem = CreateItem(input, parsedQuantity);
        await _database.AddShoppingListItemAsync(newItem);
        return newItem;
    }

    //STOK-173: Edit Grocery Items on Shopping List
    public async Task<ShoppingListItemTable> UpdateShoppingListItemAsync(
        ShoppingListItemTable existingItem,
        ShoppingListItemInput input,
        double parsedQuantity)
    {
        var updatedItem = CreateItem(input, parsedQuantity);
        updatedItem.Id = existingItem.Id;
        await _database.UpdateShoppingListItemAsync(updatedItem);

        existingItem.Name = updatedItem.Name;
        existingItem.Quantity = updatedItem.Quantity;
        existingItem.Unit = updatedItem.Unit;
        existingItem.CategoryId = updatedItem.CategoryId;
        existingItem.Category = updatedItem.Category;
        existingItem.Notes = updatedItem.Notes;
        return existingItem;
    }

    private static ShoppingListItemTable CreateItem(ShoppingListItemInput input, double parsedQuantity) => new()
    {
        Name = input.Name.Trim(),
        Quantity = parsedQuantity,
        Unit = input.Unit.Trim(),
        Category = input.Category!,
        Notes = input.Notes.Trim()
    };

    public Task<List<ShoppingListItemTable>> GetShoppingListItemsAsync()
    {
        return _database.GetShoppingListItemsAsync();
    }

    public Task UpdateShoppingListItemCheckedStatusAsync(ShoppingListItemTable item)
    {
        return _database.UpdateShoppingListItemAsync(item);
    }

    public Task DeleteShoppingListItemAsync(int id)
    {
        return _database.DeleteShoppingListItemAsync(id);
    }
}
