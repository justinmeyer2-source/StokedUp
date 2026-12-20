using StokedUp.Data;
using StokedUp.Models;
using Microsoft.Maui.Storage;

namespace StokedUp.Services
{
    public interface ISettingsService
    {
        IReadOnlyList<int> ExpirationAlertDayValues { get; }
        IReadOnlyList<string> ExpirationAlertOptions { get; }
        int ExpirationAlertDays { get; set; }
        bool SendExpirationNotifications { get; set; }

        string FormatExpirationAlertOption(int days);
        int ParseExpirationAlertDays(string? option);
    }

    public sealed class SettingsService : ISettingsService
    {
        private const string ExpirationAlertDaysKey = "ExpirationAlertDays";
        private const string SendExpirationNotificationsKey = "SendExpirationNotifications";

        public const int DefaultExpirationAlertDays = 7;
        public const bool DefaultSendExpirationNotifications = true;

        public IReadOnlyList<int> ExpirationAlertDayValues { get; } = [1, 3, 5, 7, 14];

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
            return sanitized == 1 ? "1 day" : $"{sanitized} days";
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

        private int SanitizeDays(int days) =>
            ExpirationAlertDayValues.Contains(days) ? days : DefaultExpirationAlertDays;
    }
}
