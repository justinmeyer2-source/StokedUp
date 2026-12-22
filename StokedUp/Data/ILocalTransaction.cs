using StokedUp.Models;

namespace StokedUp.Data;

public interface ILocalTransaction
{
    StokpileItemTable? FindStokpileItem(int id);
    bool ShoppingListNameExists(string name);
    List<ShoppingListItemTable> GetCheckedShoppingListItems();
    Dictionary<int, DateTime> GetCategoryExpirations();
    bool InsertShoppingListItem(ShoppingListItemTable item);
    bool InsertStokpileItem(StokpileItemTable item);
    bool DeleteShoppingListItem(int id);
    bool DeleteStokpileItem(int id);
    bool CategoryIsReferenced(int id);
    bool DeleteCategory(int id);
    List<int> GetOrderedCategoryIds();
    void SetCategoryOrder(int id, int order);
}
