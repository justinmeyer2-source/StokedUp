using StokedUp.Models;

namespace StokedUp.Services;

public interface INavigationService
{
    Task NavigateToAsync(MainDestination destination);
    Task OpenStokpileEditorAsync(StokpileItemTable? item = null);
    Task OpenShoppingListEditorAsync(ShoppingListItemTable? item = null);
    Task CloseEditorAsync(IItemEditor editor);
}
