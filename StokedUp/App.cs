
using StokedUp.Constants;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using StokedUp.Views;

namespace StokedUp
{
    public sealed partial class App : Application
    {
        private readonly IThemeService _themeService;
        private readonly StokpilePage _stokpilePage;
        private readonly IExpirationAlertService _expirationAlertService;

        private readonly ISettingsService _settingsService;

        public App(StokpilePage stokpilePage, IThemeService themeService,
            IExpirationAlertService expirationAlertService, ISettingsService settingsService)
        {
            _stokpilePage = stokpilePage;
            _themeService = themeService;
            _themeService.SetTheme(_themeService.CurrentTheme, force:true);
            _expirationAlertService = expirationAlertService;
            _settingsService = settingsService;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = new Window(new NavigationPage(_stokpilePage));
            window.Activated += OnFirstActivation;

            return window;
        }

        private async void OnFirstActivation(object? sender, EventArgs e)
        {
            // The permission dialog can activate the window again.
            if (sender is Window window)
                window.Activated -= OnFirstActivation;

            try
            {
                if (OperatingSystem.IsAndroidVersionAtLeast(33) &&
                    !Preferences.Default.Get(AppSettingKeys.NotificationPermissionRequested, false) &&
                    await _settingsService.GetSendExpirationNotificationsAsync())
                {
                    await _expirationAlertService.RequestNotificationPermissionAsync();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to request notification permission: {ex.Message}");
            }

            try
            {
                await _expirationAlertService.RefreshUnreadAlertCountAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to initialize expiration notifications: {ex.Message}");
            }
        }
    }
}
