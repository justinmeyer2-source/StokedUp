using Android.App;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using StokedUp.Services.Contracts;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.Maui.Storage;

namespace StokedUp.ViewModels
{
    public class ExpirationAlertsPageViewModel : MainPagesViewModel, IDisposable
    {
        private readonly IExpirationAlertService _expirationAlertService;
        private readonly ISettingsService _settingsService;
        private bool _isDisposed;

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


        public ExpirationAlertsPageViewModel(IExpirationAlertService expirationAlertService,
                                            ISettingsService settingsService,
                                            INavigationService navigationService)
                                            : base(navigationService)
        {
            _expirationAlertService = expirationAlertService;
            _settingsService = settingsService;
            _expirationAlertService.UnreadAlertCountChanged += OnUnreadAlertCountChanged;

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

        // Refresh Alerts page when the service reports an unread-count change.
        private async void OnUnreadAlertCountChanged(object? sender, int unreadCount)
        {
            if (_isDisposed)
                return;

            try
            {
                await MainThread.InvokeOnMainThreadAsync(LoadAlertsAsync);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Unable to refresh expiration alerts after notification: {ex.Message}");
            }
        }

        private async Task LoadAlertsAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                int daysBefore = await _settingsService.GetExpirationAlertDaysAsync();

                ApproachingSectionTitle = daysBefore == 1
                    ? "Expires Within 1 Day"
                    : $"Expires Within {daysBefore} Days";

                var alerts = await _expirationAlertService.GetExpirationAlertsAsync();

                var approaching = alerts
                    .Where(alert => !alert.IsExpired)
                    .Select(CreateAlertVm)
                    .ToList();

                var expired = alerts
                    .Where(alert => alert.IsExpired)
                    .Select(CreateAlertVm)
                    .ToList();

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

        private ExpirationAlertItemViewModel CreateAlertVm(ExpirationAlert alert)
        {
            var vm = new ExpirationAlertItemViewModel(alert);

            vm.ToggleReadCommand = new Command(async () => await ToggleItemReadAsync(vm));

            return vm;
        }

        private async Task ToggleItemReadAsync(ExpirationAlertItemViewModel vm)
        {
            await ExecuteBusyAsync(async () =>
            {
                bool newIsRead = !vm.IsRead;

                await _expirationAlertService.SetAlertReadStatusAsync(vm.NotificationKey, newIsRead);

                vm.IsRead = newIsRead;

            }, "Unable to update expiration alert status.");
        }

        private async Task ReadAllAlertsAsync()
        {
            await ExecuteBusyAsync(async () =>
            {
                var allAlerts = ApproachingItems.Concat(ExpiredItems).ToList();

                if (!allAlerts.Any(item => !item.IsRead))
                    return;

                await _expirationAlertService.MarkAllAlertsAsReadAsync();

                foreach (var vm in allAlerts)
                {
                    vm.IsRead = true;
                }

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

        public void Dispose()
        {
            if (_isDisposed)
                return;
            _isDisposed = true;
            _expirationAlertService.UnreadAlertCountChanged -= OnUnreadAlertCountChanged;
        }
    }
}
