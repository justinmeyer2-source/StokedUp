using SQLite;
using StokedUp.Constants;
using StokedUp.Models;

namespace StokedUp.Data
{
    public class LocalDatabase
    {
        private readonly string _databasePath;
        private readonly SQLiteOpenFlags _flags;
        private SQLiteAsyncConnection? _database;
        private readonly SemaphoreSlim _initializationLock = new(1, 1);


        public LocalDatabase(string? databasePath = null,
            SQLiteOpenFlags flags = SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
                throw new ArgumentException("Database path cannot be null or whitespace.", nameof(databasePath));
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

        private static void InitializeSchema(SQLiteConnection connection)
        {
            if (connection.ExecuteScalar<int>("PRAGMA user_version") >= 1)
                return;

            connection.Execute("""
                CREATE TABLE Categories (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    NameKey TEXT NOT NULL UNIQUE
                )
                """);

            foreach (var name in GroceryCategories.Categories)
                GetOrCreateCategory(connection, name);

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
                    Notes TEXT
                )
                """);
            connection.Execute("CREATE INDEX IX_StokpileItems_CategoryId ON StokpileItems(CategoryId)");

            if (hasLegacyItems)
            {
                var categories = connection.QueryScalars<string>(
                    "SELECT DISTINCT COALESCE(Category, '') FROM LegacyStokpileItems");
                foreach (var category in categories)
                {
                    var name = string.IsNullOrWhiteSpace(category) ? "Miscellaneous" : category.Trim();
                    var id = GetOrCreateCategory(connection, name).Id;
                    connection.Execute("""
                        INSERT INTO StokpileItems (Id, Name, Quantity, Unit, CategoryId, ExpirationDate, Notes)
                        SELECT Id, Name, Quantity, Unit, ?, ExpirationDate, Notes
                        FROM LegacyStokpileItems WHERE COALESCE(Category, '') = ?
                        """, id, category);
                }

                connection.Execute("DROP TABLE LegacyStokpileItems");
            }

            connection.Execute("PRAGMA user_version = 1");
        }

        private static CategoryRow GetOrCreateCategory(SQLiteConnection connection, string name)
        {
            var key = name.ToUpperInvariant();
            connection.Execute("INSERT OR IGNORE INTO Categories (Name, NameKey) VALUES (?, ?)", name, key);
            return connection.FindWithQuery<CategoryRow>(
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

        //US-01: Add Grocery Items to Stokpile
        public async Task AddStokpileItemAsync(StokpileItemTable item)
        {
            await InitializeAsync();
            await ResolveCategoryAsync(item);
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
            CategoryRow? category = null;
            await _database!.RunInTransactionAsync(connection =>
                category = GetOrCreateCategory(connection, name.Trim()));
            return category!.Name;
        }

        private Task<List<CategoryRow>> ReadCategoriesAsync() =>
            _database!.QueryAsync<CategoryRow>("SELECT Id, Name FROM Categories ORDER BY Id");

        private async Task ResolveCategoryAsync(StokpileItemTable item)
        {
            var categories = await _database!.QueryAsync<CategoryRow>(
                "SELECT Id, Name FROM Categories WHERE NameKey = ?", item.Category.Trim().ToUpperInvariant());
            var category = categories.SingleOrDefault()
                ?? throw new InvalidOperationException("Select an existing category.");
            item.CategoryId = category.Id;
            item.Category = category.Name;
        }

        private sealed class CategoryRow
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }
    }
}