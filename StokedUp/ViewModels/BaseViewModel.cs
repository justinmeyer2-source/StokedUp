using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace StokedUp.ViewModels
{
    public class BaseViewModel : INotifyPropertyChanged
    {
        //base ViewModel properties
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
                {
                    OnIsBusyChanged();
                }
            }
        }

        // Run an asynchronous operation with busy and error handling.
        protected async Task ExecuteBusyAsync(
            Func<Task> operation,
            string errorMessage)
        {
            if (IsBusy)
                return;

            try
            {
                IsBusy = true;
                ErrorMessage = string.Empty;

                await operation();
            }
            catch (Exception ex)
            {
                ErrorMessage = errorMessage;
                System.Diagnostics.Debug.WriteLine(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        //notify derived ViewModels when IsBusy changes
        protected virtual void OnIsBusyChanged()
        {
        }

        //update bound properties when values change
        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }

        //update UI when property changes
        protected bool SetProperty<T>(ref T backingField, T value,
            [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(backingField, value))
                return false;

            backingField = value;
            OnPropertyChanged(propertyName);
            return true;
        }
    }
}