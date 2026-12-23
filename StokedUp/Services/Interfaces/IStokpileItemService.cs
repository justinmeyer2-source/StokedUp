using StokedUp.Models;

namespace StokedUp.Services;

public interface IStokpileItemService
{
    StokpileValidationResult Validate(StokpileItemInput input, DateTime? today = null);
    Task<StokpileItemTable> AddStokpileItemAsync(StokpileItemInput input, double parsedQuantity);
    Task<StokpileItemTable> UpdateStokpileItemAsync(StokpileItemTable existingItem, StokpileItemInput input, double parsedQuantity);
    Task<List<StokpileItemTable>> GetStokpileItemsAsync();
    Task DeleteStokpileItemAsync(int id);
}
