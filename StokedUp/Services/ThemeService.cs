using System.Linq;
using Microsoft.Maui;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using StokedUp.Resources.Themes;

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
        void SetTheme(AppThemeMode theme, bool force = false);
        void ToggleTheme();
    }

    public class ThemeService : IThemeService
    {
        private const string ThemePreferenceKey = "AppThemeMode";

        public AppThemeMode CurrentTheme { get; private set; }

        public ThemeService()
        {
            var saved = Preferences.Default.Get(ThemePreferenceKey, nameof(AppThemeMode.Light));
            CurrentTheme = Enum.TryParse(saved, out AppThemeMode mode) ? mode : AppThemeMode.Light;
        }

        public void SetTheme(AppThemeMode theme, bool force = false)
        {
            if (!force && CurrentTheme == theme)
                return;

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
            void Apply()
            {
                var app = Application.Current;
                if (app?.Resources is null)
                    return;

                app.UserAppTheme = theme == AppThemeMode.Dark 
                    ? AppTheme.Dark 
                    : AppTheme.Light;

                var existingThemes = app.Resources.MergedDictionaries
                    .Where(d => d is LightTheme or DarkTheme)
                    .ToList();

                foreach (var old in existingThemes)
                    app.Resources.MergedDictionaries.Remove(old);

                ResourceDictionary themeDict = theme == AppThemeMode.Dark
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