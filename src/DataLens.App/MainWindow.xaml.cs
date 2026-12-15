using System.Windows;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App;

public partial class MainWindow : Window
{
    private readonly User _user;
    private readonly PermissionService _permissions;

    public MainWindow(User user, PermissionService permissions)
    {
        InitializeComponent();
        _user = user;
        _permissions = permissions;
        UserInfoText.Text = $"{_user.Username} · {_user.RoleName}";
        WelcomeText.Text = _user.RoleCode switch
        {
            "admin" => "Вы вошли как администратор: доступны пользователи, источники, настройки, аудит и резервное копирование.",
            "analyst" => "Вы вошли как аналитик: доступны импорт данных, очистка, графики и дашборды.",
            _ => "Вы вошли как зритель: доступен просмотр сохранённых дашбордов."
        };
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e) => Close();
}