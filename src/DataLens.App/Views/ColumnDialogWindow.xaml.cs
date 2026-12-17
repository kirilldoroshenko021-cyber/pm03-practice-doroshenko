using System.Windows;
using DataLens.App.Infrastructure;
using System.Windows.Controls;

namespace DataLens.App.Views;

public partial class ColumnDialogWindow : AppWindow
{
    public string ColumnName => NameBox.Text.Trim();

    public string ColumnType =>
        (TypeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "text";

    public ColumnDialogWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        Loaded += (_, _) => NameBox.Focus();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            ErrorText.Text = "Введите название колонки.";
            return;
        }
        if (name.StartsWith("__", StringComparison.Ordinal))
        {
            ErrorText.Text = "Название не должно начинаться с двух подчёркиваний.";
            return;
        }
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}