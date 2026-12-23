namespace StokedUp.Services;

public sealed record ShoppingListValidationResult(
    bool IsValid,
    string ErrorMessage,
    double ParsedQuantity,
    ShoppingListValidationField ErrorField = ShoppingListValidationField.None)
{
    public static ShoppingListValidationResult Success(double quantity)
        => new(true, string.Empty, quantity);

    public static ShoppingListValidationResult Fail(
        string errorMessage,
        ShoppingListValidationField errorField = ShoppingListValidationField.None)
        => new(false, errorMessage, 0, errorField);
}
