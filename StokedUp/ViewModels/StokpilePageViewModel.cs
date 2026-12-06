using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class StokpilePageViewModel : MainPagesViewModel
{
    private readonly LocalDatabase _database;
    private readonly IDialogService _dialogs;

    // STOK-227, STOK-228, STOK-235:Retain all Stokpile items before filtering and sorting.
    private readonly List<StokpileItemViewModel> _allStokpileItems = [];

    private static readonly CategoryFilter AllCategories = new("All Categories", null);
    private CategoryFilter _selectedCategory = AllCategories;
    private string _selectedSortOption = "Recently Added";

    //grocery items displayed in Stokpile
    public ObservableCollection<StokpileItemViewModel> StokpileItems { get; } = [];

    public ObservableCollection<CategoryFilter> Categories { get; } = [AllCategories];

    public CategoryFilter SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (value != null && SetProperty(ref _selectedCategory, value))
                ApplyFilterAndSort();
        }
    }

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

            if (SelectedCategory.CategoryName != null)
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
    public StokpilePageViewModel(LocalDatabase database, INavigationService navigationService, IDialogService dialogs)
        : base(navigationService)
    {
        _database = database;
        _dialogs = dialogs;

        AddStokpileItemCommand = new Command(async () => await OpenAddStokpileItemPageAsync(),
                                () => !IsBusy);

        EditStokpileItemCommand = new Command<StokpileItemViewModel>(async item => await OpenEditStokpileItemPageAsync(item),
                                    item => !IsBusy && item != null);

        DeleteStokpileItemCommand = new Command<StokpileItemViewModel>(async item => await DeleteStokpileItemAsync(item),
                                    item => !IsBusy && item != null);

        RetryLoadCommand = new Command(async () => await LoadItemsAsync(), () => !IsBusy);
        SearchCommand = new Command(() => ApplyFilterAndSort(), () => !IsBusy);

    }

    protected override void OnIsBusyChanged()
    {
        OnPropertyChanged(nameof(ShowEmptyMessage));
        if (RetryLoadCommand is Command retryCmd) retryCmd.ChangeCanExecute();
        if (AddStokpileItemCommand is Command addCmd) addCmd.ChangeCanExecute();
        if (EditStokpileItemCommand is Command editCmd) editCmd.ChangeCanExecute();
        if (DeleteStokpileItemCommand is Command deleteCmd) deleteCmd.ChangeCanExecute();
        if (SearchCommand is Command searchCmd) searchCmd.ChangeCanExecute();
        if (NavigateCommand is Command navCmd) navCmd.ChangeCanExecute();
    }

    public async Task LoadItemsAsync()
    {
        if (IsBusy)
            return;

        await ExecuteBusyAsync(async () =>
        {
            var categories = await _database.GetCategoriesAsync();
            var items = await _database.GetStokpileItemsAsync();

            LoadCategories(categories);

            // STOK-227, STOK-228: Retain the complete Stokpile collection.
            _allStokpileItems.Clear();

            foreach (var item in items)
            {
                _allStokpileItems.Add(new StokpileItemViewModel(item));
            }

            // STOK-235: Apply filtering and sorting to loaded items.
            ApplyFilterAndSort();
        },
        "Unable to load Stokpile items.");

        LoadErrorMessage = ErrorMessage;
    }

    private void LoadCategories(IEnumerable<string> categories)
    {
        var categoryNames = categories.ToHashSet(StringComparer.Ordinal);

        if (SelectedCategory.CategoryName is string selectedName && !categoryNames.Contains(selectedName))
            SetProperty(ref _selectedCategory, AllCategories, nameof(SelectedCategory));

        for (int i = Categories.Count - 1; i >= 1; i--)
        {
            if (!categoryNames.Contains(Categories[i].Name))
                Categories.RemoveAt(i);
        }

        foreach (var category in categories)
        {
            if (!Categories.Any(existing => existing.CategoryName == category))
                Categories.Add(new CategoryFilter(category, category));
        }
    }

    private void ApplyFilterAndSort()
    {
        // STOK-227, STOK-228: Filter items by the selected category.
        var filteredItems = StokpileFilterService.FilterByCategory(
            _allStokpileItems,
            SelectedCategory.CategoryName,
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

    private async Task DeleteStokpileItemAsync(StokpileItemViewModel? itemViewModel)
    {
        if (itemViewModel == null)
            return;

        await ExecuteBusyAsync(
            async () =>
            {
                StokpileItemTable item = itemViewModel.Item;

                // Confirm deletion.
                bool confirm = await _dialogs.ConfirmAsync(
                    "Delete Stokpile Item",
                    $"Are you sure you want to delete {item.Name} from your Stokpile?",
                    "Delete",
                    "Cancel");

                if (!confirm)
                    return;

                //delete from database
                await _database.DeleteStokpileItemAsync(item.Id);

                // STOK-227, STOK-228, STOK-235: Keep the complete collection synchronized after deleting an item.
                _allStokpileItems.Remove(itemViewModel);
                ApplyFilterAndSort();

                await _dialogs.AlertAsync(
                    "Deleted",
                    "Grocery item removed from your Stokpile.");
            },
            "Unable to delete grocery item.");
    }

}
