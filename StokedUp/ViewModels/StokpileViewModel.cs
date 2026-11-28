using StokedUp.Data;
using StokedUp.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace StokedUp.ViewModels
{
    public class StokpileViewModel : BaseViewModel
    {
        private readonly LocalDatabase _database;

        //grocery items displayed in Stokpile
        public ObservableCollection<StokpileItemTable> StokpileItems { get; } = [];

        //commands
        public Command<StokpileItemTable> DeleteItemCommand { get; }

        //receive database service
        public StokpileViewModel(LocalDatabase localDatabase)
        {
            _database = localDatabase;

            DeleteItemCommand = new Command<StokpileItemTable>(
                async (item) => await DeleteItemAsync(item),
                item => !IsBusy && item != null);
        }

        //Load existing Stokpile items from SQLite
        public async Task LoadStokpileAsync()
        {
            if (IsBusy) return;

            try
            {
                IsBusy = true;
                ErrorMessage = string.Empty;

                await UpdateStokpileAsync();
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

        //retrieve Stokpile items from SQLite and update Stokpile UI
        private async Task UpdateStokpileAsync()
        {
            var items = await _database.GetStokpileItemsAsync();

            StokpileItems.Clear();

            foreach (var item in items)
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

                StokpileItems.Remove(item);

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