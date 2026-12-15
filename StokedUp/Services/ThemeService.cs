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

            // Remove old theme dictionaries
            var toRemove = app.Resources.MergedDictionaries
                .Where(d => d.Source?.OriginalString?.Contains("Theme", StringComparison.OrdinalIgnoreCase) == true)
                .ToList();

            foreach (var d in toRemove)
                app.Resources.MergedDictionaries.Remove(d);

            // Load new theme
            var themeDict = new ResourceDictionary
            {
                Source = new Uri(
                    theme == AppThemeMode.Dark
                        ? "Resources/Themes/DarkTheme.xaml"
                        : "Resources/Themes/LightTheme.xaml",
                    UriKind.Relative)
            };

            app.Resources.MergedDictionaries.Add(themeDict);

            // Force visual tree to re-evaluate DynamicResources
            if (app.Windows.Count > 0 && app.Windows[0].Page is not null)
            {
                // This is a lightweight way to trigger a refresh
                var currentPage = app.Windows[0].Page;
                app.Windows[0].Page = null;
                app.Windows[0].Page = currentPage;
            }
        }
    }
}
