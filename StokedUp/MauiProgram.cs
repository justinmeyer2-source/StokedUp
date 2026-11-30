using StokedUp.Data;
using StokedUp.Services;
using StokedUp.ViewModels;
using StokedUp.Views;
using System.Diagnostics;

namespace StokedUp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        //register database and navigation as singleton service
        builder.Services.AddSingleton<LocalDatabase>();
        builder.Services.AddSingleton<INavigationService, NavigationService>();

        //register ViewModels
        builder.Services.AddTransient<StokpileViewModel>();
        builder.Services.AddTransient<AddStokpileItemViewModel>();
        // builder.Services.AddTransient<EditStokpileItemViewModel>();

        //register Views
        builder.Services.AddTransient<StokpilePage>();
        //builder.Services.AddTransient<AddStokpileItemPage>();
        // builder.Services.AddTransient<EditStokpileItemPage>();

#if DEBUG
        Debug.WriteLine("StokedUp application is starting.");
#endif

        return builder.Build();
    }
}
