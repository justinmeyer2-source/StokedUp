using StokedUp.Constants;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System.Collections.ObjectModel;

namespace StokedUp.ViewModels
{
    public class StokpileViewModel : BaseViewModel
    {
        private readonly LocalDatabase _database;
        private List<StokpileItemTable> _allStokpileItems = [];
        private string? _selectedCategory;

        //grocery items displayed in Stokpile
        public ObservableCollection<StokpileItemTable> StokpileItems { get; } = [];
        //predefined categories
        public ObservableCollection<CategoryFilter> Categories { get; } = [];


        //commands
        public Command<StokpileItemTable> DeleteStokpileItemCommand { get; }
        public Command<CategoryFilter> ToggleCategoryCommand { get; }

        //receive database service
        public StokpileViewModel(LocalDatabase localDatabase)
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

            ToggleCategoryCommand = new Command<CategoryFilter>(ToggleCategory);

            DeleteStokpileItemCommand = new Command<StokpileItemTable>(
                async item => await DeleteItemAsync(item),
                item => !IsBusy && item != null);
        }

        //update command availability when busy state changes
        protected override void OnIsBusyChanged()
        {
            DeleteStokpileItemCommand.ChangeCanExecute();
        }

        //Load all Stokpile items from SQLite
        public async Task LoadStokpileAsync()
        {
            if (IsBusy) return;

            try
            {
                IsBusy = true;
                ErrorMessage = string.Empty;

                _allStokpileItems = await _database.GetStokpileItemsAsync();

                //display all items or apply selected category filter
                ApplyCategoryFilter();
            }
            catch (Exception ex)
            {
                ErrorMessage = "Unable to load Stokpile items.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        //select or clear a category filter
        private void ToggleCategory(CategoryFilter? category)
        {
            if (category == null)
                return;

            //clear filter if selected category is tapped again
            _selectedCategory = category.IsSelected
                ? null
                : category.Type;

            //update category selection indicators
            foreach (var availableCategory in Categories)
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
                StokpileItems.Add(item);
            }
        }

        //US-03: Delete grocery items from Stokpile
        private async Task DeleteItemAsync(StokpileItemTable? item)
        {
            if (item == null || IsBusy)
                return;

            try
            {
                IsBusy = true;
                ErrorMessage = string.Empty;

                bool confirm = await Shell.Current.DisplayAlertAsync(
                           "Delete Stokpile Item",
                           $"Are you sure you want to delete {item.Name} from your Stokpile?",
                           "Delete",
                           "Cancel");

                if (!confirm)
                    return;

                await _database.DeleteStokpileItemAsync(item.Id);

                _allStokpileItems.Remove(item);
                ApplyCategoryFilter();

                await Shell.Current.DisplayAlertAsync(
                    "Deleted",
                    "Grocery item removed from your Stokpile.",
                    "OK");
            }
            catch (Exception ex)
            {
                ErrorMessage = "Unable to delete grocery item.";
                System.Diagnostics.Debug.WriteLine(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}