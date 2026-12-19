
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace StokedUp.Controls;

// Reusable, non-blocking success notification.
internal sealed class SuccessNotification : Border
{
    public SuccessNotification(string message)
    {
        // Notification appearance.
        BackgroundColor = Color.FromArgb("#315B39");
        StrokeThickness = 0;
        StrokeShape = new RoundRectangle
        {
            CornerRadius = new CornerRadius(12)
        };

        Padding = new Thickness(16, 12);
        Margin = new Thickness(16, 0, 16, 12);

        // Position above the bottom navigation bar.
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.End;
        MaximumWidthRequest = 500;

        // Display above other page content.
        ZIndex = 100;

        // Allow the user to continue interacting with the page.
        InputTransparent = true;

        var checkmark = new Label
        {
            Text = "✓",
            TextColor = Colors.White,
            FontSize = 20,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center
        };

        var messageLabel = new Label
        {
            Text = message,
            TextColor = Colors.White,
            FontSize = 14,
            LineBreakMode = LineBreakMode.WordWrap,
            VerticalOptions = LayoutOptions.Center
        };

        var layout = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions =
            {
                new ColumnDefinition
                {
                    Width = GridLength.Auto
                },
                new ColumnDefinition
                {
                    Width = GridLength.Star
                }
            }
        };

        layout.Add(checkmark, 0, 0);
        layout.Add(messageLabel, 1, 0);

        Content = layout;
    }
}