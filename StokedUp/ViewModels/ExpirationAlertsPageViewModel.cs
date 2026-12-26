using Android.App;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class ExpirationAlertsPageViewModel : MainPagesViewModel
    {
        private readonly IStokpileItemService _stokpileItemService;
        private readonly IDialogService _dialogs;


        // Expiration Alert items displayed in UI
        public ObservableCollection<ExpirationAlertItemViewModel> ApproachingItems { get; } = new();
        public ObservableCollection<ExpirationAlertItemViewModel> ExpiredItems { get; } = new();

        public string ApproachingSectionTitle { get; set; } = "Expires Within ? Days";
        public string ApproachingCountText { get; set; } = "0 items";
        public string ExpiredCountText { get; set; } = "0 items";

        public bool HasApproachingItems => ApproachingItems.Count > 0;
        public bool ShowApproachingEmpty => !HasApproachingItems;
        public bool HasExpiredItems => ExpiredItems.Count > 0;
        public bool ShowExpiredEmpty => !HasExpiredItems;

        public ICommand ReadAllAlertsCommand { get; }


        public ExpirationAlertsPageViewModel(IStokpileItemService stokpileItemService,
                                            INavigationService navigationService,
                                            IDialogService dialogs)
                                            : base(navigationService)
        {
            _stokpileItemService = stokpileItemService;
            _dialogs = dialogs;

            /* ReadAllAlertsCommand = new Command(async () => await ReadAllAlertsAsync(),
                                    () => !IsBusy); */
        }

        public void RefreshExpirationAlertSettings()
        {
            // TO DO: load threshold from settings, reload ApproachingItems / ExpiredItems, update titles & counts

        }
    }
}
