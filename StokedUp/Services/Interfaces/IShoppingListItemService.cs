using StokedUp.Models;

namespace StokedUp.Services.Interfaces;

public interface IShoppingListItemService
{
    ShoppingListValidationResult Validate(ShoppingListItemInput input);

    Task<ShoppingListItemTable> AddShoppingListItemAsync(ShoppingListItemInput input, double parsedQuantity);
    Task<ShoppingListItemTable> UpdateShoppingListItemAsync(ShoppingListItemTable existingItem, ShoppingListItemInput input, double parsedQuantity);
    Task<List<ShoppingListItemTable>> GetShoppingListItemsAsync();
    Task UpdateShoppingListItemCheckedStatusAsync(ShoppingListItemTable item);
    Task DeleteShoppingListItemAsync(int id);
}
