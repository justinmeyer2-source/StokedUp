using SQLite;

namespace StokedUp.Models;

[Table("AppSettings")]
public class AppSettingsTable
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [NotNull, Unique]
    public string SettingKey { get; set; } = string.Empty;

    [NotNull]
    public string SettingValue { get; set; } = string.Empty;
}