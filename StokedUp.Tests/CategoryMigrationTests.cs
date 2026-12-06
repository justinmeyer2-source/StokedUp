using SQLite;
using StokedUp.Data;
using StokedUp.Services;

namespace StokedUp.Tests;

public class CategoryMigrationTests
{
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
            Assert.Equal("Herbs", await database.AddCategoryAsync(" HERBS "));
            Assert.Equal("Spices", await database.AddCategoryAsync(" Spices "));

            await database.CloseAsync();
            Assert.Contains("Spices", await database.GetCategoriesAsync());

            using var inspector = new SQLiteConnection(path);
            inspector.Execute("PRAGMA foreign_keys = ON");
            Assert.Equal(3, inspector.ExecuteScalar<int>("PRAGMA user_version"));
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
            Assert.Equal("Épices", await database.AddCategoryAsync("  épices  "));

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
            Assert.Equal(3, inspector.ExecuteScalar<int>("PRAGMA user_version"));
            Assert.DoesNotContain(inspector.GetTableInfo("Categories"), column => column.Name == "CategoryType");
            Assert.Equal(0, inspector.ExecuteScalar<int>("SELECT COUNT(*) FROM pragma_foreign_key_check"));
        }
        finally
        {
            await database.CloseAsync();
            File.Delete(path);
        }
    }

}
