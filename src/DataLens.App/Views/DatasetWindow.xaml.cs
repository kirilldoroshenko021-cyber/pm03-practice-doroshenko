using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;
using DataLens.App.Services;
using Microsoft.Win32;
using MessageBox = DataLens.App.Views.AppDialog;

namespace DataLens.App.Views;

public partial class DatasetWindow : Window
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly User _currentUser;
    private readonly PermissionService _permissions;
    private readonly DatasetService _datasetService;
    private readonly ExportService _exportService;
    private readonly long _datasetId;
    private readonly int _pageSize;
    private readonly bool _canEdit;
    private List<DatasetColumn> _columns = new();
    private int _totalRows;
    private int _page = 1;
    private int _totalPages = 1;

    public DatasetWindow(Database db, AuditService audit, User currentUser,
        PermissionService permissions, long datasetId)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _permissions = permissions;
        _datasetId = datasetId;
        _datasetService = new DatasetService(db);
        _exportService = new ExportService(db, audit);
        _pageSize = AppConfig.PageSize;
        _canEdit = _permissions.Has(_currentUser.RoleId, "import_datasets");

        var dataset = _datasetService.GetById(datasetId);
        if (dataset is null)
        {
            MessageBox.Show("Датасет не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        Title = $"DataLens 1.0 — {dataset.Name}";
        TitleText.Text = dataset.Name;

        if (!_permissions.Has(_currentUser.RoleId, "export_data"))
            ExportButton.Visibility = Visibility.Collapsed;
        if (!_canEdit)
            EditToolbar.Visibility = Visibility.Collapsed;

        DataGridTable.IsReadOnly = !_canEdit;
        DataGridTable.CanUserAddRows = false;
        DataGridTable.CanUserDeleteRows = false;

        LoadPage();
    }

    private void LoadPage()
    {
        _columns = _datasetService.GetColumns(_datasetId);
        var table = _datasetService.GetPage(_datasetId, _page, _pageSize, out _totalRows);
        DataGridTable.ItemsSource = table.DefaultView;

        _totalPages = Math.Max(1, (int)Math.Ceiling(_totalRows / (double)_pageSize));
        if (_page > _totalPages) _page = _totalPages;

        var rowNoColumn = DataGridTable.Columns.FirstOrDefault(c => Equals(c.Header, "__row_no"));
        if (rowNoColumn is not null)
        {
            rowNoColumn.Visibility = Visibility.Collapsed;
            rowNoColumn.Width = new DataGridLength(0);
        }

        PageText.Text = $"Страница {_page} из {_totalPages} (всего {_totalRows})";
        PrevButton.IsEnabled = _page > 1;
        NextButton.IsEnabled = _page < _totalPages;

        var dataset = _datasetService.GetById(_datasetId);
        if (dataset is not null)
            InfoText.Text = $"Файл: {dataset.OriginalFileName} · строк: {dataset.RowsCount} · колонок: {dataset.ColumnsCount} · создан: {dataset.CreatedAt}";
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

    private void AddRowButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        try
        {
            var total = _datasetService.AddRow(_datasetId, _currentUser.Id);
            _page = Math.Max(1, (int)Math.Ceiling(total / (double)_pageSize));
            LoadPage();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось добавить строку:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteRowButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        if (DataGridTable.SelectedItem is not DataRowView rowView ||
            !rowView.Row.Table.Columns.Contains("__row_no"))
        {
            MessageBox.Show("Выберите строку в таблице.", "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var rowNo = Convert.ToInt32(rowView.Row["__row_no"]);
        if (MessageBox.Show($"Удалить строку {rowNo}?", "DataLens 1.0",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            _datasetService.DeleteRow(_datasetId, rowNo, _currentUser.Id);
            LoadPage();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось удалить строку:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddColumnButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        var dialog = new ColumnDialogWindow { Owner = this };
        if (dialog.ShowDialog() != true) return;

        try
        {
            _datasetService.AddColumn(_datasetId, dialog.ColumnName, dialog.ColumnType, _currentUser.Id);
            LoadPage();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось добавить колонку:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteColumnButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        var header = DataGridTable.CurrentCell.Column?.Header?.ToString();
        if (string.IsNullOrWhiteSpace(header) || header == "__row_no")
        {
            MessageBox.Show("Кликните по ячейке в колонке, которую нужно удалить.", "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var column = _columns.FirstOrDefault(c => c.Name == header);
        if (column is null) return;

        if (MessageBox.Show($"Удалить колонку «{column.Name}»? Данные этой колонки будут потеряны.",
                "DataLens 1.0", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            _datasetService.DeleteColumn(_datasetId, column.Ordinal, _currentUser.Id);
            LoadPage();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось удалить колонку:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DataGridTable_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        if (e.PropertyName == "__row_no" ||
            string.Equals(e.Column.Header?.ToString(), "__row_no", StringComparison.Ordinal))
        {
            e.Cancel = true;
        }
    }

    private void DataGridTable_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (!_canEdit || e.EditAction != DataGridEditAction.Commit) return;
        if (e.Column is not DataGridTextColumn) return;
        if (e.Row.Item is not DataRowView rowView ||
            !rowView.Row.Table.Columns.Contains("__row_no")) return;

        var rowNo = Convert.ToInt32(rowView.Row["__row_no"]);
        var header = e.Column.Header?.ToString();
        var column = _columns.FirstOrDefault(c => c.Name == header);
        if (column is null) return;

        var newValue = (e.EditingElement as TextBox)?.Text ?? string.Empty;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                _datasetService.UpdateCell(_datasetId, rowNo, column.Ordinal, newValue, _currentUser.Id);
                LoadPage();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось сохранить ячейку:\n" + ex.Message, "Датасет",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                LoadPage();
            }
        }), DispatcherPriority.Background);
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var ch in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(ch, '_');
        return string.IsNullOrWhiteSpace(name) ? "dataset" : name;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}