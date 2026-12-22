namespace StokedUp.Services;

public sealed record StokpileValidationResult(
    bool IsValid,
    string ErrorMessage,
    double ParsedQuantity,
    StokpileValidationField ErrorField = StokpileValidationField.None)
{
    public static StokpileValidationResult Success(double quantity)
        => new(true, string.Empty, quantity);

    public static StokpileValidationResult Fail(
        string errorMessage,
        StokpileValidationField errorField = StokpileValidationField.None)
        => new(false, errorMessage, 0, errorField);
}
