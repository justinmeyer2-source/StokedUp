using System;
using System.Collections.Generic;
using System.Text;

namespace StokedUp.Services
{
    public enum AppThemeMode
    {
        Light,
        Dark
    }

    public interface IThemeService
    {
        AppThemeMode CurrentTheme { get; }
        void SetTheme(AppThemeMode theme);
        void ToggleTheme();
    }

    public class ThemeService : IThemeService
    {
        private const string ThemePreferenceKey = "AppThemeMode";

        public AppThemeMode CurrentTheme { get; private set; }

        public ThemeService()
        {
            //Load saved preference (default = Light)
            var saved = Preferences.Default.Get(ThemePreferenceKey, nameof(AppThemeMode.Light));
            CurrentTheme = Enum.TryParse(saved, out AppThemeMode mode) ? mode : AppThemeMode.Light;
            ApplyTheme(CurrentTheme);
        }

        public void SetTheme(AppThemeMode theme)
        {
            if (CurrentTheme == theme) return;

            CurrentTheme = theme;
            Preferences.Default.Set(ThemePreferenceKey, theme.ToString());
            ApplyTheme(theme);
        }

        public void ToggleTheme()
        {
            SetTheme(CurrentTheme == AppThemeMode.Light
                ? AppThemeMode.Dark
                : AppThemeMode.Light);
        }

        private static void ApplyTheme(AppThemeMode theme)
        {
            var app = Application.Current;
            if (app?.Resources is null) return;

            // Remove any previously merged theme dictionaries
            var existing = app.Resources.MergedDictionaries
                .Where(d => d.Source?.OriginalString?.Contains("Theme") == true)
                .ToList();

            foreach (var dict in existing)
                app.Resources.MergedDictionaries.Remove(dict);

            //Load correct theme
            ResourceDictionary themeDict = theme switch
            {
                AppThemeMode.Dark => new ResourceDictionary
                {
                    Source = new Uri("Resources/Themes/DarkTheme.xaml", UriKind.Relative)
                },
                _ => new ResourceDictionary
                {
                    Source = new Uri("Resources/Themes/LightTheme.xaml", UriKind.Relative)
                }
            };

            app.Resources.MergedDictionaries.Add(themeDict);
        }
    }
}
