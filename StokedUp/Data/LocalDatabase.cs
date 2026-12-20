using SQLite;
using StokedUp.Constants;
using StokedUp.Models;
using System;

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

                try
                {
                    await connection.ExecuteAsync("PRAGMA foreign_keys = ON");
                    await connection.RunInTransactionAsync(InitializeSchema);
                    _database = connection;
                }
                catch
                {
                    await connection.CloseAsync();
                    throw;
                }
            }
            finally
            {
                _initializationLock.Release();
            }
        }

        // Create database tables and insert default data
        private static void InitializeSchema(SQLiteConnection connection)
        {
            var schemaVersion = connection.ExecuteScalar<int>("PRAGMA user_version");
            if (schemaVersion < 3)
            {
                MigrateInventory(connection);
                connection.Execute("PRAGMA user_version = 3");
            }

            if (schemaVersion < 4)
            {
                AddPageTables(connection);
                connection.Execute("PRAGMA user_version = 4");
            }

            if (schemaVersion < 5)
            {
                var columns = connection.GetTableInfo("ShoppingListItems");

                if (columns.Count > 0 &&
                    !columns.Any(column => column.Name == "Notes"))
                {
                    connection.Execute("""
                        ALTER TABLE ShoppingListItems
                        ADD COLUMN Notes TEXT
                        """);
                }

                connection.Execute("PRAGMA user_version = 5");
            }

            if (schemaVersion < 6)
            {
                MigrateShoppingList(connection);
                connection.Execute("PRAGMA user_version = 6");
            }

            if (schemaVersion < 7)
            {
                MigrateDefaultCategoryExpirations(connection);
                connection.Execute("PRAGMA user_version = 7");
            }

            if (schemaVersion < 8)
            {
                connection.Execute("""
                    ALTER TABLE Categories
                    ADD COLUMN SortOrder INTEGER NOT NULL DEFAULT 0
                    """);

                var categoryIds = connection.QueryScalars<int>(
                    "SELECT Id FROM Categories ORDER BY Id");

                for (int i = 0; i < categoryIds.Count; i++)
                {
                    connection.Execute("""
                        UPDATE Categories
                        SET SortOrder = ?
                        WHERE Id = ?
                        """, i, categoryIds[i]);
                }

                connection.Execute("PRAGMA user_version = 8");
            }

            /* Insert predefined categories only when the database is first created, which allows
            them to be deleted in Manage Categories setting. */
            if (schemaVersion == 0)
            {
                foreach (var name in DefaultCategories)
                    GetOrCreateCategory(connection, name);
            }
        }

        private static void AddPageTables(SQLiteConnection connection)
        {
            CreateShoppingList(connection);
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

            var defaultSettings = new Dictionary<string, string>
            {
                [AppSettingKeys.ExpirationAlertsEnabled] = "true",
                [AppSettingKeys.ExpirationAlertDaysBefore] = "5",
            };

            foreach (var setting in defaultSettings)
            {
                connection.Execute("""
                        INSERT OR IGNORE INTO AppSettings (SettingKey, SettingValue)
                        VALUES (?, ?)
                        """, setting.Key, setting.Value);
            }
        }

        private static void CreateShoppingList(SQLiteConnection connection)
        {
            connection.Execute("""
                   CREATE TABLE IF NOT EXISTS ShoppingListItems (
                       Id INTEGER PRIMARY KEY AUTOINCREMENT,
                       Name TEXT NOT NULL,
                       Quantity REAL NOT NULL,
                       Unit TEXT,
                       CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE RESTRICT,
                       Notes TEXT,
                       IsChecked INTEGER NOT NULL DEFAULT 0
                   )
                   """);
        }

        private static void MigrateInventory(SQLiteConnection connection)
        {
            var itemColumns = connection.GetTableInfo("StokpileItems");
            // Zero ticks represents an unknown add date for rows created before DateAdded.
            var legacyDateAdded = itemColumns.Any(column => column.Name == "DateAdded")
                ? "COALESCE(DateAdded, 0)"
                : "0";
            var categoryColumns = connection.GetTableInfo("Categories");
            var shoppingListColumns = connection.GetTableInfo("ShoppingListItems");

            // Check whether the legacy Shopping List table contains Notes.
            var legacyShoppingListNotes = shoppingListColumns.Any(
                column => column.Name == "Notes")
                    ? "COALESCE (Notes, '')"
                    : "''";

            // The additional-tables branch could create this table before stamping a schema version.
            bool hasShoppingList = connection.GetTableInfo("ShoppingListItems").Count > 0;
            if (hasShoppingList)
                connection.Execute("ALTER TABLE ShoppingListItems RENAME TO LegacyShoppingListItems");

            // Rename children first and drop them before the parent to keep foreign keys enabled.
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

            if (hasShoppingList)
            {
                CreateShoppingList(connection);

                foreach (var (oldId, newId) in categoryIds)
                {
                    connection.Execute($"""
                        INSERT INTO ShoppingListItems (Id, Name, Quantity, Unit, CategoryId, Notes, IsChecked)
                        SELECT Id, Name, Quantity, Unit, ?, {legacyShoppingListNotes}, IsChecked
                        FROM LegacyShoppingListItems WHERE CategoryId = ?
                        """, newId, oldId);
                }

                if (connection.ExecuteScalar<long>("SELECT COUNT(*) FROM ShoppingListItems") !=
                    connection.ExecuteScalar<long>("SELECT COUNT(*) FROM LegacyShoppingListItems"))
                {
                    throw new InvalidOperationException("Some shopping list items could not be migrated.");
                }

                connection.Execute("DROP TABLE LegacyShoppingListItems");
            }


            if (categoryColumns.Count > 0)
                connection.Execute("DROP TABLE LegacyCategories");

            connection.Execute("CREATE INDEX IX_StokpileItems_CategoryId ON StokpileItems(CategoryId)");
        }

        private static void MigrateShoppingList(SQLiteConnection connection)
        {
            connection.Execute("""
                CREATE TABLE ShoppingListItems_New (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    Quantity REAL NOT NULL,
                    Unit TEXT,
                    CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE RESTRICT,
                    Notes TEXT,
                    IsChecked INTEGER NOT NULL DEFAULT 0
                )
                """);

            connection.Execute("""
                INSERT INTO ShoppingListItems_New
                SELECT Id, Name, Quantity, Unit, CategoryId, COALESCE(Notes, ''), IsChecked
                FROM ShoppingListItems
                """);

            connection.Execute("DROP TABLE ShoppingListItems");

            connection.Execute("""
                ALTER TABLE ShoppingListItems_New
                RENAME TO ShoppingListItems
                """);

            connection.Execute("""
                CREATE INDEX IF NOT EXISTS IX_ShoppingListItems_CategoryId
                ON ShoppingListItems(CategoryId)
                """);
        }

        private static string GetCategoryKey(string name) => name.Trim().ToUpperInvariant();

        private static CategoryTable GetOrCreateCategory(SQLiteConnection connection, string name)
        {
            name = name.Trim();
            var key = GetCategoryKey(name);

            var columns = connection.GetTableInfo("Categories");

            bool hasCategoryExpiration = columns.Any(column => column.Name == "DefaultCategoryExpiration");

            bool hasSortOrder = columns.Any(column => column.Name == "SortOrder");

            var categoryExpirationDate = DateTime.Today.AddDays(GetInitialCategoryExpirations(key));


            if (hasCategoryExpiration && hasSortOrder)
            {
                connection.Execute("""
                    INSERT OR IGNORE INTO Categories (Name, NameKey, DefaultCategoryExpiration, SortOrder)
                    VALUES (?, ?, ?, (SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM Categories))
                    """, name, key, categoryExpirationDate.Ticks);
            }
            else if (hasCategoryExpiration)
            {
                connection.Execute("""
                    INSERT OR IGNORE INTO Categories (Name, NameKey, DefaultCategoryExpiration)
                    VALUES (?, ?, ?)
                    """, name, key, categoryExpirationDate.Ticks);
            }
            else if (hasSortOrder)
            {
                connection.Execute("""
                    INSERT OR IGNORE INTO Categories (Name, NameKey, SortOrder)
                    VALUES (?, ?, (SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM Categories))
                    """, name, key);
            }
            else
            {
                connection.Execute("""
                    INSERT OR IGNORE INTO Categories (Name, NameKey) VALUES (?, ?)
                    """, name, key);
            }

            return connection.FindWithQuery<CategoryTable>(
                "SELECT * FROM Categories WHERE NameKey = ?", key);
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
            {
                item.Category = namesById[item.CategoryId];
            }

            return items;
        }

        // STOK-270: Query Stokpile for existing grocery items by name.
        // STOK-271: Identify matching grocery items.
        public async Task<List<StokpileItemTable>> FindMatchingStokpileItemsAsync(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return new List<StokpileItemTable>();
            }

            await InitializeAsync();

            return await _database!.QueryAsync<StokpileItemTable>(
                """
                SELECT *
                FROM StokpileItems
                WHERE TRIM(Name) = ? COLLATE NOCASE
                """, name.Trim());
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

        // STOK-328, STOK-329, STOK-331:
        // Transfer a Stokpile item to the Shopping List without creating duplicates.
        public async Task<bool> MoveStokpileItemToShoppingListAsync(int id)
        {
            await InitializeAsync();

            bool itemTransferred = false;

            await _database!.RunInTransactionAsync(connection =>
            {
                // Retrieve the original Stokpile item.
                var item = connection.Find<StokpileItemTable>(id)
                    ?? throw new KeyNotFoundException(
                        $"Stokpile item {id} no longer exists.");

                // STOK-331: Check for an existing Shopping List item.
                var matchingItems = connection.Query<ShoppingListItemTable>(
                    """
                    SELECT *
                    FROM ShoppingListItems
                    WHERE TRIM(Name) = ? COLLATE NOCASE
                    """, item.Name.Trim());

                if (matchingItems.Count == 0)
                {
                    // STOK-328: Preserve the grocery item's information.
                    var shoppingListItem = new ShoppingListItemTable
                    {
                        Name = item.Name,
                        Quantity = item.Quantity,
                        Unit = item.Unit,
                        CategoryId = item.CategoryId,
                        Notes = item.Notes,
                        IsChecked = false
                    };

                    // STOK-329: Save the item to the Shopping List.
                    connection.Insert(shoppingListItem);

                    itemTransferred = true;
                }

                // Remove the original item from Stokpile.
                int deletedRows = connection.Delete<StokpileItemTable>(id);

                if (deletedRows == 0)
                {
                    throw new KeyNotFoundException(
                        $"Stokpile item {id} could not be deleted.");
                }
            });

            return itemTransferred;
        }

        //STOK-381: Transfer checked off Shopping List items to Stokpile
        public async Task<List<int>> MoveCheckedShoppingListItemsToStokpileAsync()
        {
            await InitializeAsync();

            var transferredIds = new List<int>();

            await _database!.RunInTransactionAsync(connection =>
            {
                var checkedItems = connection.Table<ShoppingListItemTable>()
                    .Where(item => item.IsChecked)
                    .ToList();

                if (checkedItems.Count == 0)
                    return;

                var expirationDateByCategory = connection.Table<CategoryTable>()
                    .ToDictionary(category => category.Id, category => category.DefaultCategoryExpiration);

                foreach (var item in checkedItems)
                {
                    var stokpileItem = new StokpileItemTable
                    {
                        Name = item.Name,
                        Quantity = item.Quantity,
                        Unit = item.Unit,
                        CategoryId = item.CategoryId,
                        Notes = item.Notes,
                        ExpirationDate = expirationDateByCategory[item.CategoryId]
                    };

                    if (connection.Insert(stokpileItem) != 1 ||
                        connection.Delete<ShoppingListItemTable>(item.Id) != 1)
                    {
                        throw new InvalidOperationException($"Shopping List item {item.Id} could not be moved.");
                    }

                    transferredIds.Add(item.Id);
                }
            });

            return transferredIds;
        }

        private static void MigrateDefaultCategoryExpirations(SQLiteConnection connection)
        {
            connection.Execute("""
                ALTER TABLE Categories
                ADD COLUMN DefaultCategoryExpiration INTEGER NOT NULL DEFAULT 0
                """);

            var categories = connection.Query<CategoryTable>(
                "SELECT Id, NameKey FROM Categories");

            foreach (var category in categories)
            {
                var expirationDate = DateTime.Today.AddDays(GetInitialCategoryExpirations(category.NameKey));

                connection.Execute("""
                    UPDATE Categories
                    SET DefaultCategoryExpiration = ?
                    WHERE Id = ?
                    """, expirationDate.Ticks, category.Id);
            }
        }


        private static int GetInitialCategoryExpirations(string categoryKey) => categoryKey switch
        {
            "MEAT" => 3,
            "FRESH PRODUCE" => 5,
            "DAIRY" => 7,
            "DRINK" or "SWEETS" => 30,
            "FROZEN" or "NUT" or "CONDIMENT" => 90,
            "GRAIN" or "OIL" => 180,
            "CANNED" => 365,
            _ => 14
        };

        //STOK-164: Update Existing Stokpile Item
        public async Task UpdateStokpileItemAsync(StokpileItemTable item)
        {
            await InitializeAsync();
            await ResolveCategoryAsync(item);

            // DateAdded is assigned when an item is inserted.
            var updatedRows = await _database!.ExecuteAsync("""
                UPDATE StokpileItems
                SET Name = ?, Quantity = ?, Unit = ?, CategoryId = ?, ExpirationDate = ?, Notes = ?
                WHERE Id = ?
                """, item.Name, item.Quantity, item.Unit, item.CategoryId, item.ExpirationDate.Ticks, item.Notes, item.Id);
            if (updatedRows == 0)
                throw new KeyNotFoundException($"Stokpile item {item.Id} no longer exists.");
        }

        // STOK-392: Retrieve category names in the saved order for category dropdowns.
        public async Task<List<string>> GetCategoriesAsync()
        {
            await InitializeAsync();
            var categories = await ReadCategoriesAsync();
            return categories.Select(category => category.Name).ToList();
        }

        // STOK-392: Refresh the displayed category options for filter tiles and add/edit pages
        // after adding a category.
        public async Task<List<CategoryTable>> GetCategoryRecordsAsync()
        {
            await InitializeAsync();
            return await ReadCategoriesAsync();
        }

        // STOK-400: Add a new category record to SQLite.
        public async Task<string> AddCategoryAsync(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            await InitializeAsync();

            name = name.Trim();
            var nameKey = GetCategoryKey(name);

            var existingCategory = await _database!.Table<CategoryTable>()
                .Where(category => category.NameKey == nameKey)
                .FirstOrDefaultAsync();

            if (existingCategory != null)
                return existingCategory.Name;

            var categoryExpirationDate = DateTime.Today.AddDays(14);

            await _database!.RunInTransactionAsync(connection =>
            {
                connection.Execute("""
                INSERT OR IGNORE INTO Categories (Name, NameKey, DefaultCategoryExpiration, SortOrder)
                VALUES (?, ?, ?, (SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM Categories))
                """, name, nameKey, categoryExpirationDate.Ticks);
            });
                

            var categories = await _database.QueryAsync<CategoryTable>(
                "SELECT * FROM Categories WHERE NameKey = ?", nameKey);

            var category = categories.SingleOrDefault()
                ?? throw new InvalidOperationException("Unable to add category.");

            return category.Name;
        }

        // STOK-400, STOK-419: Update an existing category record and its default expiration in SQLite.
        public async Task UpdateCategoryAsync(CategoryTable category)
        {
            ArgumentNullException.ThrowIfNull(category);
            ArgumentException.ThrowIfNullOrWhiteSpace(category.Name);

            if (category.DefaultCategoryExpiration.Date < DateTime.Today)
                throw new ArgumentOutOfRangeException(
                    nameof(category),
                    "Default category expiration cannot be in the past.");

            await InitializeAsync();

            var name = category.Name.Trim();
            var nameKey = GetCategoryKey(name);

            var updatedRows = await _database!.ExecuteAsync("""
                UPDATE Categories
                SET Name = ?, NameKey = ?, DefaultCategoryExpiration = ?
                WHERE Id = ?
                """, name, nameKey, category.DefaultCategoryExpiration.Ticks, category.Id);

            if (updatedRows == 0)
                throw new KeyNotFoundException($"Category {category.Id} no longer exists.");

            category.Name = name;
            category.NameKey = nameKey;
        }

        // STOK-421: Save the rearranged category order to SQLite.
        public async Task UpdateCategoryOrderAsync(IReadOnlyList<CategoryTable> categories)
        {
            ArgumentNullException.ThrowIfNull(categories);

            await InitializeAsync();

            await _database!.RunInTransactionAsync(connection =>
            {
                for (int i = 0; i < categories.Count; i++)
                {
                    connection.Execute("""
                        UPDATE Categories
                        SET SortOrder = ?
                        WHERE Id = ?
                        """, i, categories[i].Id);
                }
            });

            for (int i = 0; i < categories.Count; i++)
                categories[i].SortOrder = i;
        }

        // STOK-391: Delete a category record from SQLite and update the remaining category order.
        public async Task<bool> DeleteCategoryAsync(int id)
        {
            await InitializeAsync();

            bool deleted = false;

            await _database!.RunInTransactionAsync(connection =>
            {
                var stokpileCount = connection.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM StokpileItems WHERE CategoryId = ?", id);

                var shoppingListCount = connection.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM ShoppingListItems WHERE CategoryId = ?", id);

                if (stokpileCount > 0 || shoppingListCount > 0)
                    return;

                if (connection.Execute("DELETE FROM Categories WHERE Id = ?", id) == 0)
                    return;

                deleted = true;

                // Compact SortOrder values for the remaining categories.
                var categoryIds = connection.QueryScalars<int>(
                    "SELECT Id FROM Categories ORDER BY SortOrder, Id");

                for (int i = 0; i < categoryIds.Count; i++)
                {
                    connection.Execute("""
                        UPDATE Categories SET SortOrder = ? WHERE Id = ?
                        """, i, categoryIds[i]);
                }
            });

            return deleted;
        }

        // STOK-421: Retrieve categories in their saved display order.
        private Task<List<CategoryTable>> ReadCategoriesAsync()
        {
            return _database!.Table<CategoryTable>().OrderBy(category => category.SortOrder).ToListAsync();
        }

        private async Task<(int Id, string Name)> ResolveCategoryAsync(string? categoryName)
        {
            if (string.IsNullOrWhiteSpace(categoryName))
                throw new InvalidOperationException("Select an existing category.");

            var categories = await _database!.QueryAsync<CategoryTable>(
                "SELECT Id, Name FROM Categories WHERE NameKey = ?", GetCategoryKey(categoryName));

            var category = categories.SingleOrDefault()
                ?? throw new InvalidOperationException("Select an existing category.");

            return (category.Id, category.Name);
        }

        private async Task ResolveCategoryAsync(StokpileItemTable item)
        {
            var (id, name) = await ResolveCategoryAsync(item.Category);
            item.CategoryId = id;
            item.Category = name;
        }

        private async Task ResolveCategoryAsync(ShoppingListItemTable item)
        {
            var (id, name) = await ResolveCategoryAsync(item.Category);
            item.CategoryId = id;
            item.Category = name;
        }

        //STOK-406: Retrieve all grocery items from Shopping List
        public async Task<List<ShoppingListItemTable>> GetShoppingListItemsAsync()
        {
            await InitializeAsync();

            var items = await _database!.Table<ShoppingListItemTable>().ToListAsync();
            var categories = await ReadCategoriesAsync();

            var namesById = categories.ToDictionary(category => category.Id, category => category.Name);

            foreach (var item in items)
                item.Category = namesById[item.CategoryId];

            return items;
        }

        // STOK-243: Add Grocery Items to ShoppingList
        public async Task AddShoppingListItemAsync(ShoppingListItemTable item)
        {
            await InitializeAsync();
            await ResolveCategoryAsync(item);
            await _database!.InsertAsync(item);
        }

        // STOK-256: Delete Grocery Items from Shopping List
        public async Task DeleteShoppingListItemAsync(int id)
        {
            await InitializeAsync();
            await _database!.DeleteAsync<ShoppingListItemTable>(id);
        }


        //STOK-251: Update Existing Shopping List Item
        public async Task UpdateShoppingListItemAsync(ShoppingListItemTable item)
        {
            await InitializeAsync();
            await ResolveCategoryAsync(item);

            var updatedRows = await _database!.ExecuteAsync("""
                UPDATE ShoppingListItems
                SET Name = ?, Quantity = ?, Unit = ?, CategoryId = ?, Notes = ?, IsChecked = ?
                WHERE Id = ?
                """, item.Name, item.Quantity, item.Unit, item.CategoryId, item.Notes, item.IsChecked, item.Id);

            if (updatedRows == 0)
                throw new KeyNotFoundException($"Shopping List item {item.Id} no longer exists.");
        }
    }
}
