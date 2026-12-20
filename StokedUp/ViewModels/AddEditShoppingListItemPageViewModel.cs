using StokedUp.Data;
using StokedUp.Models;
using StokedUp.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class AddEditShoppingListItemPageViewModel : BaseViewModel
{
    private readonly ICategoryService _categoryService;
    private readonly INavigationService _navigationService;

    private readonly IShoppingListItemService _itemService;
    private readonly IDialogService _dialogs;
    private ShoppingListItemTable? _shoppingListItemEdit;

    public ObservableCollection<string> CategoryOptions { get; } = [];

    public string PageTitle => _shoppingListItemEdit == null ? "Add Shopping List Item" : "Edit Shopping List Item";


    //STOK-408: Connect Shopping List to add, edit, delete functions
    public ICommand AddCategoryCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand BackToCancelCommand { get; }


    public AddEditShoppingListItemPageViewModel(ICategoryService categoryService, INavigationService navigationService, IShoppingListItemService shoppingListItemService, IDialogService dialogs)
    {
        _categoryService = categoryService;
        _navigationService = navigationService;
        _itemService = shoppingListItemService;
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
    private string _shoppingListItemName = string.Empty;
    public string ShoppingListItemName
    {
        get => _shoppingListItemName;
        set => SetProperty(ref _shoppingListItemName, value);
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

    private string _notesError = string.Empty;
    public string NotesError
    {
        get => _notesError;
        set => SetProperty(ref _notesError, value);
    }

    //Gets Shopping List item data when editing item
    public ShoppingListItemTable? ShoppingListItemEdit
    {
        get => _shoppingListItemEdit;
        set
        {
            if (SetProperty(ref _shoppingListItemEdit, value))
            {
                if (value != null)
                {
                    ShoppingListItemName = value.Name;
                    Quantity = value.Quantity.ToString();
                    Unit = value.Unit ?? string.Empty;
                    Category = value.Category;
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

    public async Task InitializeAsync(ShoppingListItemTable? shoppingListItemToEdit = null)
    {
        await LoadCategoriesAsync();
        ShoppingListItemEdit = shoppingListItemToEdit;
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

    private ShoppingListItemInput BuildInput() => new(
        Name: ShoppingListItemName,
        QuantityText: Quantity,
        Unit: Unit,
        Category: Category,
        Notes: Notes,
        AllowedCategories: CategoryOptions);

    // Clear previous field-specific validation messages.
    private void ClearValidationErrors()
    {
        NameError = string.Empty;
        QuantityError = string.Empty;
        UnitError = string.Empty;
        CategoryError = string.Empty;
        NotesError = string.Empty;
    }

    //Save (for adding or editing)
    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;
        ClearValidationErrors();

        ShoppingListItemInput input = BuildInput();
        ShoppingListValidationResult validation = _itemService.Validate(input);

        if (!validation.IsValid)
        {
            // Display the validation message under the corresponding field.
            switch (validation.ErrorField)
            {
                case ShoppingListValidationField.Name:
                    NameError = validation.ErrorMessage;
                    break;

                case ShoppingListValidationField.Quantity:
                    QuantityError = validation.ErrorMessage;
                    break;

                case ShoppingListValidationField.Unit:
                    UnitError = validation.ErrorMessage;
                    break;

                case ShoppingListValidationField.Category:
                    CategoryError = validation.ErrorMessage;
                    break;

                case ShoppingListValidationField.Notes:
                    NotesError = validation.ErrorMessage;
                    break;

                default:
                    ErrorMessage = validation.ErrorMessage;
                    break;
            }

            return;
        }

        bool isAdding = _shoppingListItemEdit == null;

        // STOK-176: Detect when an existing item's name changes.
        bool isNameChanged = !isAdding &&
            !string.Equals(
                _shoppingListItemEdit!.Name.Trim(),
                input.Name.Trim(),
                StringComparison.OrdinalIgnoreCase);

        await ExecuteBusyAsync(async () =>
        {
            // STOK-176: Check for duplicates when adding or renaming an item.
            if (isAdding || isNameChanged)
            {
                // STOK-269, STOK-270, STOK-271:
                // Check for matching Stokpile items.
                var matchingItems = await _itemService
                    .FindMatchingStokpileItemsAsync(input.Name);

                if (matchingItems.Count > 0)
                {
                    string action = isAdding ? "adding" : "updating";

                    // STOK-272, STOK-273, STOK-274:
                    // Display duplicate warning.
                    bool confirm = await _dialogs.ConfirmAsync(
                        "Duplicate Grocery Item",
                        $"You may already have {matchingItems[0].Name} in your Stokpile. " +
                        $"Would you like to continue {action} this item in your Shopping List?",
                        "Continue",
                        "Cancel");

                    // STOK-276: Cancel saving if the user declines.
                    if (!confirm)
                    {
                        return;
                    }
                }
            }

            if (isAdding)
            {
                    // STOK-275: Continue adding the item.
                    await _itemService.AddShoppingListItemAsync(
                        input, validation.ParsedQuantity);
            }
            else
            {
                    // Save changes to the existing item.
                    await _itemService.UpdateShoppingListItemAsync(
                        _shoppingListItemEdit!, input, validation.ParsedQuantity);
            }

            // Determine the appropriate success message.
            string successMessage = isAdding
                ? $"{input.Name} was added to Shopping List!"
                : $"{input.Name} was updated!";

            ClearForm();

            // Return to the Shopping List page.
            await _navigationService.PopAddEditShoppingListItemPageAsync(this);

            // Display the notification on the destination page.
            await _dialogs.ShowSuccessAsync(successMessage);
        },
        isAdding
            ? "Unable to add Shopping List item."
            : "Unable to update Shopping List item.");
    }

    private void ClearForm()
    {
        ShoppingListItemName = string.Empty;
        Quantity = "1";
        Unit = string.Empty;
        Category = null;
        Notes = string.Empty;
        ErrorMessage = string.Empty;

        ClearValidationErrors();
    }

    private Task CancelAsync() => ExecuteBusyAsync(
        () => _navigationService.PopAddEditShoppingListItemPageAsync(this),

        "Unable to close the item form.");
}
