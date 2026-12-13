using StokedUp.Models;
using System.Windows.Input;

namespace StokedUp.ViewModels;

public class ShoppingListItemViewModel : BaseViewModel
{
    public ShoppingListItemTable Item { get; }

    public bool HasNotes => !string.IsNullOrWhiteSpace(Item.Notes);

    private bool _isNotesExpanded;
    public bool IsNotesExpanded
    {
        get => _isNotesExpanded;
        set => SetProperty(ref _isNotesExpanded, value);
    }

    public ICommand ToggleNotesCommand { get; }

    public ShoppingListItemViewModel(ShoppingListItemTable item)
    {
        Item = item;

        ToggleNotesCommand = new Command(() =>
        {
            IsNotesExpanded = !IsNotesExpanded;
        });
    }

    public bool IsChecked
    {
        get => Item.IsChecked;
        set
        {
            if (Item.IsChecked == value)
                return;

            Item.IsChecked = value;
            OnPropertyChanged();
        }
    }
}