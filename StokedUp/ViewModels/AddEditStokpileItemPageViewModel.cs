using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Views;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class AddEditStokpileItemPageViewModel : INotifyPropertyChanged
{
    private readonly LocalDatabase _database;
    private StokpileItemTable? _stokpileItemEdit;

    public ObservableCollection<string> CategoryOptions { get; } = new();

    public string PageTitle => _stokpileItemEdit == null ? "Add Stokpile Item" : "Edit Stokpile Item";


    public ICommand SaveCommand { get; }
    public ICommand BackToCancelCommand { get; }
    public ICommand NavigateCommand { get; }


    public AddEditStokpileItemPageViewModel(LocalDatabase database)
    {
        _database = database;

        SaveCommand = new Command(async () => await SaveAsync(), () => !IsBusy);
        BackToCancelCommand = new Command(async () => await GoBackAsync());
        NavigateCommand = new Command<string>(async tab => await GoBackAsync());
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
                ((Command)SaveCommand).ChangeCanExecute();
        }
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


        if (stokpileItemToEdit != null)
        {
            // Edit mode
            StokpileItemName = stokpileItemToEdit.Name;
            Quantity = stokpileItemToEdit.Quantity.ToString();
            Unit = stokpileItemToEdit.Unit ?? string.Empty;
            Category = stokpileItemToEdit.Category;
            ExpirationDate = stokpileItemToEdit.ExpirationDate;
            Notes = stokpileItemToEdit.Notes ?? string.Empty;
        }
        else
        {
            ClearForm();
        }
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

    private async Task SaveAsync()
    {
        if (IsBusy || !Validate(out double qty))
            return;

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            var currentPage = Application.Current!.Windows[0].Page!;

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
                await currentPage.DisplayAlertAsync("Success", "Item added to Stokpile!", "OK");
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

                var updatedItem = new StokpileItemTable
                {
                    Id = _stokpileItemEdit.Id,
                    Name = _stokpileItemEdit.Name,
                    Quantity = _stokpileItemEdit.Quantity,
                    Unit = _stokpileItemEdit.Unit,
                    Category = _stokpileItemEdit.Category,
                    ExpirationDate = _stokpileItemEdit.ExpirationDate,
                    Notes = _stokpileItemEdit.Notes
                };


                await _database.UpdateStokpileItemAsync(updatedItem);
                await currentPage.DisplayAlertAsync("Success", "Item updated!", "OK");
            }

            await GoBackAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = "Could not save item.";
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
        var navigation = Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;
        if (navigation != null)
            await navigation.PopAsync();
    }

    private async Task OnNavigate(string? tab)
    {
        await GoBackAsync();
    }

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