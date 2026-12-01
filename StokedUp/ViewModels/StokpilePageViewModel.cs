using System.Collections.ObjectModel;
using System.Windows.Input;
using StokedUp.Constants;
using StokedUp.Models;
using StokedUp.Data;
using StokedUp.Services;

namespace StokedUp.ViewModels;

public class StokpilePageViewModel : MainPagesViewModel
{
    private readonly LocalDatabase _database;

    //for sorting algorithm
    private List<StokpileItemTable> _allStokpileItems = [];

    // STOK-226: Store the currently selected category.
    private string? _selectedCategory;
    private string _selectedSortOption = "Expiration (Soonest)";


    //placeholder for searching

    //placehodler for selecting sort option


    //grocery items displayed in Stokpile
    public ObservableCollection<StokpileItemTable> StokpileItems { get; } = [];

    //// STOK-225: Store predefined categories for filtering.
    public ObservableCollection<CategoryFilter> Categories { get; } = [];

    //show message in empty space if Stokpile is empty
    public bool IsStokpileEmpty => _allStokpileItems.Count == 0;

    public List<string> SortOptions { get; } =
    [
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
            if (SetProperty(ref _selectedSortOption, value) && value != null) ;

                //ApplyFilterAndSort();
          
        }
    }



    //public string SearchText {search for items logic and ApplyFilterAndSort();}



    // STOK-226: Handle category selection from the UI.
    public ICommand ToggleCategoryCommand { get; }

    // STOK-188: Handle adding Stokpile item from the UI
    public ICommand AddStokpileItemCommand { get; }

    // STOK-320: Handle editing Stokpile item from the UI
    public ICommand EditStokpileItemCommand { get; }

    // STOK-199: Handle deleting Stokpile item from the UI
    public ICommand DeleteStokpileItemCommand { get; }

    // STOK-318: Handle toggling notes from the Stokpile page UI
    public ICommand ToggleNotesCommand { get; }

    // STOK-220: Handle searching and comparing to existing stokpile items from the UI
    public ICommand SearchCommand { get; }

    // Existing database service.
    public StokpilePageViewModel(LocalDatabase database, INavigationService navigationService)
        : base(navigationService)
    {
        _database = database;

        //initialize predefined categories
        foreach (string category in GroceryCategories.Categories)
        {
            Categories.Add(new CategoryFilter
            {
                Type = category
            });
        }

        AddStokpileItemCommand = new Command(async () => await OpenAddStokpileItemPageAsync(),
                                () => !IsBusy);

        ToggleCategoryCommand = new Command<CategoryFilter>(ToggleCategory, category => !IsBusy && category != null);

        EditStokpileItemCommand = new Command<StokpileItemViewModel>(async item => await OpenEditStokpileItemPageAsync(item),
                                    item => !IsBusy && item != null);

        DeleteStokpileItemCommand = new Command<StokpileItemViewModel>(async item => await DeleteStokpileItemAsync(item),
                                    item => !IsBusy && item != null);

        ToggleNotesCommand = new Command<StokpileItemViewModel>(item =>
            {
                if (item != null)
                    item.IsNotesExpanded = !item.IsNotesExpanded;
            });

        //SearchCommand = new Command
            
            //include ApplyFilterAndSort()
    }

    protected override void OnIsBusyChanged()
    {
        if (AddStokpileItemCommand is Command addCmd) addCmd.ChangeCanExecute();
        if (EditStokpileItemCommand is Command editCmd) editCmd.ChangeCanExecute();
        if (DeleteStokpileItemCommand is Command deleteCmd) deleteCmd.ChangeCanExecute();
        if (ToggleCategoryCommand is Command toggleCmd) toggleCmd.ChangeCanExecute();
        if (SearchCommand is Command searchCmd) searchCmd.ChangeCanExecute();
        if (NavigateCommand is Command navCmd) navCmd.ChangeCanExecute();
    }

    public async Task LoadItemsAsync()
    {
        await ExecuteBusyAsync(async () =>
        {
            _allStokpileItems = await _database.GetStokpileItemsAsync();
            OnPropertyChanged(nameof(IsStokpileEmpty));
            //ApplyFilterAndSort();
        },
    "Unable to load Stokpile items.");
    }

    // STOK-225: Load predefined categories from shared constants.
    public void LoadCategories()
    {
        if (Categories.Count > 0)
            return;

        foreach (string category in GroceryCategories.Categories)
        {
            Categories.Add(new CategoryFilter
            {
                Type = category,
                IsSelected = false
            });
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
                : category.Type;

        // Update the visual selection of every category.
        foreach (CategoryFilter availableCategory in Categories)
        {
            availableCategory.IsSelected =
                availableCategory.Type == _selectedCategory;
        }

        //ApplyFilterAndSort();
    }

    private void ApplyFilterAndSort()
    {
        //Put filtering, sorting, and search comparison logic here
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
                bool confirm = await ShowPromptAsync(
                    "Delete Stokpile Item",
                    $"Are you sure you want to delete {item.Name} from your Stokpile?",
                    "Delete",
                    "Cancel");

                if (!confirm)
                    return;

                //delete from database
                await _database.DeleteStokpileItemAsync(item.Id);

                //update displayed items
                _allStokpileItems.RemoveAll(i => i.Id == item.Id);

                OnPropertyChanged(nameof(IsStokpileEmpty));

                //ApplyFilterAndSort();

                await ShowConfirmationAsync(
                    "Deleted",
                    "Grocery item removed from your Stokpile.");
            },
            "Unable to delete grocery item.");
    }


}
