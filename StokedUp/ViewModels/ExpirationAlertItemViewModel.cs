using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Contracts;
using StokedUp.Services.Interfaces;
using System.Collections.ObjectModel;
using System.Windows.Input;


namespace StokedUp.ViewModels
{
    public class ExpirationAlertItemViewModel : BaseViewModel
    {
        public StokpileItemTable Item { get; }
        public string NotificationKey { get; }

        private bool _isRead;
        public bool IsRead
        {
            get => _isRead;
            set
            {
                if (!SetProperty(ref _isRead, value))
                    return;

                OnPropertyChanged(nameof(AlertIcon));
                OnPropertyChanged(nameof(CardOpacity));
                OnPropertyChanged(nameof(IconOpacity));
                OnPropertyChanged(nameof(CardBackground));
            }
        }

        public object? AlertIcon => GetResource(IsRead ? "ReadAlertIcon" : "UnreadAlertIcon");
        public object? CardBackground => GetResource(IsRead ? "Gradient1" : "CardBackground");
        public double CardOpacity => IsRead ? 0.50 : 1.0;
        public double IconOpacity => IsRead ? 0.50 : 1.0;

        public string FormattedExpirationDate => Item.ExpirationDate.ToString("MMM d, yyyy");

        public ICommand? ToggleReadCommand { get; set; }

        public ExpirationAlertItemViewModel(ExpirationAlert alert)
        {
            Item = alert.Item;
            NotificationKey = alert.NotificationKey;
            IsRead = alert.IsRead;
        }

        private static object? GetResource(string key) =>
            Application.Current?.Resources.TryGetValue(key, out var value) == true ? value : null;
    }
}
