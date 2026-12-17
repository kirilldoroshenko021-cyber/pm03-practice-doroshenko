using System.Windows;
using DataLens.App.Infrastructure;

namespace DataLens.App.Views;

public partial class InputDialogWindow : AppWindow
{
    public string Value => ValueBox.Text.Trim();

    public InputDialogWindow(string title, string label, string initialValue)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        TitleText.Text = title;
        LabelText.Text = label;
        ValueBox.Text = initialValue ?? string.Empty;
        Loaded += (_, _) => { ValueBox.Focus(); ValueBox.SelectAll(); };
    }

    private void OkButton_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}