using Android.Net;
using Android.Webkit;
using SQLite;
using AppConstants = StokedUp.Constants.Constants;
using StokedUp.Models;
using StokedUp.Constants;

namespace StokedUp.Data
{
    public class LocalDatabase
    {
        private SQLiteAsyncConnection? _database;

        private readonly SemaphoreSlim _initializationLock = new(1, 1);

        //initialize database and create tables
        private async Task InitializeAsync()
        {
            if (_database != null)
                return;

            await _initializationLock.WaitAsync();

            try
            {
                if (_database != null)
                    return;

                //create SQLite connection
                var connection = new SQLiteAsyncConnection(
                    AppConstants.DatabasePath,
                    AppConstants.Flags);

                await connection.CreateTableAsync<StokpileItemTable>();

                _database = connection;
            }
            finally
            {
                _initializationLock.Release();
            }
        }

        //retrieve all grocery items from Stokpile
        public async Task<List<StokpileItemTable>> GetStokpileItemsAsync()
        {
            await InitializeAsync();
            return await _database!.Table<StokpileItemTable>()
                .ToListAsync();
        }

        //US-01: Add Grocery Items to Stokpile
        public async Task AddStokpileItemAsync(StokpileItemTable item)
        {
            await InitializeAsync();
            await _database!.InsertAsync(item);
        }

        //US-03: Delete Grocery Items from Stokpile
        public async Task DeleteStokpileItemAsync(int id)
        {
            await InitializeAsync();
            await _database!.DeleteAsync<StokpileItemTable>(id);
        }


        //STOK-164: Update Existing Stokpile Item
        public async Task UpdateStokpileItemAsync(StokpileItemTable item)
        {
            await InitializeAsync();
            await _database!.UpdateAsync(item);
        }

        //STOK-226: Retrieve Categories
        public async Task<List<string>> GetCategoriesAsync()
        {
            return new List<string>(GroceryCategories.Categories);
        }
    }
}