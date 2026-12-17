using System.Windows;
using DataLens.App.Infrastructure;
using MessageBox = DataLens.App.Views.AppDialog;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class UsersWindow : AppWindow
{
    private readonly UserService _userService;
    private readonly User _currentUser;

    public UsersWindow(Database db, AuditService audit, User currentUser)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _userService = new UserService(db, audit);
        _currentUser = currentUser;
        Refresh();
    }

    private void Refresh()
    {
        var roles = _userService.GetRoles();
        var selectedRoleId = (RoleBox.SelectedItem as RoleItem)?.Id;
        RoleBox.ItemsSource = roles;
        if (selectedRoleId.HasValue)
            RoleBox.SelectedValue = selectedRoleId.Value;
        else if (roles.Count > 0)
            RoleBox.SelectedIndex = 0;

        UsersGrid.ItemsSource = _userService.GetAll();
    }

    private void CreateButton_Click(object sender, RoutedEventArgs e)
    {
        if (RoleBox.SelectedItem is not RoleItem role)
        {
            MessageBox.Show("Выберите роль.", "Пользователи", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var (ok, error) = _userService.CreateUser(UsernameBox.Text, PasswordBox.Password, role.Id, _currentUser.Id);
        if (!ok)
        {
            MessageBox.Show(error, "Пользователи", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        UsernameBox.Clear();
        PasswordBox.Clear();
        Refresh();
        MessageBox.Show("Пользователь создан.", "Пользователи", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ToggleActiveButton_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not UserListItem item)
        {
            MessageBox.Show("Выберите пользователя.", "Пользователи", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var (ok, error) = _userService.SetActive(item.Id, item.IsActive == 0, _currentUser.Id);
        if (!ok)
        {
            MessageBox.Show(error, "Пользователи", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Refresh();
    }

    private void ResetPasswordButton_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not UserListItem item)
        {
            MessageBox.Show("Выберите пользователя.", "Пользователи", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show($"Сбросить пароль пользователю {item.Username}?", "Пользователи",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var password = _userService.ResetPassword(item.Id, _currentUser.Id);
        MessageBox.Show($"Новый пароль для {item.Username}:\n\n{password}\n\nСообщите его пользователю.",
            "Пароль сброшен", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ChangeRoleButton_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not UserListItem item)
        {
            MessageBox.Show("Выберите пользователя.", "Пользователи", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (RoleBox.SelectedItem is not RoleItem role)
        {
            MessageBox.Show("Выберите роль в списке.", "Пользователи", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show($"Сменить роль пользователя {item.Username} на «{role.Name}»?", "Пользователи",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var (ok, error) = _userService.ChangeRole(item.Id, role.Id, _currentUser.Id);
        if (!ok)
        {
            MessageBox.Show(error, "Пользователи", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Refresh();
        ToastService.Show(Owner as Window, "Роль изменена");
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}