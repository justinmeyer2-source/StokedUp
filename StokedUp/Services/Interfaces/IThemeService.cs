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
        void SetTheme(AppThemeMode theme, bool force = false);
        void ToggleTheme();
    }
}
