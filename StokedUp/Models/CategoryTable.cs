using SQLite;

namespace StokedUp.Models;

[Table("Categories")]
public class CategoryTable
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [NotNull]
    public string Name { get; set; } = string.Empty;

    [NotNull, Unique]
    public string NameKey { get; set; } = string.Empty;

    [NotNull]
    public int DefaultCategoryExpirationDays { get; set; }

    [Ignore]
    public DateTime DefaultCategoryExpirationDate { get; set; } = DateTime.Today.AddDays(14);

    [NotNull]
    public int SortOrder { get; set; }
}
