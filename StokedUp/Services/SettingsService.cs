using StokedUp.Data;
using StokedUp.Constants;
using StokedUp.Services.Interfaces;

namespace StokedUp.Services
{

    public sealed class SettingsService : ISettingsService
    {
        public const int DefaultExpirationAlertDaysBefore = 7;
        public const bool DefaultSendExpirationNotifications = true;
        public const string DefaultAppTheme = "System";

        private readonly ILocalDatabase _database;
        private readonly SemaphoreSlim _initializationLock = new(1, 1);

        private bool _isInitialized;
        private int _expirationAlertDaysBefore = DefaultExpirationAlertDaysBefore;
        private bool _sendExpirationNotifications = DefaultSendExpirationNotifications;
        private string _appTheme = DefaultAppTheme;

        // STOK-297: Available expiration notification and alert preferences.
        public IReadOnlyList<int> ExpirationAlertDayValues { get; } = [3, 5, 7, 10, 14];

        public IReadOnlyList<string> ExpirationAlertOptions { get; }

        public SettingsService(ILocalDatabase database)
        {
            _database = database;

            ExpirationAlertOptions = ExpirationAlertDayValues
                .Select(FormatExpirationAlertOption)
                .ToList();
        }

        public async Task InitializeAsync()
        {
            if (_isInitialized)
                return;

            await _initializationLock.WaitAsync();

            try
            {
                if (_isInitialized)
                    return;

                string? daysValue =
                    await _database.GetAppSettingAsync(AppSettingKeys.ExpirationAlertDaysBefore);

                string? notificationsValue =
                    await _database.GetAppSettingAsync(AppSettingKeys.SendExpirationNotifications);

                string? themeValue =
                    await _database.GetAppSettingAsync(AppSettingKeys.AppTheme);

                _expirationAlertDaysBefore = int.TryParse(daysValue, out int days)
                    ? SanitizeDays(days)
                    : DefaultExpirationAlertDaysBefore;

                _sendExpirationNotifications =
                    bool.TryParse(notificationsValue, out bool enabled)
                        ? enabled
                        : DefaultSendExpirationNotifications;

                _appTheme = themeValue is "System" or "Light" or "Dark"
                   ? themeValue
                   : DefaultAppTheme;

                await _database.SetAppSettingAsync(
                    AppSettingKeys.ExpirationAlertDaysBefore,
                    _expirationAlertDaysBefore.ToString());

                await _database.SetAppSettingAsync(
                    AppSettingKeys.SendExpirationNotifications,
                    _sendExpirationNotifications.ToString().ToLowerInvariant());

                await _database.SetAppSettingAsync(
                    AppSettingKeys.AppTheme,
                    _appTheme);

                _isInitialized = true;
            }
            finally
            {
                _initializationLock.Release();
            }
        }

        public async Task<int> GetExpirationAlertDaysBeforeAsync()
        {
            await InitializeAsync();
            return _expirationAlertDaysBefore;
        }

        public async Task SetExpirationAlertDaysBeforeAsync(int days)
        {
            await InitializeAsync();

            int sanitized = SanitizeDays(days);

            if (_expirationAlertDaysBefore == sanitized)
                return;

            await _database.SetAppSettingAsync(
                AppSettingKeys.ExpirationAlertDaysBefore,
                sanitized.ToString());

            _expirationAlertDaysBefore = sanitized;
        }

        public async Task<bool> GetSendExpirationNotificationsAsync()
        {
            await InitializeAsync();
            return _sendExpirationNotifications;
        }

        public async Task SetSendExpirationNotificationsAsync(bool enabled)
        {
            await InitializeAsync();

            if (_sendExpirationNotifications == enabled)
                return;

            await _database.SetAppSettingAsync(
                AppSettingKeys.SendExpirationNotifications,
                enabled.ToString().ToLowerInvariant());

            _sendExpirationNotifications = enabled;
        }

        public async Task<string> GetAppThemeAsync()
        {
            await InitializeAsync();
            return _appTheme;
        }

        public async Task SetAppThemeAsync(string theme)
        {
            await InitializeAsync();

            if (theme is not ("System" or "Light" or "Dark"))
                return;

            if (_appTheme == theme)
                return;

            await _database.SetAppSettingAsync(
                AppSettingKeys.AppTheme,
                theme);

            _appTheme = theme;
        }

        public string FormatExpirationAlertOption(int days)
        {
            int sanitized = SanitizeDays(days);

            return $"{sanitized} days";
        }

        public int ParseExpirationAlertDaysBefore(string? option)
        {
            if (string.IsNullOrWhiteSpace(option))
                return DefaultExpirationAlertDaysBefore;

            string numberPart = new(
                option.TakeWhile(char.IsDigit).ToArray());

            return int.TryParse(numberPart, out int parsed)
                ? SanitizeDays(parsed)
                : DefaultExpirationAlertDaysBefore;
        }

        public async Task<bool> GetNotificationPermissionRequestedAsync()
        {
            await InitializeAsync();

            string? value = await _database.GetAppSettingAsync(
                AppSettingKeys.NotificationPermissionRequested);

            return bool.TryParse(value, out bool requested) && requested;
        }
        public async Task SetNotificationPermissionRequestedAsync(bool requested)
        {
            await InitializeAsync();

            await _database.SetAppSettingAsync(AppSettingKeys.NotificationPermissionRequested,
                requested.ToString().ToLowerInvariant());
        }

        private int SanitizeDays(int days) =>
            ExpirationAlertDayValues.Contains(days) ? days : DefaultExpirationAlertDaysBefore;
    }
}