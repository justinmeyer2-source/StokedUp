using System;
using System.Collections.Generic;
using System.Text;

namespace StokedUp.Services.Interfaces
{
    public enum AppThemeMode
    {
        System,
        Light,
        Dark
    }

    public interface IThemeService
    {
        AppThemeMode SelectedTheme { get; }
        AppThemeMode EffectiveTheme { get; }
        AppThemeMode CurrentTheme => EffectiveTheme;
        void SetTheme(AppThemeMode theme, bool force = false);
        void ToggleTheme();
    }
}
