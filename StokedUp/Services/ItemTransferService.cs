using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services.Interfaces;

namespace StokedUp.Services;

public sealed class ItemTransferService : IItemTransferService
{
    private readonly ILocalDatabase _database;

    public ItemTransferService(ILocalDatabase database)
    {
        _database = database;
    }

    // Transfer Stokpile item to the Shopping List.
    public Task<bool> MoveStokpileItemToShoppingListAsync(int id)
    {
        return _database.RunInTransactionAsync(tx =>
        {
            var item = tx.FindStokpileItem(id)
                ?? throw new KeyNotFoundException($"Stokpile item {id} no longer exists.");

            // Keep an existing Shopping List entry unchanged, even when its quantity differs.
            bool addToList = !tx.ShoppingListNameExists(item.Name);
            if (addToList)
            {
                var destination = new ShoppingListItemTable
                {
                    Name = item.Name,
                    Quantity = item.Quantity,
                    Unit = item.Unit,
                    CategoryId = item.CategoryId,
                    Notes = item.Notes,
                    IsChecked = false
                };
                if (!tx.InsertShoppingListItem(destination))
                    throw new InvalidOperationException($"Stokpile item {id} could not be moved.");
            }

            if (!tx.DeleteStokpileItem(id))
                throw new KeyNotFoundException($"Stokpile item {id} could not be deleted.");

            return addToList;
        });
    }

    // Transfer all checked-off Shopping List items to Stokpile.
    public Task<List<int>> MoveCheckedShoppingListItemsToStokpileAsync()
    {
        return _database.RunInTransactionAsync(tx =>
        {
            var items = tx.GetCheckedShoppingListItems();
            var transferredIds = new List<int>(items.Count);
            if (items.Count == 0)
                return transferredIds;

            var expirations = tx.GetCategoryExpirationDays();
            foreach (var item in items)
            {
                var destination = new StokpileItemTable
                {
                    Name = item.Name,
                    Quantity = item.Quantity,
                    Unit = item.Unit,
                    CategoryId = item.CategoryId,
                    Notes = item.Notes,
                    ExpirationDate = DateTime.Today.AddDays(expirations[item.CategoryId])
                };

                if (!tx.InsertStokpileItem(destination) || !tx.DeleteShoppingListItem(item.Id))
                    throw new InvalidOperationException($"Shopping List item {item.Id} could not be moved.");

                transferredIds.Add(item.Id);
            }

            return transferredIds;
        });
    }
}
