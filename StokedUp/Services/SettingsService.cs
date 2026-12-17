using StokedUp.Data;
using StokedUp.Models;

namespace StokedUp.Services
{
    public interface ISettingsService
    {
        int ExpirationAlertDays { get; set; }
        bool ExpirationNotificationsEnabled { get; set; }
    }

    public sealed class SettingsService : ISettingsService
    {
        private const string ExpirationAlertDaysKey = "ExpirationAlertDays";
        private const string ExpirationNotificationsEnabledKey = "ExpirationNotificationsEnabled";

        public const int DefaultExpirationAlertDays = 7;
        public const bool DefaultExpirationNotificationsEnabled = true;

        public int ExpirationAlertDays
        {
            get => Preferences.Default.Get(ExpirationAlertDaysKey, DefaultExpirationAlertDays);
            set
            {
                // Clamp to a sensible non-negative range (e.g., 0 to 365 days)
                int sanitized = Math.Clamp(value, 0, 365);
                Preferences.Default.Set(ExpirationAlertDaysKey, sanitized);
            }
        }

        public bool ExpirationNotificationsEnabled
        {
            get => Preferences.Default.Get(ExpirationNotificationsEnabledKey, DefaultExpirationNotificationsEnabled);
            set => Preferences.Default.Set(ExpirationNotificationsEnabledKey, value);
        }
    }
}
