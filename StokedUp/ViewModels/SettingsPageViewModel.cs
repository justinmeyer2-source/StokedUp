using StokedUp.Constants;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class SettingsPageViewModel : MainPagesViewModel
    {
        private readonly LocalDatabase _database;
        private readonly IDialogService _dialogs;

        //ThemeService here//

        public ObservableCollection<CategoryTable> Categories { get; } = [];


        //Get theme options here//


        //Expiration alert days
        public List<string> ExpirationDaysDisplayOptions { get; } =
                            ["3 days", "5 days", "7 days", "10 days", "14 days"];
        public List<int> ExpirationDaysOptions { get; } = [3, 5, 7, 10, 14];

        //Keep underlying int value for storage
        private int _expirationAlertDays = 7;
        public int ExpirationAlertDays
        {
            get => _expirationAlertDays;
            set
            {
                if (SetProperty(ref _expirationAlertDays, value))
                    Preferences.Default.Set(AppSettingKeys.ExpirationAlertDaysBefore, value.ToString());
                    OnPropertyChanged(nameof(SelectedExpirationDaysDisplay));
            }
        }

        //Helper used by the Picker
        public string SelectedExpirationDaysDisplay
        {
            get => $"{ExpirationAlertDays} days";
            set
            {
                if (int.TryParse(Preferences.Default.Get(AppSettingKeys.ExpirationAlertDaysBefore, "7"), out var days) &&
                    ExpirationDaysDisplayOptions.Contains($"{days} days"))
                {
                    ExpirationAlertDays = days;
                }
            }
        }

        //Categories popup visibility
        private bool _isCategoriesPopupVisible;
        public bool IsCategoriesPopupVisible
        {
            get => _isCategoriesPopupVisible;
            set => SetProperty(ref _isCategoriesPopupVisible, value);
        }

        public ICommand OpenCategoriesCommand { get; }
        public ICommand CloseCategoriesCommand { get; }
        public ICommand AddCategoryCommand { get; }
        public ICommand DeleteCategoryCommand { get; }
        public ICommand EditCategoryNameCommand { get; }
        public ICommand SaveCategoryDaysCommand { get; }


        public SettingsPageViewModel(LocalDatabase database,
                                     INavigationService navigationService,
                                     IDialogService dialogs)
                                    : base(navigationService)
        {
            _database = database;
            _dialogs = dialogs;
            //themeService//

            //Load current (include theme later)
            if (int.TryParse(Preferences.Default.Get(AppSettingKeys.ExpirationAlertDaysBefore, "7"), out var days)
            && ExpirationDaysOptions.Contains(days))
            { 
                ExpirationAlertDays = days;
            }

            //OpenCategoriesCommand = new Command(async () => await OpenCategoriesAsync());

            //CloseCategoriesCommand = new Command(() => IsCategoriesPopupVisible = false);

            //AddCategoryCommand = new Command(async () => await AddCategoryAsync());

            //DeleteCategoryCommand = new Command<CategoryTable>(async c => await DeleteCategoryAsync(c));

            //EditCategoryNameCommand = new Command<CategoryTable>(async c => await EditCategoryNameAsync(c));

            //SaveCategoryDaysCommand = new Command<CategoryTable>(async c => await SaveCategoryDaysAsync(c));
        }
    }
}
