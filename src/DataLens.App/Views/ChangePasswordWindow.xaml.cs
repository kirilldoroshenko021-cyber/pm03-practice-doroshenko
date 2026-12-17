using System.Windows;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class ChangePasswordWindow : AppWindow
{
    private readonly UserService _userService;
    private readonly User _currentUser;

    public ChangePasswordWindow(Database db, AuditService audit, User currentUser)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _userService = new UserService(db, audit);
        _currentUser = currentUser;
        Loaded += (_, _) => CurrentBox.Focus();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;
        if (!string.Equals(NewBox.Password, ConfirmBox.Password, StringComparison.Ordinal))
        {
            ErrorText.Text = "Новый пароль и подтверждение не совпадают.";
            return;
        }

        var (ok, error) = _userService.ChangeOwnPassword(_currentUser.Id, CurrentBox.Password, NewBox.Password);
        if (!ok)
        {
            ErrorText.Text = error;
            return;
        }

        ToastService.Show(Owner as Window, "Пароль изменён");
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}