using StokedUp.Views;
using StokedUp.Models;
using Microsoft.Extensions.DependencyInjection;

namespace StokedUp.Services
{
    public interface INavigationService
    {
        Task NavigateToAsync(string pageName);
        Task PushAsync(Page page);
        Task PushAddEditStokpileItemPageAsync(StokpileItemTable? itemToEdit = null);
        Task PopAsync();
    }

        public class NavigationService(IServiceProvider serviceProvider) : INavigationService
         {
        private readonly IServiceProvider _serviceProvider = serviceProvider;

        private static NavigationPage? CurrentNavigationPage =>
            Application.Current?.Windows.Count > 0
                ? Application.Current.Windows[0].Page as NavigationPage
                : null;

        public async Task NavigateToAsync(string pageName)
        {
            if (CurrentNavigationPage == null)
                return;

            Page? page = pageName switch
            {
                "Stokpile" =>
                    _serviceProvider.GetRequiredService<StokpilePage>(),

                _ => null
            };

            if (page == null)
                return;

            await CurrentNavigationPage.Navigation.PopToRootAsync();

            if (page is StokpilePage)
                return;

            NavigationPage.SetHasNavigationBar(page, false);

            await CurrentNavigationPage.Navigation.PushAsync(page);
        }

        public async Task PushAsync(Page page)
        {
            if (CurrentNavigationPage == null)
                return;

            NavigationPage.SetHasNavigationBar(page, false);

            await CurrentNavigationPage.Navigation.PushAsync(page);
        }

        public async Task PushAddEditStokpileItemPageAsync(StokpileItemTable? stokpileItemToEdit = null)
        {
            var page = _serviceProvider.GetRequiredService<AddEditStokpileItemPage>();

            await page.InitializeAsync(stokpileItemToEdit);

            await PushAsync(page);
        }

        public async Task PopAsync()
        {
            if (CurrentNavigationPage == null)
                return;

            if (CurrentNavigationPage.Navigation.NavigationStack.Count > 1)
            {
                await CurrentNavigationPage.Navigation.PopAsync();
            }
        }
    }
}
