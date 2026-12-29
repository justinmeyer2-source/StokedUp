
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

        public App(
            StokpilePage stokpilePage,
            IThemeService themeService,
            IExpirationAlertService expirationAlertService)
        {
            _stokpilePage = stokpilePage;
            _themeService = themeService;
            _themeService.SetTheme(_themeService.CurrentTheme, force: true);
            _expirationAlertService = expirationAlertService;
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
            await RefreshExpirationNotificationsAsync();
        }

        private async void OnWindowResumed(object? sender, EventArgs e)
        {
            await RefreshExpirationNotificationsAsync();
        }

        private async Task RefreshExpirationNotificationsAsync()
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
    }
}
