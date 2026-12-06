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
            if (connection.ExecuteScalar<int>("PRAGMA user_version") < 3)
            {
                MigrateInventory(connection);
                connection.Execute("PRAGMA user_version = 3");
            }

            foreach (var name in DefaultCategories)
                GetOrCreateCategory(connection, name);
        }

        private static void MigrateInventory(SQLiteConnection connection)
        {
            var itemColumns = connection.GetTableInfo("StokpileItems");
            // Zero ticks represents an unknown add date for rows created before DateAdded.
            var legacyDateAdded = itemColumns.Any(column => column.Name == "DateAdded")
                ? "COALESCE(DateAdded, 0)"
                : "0";
            var categoryColumns = connection.GetTableInfo("Categories");

            // Rename the child first and drop it before the parent to keep foreign keys enabled.
            if (itemColumns.Count > 0)
                connection.Execute("ALTER TABLE StokpileItems RENAME TO LegacyStokpileItems");

            if (categoryColumns.Count > 0)
                connection.Execute("ALTER TABLE Categories RENAME TO LegacyCategories");

            connection.Execute("""
                CREATE TABLE Categories (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    NameKey TEXT NOT NULL UNIQUE
                )
                """);

            connection.Execute("""
                CREATE TABLE StokpileItems (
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

            var categoryIds = new Dictionary<int, int>();
            if (categoryColumns.Count > 0)
            {
                var legacyCategories = categoryColumns.Any(column => column.Name == "Name")
                    ? connection.Query<CategoryTable>("SELECT Id, Name FROM LegacyCategories ORDER BY Id")
                    : connection.Query<CategoryTable>("SELECT Id, CategoryType AS Name FROM LegacyCategories ORDER BY Id");

                var categoryIdsByKey = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var category in legacyCategories)
                {
                    var name = string.IsNullOrWhiteSpace(category.Name) ? "Miscellaneous" : category.Name.Trim();
                    var key = GetCategoryKey(name);
                    // The lowest existing ID keeps its display name when keys collide.
                    if (!categoryIdsByKey.TryGetValue(key, out var canonicalId))
                    {
                        canonicalId = category.Id;
                        connection.Execute("INSERT INTO Categories (Id, Name, NameKey) VALUES (?, ?, ?)",
                            canonicalId, name, key);
                        categoryIdsByKey.Add(key, canonicalId);
                    }

                    categoryIds.Add(category.Id, canonicalId);
                }
            }

            if (itemColumns.Any(column => column.Name == "CategoryId"))
            {
                foreach (var (oldId, newId) in categoryIds)
                {
                    connection.Execute($"""
                        INSERT INTO StokpileItems (Id, Name, Quantity, Unit, CategoryId, ExpirationDate, Notes, DateAdded)
                        SELECT Id, Name, Quantity, Unit, ?, ExpirationDate, Notes, {legacyDateAdded}
                        FROM LegacyStokpileItems WHERE CategoryId = ?
                        """, newId, oldId);
                }
            }
            else if (itemColumns.Count > 0)
            {
                var names = connection.QueryScalars<string>(
                    "SELECT DISTINCT COALESCE(Category, '') FROM LegacyStokpileItems ORDER BY 1");
                foreach (var legacyName in names)
                {
                    var name = string.IsNullOrWhiteSpace(legacyName) ? "Miscellaneous" : legacyName.Trim();
                    var id = GetOrCreateCategory(connection, name).Id;
                    connection.Execute($"""
                        INSERT INTO StokpileItems (Id, Name, Quantity, Unit, CategoryId, ExpirationDate, Notes, DateAdded)
                        SELECT Id, Name, Quantity, Unit, ?, ExpirationDate, Notes, {legacyDateAdded}
                        FROM LegacyStokpileItems WHERE COALESCE(Category, '') = ?
                        """, id, legacyName);
                }
            }

            if (itemColumns.Count > 0)
            {
                // Roll back if any legacy item could not be associated with a category.
                if (connection.ExecuteScalar<long>("SELECT COUNT(*) FROM StokpileItems") !=
                    connection.ExecuteScalar<long>("SELECT COUNT(*) FROM LegacyStokpileItems"))
                {
                    throw new InvalidOperationException("Some inventory items could not be migrated.");
                }

                connection.Execute("DROP TABLE LegacyStokpileItems");
            }

            if (categoryColumns.Count > 0)
                connection.Execute("DROP TABLE LegacyCategories");

            connection.Execute("CREATE INDEX IX_StokpileItems_CategoryId ON StokpileItems(CategoryId)");
        }

        private static string GetCategoryKey(string name) => name.Trim().ToUpperInvariant();

        private static CategoryTable GetOrCreateCategory(SQLiteConnection connection, string name)
        {
            var key = GetCategoryKey(name);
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
            await ResolveCategoryAsync(item);
            if (await _database!.UpdateAsync(item) == 0)
                throw new KeyNotFoundException($"Stokpile item {item.Id} no longer exists.");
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
                "SELECT Id, Name FROM Categories WHERE NameKey = ?", GetCategoryKey(item.Category));

            var category = categories.SingleOrDefault()
                ?? throw new InvalidOperationException("Select an existing category.");

            item.CategoryId = category.Id;
            item.Category = category.Name;
        }
    }
}