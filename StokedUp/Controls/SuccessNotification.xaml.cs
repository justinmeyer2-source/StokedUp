namespace StokedUp.Controls;

public partial class SuccessNotification : ContentView
{
    public SuccessNotification(string message)
    {
        InitializeComponent();

        MessageLabel.Text = message;
    }
}