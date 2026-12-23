namespace StokedUp.Services;

public sealed record ShoppingListItemInput(
    string Name,
    string QuantityText,
    string Unit,
    string? Category,
    string Notes,
    IReadOnlyCollection<string> AllowedCategories);
