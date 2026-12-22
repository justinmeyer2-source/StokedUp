using StokedUp.Services;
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

            NavigateCommand = new Command<MainDestination>(
                async destination => await NavigationService.NavigateToAsync(destination),
                _ => !IsBusy);
        }
    }
}
