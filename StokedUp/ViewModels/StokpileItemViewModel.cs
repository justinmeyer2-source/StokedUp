using StokedUp.Models;
using StokedUp.Services.Contracts;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class StokpileItemViewModel : BaseViewModel
    {
        //refer to database model
        public StokpileItemTable Item { get; }

        // Stores expiration status for UI display
        public ExpirationStatus Status { get; }

        // Identify items approaching expiration
        public bool IsApproachingExpiration => Status == ExpirationStatus.Approaching;

        // Identify overdue items
        public bool IsOverdue => Status == ExpirationStatus.Overdue;

        // Determine whether the item contains notes.
        public bool HasNotes => !string.IsNullOrWhiteSpace(Item.Notes);

        //UI-only property for expanding and collapsing notes
        private bool _isNotesExpanded;

        public bool IsNotesExpanded
        {
            get => _isNotesExpanded;
            set => SetProperty(ref _isNotesExpanded, value);
        }

        // STOK-318: Handle toggling notes from the Stokpile page UI
        public ICommand ToggleNotesCommand { get; }

        public StokpileItemViewModel(StokpileItemTable item, ExpirationStatus expirationStatus = ExpirationStatus.Normal)
        {
            Item = item;
            Status = expirationStatus;

            ToggleNotesCommand = new Command(() =>
            {
                IsNotesExpanded = !IsNotesExpanded;
            });
        }
    }
}
