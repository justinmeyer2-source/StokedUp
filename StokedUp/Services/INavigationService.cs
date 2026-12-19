using StokedUp.Models;
using StokedUp.ViewModels;

namespace StokedUp.Services;

public interface INavigationService
{
    Task NavigateToAsync(string pageName);
    Task PushAsync(Page page);
    Task PushAddEditStokpileItemPageAsync(StokpileItemTable? stokpileItemToEdit = null);
    Task PopAddEditStokpileItemPageAsync(AddEditStokpileItemPageViewModel viewModel);
    Task PushAddEditShoppingListItemPageAsync(ShoppingListItemTable? shoppingListItemToEdit = null);
    Task PopAddEditShoppingListItemPageAsync(AddEditShoppingListItemPageViewModel viewModel);
}
