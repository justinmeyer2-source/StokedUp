using SQLite;

namespace StokedUp.Models
{
    [Table("ShoppingListItems")]
    public class ShoppingListItemTable
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [NotNull]
        public string Name { get; set; } = string.Empty;

        [NotNull]
        public double Quantity { get; set; }

        public string Unit { get; set; } = string.Empty;

        public int CategoryId { get; set; }

        [Ignore]
        public string Category { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;

        public string Notes { get; set; } = string.Empty;

        public bool IsChecked { get; set; }
    }
}