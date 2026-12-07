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

        //default categories inserted when database initializes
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

        private static void InitializeSchema(SQLiteConnection connection)
        {
            if (connection.ExecuteScalar<int>("PRAGMA user_version") < 1)
            {
                connection.Execute("""
                    CREATE TABLE IF NOT EXISTS Categories (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Name TEXT NOT NULL,
                        NameKey TEXT NOT NULL UNIQUE
                    )
                    """);

                MigrateCategories(connection);

                var hasLegacyItems = connection.GetTableInfo("StokpileItems").Count > 0;
                if (hasLegacyItems)
                    connection.Execute("ALTER TABLE StokpileItems RENAME TO LegacyStokpileItems");

                connection.Execute("""
                CREATE TABLE StokpileItems (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    Quantity REAL NOT NULL,
                    Unit TEXT,
                    CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE RESTRICT,
                    ExpirationDate INTEGER,
                    Notes TEXT,
                    DateAdded INTEGER
                )
                """);
                connection.Execute("CREATE INDEX IF NOT EXISTS IX_StokpileItems_CategoryId ON StokpileItems(CategoryId)");

                if (hasLegacyItems)
                {
                    var categories = connection.QueryScalars<string>(
                        "SELECT DISTINCT COALESCE(Category, '') FROM LegacyStokpileItems");
                    foreach (var category in categories)
                    {
                        var name = string.IsNullOrWhiteSpace(category) ? "Miscellaneous" : category.Trim();
                        var id = GetOrCreateCategory(connection, name).Id;
                        connection.Execute("""
                        INSERT INTO StokpileItems (Id, Name, Quantity, Unit, CategoryId, ExpirationDate, Notes, DateAdded)
                        SELECT Id, Name, Quantity, Unit, ?, ExpirationDate, Notes, ?
                        FROM LegacyStokpileItems WHERE COALESCE(Category, '') = ?
                        """, id, DateTime.Now, category);
                    }

                    connection.Execute("DROP TABLE LegacyStokpileItems");
                }

                connection.Execute("PRAGMA user_version = 1");
            }

            foreach (var name in DefaultCategories)
                GetOrCreateCategory(connection, name);
        }

        private static void MigrateCategories(SQLiteConnection connection)
        {
            var columns = connection.GetTableInfo("Categories");
            bool hasName = columns.Any(column => column.Name == "Name");
            bool hasNameKey = columns.Any(column => column.Name == "NameKey");
            bool hasCategoryType = columns.Any(column => column.Name == "CategoryType");

            // Migrate the old CategoryType column to Name.
            if (!hasName)
            {
                if (!hasCategoryType)
                    throw new InvalidOperationException(
                        "Categories table has neither Name nor CategoryType.");

                connection.Execute("ALTER TABLE Categories ADD COLUMN Name TEXT");

                connection.Execute("""
                        UPDATE Categories
                        SET Name = CategoryType
                        WHERE Name IS NULL OR TRIM(Name) = ''
                        """);
            }

            // Add and populate the normalized category name.
            if (!hasNameKey)
            {
                connection.Execute(
                    "ALTER TABLE Categories ADD COLUMN NameKey TEXT");
            }

            connection.Execute("""
                    UPDATE Categories
                    SET NameKey = UPPER(TRIM(Name))
                    WHERE NameKey IS NULL OR TRIM(NameKey) = ''
                    """);

            connection.Execute("""
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_Categories_NameKey
                    ON Categories(NameKey)
                    """);
        }

        private static CategoryTable GetOrCreateCategory(SQLiteConnection connection, string name)
        {
            var key = name.ToUpperInvariant();
            connection.Execute("INSERT OR IGNORE INTO Categories (Name, NameKey) VALUES (?, ?)", name, key);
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

        //retrieve all grocery items from Stokpile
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

            var existingItem = await _database!.FindAsync<StokpileItemTable>(item.Id);

            if (existingItem == null)
                throw new KeyNotFoundException($"Stokpile item {item.Id} no longer exists.");

            item.DateAdded = existingItem.DateAdded;

            await ResolveCategoryAsync(item);

            if (await _database.UpdateAsync(item) == 0)
                throw new KeyNotFoundException($"Stokpile item {item.Id} could not be updated.");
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