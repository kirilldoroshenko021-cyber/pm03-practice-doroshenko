using System.Windows;

namespace DataLens.App.Views;

public static class InputDialog
{
    public static string? Show(Window? owner, string title, string label, string initialValue = "")
    {
        var dialog = new InputDialogWindow(title, label, initialValue) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }
}