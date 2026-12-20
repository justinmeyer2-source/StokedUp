using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class AddEditStokpileItemPageViewModel : BaseViewModel
{
    private readonly ICategoryService _categoryService;
    private readonly INavigationService _navigationService;
    private readonly IStokpileItemService _itemService;
    private readonly IDialogService _dialogs;
    private StokpileItemTable? _stokpileItemEdit;

    public ObservableCollection<string> CategoryOptions { get; } = [];

    public string PageTitle => _stokpileItemEdit == null ? "Add Stokpile Item" : "Edit Stokpile Item";


    public ICommand AddCategoryCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand BackToCancelCommand { get; }


    public AddEditStokpileItemPageViewModel(ICategoryService categoryService, INavigationService navigationService, IStokpileItemService stokpileItemService, IDialogService dialogs)
    {
        _categoryService = categoryService;
        _navigationService = navigationService;
        _itemService = stokpileItemService;
        _dialogs = dialogs;

        AddCategoryCommand = new Command(async () => await AddCategoryAsync(), () => !IsBusy);
        SaveCommand = new Command(async () => await SaveAsync(), () => !IsBusy);
        BackToCancelCommand = new Command(async () => await CancelAsync(), () => !IsBusy);
    }

    protected override void OnIsBusyChanged()
    {
        ((Command)AddCategoryCommand).ChangeCanExecute();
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

    // Field-specific validation messages.
    private string _nameError = string.Empty;
    public string NameError
    {
        get => _nameError;
        set => SetProperty(ref _nameError, value);
    }

    private string _quantityError = string.Empty;
    public string QuantityError
    {
        get => _quantityError;
        set => SetProperty(ref _quantityError, value);
    }

    private string _unitError = string.Empty;
    public string UnitError
    {
        get => _unitError;
        set => SetProperty(ref _unitError, value);
    }

    private string _categoryError = string.Empty;
    public string CategoryError
    {
        get => _categoryError;
        set => SetProperty(ref _categoryError, value);
    }

    private string _expirationDateError = string.Empty;
    public string ExpirationDateError
    {
        get => _expirationDateError;
        set => SetProperty(ref _expirationDateError, value);
    }

    private string _notesError = string.Empty;
    public string NotesError
    {
        get => _notesError;
        set => SetProperty(ref _notesError, value);
    }

    //Gets Stokpile item data when editing item
    public StokpileItemTable? StokpileItemEdit
    {
        get => _stokpileItemEdit;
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
            var categories = await _categoryService.GetCategoryNamesAsync();

            foreach (var category in categories)
                CategoryOptions.Add(category);

        }
        catch (Exception ex)
        {
            ErrorMessage = "Could not load categories.";
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    private async Task AddCategoryAsync()
    {
        await ExecuteBusyAsync(async () =>
        {
            var name = await _dialogs.PromptAsync("Add category", "Enter a category name.");
            if (name == null)
                return;

            if (string.IsNullOrWhiteSpace(name))
            {
                ErrorMessage = "Enter a category name.";
                return;
            }

            var category = await _categoryService.AddCategoryAsync(name);

            await LoadCategoriesAsync();

            Category = category;
        },
        "Could not add the category.");
    }

    private StokpileItemInput BuildInput() => new(
        Name: StokpileItemName,
        QuantityText: Quantity,
        Unit: Unit,
        Category: Category,
        ExpirationDate: ExpirationDate,
        Notes: Notes,
        AllowedCategories: CategoryOptions);

    // Clear previous field-specific validation messages.
    private void ClearValidationErrors()
    {
        NameError = string.Empty;
        QuantityError = string.Empty;
        UnitError = string.Empty;
        CategoryError = string.Empty;
        ExpirationDateError = string.Empty;
        NotesError = string.Empty;
    }

    //Save (for adding or editing)
    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;
        ClearValidationErrors();

        StokpileItemInput input = BuildInput();
        StokpileValidationResult validation = _itemService.Validate(input);

        if (!validation.IsValid)
        {
            // Display the validation message under the corresponding field.
            switch (validation.ErrorField)
            {
                case StokpileValidationField.Name:
                    NameError = validation.ErrorMessage;
                    break;

                case StokpileValidationField.Quantity:
                    QuantityError = validation.ErrorMessage;
                    break;

                case StokpileValidationField.Unit:
                    UnitError = validation.ErrorMessage;
                    break;

                case StokpileValidationField.Category:
                    CategoryError = validation.ErrorMessage;
                    break;

                case StokpileValidationField.ExpirationDate:
                    ExpirationDateError = validation.ErrorMessage;
                    break;

                case StokpileValidationField.Notes:
                    NotesError = validation.ErrorMessage;
                    break;

                default:
                    ErrorMessage = validation.ErrorMessage;
                    break;
            }

            return;
        }

        bool isAdding = _stokpileItemEdit == null;

        // Detect when an existing item's name changes.
        bool isNameChanged = !isAdding &&
            !string.Equals(
                _stokpileItemEdit!.Name.Trim(),
                input.Name.Trim(),
                StringComparison.OrdinalIgnoreCase);

        await ExecuteBusyAsync(async () =>
        {
            if (isAdding || isNameChanged)
            {
                // Check for matching Stokpile items
                var matchingItems = await _itemService
                .FindMatchingStokpileItemsAsync(input.Name);

                // Exclude the item currently being edited.
                matchingItems = matchingItems
                    .Where(item => item.Id != _stokpileItemEdit?.Id)
                    .ToList();

                if (matchingItems.Count > 0)
                {
                    string action = isAdding ? "adding" : "updating";

                    bool confirm = await _dialogs.ConfirmAsync(
                    "Duplicate Grocery Item",
                    $"You may already have {matchingItems[0].Name} in your Stokpile. " +
                    $"Would you like to continue {action} this item in your Stokpile?",
                    "Continue",
                    "Cancel");

                    if (!confirm)
                        return;
                }
            }

            if (isAdding)
            {
                await _itemService.AddStokpileItemAsync(
                    input, validation.ParsedQuantity);
            }
            else
            {
                await _itemService.UpdateStokpileItemAsync(
                    _stokpileItemEdit!, input, validation.ParsedQuantity);
            }

            // Determine the appropriate success message.
            string successMessage = isAdding
                ? $"{input.Name} was added to Stokpile!"
                : $"{input.Name} was updated!";

            ClearForm();

            // Return to the Stokpile page.
            await _navigationService.PopAddEditStokpileItemPageAsync(this);

            // Display the notification on the destination page.
            await _dialogs.ShowSuccessAsync(successMessage);
        },
        isAdding
            ? "Unable to add Stokpile item."
            : "Unable to update Stokpile item.");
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

        ClearValidationErrors();
    }

    private Task CancelAsync() => ExecuteBusyAsync(
        () => _navigationService.PopAddEditStokpileItemPageAsync(this),
        "Unable to close the item form.");
}