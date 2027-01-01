using SQLite;
using StokedUp.Models;
using System;

namespace StokedUp.Data
{
    public class LocalDatabase : ILocalDatabase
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
                    await connection.ExecuteAsync("PRAGMA foreign_keys = OFF");
                    await connection.RunInTransactionAsync(InitializeSchema);

                    // Re-enable foreign keys after all migrations complete.
                    await connection.ExecuteAsync("PRAGMA foreign_keys = ON");

                    // Verify that the migration did not leave broken relationships.
                    var foreignKeyErrors = await connection.QueryAsync<ForeignKeyCheckResult>("PRAGMA foreign_key_check");

                    if (foreignKeyErrors.Count > 0)
                    {
                        throw new InvalidOperationException(
                            "Database migration resulted in foreign key constraint violations.");
                    }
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

            if (schemaVersion < 9)
            {
                MigrateCategoryExpirationDays(connection);

                connection.Execute("PRAGMA user_version = 9");
            }

            if (schemaVersion < 10)
            {
                MigrateNotifications(connection);

                connection.Execute("PRAGMA user_version = 10");
            }
             // Just adds expiration alert state tracking
            if (schemaVersion < 11)
            {
                MigrateNotifications(connection);
                connection.Execute("PRAGMA user_version = 11");
            }

            if (schemaVersion < 12)
            {
                MigrateRemoveLegacyCategoryExpiration(connection);
                connection.Execute("PRAGMA user_version = 12");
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
                        NotificationKey TEXT NOT NULL UNIQUE,
                        Type TEXT NOT NULL,
                        DateCreated INTEGER NOT NULL,
                        IsRead INTEGER NOT NULL DEFAULT 0,
                        StokpileItemId INTEGER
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

        private static void MigrateCategoryExpirationDays(SQLiteConnection connection)
        {
            connection.Execute("""
                ALTER TABLE Categories
                ADD COLUMN DefaultCategoryExpirationDays INTEGER NOT NULL DEFAULT 14
                """);

            var categories = connection.Query<CategoryExpirationMigrationRow>(
                """
                SELECT Id, NameKey, DefaultCategoryExpiration AS ExpirationTicks
                FROM Categories
                """);

            foreach (var category in categories)
            {

                int expirationDays = GetInitialCategoryExpirations(category.NameKey);

                if (category.ExpirationTicks > DateTime.MinValue.Ticks &&
                    category.ExpirationTicks <= DateTime.MaxValue.Ticks)
                {
                    DateTime expirationDate = new DateTime(category.ExpirationTicks).Date;

                    if (expirationDate > DateTime.Today)
                    {
                        expirationDays = (expirationDate - DateTime.Today).Days;
                    }
                }

                connection.Execute("""
                    UPDATE Categories
                    SET DefaultCategoryExpirationDays = ?
                    WHERE Id = ?
                    """, expirationDays, category.Id);
            }
        }

        private static void MigrateRemoveLegacyCategoryExpiration(
            SQLiteConnection connection)
        {
            var columns = connection.GetTableInfo("Categories");

            if (!columns.Any(column =>
                column.Name == "DefaultCategoryExpiration"))
            {
                return;
            }

            connection.Execute("PRAGMA defer_foreign_keys = ON");

            connection.Execute("""
                CREATE TABLE Categories_New (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    NameKey TEXT NOT NULL UNIQUE,
                    DefaultCategoryExpirationDays INTEGER NOT NULL DEFAULT 14,
                    SortOrder INTEGER NOT NULL DEFAULT 0
                )
                """);

            connection.Execute("""
                INSERT INTO Categories_New (
                    Id,
                    Name,
                    NameKey,
                    DefaultCategoryExpirationDays,
                    SortOrder
                )
                SELECT
                    Id,
                    Name,
                    NameKey,
                    DefaultCategoryExpirationDays,
                    SortOrder
                FROM Categories
                """);

            connection.Execute("DROP TABLE Categories");

            connection.Execute("""
                ALTER TABLE Categories_New RENAME TO Categories
                """);
        }

        private static void MigrateNotifications(SQLiteConnection connection)
        {
            var columns = connection.GetTableInfo("Notifications");

            if (columns.Count == 0)
            {
                CreateNotificationsTable(connection);
            }
            else if (!columns.Any(column => column.Name == "NotificationKey"))
            {
                connection.Execute(
                    "ALTER TABLE Notifications RENAME TO Notifications_Legacy");

                CreateNotificationsTable(connection);

                connection.Execute("""
                        INSERT INTO Notifications(
                            Id,
                            NotificationKey,
                            Type,
                            DateCreated,
                            IsRead,
                            StokpileItemId)
                        SELECT
                            Id,
                            'legacy:' || Id,
                            NotificationType,
                            DateCreated,
                            IsRead,
                            RelatedItemId
                        FROM Notifications_Legacy
                        """);

                connection.Execute("DROP TABLE Notifications_Legacy");
            }

                var updatedColumns = connection.GetTableInfo("Notifications");

                if (!updatedColumns.Any(column =>
                    column.Name == "LastKnownAlertState"))
                {
                    connection.Execute("""
                        ALTER TABLE Notifications
                        ADD COLUMN LastKnownAlertState INTEGER NULL
                        """);
                }

                connection.Execute("""
                    CREATE INDEX IF NOT EXISTS IX_Notifications_StokpileItemId
                    ON Notifications(StokpileItemId)
                    """);
            }

        private static void CreateNotificationsTable(SQLiteConnection connection)
        {
            connection.Execute("""
                CREATE TABLE IF NOT EXISTS Notifications (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    NotificationKey TEXT NOT NULL UNIQUE,
                    Type TEXT NOT NULL,
                    DateCreated INTEGER NOT NULL,
                    IsRead INTEGER NOT NULL DEFAULT 0,
                    StokpileItemId INTEGER,
                    LastKnownAlertState INTEGER NULL
                )
                """);

            connection.Execute("""
                CREATE INDEX IF NOT EXISTS IX_Notifications_StokpileItemId
                ON Notifications(StokpileItemId)
                """);
        }

        private static string GetCategoryKey(string name) => name.Trim().ToUpperInvariant();

        private static CategoryTable GetOrCreateCategory(SQLiteConnection connection, string name)
        {
            name = name.Trim();
            var key = GetCategoryKey(name);

            var columns = connection.GetTableInfo("Categories");

            bool hasDefaultCategoryExpirationDays = columns.Any(column =>
                column.Name == "DefaultCategoryExpirationDays");

            bool hasCategoryExpiration = columns.Any(column => column.Name == "DefaultCategoryExpiration");

            bool hasSortOrder = columns.Any(column => column.Name == "SortOrder");

            var categoryExpirationDate = DateTime.Today.AddDays(GetInitialCategoryExpirations(key));

            if (hasDefaultCategoryExpirationDays && hasSortOrder)
            {
                connection.Execute("""
                    INSERT OR IGNORE INTO Categories (Name, NameKey, DefaultCategoryExpirationDays, SortOrder)
                    VALUES (?, ?, ?, (SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM Categories))
                    """, name, key, GetInitialCategoryExpirations(key));
            }
            else if (hasCategoryExpiration && hasSortOrder)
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
            return await PopulateStokpileCategoriesAsync(items);
        }

        public async Task<bool> HasStokpileExpirationsFromAsync(DateTime date)
        {
            await InitializeAsync();
            return await _database!.ExecuteScalarAsync<int>(
                "SELECT EXISTS(SELECT 1 FROM StokpileItems WHERE ExpirationDate > 0 AND ExpirationDate >= ?)",
                date.Date.Ticks) != 0;
        }

        public async Task<List<StokpileItemTable>> GetStokpileItemsExpiringThroughAsync(DateTime throughDate)
        {
            await InitializeAsync();

            // SQLite stores ticks. Include the full cutoff day and exclude missing dates.
            long lastTick = throughDate.Date.Ticks + TimeSpan.TicksPerDay - 1;
            var items = await _database!.QueryAsync<StokpileItemTable>(
                "SELECT * FROM StokpileItems WHERE ExpirationDate > 0 AND ExpirationDate <= ?",
                lastTick);
            return await PopulateStokpileCategoriesAsync(items);
        }

        private async Task<List<StokpileItemTable>> PopulateStokpileCategoriesAsync(List<StokpileItemTable> items)
        {
            if (items.Count == 0)
                return items;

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

        public async Task<T> RunInTransactionAsync<T>(Func<ILocalTransaction, T> operation)
        {
            await InitializeAsync();
            T result = default!;
            await _database!.RunInTransactionAsync(connection =>
                result = operation(new LocalTransaction(connection)));
            return result;
        }

        private sealed class LocalTransaction(SQLiteConnection connection) : ILocalTransaction
        {
            public StokpileItemTable? FindStokpileItem(int id) => connection.Find<StokpileItemTable>(id);

            public bool ShoppingListNameExists(string name) =>
                connection.ExecuteScalar<int>("""
                    SELECT EXISTS(SELECT 1 FROM ShoppingListItems WHERE TRIM(Name) = ? COLLATE NOCASE)
                    """, name.Trim()) != 0;

            public List<ShoppingListItemTable> GetCheckedShoppingListItems() =>
                connection.Table<ShoppingListItemTable>().Where(item => item.IsChecked).ToList();

            public Dictionary<int, int> GetCategoryExpirationDays() =>
                connection.Table<CategoryTable>().ToDictionary(c => c.Id, c => c.DefaultCategoryExpirationDays);

            public bool InsertShoppingListItem(ShoppingListItemTable item) => connection.Insert(item) == 1;
            public bool InsertStokpileItem(StokpileItemTable item) => connection.Insert(item) == 1;
            public bool DeleteShoppingListItem(int id) => connection.Delete<ShoppingListItemTable>(id) == 1;
            public bool DeleteStokpileItem(int id) => connection.Delete<StokpileItemTable>(id) == 1;

            public bool CategoryIsReferenced(int id) =>
                connection.ExecuteScalar<int>("""
                    SELECT EXISTS(SELECT 1 FROM StokpileItems WHERE CategoryId = ?)
                        OR EXISTS(SELECT 1 FROM ShoppingListItems WHERE CategoryId = ?)
                    """, id, id) != 0;

            public bool DeleteCategory(int id) => connection.Delete<CategoryTable>(id) == 1;

            public List<int> GetOrderedCategoryIds() =>
                connection.QueryScalars<int>("SELECT Id FROM Categories ORDER BY SortOrder, Id");

            public void SetCategoryOrder(int id, int order) =>
                connection.Execute("UPDATE Categories SET SortOrder = ? WHERE Id = ?", order, id);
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
        public async Task<(string Name, bool WasCreated)> GetOrAddCategoryAsync(
            string name, int defaultCategoryExpirationDays)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            if (defaultCategoryExpirationDays <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultCategoryExpirationDays),
                    "Default expiration must be greater than zero days.");
            }

            await InitializeAsync();

            name = name.Trim();
            var nameKey = GetCategoryKey(name);

            string? storedName = null;
            bool wasCreated = false;

            await _database!.RunInTransactionAsync(connection =>
            {
                wasCreated = connection.Execute("""
                INSERT OR IGNORE INTO Categories (Name, NameKey, DefaultCategoryExpirationDays, SortOrder)
                VALUES (?, ?, ?, (SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM Categories))
                """, name, nameKey, defaultCategoryExpirationDays) == 1;

                storedName = connection.ExecuteScalar<string>(
                    "SELECT Name FROM Categories WHERE NameKey = ?", nameKey)
                    ?? throw new InvalidOperationException("Unable to add category.");
            });

            return (storedName!, wasCreated);
        }

        // STOK-400, STOK-419: Update an existing category record and its default expiration in SQLite.
        public async Task UpdateCategoryAsync(CategoryTable category)
        {
            ArgumentNullException.ThrowIfNull(category);
            ArgumentException.ThrowIfNullOrWhiteSpace(category.Name);

            if (category.DefaultCategoryExpirationDays <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(category),
                    "Default expiration must be greater than zero days.");
            }

            await InitializeAsync();

            var name = category.Name.Trim();
            var nameKey = GetCategoryKey(name);

            var updatedRows = await _database!.ExecuteAsync("""
                UPDATE Categories
                SET Name = ?, NameKey = ?, DefaultCategoryExpirationDays = ?
                WHERE Id = ?
                """, name, nameKey, category.DefaultCategoryExpirationDays, category.Id);

            if (updatedRows == 0)
                throw new KeyNotFoundException($"Category {category.Id} no longer exists.");

            category.Name = name;
            category.NameKey = nameKey;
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

        public async Task<List<string>> GetReadNotificationKeysAsync()
        {
            await InitializeAsync();

            var notifications = await _database!
                .Table<NotificationTable>()
                .Where(notification => notification.IsRead)
                .ToListAsync();

            return notifications
                .Select(notification => notification.NotificationKey)
                .ToList();
        }

        public async Task SetNotificationReadStatusAsync(NotificationTable notification)
        {
            ArgumentNullException.ThrowIfNull(notification);
            ArgumentException.ThrowIfNullOrWhiteSpace(notification.NotificationKey);

            await InitializeAsync();

            await _database!.ExecuteAsync("""
                INSERT INTO Notifications (
                    NotificationKey,
                    Type,
                    DateCreated,
                    IsRead,
                    StokpileItemId)
                VALUES (?, ?, ?, ?, ?)
                ON CONFLICT(NotificationKey)
                DO UPDATE SET
                    Type = excluded.Type,
                    IsRead = excluded.IsRead,
                    StokpileItemId = excluded.StokpileItemId
                """,
                notification.NotificationKey,
                notification.Type,
                notification.DateCreated.Ticks,
                notification.IsRead,
                notification.StokpileItemId);
        }

        // Delete expiration notification records that no longer belong
        // to an existing Stokpile item with its current expiration date.
        public async Task DeleteInactiveExpirationNotificationsAsync(IReadOnlyCollection<string> activeNotificationKeys)
        {
            ArgumentNullException.ThrowIfNull(activeNotificationKeys);
            await InitializeAsync();

            var activeKeys = activeNotificationKeys
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .ToHashSet(StringComparer.Ordinal);

            var expirationNotifications = await _database!
                .Table<NotificationTable>()
                .Where(notification => notification.Type == "Expiration")
                .ToListAsync();

            foreach (var notification in expirationNotifications)
            {
                if (!activeKeys.Contains(notification.NotificationKey))
                {
                    await _database.DeleteAsync<NotificationTable>(notification.Id);
                }
            }
        }

        // Retrieve an expiration notification, including its saved alert state.
        public async Task<NotificationTable?> GetExpirationAlertStateAsync(string notificationKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(notificationKey);

            await InitializeAsync();

            return await _database!
                .Table<NotificationTable>()
                .Where(notification =>
                    notification.NotificationKey == notificationKey &&
                    notification.Type == "Expiration")
                .FirstOrDefaultAsync();
        }

        // Save an expiration notification and its alert state.
        public async Task SaveExpirationAlertStateAsync(NotificationTable notification)
        {
            ArgumentNullException.ThrowIfNull(notification);
            ArgumentException.ThrowIfNullOrWhiteSpace(notification.NotificationKey);

            await InitializeAsync();

            await _database!.ExecuteAsync("""
                INSERT INTO Notifications (
                    NotificationKey,
                    Type,
                    DateCreated,
                    IsRead,
                    StokpileItemId,
                    LastKnownAlertState)
                VALUES (?, ?, ?, ?, ?, ?)
                ON CONFLICT(NotificationKey)
                DO UPDATE SET
                    Type = excluded.Type,
                    DateCreated = excluded.DateCreated,
                    IsRead = excluded.IsRead,
                    StokpileItemId = excluded.StokpileItemId,
                    LastKnownAlertState = excluded.LastKnownAlertState
                """,
                notification.NotificationKey,
                notification.Type,
                notification.DateCreated.Ticks,
                notification.IsRead,
                notification.StokpileItemId,
                notification.LastKnownAlertState);
        }

        public async Task<string?> GetAppSettingAsync(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            await InitializeAsync();

            var setting = await _database!
                .Table<AppSettingsTable>()
                .Where(setting => setting.SettingKey == key)
                .FirstOrDefaultAsync();

            return setting?.SettingValue;
        }

        public async Task SetAppSettingAsync(string key, string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(value);

            await InitializeAsync();

            await _database!.ExecuteAsync("""
                INSERT INTO AppSettings (SettingKey, SettingValue)
                VALUES (?, ?)
                ON CONFLICT(SettingKey)
                DO UPDATE SET SettingValue = excluded.SettingValue
                """, key, value);
        }

        private sealed class CategoryExpirationMigrationRow
        {
            public int Id { get; set; }
            public string NameKey { get; set; } = string.Empty;
            public long ExpirationTicks { get; set; }
        }

        private class ForeignKeyCheckResult
        {
            public string Table { get; set; } = string.Empty;
            public long RowId { get; set; }
            public string Parent { get; set; } = string.Empty;
            public long Fkid { get; set; }
        }
    }
}
