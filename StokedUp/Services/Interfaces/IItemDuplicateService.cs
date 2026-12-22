using StokedUp.Models;

namespace StokedUp.Services;

public interface IItemDuplicateService
{
    Task<IReadOnlyList<StokpileItemTable>> FindMatchingStokpileItemsAsync(
        string name, string? originalName = null, int? excludedStokpileId = null);
}
