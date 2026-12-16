using System.Windows;

namespace DataLens.App.Views;

public static class AppDialog
{
    public static MessageBoxResult Show(string messageBoxText, string caption,
        MessageBoxButton button, MessageBoxImage icon)
        => Show(null, messageBoxText, caption, button, icon);

    public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption,
        MessageBoxButton button, MessageBoxImage icon)
    {
        var dialog = new AppDialogWindow(owner, messageBoxText, caption, button, icon);
        dialog.ShowDialog();
        return dialog.Result;
    }

    public static MessageBoxResult Show(string messageBoxText, string caption)
        => Show(null, messageBoxText, caption, MessageBoxButton.OK, MessageBoxImage.Information);

    public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption)
        => Show(owner, messageBoxText, caption, MessageBoxButton.OK, MessageBoxImage.Information);
}