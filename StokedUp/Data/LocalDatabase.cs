using System;
using SQLite;
using StokedUp.Models;

namespace StokedUp.Data
{
    public class LocalDatabase
    {
        private readonly string _databasePath;
        private readonly SQLiteOpenFlags _flags;
        private SQLiteAsyncConnection? _database;
        private readonly SemaphoreSlim _initializationLock = new(1, 1);


        public LocalDatabase(string databasePath, SQLiteOpenFlags flags =
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

            _databasePath = databasePath;
            _flags = flags;
        }

        // Default categories inserted when database initializes
        private static readonly string[] DefaultCategories =
        [
            "Fresh Produce",
            "Dairy",
            "Meat",
            "Canned",
            "Frozen",
            "Drink",
            "Grain",
            "Sweets",
            "Oil",
            "Nut",
            "Condiment",
            "Miscellaneous"
        ];

        // Initialize database and create tables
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
                    _databasePath, _flags);

                await connection.ExecuteAsync("PRAGMA foreign_keys = ON");
                await connection.RunInTransactionAsync(InitializeSchema);

                _database = connection;
            }
            finally
            {
                _initializationLock.Release();
            }
        }

        // Create database tables and insert default data
        private static void InitializeSchema(SQLiteConnection connection)
        {
            // Categories Table
            connection.Execute("""
                  CREATE TABLE IF NOT EXISTS Categories (
                       Id INTEGER PRIMARY KEY AUTOINCREMENT,
                       Name TEXT NOT NULL,
                       NameKey TEXT NOT NULL UNIQUE
                  )
                  """);


            // Stokpile Items Table
            connection.Execute("""
                   CREATE TABLE IF NOT EXISTS StokpileItems (
                       Id INTEGER PRIMARY KEY AUTOINCREMENT,
                       Name TEXT NOT NULL,
                       Quantity REAL NOT NULL,
                       Unit TEXT,
                       CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE RESTRICT,
                       ExpirationDate INTEGER,
                       Notes TEXT,
                       DateAdded INTEGER NOT NULL
                   )
                   """);

            connection.Execute("""
                   CREATE INDEX IF NOT EXISTS IX_StokpileItems_CategoryId
                   ON StokpileItems(CategoryId)
                   """);

            // Shopping List Items Table
            connection.Execute("""
                   CREATE TABLE IF NOT EXISTS ShoppingListItems (
                       Id INTEGER PRIMARY KEY AUTOINCREMENT,
                       Name TEXT NOT NULL,
                       Quantity REAL NOT NULL,
                       Unit TEXT,
                       CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE RESTRICT,
                       IsChecked INTEGER NOT NULL DEFAULT 0
                   )
                   """);

            connection.Execute("""
                    CREATE INDEX IF NOT EXISTS IX_ShoppingListItems_CategoryId
                    ON ShoppingListItems(CategoryId)
                    """);

            // Notifications Table
            connection.Execute("""
                    CREATE TABLE IF NOT EXISTS Notifications (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Title TEXT NOT NULL,
                        Message TEXT NOT NULL,
                        NotificationType TEXT NOT NULL,
                        DateCreated INTEGER NOT NULL,
                        IsRead INTEGER NOT NULL DEFAULT 0,
                        RelatedItemId INTEGER
                    )
                    """);

            // App Settings Table
            connection.Execute("""
                    CREATE TABLE IF NOT EXISTS AppSettings (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        SettingKey TEXT NOT NULL UNIQUE,
                        SettingValue TEXT NOT NULL
                    )
                    """);

            // Insert default categories
            foreach (var name in DefaultCategories)
                GetOrCreateCategory(connection, name);

            // Insert default app settings
            var defaultSettings = new Dictionary<string, string>
            {
                ["ExpirationAlertsEnabled"] = "true",
                ["ExpirationAlertDaysBefore"] = "5",
            };

            foreach (var setting in defaultSettings)
            {
                connection.Execute("""
                        INSERT OR IGNORE INTO AppSettings (SettingKey, SettingValue)
                        VALUES (?, ?)
                        """, setting.Key, setting.Value);
            }
        }

        private static CategoryTable GetOrCreateCategory(SQLiteConnection connection, string name)
        {
            var key = name.ToUpperInvariant();

            connection.Execute(
                "INSERT OR IGNORE INTO Categories (Name, NameKey) VALUES (?, ?)", name, key);
            return connection.FindWithQuery<CategoryTable>(
                "SELECT Id, Name FROM Categories WHERE NameKey = ?", key);
        }

        internal async Task CloseAsync()
        {
            if (_database != null)
            {
                await _database.CloseAsync();
                _database = null;
            }
        }

        // Retrieve all grocery items from Stokpile
        public async Task<List<StokpileItemTable>> GetStokpileItemsAsync()
        {
            await InitializeAsync();

            var items = await _database!.Table<StokpileItemTable>().ToListAsync();
            var categories = await ReadCategoriesAsync();

            var namesById = categories.ToDictionary(category => category.Id, category => category.Name);

            foreach (var item in items)
                item.Category = namesById[item.CategoryId];

            return items;
        }

        // STOK-163: Add Grocery Items to Stokpile
        public async Task AddStokpileItemAsync(StokpileItemTable item)
        {
            await InitializeAsync();
            await ResolveCategoryAsync(item);
            await _database!.InsertAsync(item);
        }

        // STOK-165: Delete Grocery Items from Stokpile
        public async Task DeleteStokpileItemAsync(int id)
        {
            await InitializeAsync();
            await _database!.DeleteAsync<StokpileItemTable>(id);
        }


        //STOK-164: Update Existing Stokpile Item
        public async Task UpdateStokpileItemAsync(StokpileItemTable item)
        {
            await InitializeAsync();
            await ResolveCategoryAsync(item);
            await _database!.UpdateAsync(item);
        }

        public async Task<List<string>> GetCategoriesAsync()
        {
            await InitializeAsync();
            var categories = await ReadCategoriesAsync();
            return categories.Select(category => category.Name).ToList();
        }

        public async Task<string> AddCategoryAsync(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            await InitializeAsync();

            CategoryTable? category = null;

            await _database!.RunInTransactionAsync(connection =>
                category = GetOrCreateCategory(connection, name.Trim()));

            return category!.Name;
        }

        private Task<List<CategoryTable>> ReadCategoriesAsync()
        {
            return _database!.Table<CategoryTable>().OrderBy(category => category.Id).ToListAsync();
        }

        private async Task ResolveCategoryAsync(StokpileItemTable item)
        {
            if (string.IsNullOrWhiteSpace(item.Category))
                throw new InvalidOperationException("Select an existing category.");

            var categories = await _database!.QueryAsync<CategoryTable>(
                "SELECT Id, Name FROM Categories WHERE NameKey = ?", item.Category.Trim().ToUpperInvariant());

            var category = categories.SingleOrDefault()
                ?? throw new InvalidOperationException("Select an existing category.");

            item.CategoryId = category.Id;
            item.Category = category.Name;
        }
    }
}