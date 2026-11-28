using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Views;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace StokedUp.ViewModels;

[QueryProperty(nameof(StokpileItemToEdit), "stokpileItem")]
public class AddEditStokpileItemPageViewModel : INotifyPropertyChanged
{
    private readonly LocalDatabase _database;
    private StokpileItem? _stokpileItemToEdit;
    private bool _isEditMode;

    public ObservableCollection<string> CategoryOptions { get; } = new();

    public string PageTitle => _isEditMode ? "Edit Stokpile Item" : "Add Stokpile Item";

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

    private string _errorMessage = string.Empty;
    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
                SaveCommand.ChangeCanExecute();
        }
    }

    //Commands//
    public Command SaveCommand { get; }
    public Command BackToCancelCommand { get; }

    public AddEditStokpileItemPageViewModel(LocalDatabase database)
    {
        _database = database;

        SaveCommand = new Command(async () => await SaveAsync(), () => !IsBusy);
        BackToCancelCommand = new Command(async () => await Shell.Current.GoToAsync(".."));
    }

    //Gets Stokpile item data when editing item
    public StokpileItem? StokpileItemToEdit
    {
        get => _stokpileItemToEdit;
        set
        {
            _stokpileItemToEdit = value;

            if (value != null)
            {
                _isEditMode = true;
                StokpileItemName = value.Name;
                Quantity = value.Quantity.ToString();
                Unit = value.Unit ?? string.Empty;
                Category = value.Category;
                ExpirationDate = value.ExpirationDate;
                Notes = value.Notes ?? string.Empty;
            }
            else
            {
                _isEditMode = false;
            }

            OnPropertyChanged(nameof(PageTitle));
        }
    }

    public async Task LoadCategoriesAsync()
    {
        try
        {
            CategoryOptions.Clear();
            var categories = await _database.GetCategoriesAsync();

            foreach (var cat in categories)
                CategoryOptions.Add(cat.CategoryType);
        }
        catch (Exception ex)
        {
            ErrorMessage = "Could not load categories.";
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    private async Task SaveAsync()
    {
        if (IsBusy || !Validate(out double qty))
            return;

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            if (_isEditMode && _stokpileItemToEdit != null)
            {
                //EDIT STOKPILE ITEM//
                _stokpileItemToEdit.Name = StokpileItemName.Trim();
                _stokpileItemToEdit.Quantity = qty;
                _stokpileItemToEdit.Unit = Unit.Trim();
                _stokpileItemToEdit.Category = Category!;
                _stokpileItemToEdit.ExpirationDate = ExpirationDate;
                _stokpileItemToEdit.Notes = Notes.Trim();

                await _database.UpdateStokpileItemAsync(_stokpileItemToEdit);

                await Shell.Current.DisplayAlertAsync("Saved", "Item updated successfully.", "OK");
            }
            else
            {
                //ADD STOKPILE ITEM//
                var newStokpileItem = new StokpileItem
                {
                    Name = StokpileItemName.Trim(),
                    Quantity = qty,
                    Unit = Unit.Trim(),
                    Category = Category!,
                    ExpirationDate = ExpirationDate,
                    Notes = Notes.Trim()
                };

                await _database.AddStokpileItemAsync(newStokpileItem);

                await Shell.Current.DisplayAlertAsync("Saved", "Item added to your Stokpile!", "OK");
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            ErrorMessage = "Could not save the item.";
            System.Diagnostics.Debug.WriteLine(ex);
        }
        finally
        {
            IsBusy = false;
        }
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

        if (!double.TryParse(Quantity, out quantity) || quantity < 0)
        {
            ErrorMessage = "Quantity must not be a negative number.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Category))
        {
            ErrorMessage = "Please select a category.";
            return false;
        }

        if (ExpirationDate.Date < DateTime.Today)
        {
            ErrorMessage = "Expiration date cannot be in the past.";
            return false;
        }

        return true;
    }

    //INotifyPropertyChanged//
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}