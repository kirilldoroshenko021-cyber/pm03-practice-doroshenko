using System.Windows;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class DatasetWindow : Window
{
    private readonly DatasetService _datasetService;
    private readonly long _datasetId;
    private readonly int _pageSize = 100;
    private int _totalRows;
    private int _page = 1;
    private int _totalPages = 1;

    public DatasetWindow(Database db, User user, long datasetId)
    {
        InitializeComponent();
        _datasetService = new DatasetService(db);
        _datasetId = datasetId;

        var dataset = _datasetService.GetById(datasetId);
        if (dataset is null)
        {
            MessageBox.Show("Датасет не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        Title = $"DataLens — {dataset.Name}";
        TitleText.Text = dataset.Name;
        InfoText.Text = $"Файл: {dataset.OriginalFileName} · строк: {dataset.RowsCount} · колонок: {dataset.ColumnsCount} · создан: {dataset.CreatedAt}";
        LoadPage();
    }

    private void LoadPage()
    {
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

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}