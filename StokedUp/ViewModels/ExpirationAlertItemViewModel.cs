using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using StokedUp.Services.Interfaces;
using System.Collections.ObjectModel;
using System.Windows.Input;


namespace StokedUp.ViewModels
{
    public class ExpirationAlertItemViewModel : BaseViewModel
    {
        public StokpileItemTable Item { get; }

        private bool _isRead;
        public bool IsRead
        {
            get => _isRead;
            set => SetProperty(ref _isRead, value);
        }

        public string FormattedExpirationDate => Item.ExpirationDate.ToString("MMM d, yyyy");

        public ICommand? MarkAsReadCommand { get; set; }

        public ExpirationAlertItemViewModel(StokpileItemTable item)
        {
            Item = item;
        }
    }
}
