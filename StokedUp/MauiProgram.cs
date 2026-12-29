using StokedUp.Constants;
using StokedUp.Data;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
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
        builder.Services.AddSingleton<INavigationService, NavigationService>();
        builder.Services.AddSingleton(_ => new LocalDatabase(AppDatabase.DatabasePath,
                                                                  AppDatabase.Flags));
        builder.Services.AddSingleton<ILocalDatabase>(sp =>
           sp.GetRequiredService<LocalDatabase>());

        //register UI services
        builder.Services.AddSingleton<IDialogService, MauiDialogService>();
        builder.Services.AddSingleton<IStokpileItemService, StokpileItemService>();
        builder.Services.AddSingleton<IShoppingListItemService, ShoppingListItemService>();
        builder.Services.AddSingleton<IItemTransferService, ItemTransferService>();
        builder.Services.AddSingleton<IItemDuplicateService, ItemDuplicateService>();
        builder.Services.AddSingleton<ICategoryService, CategoryService>();
        builder.Services.AddSingleton<ISettingsService, SettingsService>();
        builder.Services.AddSingleton<ExpirationAlertService>();
        builder.Services.AddSingleton<IExpirationAlertService>(sp => sp.GetRequiredService<ExpirationAlertService>());
        builder.Services.AddSingleton<IThemeService, ThemeService>();
#if ANDROID
        builder.Services.AddSingleton<IExpirationNotificationService, StokedUp.Platforms.Android.ExpirationNotificationService>();
#endif


        //register ViewModels
        builder.Services.AddSingleton<StokpilePageViewModel>();
        builder.Services.AddTransient<AddEditStokpileItemPageViewModel>();
        builder.Services.AddTransient<ShoppingListPageViewModel>();
        builder.Services.AddTransient<AddEditShoppingListItemPageViewModel>();
        builder.Services.AddTransient<SettingsPageViewModel>();
        builder.Services.AddTransient<ExpirationAlertsPageViewModel>();
        builder.Services.AddTransient<MainPagesViewModel>();

        //register Views
        builder.Services.AddTransient<StokpilePage>();
        builder.Services.AddTransient<AddEditStokpileItemPage>();
        builder.Services.AddTransient<ShoppingListPage>();
        builder.Services.AddTransient<AddEditShoppingListItemPage>();
        builder.Services.AddTransient<ExpirationAlertsPage>();
        builder.Services.AddTransient<SettingsPage>();

#if DEBUG
        Debug.WriteLine("StokedUp application is starting.");
#endif

        return builder.Build();
    }
}
