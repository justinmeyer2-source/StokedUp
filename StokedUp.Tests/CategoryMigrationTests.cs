
using SQLite;
using StokedUp.Constants;
using StokedUp.Data;
using StokedUp.Services;

namespace StokedUp.Tests;

public class CategoryMigrationTests
{
    private const int ExpectedSchemaVersion = 12;

    [Fact]
    public async Task FailedMigrationReleasesFileAndAllowsRetry()
    {
        var path = Path.Combine(Path.GetTempPath(), $"stokedup-{Guid.NewGuid():N}.db3");
        var database = new LocalDatabase(path);
        try
        {
            // An incomplete v7 database cannot add SortOrder to the missing Categories table.
            using (var broken = new SQLiteConnection(path))
                broken.Execute("PRAGMA user_version = 7");

            var error = await Assert.ThrowsAsync<SQLiteException>(() => database.GetCategoriesAsync());
            Assert.Contains("Categories", error.Message);
            File.Delete(path);
            Assert.Contains("Dairy", await database.GetCategoriesAsync());
        }
        finally
        {
            await database.CloseAsync();
            File.Delete(path);
        }
    }

    [Fact]
    public async Task LegacyItemsKeepTheirIdsAndResolveToSharedCategories()
    {
        var path = Path.Combine(Path.GetTempPath(), $"stokedup-{Guid.NewGuid():N}.db3");
        var database = new LocalDatabase(path);

        try
        {
            using (var legacy = new SQLiteConnection(path))
            {
                legacy.Execute("""
                    CREATE TABLE StokpileItems (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Name TEXT NOT NULL,
                        Quantity REAL NOT NULL,
                        Unit TEXT,
                        Category TEXT NOT NULL,
                        ExpirationDate BIGINT,
                        Notes TEXT
                    )
                    """);
                legacy.Execute("INSERT INTO StokpileItems VALUES (7, 'Basil', 2, 'bunch', ' Herbs ', ?, 'Fresh')",
                    new DateTime(2030, 1, 2).Ticks);
                legacy.Execute("INSERT INTO StokpileItems VALUES (9, 'Mint', 1, '', 'herbs', ?, '')",
                    new DateTime(2030, 1, 3).Ticks);
            }

            var items = (await database.GetStokpileItemsAsync()).OrderBy(item => item.Id).ToList();
            Assert.Equal(new[] { 7, 9 }, items.Select(item => item.Id));
            Assert.All(items, item => Assert.Equal("Herbs", item.Category));
            Assert.Equal(items[0].CategoryId, items[1].CategoryId);
            Assert.Equal(new DateTime(2030, 1, 2), items[0].ExpirationDate);
            Assert.Equal("Fresh", items[0].Notes);

            var service = new CategoryService(database);

            var existingCategory = await service.AddCategoryAsync(" HERBS ");
            Assert.Equal("Herbs", existingCategory.Name);
            Assert.False(existingCategory.WasCreated);

            var newCategory = await service.AddCategoryAsync(" Spices ");
            Assert.Equal("Spices", newCategory.Name);
            Assert.True(newCategory.WasCreated);

            await database.CloseAsync();
            Assert.Contains("Spices", await database.GetCategoriesAsync());

            using var inspector = new SQLiteConnection(path);
            inspector.Execute("PRAGMA foreign_keys = ON");

            Assert.Equal(ExpectedSchemaVersion, inspector.ExecuteScalar<int>("PRAGMA user_version"));
            Assert.DoesNotContain(inspector.GetTableInfo("StokpileItems"), column => column.Name == "Category");

            Assert.Throws<SQLiteException>(() =>
                inspector.Execute("DELETE FROM Categories WHERE Id = ?", items[0].CategoryId));

            Assert.Throws<SQLiteException>(() =>
                inspector.Execute("UPDATE StokpileItems SET CategoryId = -1 WHERE Id = 7"));
        }
        finally
        {
            await database.CloseAsync();
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task DuplicateLegacyCategoriesAreMergedAndItemsKeepTheirAssociations(int schemaVersion, bool hasDateAdded)
    {
        var path = Path.Combine(Path.GetTempPath(), $"stokedup-{Guid.NewGuid():N}.db3");
        var database = new LocalDatabase(path);
        bool hasCategoryIds = schemaVersion > 0;
        var recordedDate = new DateTime(2026, 11, 3, 14, 25, 0);

        try
        {
            using (var legacy = new SQLiteConnection(path))
            {
                if (hasCategoryIds)
                {
                    legacy.Execute("""
                        CREATE TABLE Categories (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            Name TEXT NOT NULL,
                            NameKey TEXT NOT NULL UNIQUE
                        )
                        """);
                    legacy.Execute("INSERT INTO Categories VALUES (3, ' Épices ', 'ÉPICES')");
                    legacy.Execute("INSERT INTO Categories VALUES (8, 'épices', 'éPICES')");
                    legacy.Execute("INSERT INTO Categories VALUES (12, 'Teas', 'TEAS')");
                    legacy.Execute("PRAGMA foreign_keys = ON");
                    legacy.Execute($"PRAGMA user_version = {schemaVersion}");
                }
                else
                {
                    legacy.Execute("""
                        CREATE TABLE Categories (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            CategoryType TEXT NOT NULL
                        )
                        """);
                    legacy.Execute("INSERT INTO Categories VALUES (3, ' Épices '), (8, 'épices'), (12, 'Teas')");
                }

                var categoryColumn = hasCategoryIds
                    ? "CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE RESTRICT"
                    : "Category TEXT NOT NULL";

                legacy.Execute($"""
                    CREATE TABLE StokpileItems (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Name TEXT NOT NULL,
                        Quantity REAL NOT NULL,
                        Unit TEXT,
                        {categoryColumn},
                        ExpirationDate INTEGER,
                        Notes TEXT
                    )
                    """);

                if (hasCategoryIds)
                    legacy.Execute("CREATE INDEX IX_StokpileItems_CategoryId ON StokpileItems(CategoryId)");

                legacy.Execute("INSERT INTO StokpileItems VALUES (7, 'Basil', 2, 'bunch', ?, ?, 'Fresh')",
                    hasCategoryIds ? (object)3 : " Épices ", new DateTime(2030, 1, 2).Ticks);
                legacy.Execute("INSERT INTO StokpileItems VALUES (9, 'Mint', 1, '', ?, ?, '')",
                    hasCategoryIds ? (object)8 : "épices", new DateTime(2030, 1, 3).Ticks);

                if (hasDateAdded)
                {
                    legacy.Execute("ALTER TABLE StokpileItems ADD COLUMN DateAdded INTEGER");
                    legacy.Execute("UPDATE StokpileItems SET DateAdded = ? WHERE Id = 7", recordedDate.Ticks);
                }
            }

            var categories = await database.GetCategoriesAsync();
            Assert.Equal("Épices", Assert.Single(categories, name => name.Equals("épices", StringComparison.OrdinalIgnoreCase)));
            Assert.Contains("Teas", categories);

            var existingCategory = await new CategoryService(database).AddCategoryAsync("  épices  ");
            Assert.Equal("Épices", existingCategory.Name);
            Assert.False(existingCategory.WasCreated);

            var items = (await database.GetStokpileItemsAsync()).OrderBy(item => item.Id).ToList();
            Assert.Equal(new[] { 7, 9 }, items.Select(item => item.Id));
            Assert.All(items, item =>
            {
                Assert.Equal(3, item.CategoryId);
                Assert.Equal("Épices", item.Category);
            });
            Assert.Equal("Fresh", items[0].Notes);

            Assert.Equal(hasDateAdded ? recordedDate : DateTime.MinValue, items[0].DateAdded);
            Assert.Equal(DateTime.MinValue, items[1].DateAdded);

            items[0].Category = "  épices  ";
            await database.UpdateStokpileItemAsync(items[0]);
            Assert.Equal(3, items[0].CategoryId);

            await database.CloseAsync();
            Assert.Equal(categories, await database.GetCategoriesAsync());

            var reopenedItems = await database.GetStokpileItemsAsync();
            Assert.Equal(items[0].DateAdded, Assert.Single(reopenedItems, item => item.Id == 7).DateAdded);
            Assert.Equal(DateTime.MinValue, Assert.Single(reopenedItems, item => item.Id == 9).DateAdded);

            var recentlyAdded = StokpileSortService.SortByRecentlyAdded(
                reopenedItems, item => item.DateAdded, item => item.Id);

            Assert.Equal(hasDateAdded ? new[] { 7, 9 } : new[] { 9, 7 }, recentlyAdded.Select(item => item.Id));

            using var inspector = new SQLiteConnection(path);
            Assert.Equal(ExpectedSchemaVersion, inspector.ExecuteScalar<int>("PRAGMA user_version"));
            Assert.DoesNotContain(inspector.GetTableInfo("Categories"), column => column.Name == "CategoryType");
            Assert.Equal(0, inspector.ExecuteScalar<int>("SELECT COUNT(*) FROM pragma_foreign_key_check"));
        }
        finally
        {
            await database.CloseAsync();
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SchemaVersion12RemovesLegacyCategoryExpirationColumn()
    {
        var path = Path.Combine(Path.GetTempPath(), $"stokedup-{Guid.NewGuid():N}.db3");
        var database = new LocalDatabase(path);

        try
        {
            await database.GetCategoriesAsync();
            await database.CloseAsync();

            // Verify the legacy column is absent after migration.
            using var inspector = new SQLiteConnection(path);

            Assert.Equal(12, inspector.ExecuteScalar<int>("PRAGMA user_version"));
            var columns = inspector.GetTableInfo("Categories");
            Assert.DoesNotContain(columns, column => column.Name == "DefaultCategoryExpiration");
            Assert.Contains(columns, column => column.Name == "DefaultCategoryExpirationDays");
            Assert.Contains(columns, column => column.Name == "SortOrder");
        }
        finally
        {
            await database.CloseAsync();
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public async Task PageTablesAreAvailableAfterInitialization(int? startingVersion)
    {
        var path = Path.Combine(Path.GetTempPath(), $"stokedup-{Guid.NewGuid():N}.db3");
        var database = new LocalDatabase(path);
        var dateAdded = new DateTime(2026, 11, 3);

        var legacyNotificationDate = new DateTime(2026, 10, 20, 10, 30, 0);

        try
        {
            if (startingVersion is int version)
            {
                await database.AddStokpileItemAsync(new()
                {
                    Name = "Milk",
                    Quantity = 1,
                    Category = "Dairy",
                    DateAdded = dateAdded
                });

                await database.CloseAsync();

                using var previous = new SQLiteConnection(path);
                previous.Execute($"PRAGMA user_version = {version}");

                if (version < 4)
                {
                    previous.Execute("DROP TABLE ShoppingListItems");
                    previous.Execute("DROP TABLE Notifications");
                    previous.Execute("DROP TABLE AppSettings");
                }

                if (version >= 7)
                {
                    previous.Execute("""
                        ALTER TABLE Categories
                        ADD COLUMN DefaultCategoryExpiration INTEGER NOT NULL DEFAULT 0
                        """);
                }

                if (version < 8)
                    previous.Execute("ALTER TABLE Categories DROP COLUMN SortOrder");

                if (version < 9)
                    previous.Execute("ALTER TABLE Categories DROP COLUMN DefaultCategoryExpirationDays");

                if (version is >= 4 and < 10)
                {
                    // Versions 4–9 used the legacy Notifications table.
                    previous.Execute("DROP TABLE Notifications");

                    previous.Execute("""
                        CREATE TABLE Notifications (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            NotificationType TEXT NOT NULL,
                            DateCreated INTEGER NOT NULL,
                            IsRead INTEGER NOT NULL,
                            RelatedItemId INTEGER
                        )
                    """);

                    previous.Execute("""
                        INSERT INTO Notifications (
                            Id,
                            NotificationType,
                            DateCreated,
                            IsRead,
                            RelatedItemId)
                        VALUES (23, 'Expiration', ?, 1, 1)
                        """, legacyNotificationDate.Ticks);
                }
                else if (version == 10)
                {
                    // Version 10 had modern Notifications table but not LastKnownAlertState.
                    previous.Execute("DROP TABLE Notifications");
                    previous.Execute("""
                        CREATE TABLE Notifications (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            NotificationKey TEXT NOT NULL UNIQUE,
                            Type TEXT NOT NULL,
                            DateCreated INTEGER NOT NULL,
                            IsRead INTEGER NOT NULL DEFAULT 0,
                            StokpileItemId INTEGER
                        )
                        """);
                    previous.Execute("""
                        CREATE INDEX IX_Notifications_StokpileItemId
                        ON Notifications(StokpileItemId)
                        """);
                }
                else if (version == 11)
                {
                    // Version 11 had LastKnownAlertState.
                    previous.Execute("DROP TABLE Notifications");

                    previous.Execute("""
                        CREATE TABLE Notifications (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            NotificationKey TEXT NOT NULL UNIQUE,
                            Type TEXT NOT NULL,
                            DateCreated INTEGER NOT NULL,
                            IsRead INTEGER NOT NULL DEFAULT 0,
                            StokpileItemId INTEGER,
                            LastKnownAlertState INTEGER NULL
                        )
                        """);
                    previous.Execute("""
                        CREATE INDEX IX_Notifications_StokpileItemId
                        ON Notifications(StokpileItemId)
                        """);
                }

                // Versions 4 and later have a Shopping List table.
                if (version is >= 4)
                {
                    previous.Execute("""
                        INSERT INTO ShoppingListItems (
                            Id, Name, Quantity, CategoryId, Notes, IsChecked)
                        SELECT 17, 'Eggs', 2, Id, '', 1
                        FROM Categories WHERE NameKey = 'DAIRY'
                        """);

                    // Notes was introduced in version 5.
                    if (version < 5)
                    {
                        previous.Execute("""
                            ALTER TABLE ShoppingListItems DROP COLUMN Notes
                            """);
                    }
                }
            }

            var items = await database.GetStokpileItemsAsync();

            if (startingVersion.HasValue)
            {
                var item = Assert.Single(items);
                Assert.Equal("Milk", item.Name);
                Assert.Equal("Dairy", item.Category);
                Assert.Equal(dateAdded, item.DateAdded);
            }
            else
            {
                Assert.Empty(items);
            }

            var settingsService = new SettingsService(database);
            await settingsService.InitializeAsync();

            Assert.Equal(SettingsService.DefaultExpirationAlertDays,
                await settingsService.GetExpirationAlertDaysAsync());

            Assert.Equal(SettingsService.DefaultSendExpirationNotifications,
                await settingsService.GetSendExpirationNotificationsAsync());

            Assert.Equal(SettingsService.DefaultAppTheme,
                await settingsService.GetAppThemeAsync());

            await database.CloseAsync();
            await database.GetCategoriesAsync();

            using var inspector = new SQLiteConnection(path);

            Assert.Equal(ExpectedSchemaVersion, inspector.ExecuteScalar<int>("PRAGMA user_version"));

            int expectedNotificationCount =
                startingVersion is >= 4 and < 10 ? 1 : 0;

            Assert.Equal(expectedNotificationCount,
                inspector.ExecuteScalar<int>("SELECT COUNT(*) FROM Notifications"));

            if (expectedNotificationCount == 1)
            {
                Assert.Equal("legacy:23", inspector.ExecuteScalar<string>(
                    "SELECT NotificationKey FROM Notifications WHERE Id = 23"));

                Assert.Equal("Expiration", inspector.ExecuteScalar<string>(
                    "SELECT Type FROM Notifications WHERE Id = 23"));

                Assert.Equal(legacyNotificationDate.Ticks, inspector.ExecuteScalar<long>(
                    "SELECT DateCreated FROM Notifications WHERE Id = 23"));

                Assert.Equal(1, inspector.ExecuteScalar<int>(
                    "SELECT IsRead FROM Notifications WHERE Id = 23"));

                Assert.Equal(1, inspector.ExecuteScalar<int>(
                    "SELECT StokpileItemId FROM Notifications WHERE Id = 23"));
            }

            // Verify the current NotificationTable column names.
            var notificationColumns = inspector.GetTableInfo("Notifications");
            Assert.Contains(notificationColumns, column => column.Name == "LastKnownAlertState");

            Assert.Contains(notificationColumns, column => column.Name == "Id");
            Assert.Contains(notificationColumns, column => column.Name == "NotificationKey");
            Assert.Contains(notificationColumns, column => column.Name == "Type");
            Assert.Contains(notificationColumns, column => column.Name == "DateCreated");
            Assert.Contains(notificationColumns, column => column.Name == "IsRead");
            Assert.Contains(notificationColumns, column => column.Name == "StokpileItemId");

            Assert.DoesNotContain(notificationColumns, column => column.Name == "NotificationType");
            Assert.DoesNotContain(notificationColumns, column => column.Name == "RelatedItemId");

            Assert.Equal(1, inspector.ExecuteScalar<int>("""
                SELECT "notnull"
                FROM pragma_table_info('Notifications')
                WHERE name = 'NotificationKey'
                """));

            // Verify NotificationKey has a unique index.
            Assert.Equal(1, inspector.ExecuteScalar<int>("""
                SELECT COUNT(*)
                FROM pragma_index_list('Notifications')
                WHERE "unique" = 1
                AND name IN (
                    SELECT name
                    FROM sqlite_master
                    WHERE type = 'index'
                    AND tbl_name = 'Notifications'
                )
                """));

            // Verify the StokpileItemId index exists.
            Assert.Equal(1, inspector.ExecuteScalar<int>("""
                SELECT COUNT(*)
                FROM sqlite_master
                WHERE type = 'index'
                AND name = 'IX_Notifications_StokpileItemId'
                """));

            // Verify Shopping List migration.
            int expectedShoppingListCount =
                 startingVersion is >= 4 ? 1 : 0;

            Assert.Equal(expectedShoppingListCount,
                inspector.ExecuteScalar<int>("SELECT COUNT(*) FROM ShoppingListItems"));

            if (expectedShoppingListCount == 1)
            {
                Assert.Equal(1, inspector.ExecuteScalar<int>("""
                    SELECT COUNT(*)
                    FROM ShoppingListItems AS item
                    JOIN Categories AS category
                        ON category.Id = item.CategoryId
                    WHERE item.Id = 17
                    AND item.Name = 'Eggs'
                    AND item.IsChecked = 1
                    AND category.Name = 'Dairy'
                    """));

                Assert.Equal("Eggs", inspector.ExecuteScalar<string>(
                    "SELECT Name FROM ShoppingListItems WHERE Id = 17"));

                Assert.Equal(1, inspector.ExecuteScalar<int>(
                    "SELECT IsChecked FROM ShoppingListItems WHERE Id = 17"));

                Assert.Equal("", inspector.ExecuteScalar<string>(
                    "SELECT Notes FROM ShoppingListItems WHERE Id = 17"));
            }

            // Verify the Shopping List category index exists.
            Assert.Equal(1, inspector.ExecuteScalar<int>("""
                SELECT COUNT(*)
                FROM sqlite_master
                WHERE type = 'index'
                AND name = 'IX_ShoppingListItems_CategoryId'
                """));

            // Verify SettingsService created all four settings.
            Assert.Equal(4, inspector.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM AppSettings"));

            Assert.Equal("false", inspector.ExecuteScalar<string>(
                "SELECT SettingValue FROM AppSettings WHERE SettingKey = ?",
                AppSettingKeys.NotificationPermissionRequested));

            Assert.Equal("7", inspector.ExecuteScalar<string>(
                "SELECT SettingValue FROM AppSettings WHERE SettingKey = ?",
                AppSettingKeys.ExpirationAlertDays));

            Assert.Equal("true", inspector.ExecuteScalar<string>(
                "SELECT SettingValue FROM AppSettings WHERE SettingKey = ?",
                AppSettingKeys.SendExpirationNotifications));

            Assert.Equal(SettingsService.DefaultAppTheme, inspector.ExecuteScalar<string>(
                "SELECT SettingValue FROM AppSettings WHERE SettingKey = ?",
                AppSettingKeys.AppTheme));

            // Verify the legacy category expiration column was removed in version 12.
            var categoryColumns = inspector.GetTableInfo("Categories");

            Assert.DoesNotContain(categoryColumns, column => column.Name == "DefaultCategoryExpiration");
            Assert.Contains(categoryColumns, column => column.Name == "DefaultCategoryExpirationDays");
            Assert.Contains(categoryColumns, column => column.Name == "SortOrder");

            // Verify the Shopping List foreign key references Categories.
            Assert.Equal(1, inspector.ExecuteScalar<int>("""
                SELECT COUNT(*)
                FROM pragma_foreign_key_list('ShoppingListItems')
                WHERE "table" = 'Categories'
                AND "from" = 'CategoryId'
                AND "to" = 'Id'
                """));

            // Verify there are no foreign key violations.
            Assert.Equal(0, inspector.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM pragma_foreign_key_check"));
        }
        finally
        {
            await database.CloseAsync();
            File.Delete(path);
        }
    }
}
