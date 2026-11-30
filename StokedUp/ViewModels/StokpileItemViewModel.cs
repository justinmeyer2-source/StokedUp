using StokedUp.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace StokedUp.ViewModels
{
    public class StokpileItemViewModel : BaseViewModel
    {
        public StokpileItemTable Item { get; }

        private bool _isNotesExpanded;
        public bool IsNotesExpanded
        {
            get => _isNotesExpanded;
            set => SetProperty(ref _isNotesExpanded, value);
        }

        public Command ToggleNotesCommand { get; }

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
