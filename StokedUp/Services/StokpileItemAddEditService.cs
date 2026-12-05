using StokedUp.Data;
using StokedUp.Models;

namespace StokedUp.Services;

public sealed record StokpileItemInput(
    string Name,
    string QuantityText,
    string Unit,
    string? Category,
    DateTime ExpirationDate,
    string Notes,
    IReadOnlyCollection<string> AllowedCategories);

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

public interface IStokpileItemService
{
    StokpileValidationResult Validate(StokpileItemInput input, DateTime? today = null);
    Task<StokpileItemTable> AddStokpileItemAsync(StokpileItemInput input, double parsedQuantity);
    Task<StokpileItemTable> UpdateStokpileItemAsync(StokpileItemTable existingItem, StokpileItemInput input, double parsedQuantity);
}

public class StokpileItemService : IStokpileItemService
{
    private readonly LocalDatabase _database;


    public StokpileItemService(LocalDatabase database)
    {
        _database = database;
    }

    public StokpileValidationResult Validate(StokpileItemInput input, DateTime? today = null)
    {
        DateTime referenceToday = (today ?? DateTime.Today).Date;
        string trimmedName = input.Name?.Trim() ?? string.Empty;
        string trimmedUnit = (input.Unit ?? string.Empty).Trim();
        string notes = input.Notes ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedName))
            return StokpileValidationResult.Fail(
                "Please enter an item name.",
                StokpileValidationField.Name);

        if (trimmedName.Length > 100)
            return StokpileValidationResult.Fail(
                "Item name cannot exceed 100 characters.",
                StokpileValidationField.Name);

        if (!double.TryParse(input.QuantityText, out double quantity) ||
            double.IsNaN(quantity) ||
            double.IsInfinity(quantity) ||
            quantity <= 0)
        {
            return StokpileValidationResult.Fail(
                "Quantity must be a valid number greater than 0.",
                StokpileValidationField.Quantity);
        }

        if (trimmedUnit.Any(c => !char.IsLetter(c) && c != '.' && c != '/' && c != ',' && c != ' '))
            return StokpileValidationResult.Fail(
                "Unit can only contain letters, periods, commas, and slashes.",
                StokpileValidationField.Unit);

        if (string.IsNullOrWhiteSpace(input.Category) ||
            !input.AllowedCategories.Contains(input.Category))
        {
            return StokpileValidationResult.Fail(
                "Please select a valid category.",
                StokpileValidationField.Category);
        }

        if (input.ExpirationDate.Date < referenceToday)
            return StokpileValidationResult.Fail(
                "Expiration date cannot be in the past.",
                StokpileValidationField.ExpirationDate);

        if (notes.Trim().Length > 500)
            return StokpileValidationResult.Fail(
                "Notes cannot exceed 500 characters.",
                StokpileValidationField.Notes);

        return StokpileValidationResult.Success(quantity);
    }

    public async Task<StokpileItemTable> AddStokpileItemAsync(StokpileItemInput input, double parsedQuantity)
    {
        var newItem = new StokpileItemTable
        {
            Name = input.Name.Trim(),
            Quantity = parsedQuantity,
            Unit = input.Unit.Trim(),
            Category = input.Category!,
            ExpirationDate = input.ExpirationDate,
            Notes = input.Notes.Trim()
        };

        await _database.AddStokpileItemAsync(newItem);
        return newItem;
    }

    public async Task<StokpileItemTable> UpdateStokpileItemAsync(
        StokpileItemTable existingItem,
        StokpileItemInput input,
        double parsedQuantity)
    {
        existingItem.Name = input.Name.Trim();
        existingItem.Quantity = parsedQuantity;
        existingItem.Unit = input.Unit.Trim();
        existingItem.Category = input.Category!;
        existingItem.ExpirationDate = input.ExpirationDate;
        existingItem.Notes = input.Notes.Trim();

        await _database.UpdateStokpileItemAsync(existingItem);
        return existingItem;
    }
}
