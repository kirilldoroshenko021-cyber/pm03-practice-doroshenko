using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;
using MessageBox = DataLens.App.Views.AppDialog;

namespace DataLens.App.Views;

public partial class DashboardsPage : UserControl
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly User _currentUser;
    private readonly PermissionService _permissions;
    private readonly DashboardService _dashboardService;
    private List<Dashboard> _dashboards = new();

    public DashboardsPage(Database db, AuditService audit, User currentUser, PermissionService permissions)
    {
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _permissions = permissions;
        _dashboardService = new DashboardService(db, audit);
        InitializeComponent();

        if (!_permissions.Has(_currentUser.RoleId, "edit_dashboards"))
        {
            CreatePanel.Visibility = Visibility.Collapsed;
            RenameButton.Visibility = Visibility.Collapsed;
            DeleteButton.Visibility = Visibility.Collapsed;
        }

        Refresh();
    }

    public void Refresh()
    {
        _dashboards = _dashboardService.GetAll();
        DashboardsGrid.ItemsSource = _dashboards;
        EmptyPanel.Visibility = _dashboards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();
    private void OpenButton_Click(object sender, RoutedEventArgs e) => OpenSelected();
    private void DashboardsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void CreateButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_permissions.Has(_currentUser.RoleId, "edit_dashboards")) return;
        var name = NameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Введите название дашборда.", "Дашборды", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _dashboardService.Create(name, DescriptionBox.Text.Trim(), _currentUser.Id);
        NameBox.Clear();
        DescriptionBox.Clear();
        Refresh();
        ToastService.Show(Window.GetWindow(this), "Дашборд создан");
    }

    private void RenameButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_permissions.Has(_currentUser.RoleId, "edit_dashboards")) return;
        if (DashboardsGrid.SelectedItem is not Dashboard dashboard)
        {
            MessageBox.Show("Выберите дашборд в списке.", "Дашборды", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var owner = Window.GetWindow(this);
        var newName = InputDialog.Show(owner, "Переименовать дашборд", "Новое название", dashboard.Name);
        if (string.IsNullOrWhiteSpace(newName)) return;
        try
        {
            _dashboardService.RenameDashboard(dashboard.Id, newName, _currentUser.Id);
            Refresh();
            ToastService.Show(owner, "Дашборд переименован");
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Не удалось переименовать дашборд:\n" + ex.Message, "Дашборды",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_permissions.Has(_currentUser.RoleId, "edit_dashboards")) return;
        if (DashboardsGrid.SelectedItem is not Dashboard dashboard)
        {
            MessageBox.Show("Выберите дашборд в списке.", "Дашборды", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var owner = Window.GetWindow(this);
        if (MessageBox.Show(owner, $"Удалить дашборд «{dashboard.Name}» и все его виджеты?",
                "DataLens 1.0", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            _dashboardService.DeleteDashboard(dashboard.Id, _currentUser.Id);
            Refresh();
            ToastService.Show(owner, "Дашборд удалён");
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Не удалось удалить дашборд:\n" + ex.Message, "Дашборды",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenSelected()
    {
        if (DashboardsGrid.SelectedItem is not Dashboard dashboard)
        {
            MessageBox.Show("Выберите дашборд в списке.", "Дашборды", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var window = new DashboardWindow(_db, _audit, _currentUser, _permissions, dashboard.Id) { Owner = Window.GetWindow(this) };
        window.ShowDialog();
        Refresh();
    }
}