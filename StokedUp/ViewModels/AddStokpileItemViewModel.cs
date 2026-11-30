using IntelliJ.Lang.Annotations;
using StokedUp.Constants;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;

namespace StokedUp.ViewModels
{
    public class AddStokpileItemViewModel : BaseViewModel
    {
        private readonly LocalDatabase _database;
        private readonly INavigationService _navigationService;


        public List<string> Categories { get; } = GroceryCategories.Categories;

        //command to validate and save item to Stokpile
        public Command SaveStokpileItemCommand { get; }

        //receive database service
        public AddStokpileItemViewModel(LocalDatabase localDatabase, INavigationService navigationService)
        {
            _database = localDatabase;
            _navigationService = navigationService;

            SaveStokpileItemCommand = new Command(async () => await AddItemAsync(),
                () => !IsBusy);
        }

        //update command availability when busy state changes
        protected override void OnIsBusyChanged()
        {
            SaveStokpileItemCommand.ChangeCanExecute();
        }

        //grocery item form properties
        private string _itemName = string.Empty;
        public string ItemName
        {
            get => _itemName;
            set => SetProperty(ref _itemName, value);
        }

        private string _quantity = "1";
        public string Quantity
        {
            get => _quantity;
            set => SetProperty(ref _quantity, value);
        }

        private string _itemUnit = string.Empty;

        public string ItemUnit
        {
            get => _itemUnit;
            set => SetProperty(ref _itemUnit, value);
        }

        private string? _selectedCategory;
        public string? SelectedCategory
        {
            get => _selectedCategory;
            set => SetProperty(ref _selectedCategory, value);
        }

        private DateTime _expirationDate = DateTime.Today;
        public DateTime ExpirationDate
        {
            get => _expirationDate;
            set => SetProperty(ref _expirationDate, value);
        }

        private string _notes = string.Empty;
        public string Notes
        {
            get => _notes;
            set => SetProperty(ref _notes, value);
        }

        //US-01: Add grocery items to Stokpile
        private async Task AddItemAsync()
        {
            if (!ValidateItem(out double quantity))
                return;

            await ExecuteBusyAsync(async () =>
            {
                var newItem = new StokpileItemTable
                {
                    Name = ItemName.Trim(),
                    Quantity = quantity,
                    Unit = ItemUnit.Trim(),
                    Category = SelectedCategory!,
                    ExpirationDate = ExpirationDate,
                    Notes = Notes.Trim()
                };

                //add and save item to SQLite
                await _database.AddStokpileItemAsync(newItem);

                ClearForm();

                await ShowConfirmationAsync(
                        "Success",
                        "Grocery item added to your Stokpile!");

                //return to main Stokpile page
                await _navigationService.PopAsync();
            },
                "Unable to add grocery item.");
        }

        //validate Stokpile item info before saving
        private bool ValidateItem(out double quantity)
        {
            quantity = 0;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(ItemName))
            {
                ErrorMessage = "Please enter a grocery item name.";
                return false;
            }

            if (ItemName.Trim().Length > 100)
            {
                ErrorMessage = "Item name cannot exceed 100 characters.";
                return false;
            }

            if (!double.TryParse(Quantity, out quantity) ||
                double.IsNaN(quantity) || double.IsInfinity(quantity)
                || quantity <= 0)
            {
                ErrorMessage = "Quantity must be a valid number greater than 0.";
                return false;
            }

            if (ItemUnit.Length > 10)
            {
                ErrorMessage = "Unit cannot exceed 10 characters.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(SelectedCategory) ||
                    !Categories.Contains(SelectedCategory))
            {
                ErrorMessage = "Please select a valid category.";
                return false;
            }

            if (ExpirationDate.Date < DateTime.Today)
            {
                ErrorMessage = "Expiration date cannot be in the past.";
                return false;
            }

            if (Notes.Length > 500)
            {
                ErrorMessage = "Notes cannot exceed 500 characters.";
                return false;
            }

            return true;
        }

        //reset form after adding an item
        private void ClearForm()
        {
            ItemName = string.Empty;
            Quantity = "1";
            ItemUnit = string.Empty;
            SelectedCategory = null;
            ExpirationDate = DateTime.Today;
            Notes = string.Empty;
        }
    }
}
