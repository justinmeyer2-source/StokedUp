using StokedUp.Constants;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Views;
using StokedUp.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.ObjectModel;

namespace StokedUp.ViewModels
{
    public class StokpileViewModel : MainPagesViewModel
    {
        private readonly LocalDatabase _database;
        private List<StokpileItemTable> _allStokpileItems = [];
        public bool IsStokpileEmpty => _allStokpileItems.Count == 0;
        private string? _selectedCategory;

        //grocery items displayed in Stokpile
        public ObservableCollection<StokpileItemViewModel> StokpileItems { get; } = [];

        //predefined categories
        public ObservableCollection<CategoryFilter> Categories { get; } = [];


        //commands
        public Command AddStokpileItemCommand { get; }
        public Command<StokpileItemViewModel> DeleteStokpileItemCommand { get; }
        public Command<CategoryFilter> ToggleCategoryCommand { get; }

        //receive database service and service provider
        public StokpileViewModel(LocalDatabase localDatabase, INavigationService navigationService)
                                    : base(navigationService)
        {
            _database = localDatabase;

            //initialize predefined categories
            foreach (string category in GroceryCategories.Categories)
            {
                Categories.Add(new CategoryFilter
                {
                    Type = category
                });
            }

            //navigate to Add Stokpile Item page
            AddStokpileItemCommand = new Command(async () =>
                                    await OpenAddStokpileItemPageAsync(), () => !IsBusy);

            ToggleCategoryCommand = new Command<CategoryFilter>(ToggleCategory,
                                                    category => !IsBusy && category != null);

            DeleteStokpileItemCommand = new Command<StokpileItemViewModel>(
                async item => await DeleteItemAsync(item),
                item => !IsBusy && item != null);
        }

        //update command availability when busy state changes
        protected override void OnIsBusyChanged()
        {
            AddStokpileItemCommand.ChangeCanExecute();
            DeleteStokpileItemCommand.ChangeCanExecute();
            ToggleCategoryCommand.ChangeCanExecute();
        }

        //open Add Stokpile Item page
        private async Task OpenAddStokpileItemPageAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                await NavigationService.PushAddStokpileItemPageAsync();
            },
            "Unable to open Add Stokpile Item page.");
        }

        //Load all Stokpile items from SQLite
        public async Task LoadStokpileAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                _allStokpileItems = await _database.GetStokpileItemsAsync();

                OnPropertyChanged(nameof(IsStokpileEmpty));

                ApplyCategoryFilter();
            },
            "Unable to load Stokpile items.");
        }

        //select or clear a category filter
        private void ToggleCategory(CategoryFilter? category)
        {
            if (category == null || IsBusy)
                return;

            //clear filter if selected category is tapped again
            _selectedCategory = category.IsSelected
                ? null
                : category.Type;

            //update category selection indicators
            foreach (CategoryFilter availableCategory in Categories)
            {
                availableCategory.IsSelected =
                    availableCategory.Type == _selectedCategory;
            }

            ApplyCategoryFilter();
        }

        //display all items or only items matching selected category
        private void ApplyCategoryFilter()
        {
            var filteredItems = StokpileFilterService.FilterByCategory(
                _allStokpileItems,
                _selectedCategory,
                item => item.Category);

            StokpileItems.Clear();

            foreach (var item in filteredItems)
            {
                StokpileItems.Add(new StokpileItemViewModel(item));
            }
        }

        //US-03: Delete grocery items from Stokpile
        private async Task DeleteItemAsync(StokpileItemViewModel? itemViewModel)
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
                    _allStokpileItems.Remove(item);

                    OnPropertyChanged(nameof(IsStokpileEmpty));

                    ApplyCategoryFilter();

                    await ShowConfirmationAsync(
                        "Deleted",
                        "Grocery item removed from your Stokpile.");
                },
                "Unable to delete grocery item.");
        }
    }
}