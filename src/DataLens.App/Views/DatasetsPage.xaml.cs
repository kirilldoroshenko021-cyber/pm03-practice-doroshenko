using System.Windows;
using MessageBox = DataLens.App.Views.AppDialog;
using System.Windows.Controls;
using System.Windows.Input;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class DatasetsPage : UserControl
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly User _currentUser;
    private readonly PermissionService _permissions;
    private readonly DatasetService _datasetService;
    private List<Dataset> _datasets = new();

    public DatasetsPage(Database db, AuditService audit, User currentUser, PermissionService permissions)
    {
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _permissions = permissions;
        _datasetService = new DatasetService(db);
        InitializeComponent();

        if (!_permissions.Has(_currentUser.RoleId, "import_datasets"))
            ImportButton.Visibility = Visibility.Collapsed;

        Refresh();
    }

    public void Refresh()
    {
        _datasets = _datasetService.GetAll();
        DatasetsGrid.ItemsSource = _datasets;
        EmptyText.Visibility = _datasets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new ImportWindow(_db, _audit, _currentUser) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
            Refresh();
    }

    private void OpenButton_Click(object sender, RoutedEventArgs e) => OpenSelected();

    private void DatasetsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void OpenSelected()
    {
        if (DatasetsGrid.SelectedItem is not Dataset dataset)
        {
            MessageBox.Show("Выберите датасет в списке.", "Датасеты", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var window = new DatasetWindow(_db, _audit, _currentUser, _permissions, dataset.Id) { Owner = Window.GetWindow(this) };
        window.ShowDialog();
    }
}