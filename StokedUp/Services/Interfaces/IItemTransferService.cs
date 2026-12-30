namespace StokedUp.Services.Interfaces;

public interface IItemTransferService
{
    Task<bool> MoveStokpileItemToShoppingListAsync(int id);
    Task<List<int>> MoveCheckedShoppingListItemsToStokpileAsync();
}
