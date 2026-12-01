using StokedUp.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Input;

namespace StokedUp.ViewModels
{
    public class StokpileItemViewModel : BaseViewModel
    {
       //refer to database model
        public StokpileItemTable Item { get; }

        //UI-only property for expanding and collapsing notes
        private bool _isNotesExpanded;

        public bool IsNotesExpanded
        {
            get => _isNotesExpanded;
            set => SetProperty(ref _isNotesExpanded, value);
        }

        // STOK-318: Handle toggling notes from the Stokpile page UI
        public ICommand ToggleNotesCommand { get; }

        public StokpileItemViewModel(StokpileItemTable item)
        {
            Item = item;

            ToggleNotesCommand = new Command(() =>
            {
                IsNotesExpanded = !IsNotesExpanded;
            });
        }
    }
}
