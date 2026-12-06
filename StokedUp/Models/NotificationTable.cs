using SQLite;

namespace StokedUp.Models;

[Table("Notifications")]
public class NotificationTable
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [NotNull]
    public string Title { get; set; } = string.Empty;

    [NotNull]
    public string Message { get; set; } = string.Empty;

    [NotNull]
    public string NotificationType { get; set; } = string.Empty;

    public DateTime DateCreated { get; set; } = DateTime.Now;

    public bool IsRead { get; set; }

    public int? RelatedItemId { get; set; }
}