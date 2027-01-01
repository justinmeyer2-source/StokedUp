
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
            _themeService.SetTheme(AppThemeMode.System, force: true);
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = new Window(new NavigationPage(_stokpilePage));

            window.Created += OnWindowCreated;
            window.Resumed += OnWindowResumed;
            window.Activated += OnFirstActivation;

            // The Android job can be delayed or disabled. Keep the open app current
            // across midnight even when device reminders are turned off.
            var date = DateTime.Today;
            var timer = window.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromMinutes(1);
            timer.Tick += (_, _) =>
            {
                if (date == DateTime.Today)
                    return;
                date = DateTime.Today;
                OnWindowResumed(window, EventArgs.Empty);
            };
            window.Activated += (_, _) =>
            {
                date = DateTime.Today;
                timer.Start();
            };
            window.Stopped += (_, _) => timer.Stop();
            window.Destroying += (_, _) => timer.Stop();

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
        }

        private async void OnFirstActivation(object? sender, EventArgs e)
        {
            // The permission dialog can activate the window again.
            if (sender is Window window)
                window.Activated -= OnFirstActivation;

            try
            {
                bool permissionAlreadyRequested = await _settingsService.GetNotificationPermissionRequestedAsync();
                if (OperatingSystem.IsAndroidVersionAtLeast(33) && !permissionAlreadyRequested &&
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
                await _expirationAlertService.CheckRemindersAsync(CancellationToken.None);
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
                await _expirationAlertService.CheckRemindersAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to refresh expiration notifications: {ex.Message}");
            }
        }
    }
}
