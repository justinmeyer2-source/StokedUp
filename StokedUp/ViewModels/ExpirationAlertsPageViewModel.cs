using Android.App;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.Maui.Storage;

namespace StokedUp.ViewModels
{
    public class ExpirationAlertsPageViewModel : MainPagesViewModel
    {
        private const string ReadAlertKeysPreference = "ExpirationAlert_ReadKeys";

        private readonly IStokpileItemService _stokpileItemService;
        private readonly ISettingsService _settingsService;
        private readonly IDialogService _dialogs;

        private readonly HashSet<string> _readKeys = new(StringComparer.Ordinal);


        // Expiration Alert items displayed in UI
        public ObservableCollection<ExpirationAlertItemViewModel> ApproachingItems { get; } = [];
        public ObservableCollection<ExpirationAlertItemViewModel> ExpiredItems { get; } = [];

        private string _approachingSectionTitle = "Expires Within ? Days";
        public string ApproachingSectionTitle 
        {
            get => _approachingSectionTitle;
            set => SetProperty(ref _approachingSectionTitle, value);
        }

        private string _approachingCountText = "0 items";
        public string ApproachingCountText
        {
            get => _approachingCountText;
            set => SetProperty(ref _approachingCountText, value);
        }

        private string _expiredCountText = "0 items";
        public string ExpiredCountText
        {
            get => _expiredCountText;
            set => SetProperty(ref _expiredCountText, value);
        }

        public bool HasApproachingItems => ApproachingItems.Count > 0;
        public bool ShowApproachingEmpty => !HasApproachingItems;
        public bool HasExpiredItems => ExpiredItems.Count > 0;
        public bool ShowExpiredEmpty => !HasExpiredItems;

        public ICommand ReadAllAlertsCommand { get; }


        public ExpirationAlertsPageViewModel(IStokpileItemService stokpileItemService,
                                            ISettingsService settingsService,
                                            INavigationService navigationService,
                                            IDialogService dialogs)
                                            : base(navigationService)
        {
            _stokpileItemService = stokpileItemService;
            _settingsService = settingsService;
            _dialogs = dialogs;

            ReadAllAlertsCommand = new Command(async () => await ReadAllAlertsAsync(),
                                    () => !IsBusy);
        }

        protected override void OnIsBusyChanged()
        {
            ((Command)ReadAllAlertsCommand).ChangeCanExecute();
        }

        //Load threshold from Settings, reload ApproachingItems/ExpiredItems, updates titles & counts
        public void RefreshExpirationAlertSettings()
        {
            _ = LoadAlertsAsync();
        }

        private async Task LoadAlertsAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                LoadReadKeysFromPreferences();

                int daysBefore = _settingsService.ExpirationAlertDays;
                DateTime today = DateTime.Today;
                DateTime approachingCutoff = today.AddDays(daysBefore);

                ApproachingSectionTitle = daysBefore == 1
                    ? "Expires Within 1 Day"
                    : $"Expires Within {daysBefore} Days";

                var items = await _stokpileItemService.GetStokpileItemsAsync();

                var approaching = new List<ExpirationAlertItemViewModel>();
                var expired = new List<ExpirationAlertItemViewModel>();

                foreach (var item in items)
                {
                    // Skip items with no meaningful expiration (default/min).
                    if (item.ExpirationDate == default ||
                        item.ExpirationDate == DateTime.MinValue)
                    {
                        continue;
                    }

                    DateTime exp = item.ExpirationDate.Date;

                    if (exp < today)
                    {
                        expired.Add(CreateAlertVm(item));
                    }
                    else if (exp <= approachingCutoff)
                    {
                        approaching.Add(CreateAlertVm(item));
                    }
                }

                // Soonest first for approaching; most overdue first for expired.
                approaching = approaching
                    .OrderBy(a => a.Item.ExpirationDate)
                    .ThenBy(a => a.Item.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                expired = expired
                    .OrderBy(a => a.Item.ExpirationDate)
                    .ThenBy(a => a.Item.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                ReplaceCollection(ApproachingItems, approaching);
                ReplaceCollection(ExpiredItems, expired);

                UpdateSectionCounts();
                NotifySectionVisibility();
            }, "Unable to load expiration alerts.");
        }

        private ExpirationAlertItemViewModel CreateAlertVm(StokpileItemTable item)
        {
            var vm = new ExpirationAlertItemViewModel(item)
            {
                IsRead = _readKeys.Contains(BuildReadKey(item))
            };

            vm.ToggleReadCommand = new Command(() => ToggleItemRead(vm));
            return vm;
        }

        private void ToggleItemRead(ExpirationAlertItemViewModel vm)
        {
            bool newIsRead = !vm.IsRead;
            vm.IsRead = newIsRead;

            string key = BuildReadKey(vm.Item);
            bool changed = newIsRead ? _readKeys.Add(key) : _readKeys.Remove(key);

            if (changed)
                SaveReadKeysToPreferences();
        }

        private async Task ReadAllAlertsAsync()
        {
            await ExecuteBusyAsync(() =>
            {
                bool anyUnread = false;

                foreach (var vm in ApproachingItems.Concat(ExpiredItems))
                {
                    if (vm.IsRead)
                        continue;

                    vm.IsRead = true;
                    _readKeys.Add(BuildReadKey(vm.Item));
                    anyUnread = true;
                }

                if (anyUnread)
                    SaveReadKeysToPreferences();

                return Task.CompletedTask;
            }, "Unable to mark alerts as read.");
        }

        private void UpdateSectionCounts()
        {
            ApproachingCountText = FormatCount(ApproachingItems.Count);
            ExpiredCountText = FormatCount(ExpiredItems.Count);
        }

        private static string FormatCount(int count) =>
            count == 1 ? "1 item" : $"{count} items";

        private void NotifySectionVisibility()
        {
            OnPropertyChanged(nameof(HasApproachingItems));
            OnPropertyChanged(nameof(ShowApproachingEmpty));
            OnPropertyChanged(nameof(HasExpiredItems));
            OnPropertyChanged(nameof(ShowExpiredEmpty));
        }

        private static void ReplaceCollection(
            ObservableCollection<ExpirationAlertItemViewModel> target,
            List<ExpirationAlertItemViewModel> source)
        {
            target.Clear();
            foreach (var item in source)
                target.Add(item);
        }

        private static string BuildReadKey(StokpileItemTable item) =>
            $"{item.Id}:{item.ExpirationDate.Ticks}";

        private void LoadReadKeysFromPreferences()
        {
            _readKeys.Clear();
            string raw = Preferences.Default.Get(ReadAlertKeysPreference, string.Empty);
            if (string.IsNullOrWhiteSpace(raw))
                return;

            foreach (var part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
                _readKeys.Add(part);
        }

        private void SaveReadKeysToPreferences()
        {
            Preferences.Default.Set(
                ReadAlertKeysPreference,
                string.Join('|', _readKeys));
        }
    }
}
