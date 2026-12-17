using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;
using DataLens.App.Services;
using Microsoft.Win32;
using MessageBox = DataLens.App.Views.AppDialog;

namespace DataLens.App.Views;

public partial class DatasetWindow : AppWindow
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
    private readonly Stack<UndoEntry> _undoStack = new();
    private List<DatasetColumn> _columns = new();
    private int _totalRows;
    private int _page = 1;
    private int _totalPages = 1;
    private int? _sortOrdinal;
    private bool _sortAscending = true;
    private string? _search;
    private bool _isLoading;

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

        UpdateInfo(dataset);
        _ = LoadPageAsync();
    }

    private void UpdateInfo(Dataset? dataset = null)
    {
        dataset ??= _datasetService.GetById(_datasetId);
        if (dataset is null) return;
        InfoText.Text = $"Файл: {dataset.OriginalFileName} · строк: {dataset.RowsCount} · колонок: {dataset.ColumnsCount} · создан: {dataset.CreatedAt}";
    }

    private async Task LoadPageAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        LoadingPanel.Visibility = Visibility.Visible;
        try
        {
            var page = _page;
            var pageSize = _pageSize;
            var search = _search;
            var sortOrdinal = _sortOrdinal;
            var sortAsc = _sortAscending;

            var result = await Task.Run(() =>
            {
                var cols = _datasetService.GetColumns(_datasetId);
                var table = _datasetService.GetPage(_datasetId, page, pageSize, search, sortOrdinal, sortAsc, out var total);
                return (Table: table, Total: total, Columns: cols);
            });

            _columns = result.Columns;
            _totalRows = result.Total;
            DataGridTable.ItemsSource = result.Table.DefaultView;

            _totalPages = Math.Max(1, (int)Math.Ceiling(_totalRows / (double)_pageSize));
            if (_page > _totalPages) _page = _totalPages;

            if (_sortOrdinal.HasValue)
            {
                var sortedMeta = _columns.FirstOrDefault(c => c.Ordinal == _sortOrdinal.Value);
                if (sortedMeta is not null)
                {
                    var sortedColumn = DataGridTable.Columns.FirstOrDefault(c => Equals(c.Header, sortedMeta.Name));
                    if (sortedColumn is not null)
                        sortedColumn.SortDirection = _sortAscending ? ListSortDirection.Ascending : ListSortDirection.Descending;
                }
            }

            PageText.Text = $"Страница {_page} из {_totalPages} (всего {_totalRows})";
            PrevButton.IsEnabled = _page > 1;
            NextButton.IsEnabled = _page < _totalPages;
            UpdateInfo();
            UpdateUndoButton();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка загрузки данных:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isLoading = false;
            LoadingPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        if (_page > 1) { _page--; _ = LoadPageAsync(); }
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_page < _totalPages) { _page++; _ = LoadPageAsync(); }
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        _search = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim();
        _page = 1;
        _ = LoadPageAsync();
    }

    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        _search = null;
        _page = 1;
        _ = LoadPageAsync();
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SearchButton_Click(sender, e);
            e.Handled = true;
        }
    }

    private void DataGridTable_Sorting(object sender, DataGridSortingEventArgs e)
    {
        var header = e.Column.Header?.ToString();
        var meta = _columns.FirstOrDefault(c => c.Name == header);
        if (meta is null)
        {
            e.Handled = true;
            return;
        }

        if (_sortOrdinal == meta.Ordinal)
            _sortAscending = !_sortAscending;
        else
        {
            _sortOrdinal = meta.Ordinal;
            _sortAscending = true;
        }

        foreach (var column in DataGridTable.Columns)
            column.SortDirection = null;
        e.Column.SortDirection = _sortAscending
            ? ListSortDirection.Ascending
            : ListSortDirection.Descending;

        _page = 1;
        e.Handled = true;
        _ = LoadPageAsync();
    }

    private void SummaryButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new SummaryWindow(_db, _datasetId) { Owner = this };
        window.ShowDialog();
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
            ToastService.Show(this, $"Экспортировано строк: {exported}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Ошибка экспорта:\n" + ex.Message, "Экспорт CSV",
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
            _ = LoadPageAsync();
            ToastService.Show(this, "Строка добавлена");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось добавить строку:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteRowButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        if (DataGridTable.SelectedItem is not DataRowView rowView ||
            !rowView.Row.Table.Columns.Contains("__row_no"))
        {
            MessageBox.Show(this, "Выберите строку в таблице.", "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var rowNo = Convert.ToInt32(rowView.Row["__row_no"]);
        if (MessageBox.Show(this, $"Удалить строку {rowNo}?", "DataLens 1.0",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            _datasetService.DeleteRow(_datasetId, rowNo, _currentUser.Id);
            _ = LoadPageAsync();
            ToastService.Show(this, "Строка удалена");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось удалить строку:\n" + ex.Message, "Датасет",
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
            _ = LoadPageAsync();
            ToastService.Show(this, "Колонка добавлена");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось добавить колонку:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteColumnButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEdit) return;
        var header = DataGridTable.CurrentCell.Column?.Header?.ToString();
        if (string.IsNullOrWhiteSpace(header) || header == "__row_no")
        {
            MessageBox.Show(this, "Кликните по ячейке в колонке, которую нужно удалить.", "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var column = _columns.FirstOrDefault(c => c.Name == header);
        if (column is null) return;

        if (MessageBox.Show(this, $"Удалить колонку «{column.Name}»? Данные этой колонки будут потеряны.",
                "DataLens 1.0", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            _datasetService.DeleteColumn(_datasetId, column.Ordinal, _currentUser.Id);
            _undoStack.Clear();
            _ = LoadPageAsync();
            ToastService.Show(this, "Колонка удалена");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось удалить колонку:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DataGridTable_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        var header = e.Column.Header?.ToString() ?? e.PropertyName;
        if (header == "__row_no" || e.PropertyName == "__row_no")
        {
            e.Cancel = true;
            return;
        }

        var meta = _columns.FirstOrDefault(c => c.Name == header);
        if (meta?.DataType == "number")
            e.Column.Width = new DataGridLength(120);
        else if (meta?.DataType == "date")
            e.Column.Width = new DataGridLength(150);
        else
        {
            e.Column.MinWidth = 150;
            e.Column.Width = new DataGridLength(1, DataGridLengthUnitType.Star);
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
                var previous = _datasetService.UpdateCell(_datasetId, rowNo, column.Ordinal, newValue, _currentUser.Id);
                _undoStack.Push(new UndoEntry
                {
                    RowNo = rowNo,
                    ColumnOrdinal = column.Ordinal,
                    PreviousValue = previous,
                    ColumnName = column.Name
                });
                UpdateUndoButton();
                ToastService.Show(this, "Ячейка сохранена");
                _ = LoadPageAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось сохранить ячейку:\n" + ex.Message, "Датасет",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                _ = LoadPageAsync();
            }
        }), DispatcherPriority.Background);
    }

    private void UpdateUndoButton() => UndoButton.IsEnabled = _undoStack.Count > 0;

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_undoStack.Count == 0) return;
        var undo = _undoStack.Pop();
        try
        {
            _datasetService.UpdateCell(_datasetId, undo.RowNo, undo.ColumnOrdinal, undo.PreviousValue, _currentUser.Id);
            ToastService.Show(this, $"Отменено: «{undo.ColumnName}»");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось отменить изменение:\n" + ex.Message, "Датасет",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        UpdateUndoButton();
        _ = LoadPageAsync();
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var ch in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(ch, '_');
        return string.IsNullOrWhiteSpace(name) ? "dataset" : name;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private sealed class UndoEntry
    {
        public int RowNo { get; set; }
        public int ColumnOrdinal { get; set; }
        public string PreviousValue { get; set; } = string.Empty;
        public string ColumnName { get; set; } = string.Empty;
    }
}