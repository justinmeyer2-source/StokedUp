using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class ShoppingListPageViewModel : MainPagesViewModel
{
    private readonly IShoppingListItemService _shoppingListItemService;
    private readonly IItemTransferService _itemTransferService;
    private readonly IExpirationAlertService _expirationAlertService;
    private readonly IDialogService _dialogs;

    // Shopping List items displayed in UI
    public ObservableCollection<ShoppingListItemViewModel> ShoppingListItems { get; } = [];

    public bool IsShoppingListEmpty => ShoppingListItems.Count == 0;

    private string _loadErrorMessage = string.Empty;
    public string LoadErrorMessage
    {
        get => _loadErrorMessage;
        private set
        {
            if (SetProperty(ref _loadErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasLoadError));
                OnPropertyChanged(nameof(ShowEmptyMessage));
            }
        }
    }

    public bool HasLoadError => !string.IsNullOrEmpty(LoadErrorMessage);

    public bool ShowEmptyMessage => IsShoppingListEmpty && !HasLoadError && !IsBusy;

    //displays message if Shopping List is empty
    public string EmptyMessage => "Your Shopping List is empty!";


    // STOK-243: Handle adding Shopping List item from the UI
    public ICommand AddShoppingListItemCommand { get; }

    // STOK-251: Handle editing Shopping List item from the UI
    public ICommand EditShoppingListItemCommand { get; }

    // STOK-256: Handle deleting Shopping List item from the UI
    public ICommand DeleteShoppingListItemCommand { get; }

    // STOK-260: Handle checking whether a Shopping List item is checked off
    public ICommand ToggleCheckedCommand { get; }

    // STOK-378: Handle transferring all checked off Shopping List items to the Stokpile
    public ICommand TransferAllCommand { get; }

    public ICommand RetryLoadCommand { get; }

    // Existing database service.
    public ShoppingListPageViewModel(IShoppingListItemService shoppingListItemService,
                                        IItemTransferService itemTransferService,
                                        IExpirationAlertService expirationAlertService,
                                        INavigationService navigationService,
                                        IDialogService dialogs)
                                        : base(navigationService)
    {
        _shoppingListItemService = shoppingListItemService;
        _itemTransferService = itemTransferService;
        _expirationAlertService = expirationAlertService;
        _dialogs = dialogs;

        AddShoppingListItemCommand = new Command(async () => await OpenAddShoppingListItemPageAsync(),
                                () => !IsBusy);

        EditShoppingListItemCommand = new Command<ShoppingListItemViewModel>(async item => await OpenEditShoppingListItemPageAsync(item),
                                    item => !IsBusy && item != null);

        DeleteShoppingListItemCommand = new Command<ShoppingListItemViewModel>(async item => await DeleteShoppingListItemAsync(item),
            item => !IsBusy && item != null);

        ToggleCheckedCommand = new Command<ShoppingListItemViewModel>(async item => await ToggleCheckedAsync(item),
            item => !IsBusy && item != null);

        TransferAllCommand = new Command(async () => await TransferAllAsync(),
            () => !IsBusy);

        RetryLoadCommand = new Command(async () => await LoadShoppingListItemsAsync(),
            () => !IsBusy);
    }

    protected override void OnIsBusyChanged()
    {
        OnPropertyChanged(nameof(ShowEmptyMessage));

        if (AddShoppingListItemCommand is Command add) add.ChangeCanExecute();
        if (EditShoppingListItemCommand is Command edit) edit.ChangeCanExecute();
        if (DeleteShoppingListItemCommand is Command delete) delete.ChangeCanExecute();
        if (ToggleCheckedCommand is Command toggle) toggle.ChangeCanExecute();
        if (TransferAllCommand is Command transfer) transfer.ChangeCanExecute();
        if (RetryLoadCommand is Command retry) retry.ChangeCanExecute();
        if (NavigateCommand is Command nav) nav.ChangeCanExecute();
    }

    public async Task LoadShoppingListItemsAsync()
    {
        if (IsBusy)
            return;

        await ExecuteBusyAsync(async () =>
        {
            var items = await _shoppingListItemService.GetShoppingListItemsAsync();

            ShoppingListItems.Clear();

            foreach (var item in items)
            {
                ShoppingListItems.Add(new ShoppingListItemViewModel(item));
            }

            IfShoppingListChanged();
        },
        "Unable to load Shopping List items.");

        LoadErrorMessage = ErrorMessage;
    }

    private void IfShoppingListChanged()
    {
        OnPropertyChanged(nameof(IsShoppingListEmpty));
        OnPropertyChanged(nameof(ShowEmptyMessage));
    }

    private async Task OpenAddShoppingListItemPageAsync()
    {
        await ExecuteBusyAsync(async () =>
        {
            await NavigationService.PushAddEditShoppingListItemPageAsync();
        },
        "Unable to open Add Shopping List Item page."); //null value means item being added
    }

    private async Task OpenEditShoppingListItemPageAsync(ShoppingListItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        await ExecuteBusyAsync(async () =>
        {
            await NavigationService.PushAddEditShoppingListItemPageAsync(itemViewModel.Item);
        },
        "Unable to open Edit Shopping List Item page."); //existing value means item has data and is being edited
    }

    // STOK-174: Delete Grocery Items from Shopping List
    private async Task DeleteShoppingListItemAsync(ShoppingListItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        await ExecuteBusyAsync(async () =>
        {
            var item = itemViewModel.Item;

            bool confirm = await _dialogs.ConfirmAsync(
                "Delete Item",
                $"Are you sure you want to delete {item.Name} from your Shopping List?",
                "Delete",
                "Cancel");

            if (!confirm)
                return;

            await _shoppingListItemService.DeleteShoppingListItemAsync(item.Id);

            ShoppingListItems.Remove(itemViewModel);
            IfShoppingListChanged();

            // Display a temporary success notification.
            await _dialogs.ShowSuccessAsync(
                $"{item.Name} was removed from your Shopping List.");
        },
        "Unable to delete grocery item.");
    }

    //STOK-262 & STOK-333: Detect when item is checked
    private async Task ToggleCheckedAsync(ShoppingListItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        bool originalValue = itemViewModel.IsChecked;

        await ExecuteBusyAsync(async () =>
        {
            itemViewModel.IsChecked = !originalValue;

            try
            {
                await _shoppingListItemService.UpdateShoppingListItemCheckedStatusAsync(itemViewModel.Item);
            }
            catch
            {
                itemViewModel.IsChecked = originalValue;

                throw;
            }
        },
        "Unable to update item.");
    }

    //STOK-378 & STOK-381: Transfer all checked off items to Stokpile
    internal async Task TransferAllAsync()
    {
        await ExecuteBusyAsync(async () =>
        {
            var checkedItems = ShoppingListItems
                .Where(x => x.Item.IsChecked)
                .ToList();

            if (checkedItems.Count == 0)
            {
                await _dialogs.AlertAsync("Nothing Selected", "There are no checked-off items to transfer.");
                    return;
            }

            bool confirm = await _dialogs.ConfirmAsync(
                "Transfer All",
                $"Transfer {checkedItems.Count} item(s) to your Stokpile?\n\n" +
                 "Default expiration dates will be assigned based on each item's category.\n\n" + 
                 "To change the transferred items' expiration dates, edit the items manually in your Stokpile or " +
                 "change the default category expiration dates in Settings to apply them to all future transfers.",
                "Transfer",
                "Cancel");

            if (!confirm)
                return;

            var transferredIds = await _itemTransferService.MoveCheckedShoppingListItemsToStokpileAsync();
            if (transferredIds.Count == 0)
            {
                await _dialogs.AlertAsync("Nothing Selected", "There are no checked-off items to transfer.");
                    return;
            }

            var transferredIdSet = transferredIds.ToHashSet();
            foreach (var item in ShoppingListItems.Where(item => transferredIdSet.Contains(item.Item.Id)).ToList())
            {
                ShoppingListItems.Remove(item);
            }

            IfShoppingListChanged();

            await _expirationAlertService.CheckRemindersAsync(CancellationToken.None);

            // Display a temporary success notification.
            await _dialogs.ShowSuccessAsync(
                $"Moved {transferredIds.Count} item(s) to your Stokpile.");
        },
        "Unable to transfer items.");

        if (!string.IsNullOrEmpty(ErrorMessage))
            await _dialogs.AlertAsync("Transfer Failed", ErrorMessage);
    }
}
