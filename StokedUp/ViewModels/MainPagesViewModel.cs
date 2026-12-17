
using StokedUp.Services;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class MainPagesViewModel : BaseViewModel
    {
        protected INavigationService NavigationService { get; }
        public ICommand NavigateCommand { get; }
        private readonly ISettingsService? _settingsService;

        private const string ExpirationAlertDaysKey = "ExpirationAlertDays";
        private const int DefaultExpirationAlertDays = 7;

        public List<int> ExpirationAlertDayOptions { get; } = [1, 3, 5, 7, 14, 30];

        private int _selectedExpirationAlertDays;
        public int SelectedExpirationAlertDays
        {
            get => _selectedExpirationAlertDays;
            set
            {
                if (SetProperty(ref _selectedExpirationAlertDays, value))
                {
                    Preferences.Default.Set(ExpirationAlertDaysKey, value);
                    OnPropertyChanged(nameof(SelectedExpirationAlertLabel));
                }
            }
        }

        public string SelectedExpirationAlertLabel =>
            SelectedExpirationAlertDays == 1 ? "1 day" : $"{SelectedExpirationAlertDays} days";

        public MainPagesViewModel(INavigationService navigationService)
        {
            NavigationService = navigationService;

            int savedDays = Preferences.Default.Get(ExpirationAlertDaysKey, DefaultExpirationAlertDays);
            _selectedExpirationAlertDays = ExpirationAlertDayOptions.Contains(savedDays)
                ? savedDays
                : DefaultExpirationAlertDays;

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