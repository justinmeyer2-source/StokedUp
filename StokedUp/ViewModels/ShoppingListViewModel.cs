using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class ShoppingListViewModel : MainPagesViewModel
{
    private readonly LocalDatabase _database;
    private readonly IDialogService _dialogs;

    //grocery items displayed in Shopping List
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
    

    // STOK-243: Handle adding Shipping List item from the UI
    public ICommand AddShoppingListItemCommand { get; }

    // STOK-251: Handle editing Shipping List item from the UI
    public ICommand EditShoppingListItemCommand { get; }

    // STOK-256: Handle deleting Shipping List item from the UI
    public ICommand DeleteShoppingListItemCommand { get; }

    // STOK-260: Handle checking whether a Shipping List item is checked off
    public ICommand ToggleCheckedCommand { get; }

    // STOK-378: Handle transferring all checked off Shipping List items to the Stokpile
    public ICommand TransferAllCommand { get; }

    public ICommand RetryLoadCommand { get; }

    // Existing database service.
    public ShoppingListViewModel(LocalDatabase database, INavigationService navigationService, IDialogService dialogs)
        : base(navigationService)
    {
        _database = database;
        _dialogs = dialogs;

        AddShoppingListItemCommand = new Command(async () => await OpenAddShoppingListItemPageAsync(),
                                () => !IsBusy);

        EditShoppingListItemCommand = new Command<ShoppingListItemViewModel>(async item => await OpenEditShoppingListItemPageAsync(item),
                                    item => !IsBusy && item != null);

        DeleteShoppingListItemCommand = new Command<ShoppingListItemViewModel>(async item => await DeleteItemAsync(item),
            item => !IsBusy && item != null);

        ToggleCheckedCommand = new Command<ShoppingListItemViewModel>(async item => await ToggleCheckedAsync(item),
            item => !IsBusy && item != null);

        TransferAllCommand = new Command(async () => await TransferAllAsync(),
            () => !IsBusy);

        RetryLoadCommand = new Command(async () => await LoadItemsAsync(),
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

    public async Task LoadItemsAsync()
    {
        if (IsBusy)
            return;

        await ExecuteBusyAsync(async () =>
        {


            //LocalDatabase needs DeleteShoppingListItemAsync method!!!
            //var items = await _database.GetShoppingListItemsAsync();

            ShoppingListItems.Clear();

            //foreach (var item in items)
            {
               // ShoppingListItems.Add(new ShoppingListItemViewModel(item));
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
            //INavigationService needs PushAddEditShoppingListItemPageAsync method!!!
            //await NavigationService.PushAddEditShoppingListItemPageAsync();
        },
        "Unable to open Add Shopping List Item page."); //null value means item being added
    }

    private async Task OpenEditShoppingListItemPageAsync(ShoppingListItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        await ExecuteBusyAsync(async () =>
        {
            //INavigationService needs PushAddEditShoppingListItemPageAsync method!!!
            //await NavigationService.PushAddEditShoppingListItemPageAsync(itemViewModel.Item);
        },
        "Unable to open Edit Shopping List Item page."); //existing value means item has data and is being edited
    }

    private async Task DeleteItemAsync(ShoppingListItemViewModel? itemViewModel)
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

            //LocalDatabase needs DeleteShoppingListItemAsync method!!!
            //await _database.DeleteShoppingListItemAsync(item.Id);

            ShoppingListItems.Remove(itemViewModel);
            IfShoppingListChanged();

            await _dialogs.AlertAsync("Deleted", "Grocery item removed from your Shopping List.");
        },
        "Unable to delete grocery item.");
    }

    private async Task ToggleCheckedAsync(ShoppingListItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        await ExecuteBusyAsync(async () =>
        {
            itemViewModel.Item.IsChecked = !itemViewModel.Item.IsChecked;

            //LocalDatabase needs UpdateShoppingListItemAsync method!!!
            //await _database.UpdateShoppingListItemAsync(itemViewModel.Item);
        },
        "Unable to update item.");
    }

    private async Task TransferAllAsync()
    {
        await ExecuteBusyAsync(async () =>
        {
            var checkedItems = ShoppingListItems
                .Where(x => x.Item.IsChecked)
                .ToList();

            if (checkedItems.Count == 0)
            {
                await _dialogs.AlertAsync("Nothing Selected", "Check the items you want to transfer first.");
                return;
            }

            bool confirm = await _dialogs.ConfirmAsync(
                "Transfer All",
                $"Transfer {checkedItems.Count} item(s) to your Stokpile? Keep in mind that " +
                            $"default expirations will be set for each item based on the category you selected" +
                            $"and you will have to change them manually in the Stokpile.",
                "Transfer",
                "Cancel");

            if (!confirm)
                return;

            // TO DO: Implement actual transfer logic in LocalDatabase
            // (create Stokpile items + delete from Shopping List)

            await _dialogs.AlertAsync("Transferred", "Selected items were moved to your Stokpile.");
            await LoadItemsAsync();
        },
        "Unable to transfer items.");
    }
}
