using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;
using MessageBox = DataLens.App.Views.AppDialog;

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
        {
            ImportButton.Visibility = Visibility.Collapsed;
            RenameButton.Visibility = Visibility.Collapsed;
        }
        if (!_permissions.Has(_currentUser.RoleId, "delete_data"))
            DeleteButton.Visibility = Visibility.Collapsed;

        Refresh();
    }

    public void Refresh()
    {
        _datasets = _datasetService.GetAll();
        DatasetsGrid.ItemsSource = _datasets;
        EmptyText.Visibility = _datasets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();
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
        Refresh();
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new ImportWindow(_db, _audit, _currentUser) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
            Refresh();
    }

    private void RenameButton_Click(object sender, RoutedEventArgs e)
    {
        if (DatasetsGrid.SelectedItem is not Dataset dataset)
        {
            MessageBox.Show("Выберите датасет в списке.", "Датасеты", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var owner = Window.GetWindow(this);
        var newName = InputDialog.Show(owner, "Переименовать датасет", "Новое название", dataset.Name);
        if (string.IsNullOrWhiteSpace(newName)) return;

        try
        {
            _datasetService.RenameDataset(dataset.Id, newName, _currentUser.Id);
            Refresh();
            ToastService.Show(owner, "Датасет переименован");
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Не удалось переименовать датасет:\n" + ex.Message, "Датасеты",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_permissions.Has(_currentUser.RoleId, "delete_data")) return;
        if (DatasetsGrid.SelectedItem is not Dataset dataset)
        {
            MessageBox.Show("Выберите датасет в списке.", "Датасеты", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var owner = Window.GetWindow(this);
        if (MessageBox.Show(owner, $"Удалить датасет «{dataset.Name}» и связанные с ним виджеты?",
                "DataLens 1.0", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            _datasetService.DeleteDataset(dataset.Id, _currentUser.Id);
            Refresh();
            ToastService.Show(owner, "Датасет удалён");
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Не удалось удалить датасет:\n" + ex.Message, "Датасеты",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void HistoryButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new ImportHistoryWindow(_db) { Owner = Window.GetWindow(this) };
        window.ShowDialog();
    }

    private void Page_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void Page_Drop(object sender, DragEventArgs e)
    {
        if (!_permissions.Has(_currentUser.RoleId, "import_datasets")) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;

        var path = files[0];
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext is not (".csv" or ".xlsx" or ".xls"))
        {
            MessageBox.Show(Window.GetWindow(this), "Поддерживаются только файлы CSV, XLSX и XLS.",
                "Импорт", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var window = new ImportWindow(_db, _audit, _currentUser, path) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
            Refresh();
    }
}