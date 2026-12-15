using System.Windows;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;
using DataLens.App.Views;

namespace DataLens.App;

public partial class MainWindow : Window
{
    private readonly User _user;
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;

    public MainWindow(User user, Database db, AuditService audit, PermissionService permissions)
    {
        InitializeComponent();
        _user = user;
        _db = db;
        _audit = audit;
        _permissions = permissions;

        UserInfoText.Text = $"{_user.Username} · {_user.RoleName}";
        WelcomeText.Text = _user.RoleCode switch
        {
            "admin" => "Вы вошли как администратор: доступны датасеты, импорт, пользователи и настройки.",
            "analyst" => "Вы вошли как аналитик: доступны импорт данных, датасеты и графики.",
            _ => "Вы вошли как зритель: доступен просмотр дашбордов."
        };

        DatasetsButton.IsEnabled = _permissions.Has(_user.RoleId, "view_datasets");
        ImportButton.IsEnabled = _permissions.Has(_user.RoleId, "import_datasets");
        DashboardsButton.IsEnabled = _permissions.Has(_user.RoleId, "view_dashboards");

        if (DatasetsButton.IsEnabled)
            ShowDatasets();
    }

    private void ShowDatasets()
    {
        WelcomePanel.Visibility = Visibility.Collapsed;
        ContentHost.Content = new DatasetsPage(_db, _audit, _user, _permissions);
    }

    private void DatasetsButton_Click(object sender, RoutedEventArgs e) => ShowDatasets();

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new ImportWindow(_db, _audit, _user) { Owner = this };
        if (window.ShowDialog() == true)
        {
            if (ContentHost.Content is DatasetsPage page)
                page.Refresh();
            else
                ShowDatasets();
        }
    }

    private void DashboardsButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Раздел «Дашборды» будет добавлен на следующем этапе.", "DataLens",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e) => Close();
}