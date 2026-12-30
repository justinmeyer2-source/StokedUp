using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class StokpilePageViewModel : MainPagesViewModel
{
    private readonly IStokpileItemService _stokpileItemService;
    private readonly ICategoryService _categoryService;
    private readonly IItemTransferService _itemTransferService;
    private readonly IExpirationAlertService _expirationAlertService;
    private readonly IDialogService _dialogs;

    // STOK-227, STOK-228, STOK-235: Retain all Stokpile items before filtering and sorting.
    private readonly List<StokpileItemViewModel> _allStokpileItems = [];

    // STOK-226: Store the currently selected category.
    private string? _selectedCategory;
    private string _selectedSortOption = "Recently Added";

    //grocery items displayed in Stokpile
    public ObservableCollection<StokpileItemViewModel> StokpileItems { get; } = [];

    //// STOK-225: Store predefined categories for filtering.
    public ObservableCollection<CategoryFilter> Categories { get; } = [];

    //show message in empty space if Stokpile is empty
    public bool IsStokpileEmpty => StokpileItems.Count == 0;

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

    public bool ShowEmptyMessage => IsStokpileEmpty && !HasLoadError && !IsBusy;

    //displays different message depending on empty Stokpile or no filter found
    public string EmptyMessage
    {
        get
        {
            if (_allStokpileItems.Count == 0)
                return "Your Stokpile is empty!";

            if (_selectedCategory != null)
                return "No items found in this category.";

            return "No items found.";
        }
    }

    public List<string> SortOptions { get; } =
    [
        "Recently Added",
        "Name (A–Z)",
        "Name (Z–A)",
        "Expiration (Soonest)",
        "Expiration (Latest)"
    ];

    public string SelectedSortOption
    {
        get => _selectedSortOption;
        set
        {
            // STOK-235: Refresh items when the sorting option changes.
            if (value != null && SetProperty(ref _selectedSortOption, value))
            {
                ApplyFilterAndSort();
            }
        }
    }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilterAndSort();
            }
        }
    }


    // STOK-226: Handle category selection from the UI.
    public ICommand ToggleCategoryCommand { get; }

    // STOK-188: Handle adding Stokpile item from the UI
    public ICommand AddStokpileItemCommand { get; }

    // STOK-320: Handle editing Stokpile item from the UI
    public ICommand EditStokpileItemCommand { get; }

    // STOK-199: Handle deleting Stokpile item from the UI
    public ICommand DeleteStokpileItemCommand { get; }

    public ICommand RetryLoadCommand { get; }

    // STOK-220: Handle searching and comparing to existing stokpile items from the UI
    public ICommand SearchCommand { get; }

    // Existing database service.
    public StokpilePageViewModel(IStokpileItemService stokpileItemService, ICategoryService categoryService,
                                    IItemTransferService itemTransferService, 
                                    IExpirationAlertService expirationAlertService,
                                    INavigationService navigationService,
                                    IDialogService dialogs)
                                    : base(navigationService)
    {
        _stokpileItemService = stokpileItemService;
        _categoryService = categoryService;
        _itemTransferService = itemTransferService;
        _expirationAlertService = expirationAlertService;
        _dialogs = dialogs;

        AddStokpileItemCommand = new Command(async () => await OpenAddStokpileItemPageAsync(),
                                () => !IsBusy);

        ToggleCategoryCommand = new Command<CategoryFilter>(ToggleCategory, category => !IsBusy && category != null);

        EditStokpileItemCommand = new Command<StokpileItemViewModel>(async item => await OpenEditStokpileItemPageAsync(item),
                                    item => !IsBusy && item != null);

        DeleteStokpileItemCommand = new Command<StokpileItemViewModel>(async item => await DeleteStokpileItemAsync(item),
                                    item => !IsBusy && item != null);

        RetryLoadCommand = new Command(async () => await LoadStokpileItemsAsync(), () => !IsBusy);

        SearchCommand = new Command(() => ApplyFilterAndSort(), () => !IsBusy);

    }

    protected override void OnIsBusyChanged()
    {
        OnPropertyChanged(nameof(ShowEmptyMessage));
        if (RetryLoadCommand is Command retryCmd) retryCmd.ChangeCanExecute();
        if (AddStokpileItemCommand is Command addCmd) addCmd.ChangeCanExecute();
        if (EditStokpileItemCommand is Command editCmd) editCmd.ChangeCanExecute();
        if (DeleteStokpileItemCommand is Command deleteCmd) deleteCmd.ChangeCanExecute();
        if (ToggleCategoryCommand is Command toggleCmd) toggleCmd.ChangeCanExecute();
        if (SearchCommand is Command searchCmd) searchCmd.ChangeCanExecute();
        if (NavigateCommand is Command navCmd) navCmd.ChangeCanExecute();
    }

    public async Task LoadStokpileItemsAsync()
    {
        if (IsBusy)
            return;

        await ExecuteBusyAsync(async () =>
        {
            var categories = await _categoryService.GetCategoryNamesAsync();
            var items = await _stokpileItemService.GetStokpileItemsAsync();
            var expirationStatuses = await _expirationAlertService.GetExpirationStatusesAsync(items);

            LoadCategories(categories);

            // STOK-227, STOK-228: Retain the complete Stokpile collection.
            _allStokpileItems.Clear();

            foreach (var item in items)
            {
                expirationStatuses.TryGetValue(item.Id, out var expirationStatus);
                _allStokpileItems.Add(new StokpileItemViewModel(item, expirationStatus));
            }

            // STOK-235: Apply filtering and sorting to loaded items.
            ApplyFilterAndSort();
        },
        "Unable to load Stokpile items.");

        LoadErrorMessage = ErrorMessage;
    }

    // STOK-225: Load available categories from database.
    private void LoadCategories(IEnumerable<string> categories)
    {
        var categoryNames = categories.ToList();

        //remove categories that no longer exist in database
        for (int i = Categories.Count - 1; i >= 0; i--)
        {
            if (!categoryNames.Contains(Categories[i].Name))
                Categories.RemoveAt(i);
        }

        // Rebuild the collection in the database's saved order.
        var orderedCategories = categoryNames.Select(name => Categories.FirstOrDefault(
                existing => existing.Name == name) ?? new CategoryFilter
                {
                    Name = name,
                    IsSelected = name == _selectedCategory
                })
            .ToList();

        Categories.Clear();

        //add categories that are not already displayed
        foreach (var category in orderedCategories)
        {
            category.IsSelected = category.Name == _selectedCategory;
            Categories.Add(category);
        }
    }

    // STOK-226: Identify and update the selected category.
    private void ToggleCategory(CategoryFilter? category)
    {
        if (category == null || IsBusy)
            return;

        // STOK-228: Clear the selection when tapped again.
        _selectedCategory = category.IsSelected
                ? null
                : category.Name;

        // Update the visual selection of every category.
        foreach (CategoryFilter availableCategory in Categories)
        {
            availableCategory.IsSelected =
                availableCategory.Name == _selectedCategory;
        }

        // STOK-227, STOK-228: Refresh items after changing the category.
        ApplyFilterAndSort();
    }

    private void ApplyFilterAndSort()
    {
        // STOK-227, STOK-228: Filter items by the selected category.
        var filteredItems = StokpileFilterService.FilterByCategory(
            _allStokpileItems,
            _selectedCategory,
            item => item.Item.Category);

        filteredItems = StokpileFilterService.FilterByName(
            filteredItems,
            SearchText,
            item => item.Item.Name);

        // STOK-232, STOK-233, STOK-234, STOK-376: Apply the selected sorting option.
        var sortedItems = _selectedSortOption switch
        {
            "Recently Added" => StokpileSortService.SortByRecentlyAdded(
                filteredItems, item => item.Item.DateAdded, item => item.Item.Id),

            "Name (A–Z)" => StokpileSortService.SortByName(
                filteredItems, item => item.Item.Name, true),

            "Name (Z–A)" => StokpileSortService.SortByName(
                filteredItems, item => item.Item.Name, false),

            "Expiration (Soonest)" => StokpileSortService.SortByExpirationDate(
                filteredItems, item => item.Item.ExpirationDate, true),

            "Expiration (Latest)" => StokpileSortService.SortByExpirationDate(
                filteredItems, item => item.Item.ExpirationDate, false),

            _ => filteredItems
        };

        // STOK-235: Update the displayed Stokpile items.
        StokpileItems.Clear();

        foreach (var item in sortedItems)
        {
            StokpileItems.Add(item);
        }

        OnPropertyChanged(nameof(IsStokpileEmpty));
        OnPropertyChanged(nameof(ShowEmptyMessage));
        OnPropertyChanged(nameof(EmptyMessage));
    }

    private async Task OpenAddStokpileItemPageAsync()
    {
        await ExecuteBusyAsync(async () =>
        {
            await NavigationService.PushAddEditStokpileItemPageAsync();
        },
        "Unable to open Add Stokpile Item page."); //null value means item being added
    }

    private async Task OpenEditStokpileItemPageAsync(StokpileItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        await ExecuteBusyAsync(async () =>
        {
            await NavigationService.PushAddEditStokpileItemPageAsync(itemViewModel.Item);
        },
        "Unable to open Edit Stokpile Item page."); //existing value means item has data and is being edited
    }

    private async Task DeleteStokpileItemAsync(
        StokpileItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        await ExecuteBusyAsync(
            async () =>
            {
                // STOK-326: Identify the Stokpile item selected for deletion.
                StokpileItemTable item = itemViewModel.Item;

                // Confirm deletion.
                bool confirm = await _dialogs.ConfirmAsync(
                    "Delete Stokpile Item",
                    $"Are you sure you want to delete {item.Name} from your Stokpile?",
                    "Delete",
                    "Cancel");

                if (!confirm)
                    return;

                // STOK-327: Ask whether to move the item to the Shopping List.
                bool moveToShoppingList = await _dialogs.ConfirmAsync(
                    "Move to Shopping List?",
                    $"Would you like to add {item.Name} to your Shopping List before removing it from your Stokpile?",
                    "Yes",
                    "No");

                bool itemTransferred = false;

                if (moveToShoppingList)
                {
                    // STOK-328, STOK-329, STOK-331:
                    // Transfer the item without creating duplicates.
                    itemTransferred = await _itemTransferService
                        .MoveStokpileItemToShoppingListAsync(item.Id);
                }
                else
                {
                    // Delete without transferring.
                    await _stokpileItemService.DeleteStokpileItemAsync(item.Id);
                }

                await _expirationAlertService.CheckRemindersAsync(CancellationToken.None);

                // STOK-227, STOK-228, STOK-235, STOK-332:
                // Keep the complete collection synchronized.
                _allStokpileItems.Remove(itemViewModel);
                ApplyFilterAndSort();

                if (moveToShoppingList && itemTransferred)
                {
                    await _dialogs.ShowSuccessAsync(
                        $"{item.Name} was moved to your Shopping List.");
                }
                else if (moveToShoppingList)
                {
                    // STOK-331: Inform the user that the item already exists.
                    await _dialogs.AlertAsync(
                        "Item Already Exists",
                        $"{item.Name} is already on your Shopping List. " +
                        "The existing Shopping List item was kept, and the item was removed from your Stokpile.");
                }
                else
                {
                    // Display a temporary success notification.
                    await _dialogs.ShowSuccessAsync(
                        $"{item.Name} was removed from your Stokpile.");
                }
            },
            "Unable to delete or transfer grocery item.");
    }
}
