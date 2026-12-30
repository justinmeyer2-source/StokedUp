using SQLite;

namespace StokedUp.Models;

[Table("Notifications")]
public class NotificationTable
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Unique, NotNull]
    public string NotificationKey { get; set; } = string.Empty;

    [NotNull]
    public string Type { get; set; } = string.Empty;

    [NotNull]
    public DateTime DateCreated { get; set; } = DateTime.Now;

    [NotNull]
    public bool IsRead { get; set; }

    public int? StokpileItemId { get; set; }

    public int? LastKnownAlertState { get; set; }
}