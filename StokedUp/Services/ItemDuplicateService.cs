using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services.Interfaces;

namespace StokedUp.Services;

public sealed class ItemDuplicateService(ILocalDatabase database) : IItemDuplicateService
{
    public async Task<IReadOnlyList<StokpileItemTable>> FindMatchingStokpileItemsAsync(
        string name, string? originalName = null, int? excludedStokpileId = null)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            string.Equals(name.Trim(), originalName?.Trim(), StringComparison.OrdinalIgnoreCase))
            return [];

        var matches = await database.FindMatchingStokpileItemsAsync(name);
        // Shopping List IDs are independent and must never exclude a Stokpile row.
        if (excludedStokpileId is int id)
            matches.RemoveAll(item => item.Id == id);

        return matches;
    }
}
