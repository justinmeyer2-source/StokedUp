using SQLite;
using StokedUp.Data;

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
            Assert.Equal(1, inspector.ExecuteScalar<int>("PRAGMA user_version"));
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
}
