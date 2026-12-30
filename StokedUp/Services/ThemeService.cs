using System.Linq;
using Microsoft.Maui;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using StokedUp.Resources.Themes;
using StokedUp.Services.Interfaces;

namespace StokedUp.Services
{
    public class ThemeService : IThemeService
    {
        private bool _isSubscribedToSystemTheme;
        public AppThemeMode SelectedTheme { get; private set; } = AppThemeMode.System;
        public AppThemeMode EffectiveTheme { get; private set; } = AppThemeMode.Light;

        public void SetTheme(AppThemeMode theme, bool force = false)
        {
            if (!force && SelectedTheme == theme)
                return;

            SelectedTheme = theme;
            SyncSystemThemeSubscription(theme);
            ApplyTheme(force);
        }

        public void ToggleTheme()
        {
            //Cycles System -> Light -> Dark -> System (or flips EffectiveTheme if preferred)
            AppThemeMode next = SelectedTheme switch
            {
                AppThemeMode.System => AppThemeMode.Light,
                AppThemeMode.Light => AppThemeMode.Dark,
                _ => AppThemeMode.System
            };

            SetTheme(next);
        }

        private void SyncSystemThemeSubscription(AppThemeMode selectedTheme)
        {
            var app = Application.Current;
            if (app is null)
                return;

            if (selectedTheme == AppThemeMode.System)
            {
                if (!_isSubscribedToSystemTheme)
                {
                    app.RequestedThemeChanged += OnSystemRequestedThemeChanged;
                    _isSubscribedToSystemTheme = true;
                }
            }
            else if (_isSubscribedToSystemTheme)
            {
                app.RequestedThemeChanged -= OnSystemRequestedThemeChanged;
                _isSubscribedToSystemTheme = false;
            }
        }

        private void OnSystemRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
        {
            if (SelectedTheme != AppThemeMode.System)
                return;

            ApplyTheme(force: false);
        }

        private void ApplyTheme(bool force)
        {
            void Apply()
            {
                var app = Application.Current;
                if (app?.Resources is null)
                    return;

                app.UserAppTheme = SelectedTheme switch
                {
                    AppThemeMode.Dark => AppTheme.Dark,
                    AppThemeMode.Light => AppTheme.Light,
                    _ => AppTheme.Unspecified
                };

                AppThemeMode resolved = SelectedTheme switch
                {
                    AppThemeMode.Dark => AppThemeMode.Dark,
                    AppThemeMode.Light => AppThemeMode.Light,
                    _ => app.RequestedTheme == AppTheme.Dark
                        ? AppThemeMode.Dark
                        : AppThemeMode.Light
                };

                bool dictionaryAlreadyMatches =
                    app.Resources.MergedDictionaries.Any(d =>
                        resolved == AppThemeMode.Dark ? d is DarkTheme : d is LightTheme);

                if (!force && EffectiveTheme == resolved && dictionaryAlreadyMatches)
                    return;

                EffectiveTheme = resolved;

                var existingThemes = app.Resources.MergedDictionaries
                    .Where(d => d is LightTheme or DarkTheme)
                    .ToList();

                foreach (var old in existingThemes)
                    app.Resources.MergedDictionaries.Remove(old);

                ResourceDictionary themeDict = resolved == AppThemeMode.Dark
                    ? new DarkTheme()
                    : new LightTheme();

                app.Resources.MergedDictionaries.Add(themeDict);
            }

            if (MainThread.IsMainThread)
                Apply();
            else
                MainThread.BeginInvokeOnMainThread(Apply);
        }
    }
}