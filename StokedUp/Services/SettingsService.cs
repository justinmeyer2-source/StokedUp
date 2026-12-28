using StokedUp.Data;
using StokedUp.Models;
using Microsoft.Maui.Storage;

namespace StokedUp.Services
{

    public sealed class SettingsService : ISettingsService
    {
        private const string ExpirationAlertDaysKey = "ExpirationAlertDays";
        private const string SendExpirationNotificationsKey = "SendExpirationNotifications";
        private const string ReadAlertKeysPreference = "ReadExpirationAlertKeysPreference";

        public const int DefaultExpirationAlertDays = 7;
        public const bool DefaultSendExpirationNotifications = true;

        // STOK-297: Available expiration notification and alert preferences.
        public IReadOnlyList<int> ExpirationAlertDayValues { get; } = [3, 5, 7, 10, 14];

        public IReadOnlyList<string> ExpirationAlertOptions { get; }

        public SettingsService()
        {
            ExpirationAlertOptions = ExpirationAlertDayValues
                .Select(FormatExpirationAlertOption)
                .ToList();
        }

        public int ExpirationAlertDays
        {
            get => SanitizeDays(Preferences.Default.Get(ExpirationAlertDaysKey, DefaultExpirationAlertDays));
            set
            {
                int sanitized = SanitizeDays(value);
                if (ExpirationAlertDays == sanitized)
                    return;

                Preferences.Default.Set(ExpirationAlertDaysKey, sanitized);
            }
        }

        public bool SendExpirationNotifications
        {
            get => Preferences.Default.Get(SendExpirationNotificationsKey, DefaultSendExpirationNotifications);
            set
            {
                if (SendExpirationNotifications == value)
                    return;

                Preferences.Default.Set(SendExpirationNotificationsKey, value);
            }
        }

        public string FormatExpirationAlertOption(int days)
        {
            int sanitized = SanitizeDays(days);
            return $"{sanitized} days";
        }

        public int ParseExpirationAlertDays(string? option)
        {
            if (string.IsNullOrWhiteSpace(option))
                return DefaultExpirationAlertDays;

            string numberPart = new string(option.TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(numberPart, out int parsed)
                ? SanitizeDays(parsed)
                : DefaultExpirationAlertDays;
        }

        public IReadOnlyCollection<string> GetReadExpirationAlertKeys()
        {
            string raw = Preferences.Default.Get(
                ReadAlertKeysPreference,
                string.Empty);

            if (string.IsNullOrWhiteSpace(raw))
                return Array.Empty<string>();

            return raw.Split('|', StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }

        public void SaveReadExpirationAlertKeys(IEnumerable<string> keys)
        {
            Preferences.Default.Set(
                ReadAlertKeysPreference,
                string.Join('|', keys.Distinct(StringComparer.Ordinal)));
        }

         private int SanitizeDays(int days) =>
                ExpirationAlertDayValues.Contains(days) ? days : DefaultExpirationAlertDays;
    }
}