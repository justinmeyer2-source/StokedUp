
using StokedUp.Constants;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using StokedUp.Views;

namespace StokedUp
{
    public sealed partial class App : Application
    {
        private readonly IThemeService _themeService;
        private readonly ISettingsService _settingsService;
        private readonly StokpilePage _stokpilePage;
        private readonly IExpirationAlertService _expirationAlertService;

        public App(StokpilePage stokpilePage, IThemeService themeService, ISettingsService settingsService, IExpirationAlertService expirationAlertService)
        {
            _stokpilePage = stokpilePage;
            _themeService = themeService;
            _settingsService = settingsService;
            _expirationAlertService = expirationAlertService;

            AppThemeMode initialMode = GetCachedThemeMode();
            _themeService.SetTheme(initialMode, force: true);
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = new Window(new NavigationPage(_stokpilePage));

            window.Created += OnWindowCreated;
            window.Resumed += OnWindowResumed;

            return window;
        }

        private async void OnWindowCreated(object? sender, EventArgs e)
        {
            try
            {
                await _settingsService.InitializeAsync();
                string savedTheme = await _settingsService.GetAppThemeAsync();
                AppThemeMode mode = savedTheme switch
                {
                    "Dark" => AppThemeMode.Dark,
                    "Light" => AppThemeMode.Light,
                    _ => AppThemeMode.System
                };

                _themeService.SetTheme(mode, force: true);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to apply saved app theme: {ex.Message}");
            }
            try
            {
                await _expirationAlertService.RefreshUnreadAlertCountAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to refresh expiration notifications: {ex.Message}");
            }
        }

        private async void OnWindowResumed(object? sender, EventArgs e)
        {
            try
            {
                await _expirationAlertService.RefreshUnreadAlertCountAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to refresh expiration notifications: {ex.Message}");
            }
        }

        private static AppThemeMode GetCachedThemeMode()
        {
            string cachedTheme = Preferences.Default.Get(
                AppSettingKeys.AppTheme,
                SettingsService.DefaultAppTheme);

            return cachedTheme switch
            {
                "Dark" => AppThemeMode.Dark,
                "Light" => AppThemeMode.Light,
                _ => AppThemeMode.System
            };
        }
    }
}