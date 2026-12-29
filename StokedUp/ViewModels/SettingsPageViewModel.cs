using StokedUp.Constants;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class SettingsPageViewModel : MainPagesViewModel
    {
        private readonly ICategoryService _categoryService;
        private readonly IDialogService _dialogs;
        private readonly ISettingsService _settingsService;
        private readonly IExpirationAlertService _expirationAlertService;
        private readonly IThemeService _themeService;
        private readonly SemaphoreSlim _settingsSaveLock = new(1, 1);

        public ObservableCollection<CategoryTable> Categories { get; } = [];


        //Minimum default expiration dates for transferred shopping list items based on their category
        public static DateTime MinimumDefaultCategoryExpiration => DateTime.Today;


        //Settings XAML binding
        public IReadOnlyList<string> ExpirationAlertOptions => _settingsService.ExpirationAlertOptions;

        private int _expirationAlertDays = SettingsService.DefaultExpirationAlertDays;
        public int ExpirationAlertDays
        {
            get => _expirationAlertDays;
            set
            {
                if (!SetProperty(ref _expirationAlertDays, value))
                    return;

                string expectedOption =
                    _settingsService.FormatExpirationAlertOption(value);

                if (_selectedExpirationAlertOption != expectedOption)
                {
                    _selectedExpirationAlertOption = expectedOption;
                    OnPropertyChanged(nameof(SelectedExpirationAlertOption));
                }

                _ = SaveExpirationAlertDaysAsync();
            }
        }

        private string _selectedExpirationAlertOption = "7 days";
        public string SelectedExpirationAlertOption
        {
            get => _selectedExpirationAlertOption;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    return;

                if (SetProperty(ref _selectedExpirationAlertOption, value))
                {
                    ExpirationAlertDays =
                        _settingsService.ParseExpirationAlertDays(value);
                }
            }
        }

        //Bound to SettingsXAML toggle
        private bool _sendExpirationNotifications = true;

        public bool SendExpirationNotifications
        {
            get => _sendExpirationNotifications;
            set
            {
                if (!SetProperty(ref _sendExpirationNotifications, value))
                return;

            OnPropertyChanged(nameof(IsNotificationPermissionBlocked));
            OnPropertyChanged(nameof(NotificationStatusMessage));

            _ = SaveSendExpirationNotificationsAsync();
            }
        }

        // STOK-299: Track Android system notification permissions
        // separately from the user's saved notification preference.
        private bool _systemNotificationsEnabled;

        public bool SystemNotificationsEnabled
        {
            get => _systemNotificationsEnabled;
            private set
            {
                if (_systemNotificationsEnabled == value)
                    return;

                _systemNotificationsEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotificationPermissionBlocked));
                OnPropertyChanged(nameof(NotificationStatusMessage));
            }
        }

        // STOK-299: Determine whether Android is blocking notifications.
        public bool IsNotificationPermissionBlocked =>
            SendExpirationNotifications && !SystemNotificationsEnabled;

        // STOK-299: Display the effective notification status.
        public string NotificationStatusMessage =>
            !SendExpirationNotifications
                ? "Device notifications are disabled."
                : SystemNotificationsEnabled
                    ? "Device notifications are enabled."
                : "Notifications are blocked by Android. Enable them in your device settings.";

        //Theme options
        public IReadOnlyList<string> ThemeOptions { get; } = ["System", "Light", "Dark"];

        private string _selectedThemeOption = SettingsService.DefaultAppTheme;
        public string SelectedThemeOption
        {
            get => _selectedThemeOption;
            set
            {
                if (string.IsNullOrWhiteSpace(value) || !ThemeOptions.Contains(value))
                    return;

                if (!SetProperty(ref _selectedThemeOption, value))
                    return;

                var newTheme = ParseThemeMode(value);

                if (_themeService.SelectedTheme != newTheme)
                    _themeService.SetTheme(newTheme);

                _ = SaveAppThemeAsync();
            }
        }

        private static AppThemeMode ParseThemeMode(string? theme) => theme switch
        {
            "Dark" => AppThemeMode.Dark,
            "Light" => AppThemeMode.Light,
            _ => AppThemeMode.System
        };

        public ICommand ToggleCategoriesCommand { get; }
        public ICommand AddCategoryCommand { get; }
        public ICommand DeleteCategoryCommand { get; }
        public ICommand EditCategoryNameCommand { get; }
        public ICommand OpenNotificationSettingsCommand { get; }

        public SettingsPageViewModel(ICategoryService categoryService,
                                     INavigationService navigationService,
                                     IDialogService dialogs,
                                     ISettingsService settingsService,
                                     IExpirationAlertService expirationAlertService,
                                     IThemeService themeService)
                                        : base(navigationService)
        {
            _categoryService = categoryService;
            _dialogs = dialogs;
            _settingsService = settingsService;
            _expirationAlertService = expirationAlertService;
            _themeService = themeService;

            //Ensure defaults are written/readable immediately on first launch
            _expirationAlertDays = SettingsService.DefaultExpirationAlertDays;
            _selectedExpirationAlertOption = _settingsService.FormatExpirationAlertOption(_expirationAlertDays);
            _selectedThemeOption = _themeService.SelectedTheme.ToString();


            //Commands
            ToggleCategoriesCommand = new Command(async () => await ToggleCategoriesAsync(),
                                        () => !IsBusy);

            AddCategoryCommand = new Command(async () => await AddCategoryAsync(),
                                        () => !IsBusy);

            DeleteCategoryCommand = new Command<CategoryTable>(
                async category => await DeleteCategoryAsync(category),
                 category => !IsBusy && category != null);

            EditCategoryNameCommand = new Command<CategoryTable>
                (async category => await EditCategoryNameAsync(category),
                category => !IsBusy && category != null);

            OpenNotificationSettingsCommand =
                new Command(async () => await OpenNotificationSettingsAsync());
        }

        //Categories expanded visibility
        private bool _isCategoriesExpanded;
        public bool IsCategoriesExpanded
        {
            get => _isCategoriesExpanded;
            set => SetProperty(ref _isCategoriesExpanded, value);
        }

        protected override void OnIsBusyChanged()
        {
            if (ToggleCategoriesCommand is Command toggle) toggle.ChangeCanExecute();

            if (AddCategoryCommand is Command add) add.ChangeCanExecute();

            if (DeleteCategoryCommand is Command<CategoryTable> delete) delete.ChangeCanExecute();

            if (EditCategoryNameCommand is Command<CategoryTable> edit) edit.ChangeCanExecute();

            if (NavigateCommand is Command nav) nav.ChangeCanExecute();
        }

        public async Task InitializeSettingsAsync()
        {
            await _settingsService.InitializeAsync();

            _expirationAlertDays =
                await _settingsService.GetExpirationAlertDaysAsync();

            _selectedExpirationAlertOption =
                _settingsService.FormatExpirationAlertOption(_expirationAlertDays);

            _sendExpirationNotifications =
                await _settingsService.GetSendExpirationNotificationsAsync();

            _selectedThemeOption = await _settingsService.GetAppThemeAsync();

            AppThemeMode appTheme = ParseThemeMode(_selectedThemeOption);
            _themeService.SetTheme(appTheme, force: true);

            OnPropertyChanged(nameof(ExpirationAlertDays));
            OnPropertyChanged(nameof(SelectedExpirationAlertOption));
            OnPropertyChanged(nameof(SendExpirationNotifications));
            OnPropertyChanged(nameof(SelectedThemeOption));

            await RefreshNotificationPermissionAsync();
            OnPropertyChanged(nameof(IsNotificationPermissionBlocked));
            OnPropertyChanged(nameof(NotificationStatusMessage));
        }

        // Refresh Android notification permission status
        // without requesting permission or changing saved preferences.
        public async Task RefreshNotificationPermissionAsync()
        {
            try
            {
                SystemNotificationsEnabled =
                    await _expirationAlertService.AreNotificationsEnabledAsync();
            }
            catch (Exception ex)
            {
                SystemNotificationsEnabled = false;

                System.Diagnostics.Debug.WriteLine(
                    $"Unable to check notification permission: {ex.Message}");
            }
        }

        // STOK-299: Allow users to open Android notification settings.
        private async Task OpenNotificationSettingsAsync()
        {
            try
            {
                await _expirationAlertService.OpenNotificationSettingsAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to open notification settings: {ex.Message}");

                await _dialogs.AlertAsync(
                    "Notification Settings",
                    "Unable to open Android notification settings.");
            }
        }

        private async Task SaveExpirationAlertDaysAsync()
        {
            await _settingsSaveLock.WaitAsync();

            try
            {
                int latestDays = ExpirationAlertDays;

                await _settingsService.SetExpirationAlertDaysAsync(latestDays);
                await _expirationAlertService.RefreshUnreadAlertCountAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to save expiration alert days: {ex.Message}");
            }
            finally
            {
                _settingsSaveLock.Release();
            }
        }

        // Save notification preferences and synchronize Android permissions.
        private async Task SaveSendExpirationNotificationsAsync()
        {
            await _settingsSaveLock.WaitAsync();

            try
            {
                bool latestEnabled = SendExpirationNotifications;

                if (latestEnabled)
                {
                    await _expirationAlertService
                        .RequestNotificationPermissionAsync();
                }

                await _settingsService
                    .SetSendExpirationNotificationsAsync(latestEnabled);

                await RefreshNotificationPermissionAsync();

                await _expirationAlertService
                    .RefreshUnreadAlertCountAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to save notification setting: {ex.Message}");
            }
            finally
            {
                _settingsSaveLock.Release();
            }
        }

        private async Task SaveAppThemeAsync()
        {
            await _settingsSaveLock.WaitAsync();

            try
            {
                string latestTheme = SelectedThemeOption;

                await _settingsService.SetAppThemeAsync(latestTheme);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to save app theme: {ex.Message}");
            }
            finally
            {
                _settingsSaveLock.Release();
            }
        }

        // STOK-389: Expand or collapse the Manage Categories section and load its categories.
        private async Task ToggleCategoriesAsync()
        {
            IsCategoriesExpanded = !IsCategoriesExpanded;

            if (!IsCategoriesExpanded)
                return;

            await LoadCategoriesAsync();
        }

        // STOK-389: Retrieve category records from the database
        private async Task LoadCategoriesAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                var categories = await _categoryService.GetCategoryRecordsAsync();

                Categories.Clear();

                foreach (var category in categories)
                {
                    category.DefaultCategoryExpirationDate =
                        DateTime.Today.AddDays(category.DefaultCategoryExpirationDays);
                    Categories.Add(category);
                }
            },
            "Unable to load categories.");

            if (!string.IsNullOrEmpty(ErrorMessage))
                IsCategoriesExpanded = false;
        }

        // STOK-400: Add a new category record to SQLite.
        private async Task AddCategoryAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                string? name = await _dialogs.PromptAsync(
                    "Add Category",
                    "Enter a category name.");

                if (string.IsNullOrWhiteSpace(name))
                    return;

                var (categoryName, wasCreated) = await _categoryService.AddCategoryAsync(name);
                var categories = await _categoryService.GetCategoryRecordsAsync();

                Categories.Clear();

                foreach (var category in categories)
                {
                    category.DefaultCategoryExpirationDate =
                        DateTime.Today.AddDays(category.DefaultCategoryExpirationDays);
                    Categories.Add(category);
                }

                // Display a temporary success notification.
                string message = wasCreated
                    ? $"Category '{categoryName}' was added."
                    : $"Category '{categoryName}' already exists.";

                await _dialogs.ShowSuccessAsync(message);
            },
            "Unable to add category.");
        }

        // STOK-400: Edit an existing category name and update its SQLite record.
        private async Task EditCategoryNameAsync(CategoryTable? category)
        {
            if (category == null)
                return;

            await ExecuteBusyAsync(async () =>
            {
                string? name = await _dialogs.PromptAsync(
                    "Edit Category",
                    "Enter the new category name.",
                    category.Name);

                if (string.IsNullOrWhiteSpace(name))
                    return;

                name = name.Trim();

                if (name.Equals(category.Name, StringComparison.Ordinal))
                    return;

                bool confirm = await _dialogs.ConfirmAsync(
                    "Rename Category",
                    $"Changing '{category.Name}' to '{name}' will also update the category name for all existing Stokpile and Shopping List items assigned to it. Do you want to continue?",
                    "Continue",
                    "Cancel");

                if (!confirm)
                    return;

                string originalName = category.Name;
                category.Name = name;

                try
                {
                    await _categoryService.UpdateCategoryAsync(category);

                    var categories = await _categoryService.GetCategoryRecordsAsync();

                    Categories.Clear();

                    foreach (var updatedCategory in categories)
                        Categories.Add(updatedCategory);

                    // Display a temporary success notification.
                    await _dialogs.ShowSuccessAsync(
                        $"Category '{originalName}' was renamed to '{name}'.");
                }
                catch
                {
                    category.Name = originalName;
                    throw;
                }
            },
            "Unable to update category.");
        }

        // STOK-390, STOK-391: Delete selected category from SQLite and implement confirmation prompt
        private async Task DeleteCategoryAsync(CategoryTable? category)
        {
            if (category == null)
                return;

            await ExecuteBusyAsync(async () =>
            {
                bool confirm = await _dialogs.ConfirmAsync(
                    "Delete Category",
                    $"Are you sure you want to delete {category.Name}?",
                    "Delete",
                    "Cancel");

                if (!confirm)
                    return;

                bool deleted = await _categoryService.DeleteCategoryAsync(category.Id);

                if (!deleted)
                {
                    await _dialogs.AlertAsync(
                        "Cannot Delete Category",
                        $"'{category.Name}' cannot be deleted because it is assigned to existing Stokpile or Shopping List items. Remove or reassign those items before deleting this category.");
                    return;
                }

                Categories.Remove(category);

                // Display a temporary success notification.
                await _dialogs.ShowSuccessAsync(
                    $"Category '{category.Name}' was deleted.");
            },
            "Unable to delete category.");
        }

        // STOK-419: Save a category's updated default expiration date to SQLite.
        public async Task SaveCategoryExpirationAsync(CategoryTable? category, DateTime selectedDate)
        {
            if (category == null)
                return;

            await ExecuteBusyAsync(async () =>
            {
                DateTime expirationDate = selectedDate.Date;

                if (expirationDate < DateTime.Today)
                    throw new ArgumentOutOfRangeException(
                        nameof(selectedDate),
                        "Default expiration date cannot be in the past.");

                int previousDays = category.DefaultCategoryExpirationDays;
                DateTime previousDate = DateTime.Today.AddDays(previousDays);

                // Calculate the new number of days from today's date.
                int newDays = (expirationDate - DateTime.Today).Days;

                try
                {
                    category.DefaultCategoryExpirationDays = newDays;

                    await _categoryService.UpdateCategoryAsync(category);

                    category.DefaultCategoryExpirationDate = expirationDate;
                }
                catch
                {
                    category.DefaultCategoryExpirationDays = previousDays;
                    category.DefaultCategoryExpirationDate = previousDate;

                    throw;
                }
            },
            "Unable to save category settings.");
        }

        public void RefreshCategoryExpirationDates()
        {
            foreach (var category in Categories)
            {
                category.DefaultCategoryExpirationDate =
                    DateTime.Today.AddDays(category.DefaultCategoryExpirationDays);
            }

            OnPropertyChanged(nameof(MinimumDefaultCategoryExpiration));
        }

        // STOK-421: Reorder categories using drag and drop
        public async Task ReorderCategoryAsync(int draggedCategoryId, int newIndex)
        {
            var draggedCategory = Categories.FirstOrDefault(category => category.Id == draggedCategoryId);

            if (draggedCategory == null)
                return;

            int oldIndex = Categories.IndexOf(draggedCategory);

            if (oldIndex == newIndex || newIndex < 0 || newIndex >= Categories.Count)
                return;

            await ExecuteBusyAsync(async () =>
            {
                Categories.Move(oldIndex, newIndex);

                try
                {
                    await _categoryService.UpdateCategoryOrderAsync(Categories.ToList());
                }
                catch
                {
                    Categories.Move(newIndex, oldIndex);
                    throw;
                }
            },
            "Unable to rearrange categories.");
        }

        // STOK-421: Save the current category order.
        public async Task SaveCategoryOrderAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                await _categoryService.UpdateCategoryOrderAsync(
                    Categories.ToList());
            },
            "Unable to rearrange categories.");
        }

    }
}
