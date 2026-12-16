using System.Windows;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;
using DataLens.App.Infrastructure;
using Microsoft.Win32;

namespace DataLens.App.Views;

public partial class DatasetWindow : Window
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly User _currentUser;
    private readonly PermissionService _permissions;
    private readonly DatasetService _datasetService;
    private readonly long _datasetId;
    private readonly ExportService _exportService;
    private readonly int _pageSize;
    private int _totalRows;
    private int _page = 1;
    private int _totalPages = 1;

    public DatasetWindow(Database db, AuditService audit, User currentUser,
        PermissionService permissions, long datasetId)
    {
        InitializeComponent();
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _permissions = permissions;
        _datasetId = datasetId;
        _datasetService = new DatasetService(db);
        _exportService = new ExportService(db, audit);
        _pageSize = AppConfig.PageSize;

        var dataset = _datasetService.GetById(datasetId);
        if (dataset is null)
        {
            MessageBox.Show("Датасет не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        Title = $"DataLens 1.0 — {dataset.Name}";
        TitleText.Text = dataset.Name;
        InfoText.Text = $"Файл: {dataset.OriginalFileName} · строк: {dataset.RowsCount} · колонок: {dataset.ColumnsCount} · создан: {dataset.CreatedAt}";
        LoadPage();
    }

    private void LoadPage()
    {
        if (!_permissions.Has(_currentUser.RoleId, "export_data"))
            ExportButton.Visibility = Visibility.Collapsed;
        var table = _datasetService.GetPage(_datasetId, _page, _pageSize, out _totalRows);
        DataGridTable.ItemsSource = table.DefaultView;
        _totalPages = Math.Max(1, (int)Math.Ceiling(_totalRows / (double)_pageSize));
        PageText.Text = $"Страница {_page} из {_totalPages} (всего {_totalRows})";
        PrevButton.IsEnabled = _page > 1;
        NextButton.IsEnabled = _page < _totalPages;
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        if (_page > 1) { _page--; LoadPage(); }
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_page < _totalPages) { _page++; LoadPage(); }
    }

    private void ChartButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new ChartBuilderWindow(_db, _audit, _currentUser, _permissions, _datasetId) { Owner = this };
        window.ShowDialog();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            FileName = SanitizeFileName(TitleText.Text) + ".csv",
            Filter = "CSV с разделителем ; (*.csv)|*.csv",
            Title = "Экспорт датасета в CSV"
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var exported = _exportService.ExportDatasetCsv(_datasetId, dialog.FileName, _currentUser.Id);
            MessageBox.Show($"Экспортировано строк: {exported}\n\nФайл:\n{dialog.FileName}",
                "Экспорт CSV", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка экспорта:\n" + ex.Message, "Экспорт CSV",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var ch in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(ch, '_');
        return string.IsNullOrWhiteSpace(name) ? "dataset" : name;
    }
}