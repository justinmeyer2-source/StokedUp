
using StokedUp.Services;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class MainPagesViewModel : BaseViewModel
    {
        protected INavigationService NavigationService { get; }
        private readonly ISettingsService? _settingsService;
        public ICommand NavigateCommand { get; }

        public MainPagesViewModel(INavigationService navigationService, ISettingsService? settingsService)
        {
            NavigationService = navigationService;
            _settingsService = settingsService;

            NavigateCommand = new Command<string>(
                async page => await NavigationService.NavigateToAsync(page),
                page => !IsBusy && !string.IsNullOrWhiteSpace(page));
        }

        public int ExpirationAlertDays
        {
            get => _settingsService?.ExpirationAlertDays ?? SettingsService.DefaultExpirationAlertDays;
            set
            {
                if (_settingsService is null)
                    return;

                if (_settingsService.ExpirationAlertDays != value)
                {
                    _settingsService.ExpirationAlertDays = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool ExpirationNotificationsEnabled
        {
            get => _settingsService?.ExpirationNotificationsEnabled ?? SettingsService.DefaultExpirationNotificationsEnabled;
            set
            {
                if (_settingsService is null)
                    return;

                if (_settingsService.ExpirationNotificationsEnabled != value)
                {
                    _settingsService.ExpirationNotificationsEnabled = value;
                    OnPropertyChanged();
                }
            }
        }
    }
}