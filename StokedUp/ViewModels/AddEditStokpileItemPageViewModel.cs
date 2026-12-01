using Android.App;
using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class AddEditStokpileItemPageViewModel : BaseViewModel
{
    private readonly LocalDatabase _database;
    private readonly INavigationService _navigationService;

    private StokpileItemTable? _stokpileItemEdit;

    public ObservableCollection<string> CategoryOptions { get; } = [];

    public string PageTitle => _stokpileItemEdit == null ? "Add Stokpile Item" : "Edit Stokpile Item";


    public ICommand SaveCommand { get; }
    public ICommand BackToCancelCommand { get; }
    //public ICommand NavigateCommand { get; }


    public AddEditStokpileItemPageViewModel(LocalDatabase database, INavigationService navigationService)
    {
        _database = database;
        _navigationService = navigationService;

        SaveCommand = new Command(async () => await SaveAsync(), () => !IsBusy);
        BackToCancelCommand = new Command(async () => await GoBackAsync());
    }

    protected override void OnIsBusyChanged()
    {
        ((Command)SaveCommand).ChangeCanExecute();
        ((Command)BackToCancelCommand).ChangeCanExecute();
    }

    //Form Fields//
    private string _stokpileItemName = string.Empty;
    public string StokpileItemName
    {
        get => _stokpileItemName;
        set => SetProperty(ref _stokpileItemName, value);
    }

    private string _quantity = "1";
    public string Quantity
    {
        get => _quantity;
        set => SetProperty(ref _quantity, value);
    }

    private string _unit = string.Empty;
    public string Unit
    {
        get => _unit;
        set => SetProperty(ref _unit, value);
    }

    private string? _category;
    public string? Category
    {
        get => _category;
        set => SetProperty(ref _category, value);
    }

    private DateTime _expirationDate = DateTime.Today.AddDays(7);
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

    //Gets Stokpile item data when editing item
    public StokpileItemTable? StokpileItemEdit
    { get => _stokpileItemEdit;
        set
        {
            if (SetProperty(ref _stokpileItemEdit, value))
            {
                if (value != null)
                {
                    StokpileItemName = value.Name;
                    Quantity = value.Quantity.ToString();
                    Unit = value.Unit ?? string.Empty;
                    Category = value.Category;
                    ExpirationDate = value.ExpirationDate;
                    Notes = value.Notes ?? string.Empty;
                }
                else
                {
                    ClearForm();
                }

                OnPropertyChanged(nameof(PageTitle));
            }
        }
    }

    public async Task InitializeAsync(StokpileItemTable? stokpileItemToEdit = null)
    {
        await LoadCategoriesAsync();
        StokpileItemEdit = stokpileItemToEdit;
    }

    public async Task LoadCategoriesAsync()
    {
        try
        {
            CategoryOptions.Clear();
            var categories = await _database.GetCategoriesAsync();

            foreach (var category in categories)
                CategoryOptions.Add(category);
        }
        catch (Exception ex)
        {
            ErrorMessage = "Could not load categories.";
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    //Save (for adding or editing)
    private async Task SaveAsync()
    {
        if (!Validate(out double qty))
            return;

        await ExecuteBusyAsync(async () =>
        {
            if (_stokpileItemEdit == null)
            {
                //ADD STOKPILE ITEM//
                var newStokpileItem = new StokpileItemTable
                {
                    Name = StokpileItemName.Trim(),
                    Quantity = qty,
                    Unit = Unit.Trim(),
                    Category = Category!,
                    ExpirationDate = ExpirationDate,
                    Notes = Notes.Trim()
                };

                await _database.AddStokpileItemAsync(newStokpileItem);
                await ShowConfirmationAsync("Success", "Item added to Stokpile!");
            }
            else
            {
                //EDIT STOKPILE ITEM//
                _stokpileItemEdit.Name = StokpileItemName.Trim();
                _stokpileItemEdit.Quantity = qty;
                _stokpileItemEdit.Unit = Unit.Trim();
                _stokpileItemEdit.Category = Category!;
                _stokpileItemEdit.ExpirationDate = ExpirationDate;
                _stokpileItemEdit.Notes = Notes.Trim();

                await _database.UpdateStokpileItemAsync(_stokpileItemEdit);
                await ShowConfirmationAsync("Success", "Item updated!");
            }

            ClearForm();
            await GoBackAsync();

        },

        _stokpileItemEdit == null
            ? "Unable to add Stokpile item."
            : "Unable to update Stokpile item.");
    }

    private bool Validate(out double quantity)
    {
        quantity = 0;
        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(StokpileItemName))
        {
            ErrorMessage = "Please enter an item name.";
            return false;
        }

        if (StokpileItemName.Trim().Length > 100)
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

        if (Unit.Length > 10)
        {
            ErrorMessage = "Unit cannot exceed 10 characters.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Category) ||
            !CategoryOptions.Contains(Category))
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

    private void ClearForm()
    {
        StokpileItemName = string.Empty;
        Quantity = "1";
        Unit = string.Empty;
        Category = null;
        ExpirationDate = DateTime.Today.AddDays(7);
        Notes = string.Empty;
        ErrorMessage = string.Empty;
    }

    private async Task GoBackAsync()
    {
        await _navigationService.PopAsync();
    }
}