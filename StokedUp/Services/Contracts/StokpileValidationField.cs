namespace StokedUp.Services;

// Identify the field responsible for a validation error.
public enum StokpileValidationField
{
    None,
    Name,
    Quantity,
    Unit,
    Category,
    ExpirationDate,
    Notes
}
