namespace StokedUp.Services;

public sealed record StokpileItemInput(
    string Name,
    string QuantityText,
    string Unit,
    string? Category,
    DateTime ExpirationDate,
    string Notes,
    IReadOnlyCollection<string> AllowedCategories);
