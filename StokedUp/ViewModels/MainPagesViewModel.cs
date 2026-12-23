using StokedUp.Services;
using StokedUp.Services.Interfaces;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class MainPagesViewModel : BaseViewModel
    {

        protected INavigationService NavigationService { get; }

        public ICommand NavigateCommand { get; }


        public MainPagesViewModel(INavigationService navigationService)
        {
            NavigationService = navigationService;

            NavigateCommand = new Command<string>(
                async page => await NavigationService.NavigateToAsync(page),
                page => !IsBusy && !string.IsNullOrWhiteSpace(page));
        }
    }
}
