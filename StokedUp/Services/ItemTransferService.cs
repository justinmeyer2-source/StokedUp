using StokedUp.Data;

namespace StokedUp.Services;

public interface IItemTransferService
{
    Task<bool> MoveStokpileItemToShoppingListAsync(int id);
    Task<List<int>> MoveCheckedShoppingListItemsToStokpileAsync();
}

public sealed class ItemTransferService : IItemTransferService
{
    private readonly LocalDatabase _database;

    public ItemTransferService(LocalDatabase database)
    {
        _database = database;
    }

    // Transfer Stokpile item to the Shopping List.
    public Task<bool> MoveStokpileItemToShoppingListAsync(int id)
    {
        return _database.MoveStokpileItemToShoppingListAsync(id);
    }

    // Transfer all checked-off Shopping List items to Stokpile.
    public Task<List<int>> MoveCheckedShoppingListItemsToStokpileAsync()
    {
        return _database.MoveCheckedShoppingListItemsToStokpileAsync();
    }
}