using StokedUp.Data;
using StokedUp.Constants;
using StokedUp.Services.Interfaces;

namespace StokedUp.Services
{

    public sealed class SettingsService : ISettingsService
    {
        public const int DefaultExpirationAlertDays = 7;
        public const bool DefaultSendExpirationNotifications = true;
        public const string DefaultAppTheme = "System";

        private readonly ILocalDatabase _database;
        private readonly SemaphoreSlim _initializationLock = new(1, 1);

        private bool _isInitialized;
        private int _expirationAlertDays = DefaultExpirationAlertDays;
        private bool _sendExpirationNotifications = DefaultSendExpirationNotifications;
        private bool _notificationPermissionRequested;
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
                    await _database.GetAppSettingAsync(AppSettingKeys.ExpirationAlertDays);

                string? notificationsValue =
                    await _database.GetAppSettingAsync(AppSettingKeys.SendExpirationNotifications);

                string? permissionRequestedValue =
                    await _database.GetAppSettingAsync(AppSettingKeys.NotificationPermissionRequested);

                string? themeValue =
                    await _database.GetAppSettingAsync(AppSettingKeys.AppTheme);

                _expirationAlertDays = int.TryParse(daysValue, out int days)
                    ? SanitizeDays(days)
                    : DefaultExpirationAlertDays;

                _sendExpirationNotifications =
                    bool.TryParse(notificationsValue, out bool enabled)
                        ? enabled
                        : DefaultSendExpirationNotifications;

                _notificationPermissionRequested =
                   bool.TryParse(permissionRequestedValue, out bool permissionRequested)
                           && permissionRequested;

                _appTheme = themeValue is "System" or "Light" or "Dark"
                    ? themeValue
                    : DefaultAppTheme;


                await _database.SetAppSettingAsync(
                    AppSettingKeys.ExpirationAlertDays,
                    _expirationAlertDays.ToString());

                await _database.SetAppSettingAsync(
                    AppSettingKeys.SendExpirationNotifications,
                    _sendExpirationNotifications.ToString().ToLowerInvariant());

                await _database.SetAppSettingAsync(
                    AppSettingKeys.NotificationPermissionRequested,
                    _notificationPermissionRequested.ToString().ToLowerInvariant());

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

        public async Task<int> GetExpirationAlertDaysAsync()
        {
            await InitializeAsync();
            return _expirationAlertDays;
        }

        public async Task SetExpirationAlertDaysAsync(int days)
        {
            await InitializeAsync();

            int sanitized = SanitizeDays(days);

            if (_expirationAlertDays == sanitized)
                return;

            await _database.SetAppSettingAsync(
                AppSettingKeys.ExpirationAlertDays,
                sanitized.ToString());

            _expirationAlertDays = sanitized;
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

        public async Task<bool> GetNotificationPermissionRequestedAsync()
        {
            await InitializeAsync();
            return _notificationPermissionRequested;
        }

        public async Task SetNotificationPermissionRequestedAsync(bool requested)
        {
            await InitializeAsync();

            if (_notificationPermissionRequested == requested)
                return;

            await _database.SetAppSettingAsync(
                AppSettingKeys.NotificationPermissionRequested,
                requested.ToString().ToLowerInvariant());

            _notificationPermissionRequested = requested;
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

        public int ParseExpirationAlertDays(string? option)
        {
            if (string.IsNullOrWhiteSpace(option))
                return DefaultExpirationAlertDays;

            foreach (int days in ExpirationAlertDayValues)
            {
                if (string.Equals(option.Trim(), FormatExpirationAlertOption(days),
                    StringComparison.OrdinalIgnoreCase))
                {
                    return days;
                }
            }
            return DefaultExpirationAlertDays;
        }

        private int SanitizeDays(int days) =>
            ExpirationAlertDayValues.Contains(days) ? days : DefaultExpirationAlertDays;
    }
}