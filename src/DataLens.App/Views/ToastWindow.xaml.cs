using System.Windows;
using System.Windows.Controls;

namespace DataLens.App.Views;

public partial class ToastWindow : Window
{
    public ToastWindow()
    {
        InitializeComponent();
    }

    public void Configure(string message, bool error)
    {
        MessageText.Text = message;
        if (error)
        {
            IconText.Text = "!";
            IconBorder.SetResourceReference(Border.BackgroundProperty, "DangerBrush");
        }
        else
        {
            IconText.Text = "✓";
            IconBorder.SetResourceReference(Border.BackgroundProperty, "SuccessBrush");
        }
    }
}