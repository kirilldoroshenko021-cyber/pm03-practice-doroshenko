using System.Data;
using System.IO;
using System.Windows;
using DataLens.App.Infrastructure;
using MessageBox = DataLens.App.Views.AppDialog;
using System.Windows.Controls;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;
using Microsoft.Win32;

namespace DataLens.App.Views;

public partial class ImportWindow : AppWindow
{
    private readonly ImportService _importService;
    private readonly User _currentUser;
    private readonly bool _ready;

    public ImportReport? Result { get; private set; }

    public ImportWindow(Database db, AuditService audit, User currentUser, string? initialFilePath = null)
    {
        _currentUser = currentUser;
        _importService = new ImportService(db, audit);
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _ready = true;

        if (!string.IsNullOrWhiteSpace(initialFilePath) && File.Exists(initialFilePath))
        {
            FilePathBox.Text = initialFilePath;
            DatasetNameBox.Text = Path.GetFileNameWithoutExtension(initialFilePath);
            UpdatePreview();
        }
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите файл с данными",
            Filter = "Таблицы (*.csv;*.xlsx;*.xls)|*.csv;*.xlsx;*.xls|CSV (*.csv)|*.csv|Excel (*.xlsx;*.xls)|*.xlsx;*.xls"
        };

        if (dialog.ShowDialog(this) == true)
        {
            FilePathBox.Text = dialog.FileName;
            DatasetNameBox.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
            UpdatePreview();
        }
    }

    private void OptionSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) UpdatePreview();
    }

    private void OptionCheckChanged(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        if (DuplicatesCheckBox is not null && CleanModeRadio is not null)
            DuplicatesCheckBox.IsEnabled = CleanModeRadio.IsChecked == true;
        UpdatePreview();
    }

    private void PreviewButton_Click(object sender, RoutedEventArgs e) => UpdatePreview();

    private ImportOptions BuildOptions()
    {
        var encodingTag = (EncodingBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto";
        var delimiterTag = (DelimiterBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto";
        var delimiter = delimiterTag == "tab" ? "\t" : delimiterTag;

        return new ImportOptions
        {
            FilePath = FilePathBox.Text.Trim(),
            DatasetName = DatasetNameBox.Text.Trim(),
            EncodingName = encodingTag,
            Delimiter = delimiter,
            CleanData = CleanModeRadio.IsChecked == true,
            RemoveDuplicates = CleanModeRadio.IsChecked == true && DuplicatesCheckBox.IsChecked == true
        };
    }

    private void UpdatePreview()
    {
        var options = BuildOptions();
        if (string.IsNullOrWhiteSpace(options.FilePath) || !File.Exists(options.FilePath))
        {
            InfoText.Text = "Выберите файл CSV или Excel.";
            PreviewGrid.ItemsSource = null;
            return;
        }

        var preview = _importService.Preview(options);
        if (!string.IsNullOrEmpty(preview.Error))
        {
            InfoText.Text = "Ошибка: " + preview.Error;
            PreviewGrid.ItemsSource = null;
            return;
        }

        var table = new DataTable();
        foreach (var header in preview.Headers)
            table.Columns.Add(header, typeof(string));

        foreach (var row in preview.Rows)
        {
            var dataRow = table.NewRow();
            for (var i = 0; i < preview.Headers.Count; i++)
                dataRow[i] = i < row.Length ? row[i] : string.Empty;
            table.Rows.Add(dataRow);
        }

        PreviewGrid.ItemsSource = table.DefaultView;

        var delimiterDisplay = preview.DetectedDelimiter == "\t"
            ? "табуляция"
            : $"«{preview.DetectedDelimiter}»";
        InfoText.Text = $"Определено: кодировка {preview.DetectedEncoding}, разделитель {delimiterDisplay}. " +
                        $"Колонок: {preview.Headers.Count}, строк в файле: {preview.TotalRowsInFile}. " +
                        $"Показаны первые {preview.Rows.Count} строк после очистки.";
    }

    private async void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var options = BuildOptions();
        if (string.IsNullOrWhiteSpace(options.FilePath) || !File.Exists(options.FilePath))
        {
            MessageBox.Show(this, "Сначала выберите файл.", "Импорт", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(options.DatasetName))
        {
            MessageBox.Show(this, "Введите название датасета.", "Импорт", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusy(true);
        ImportReport? report = null;
        try
        {
            var progress = new Progress<int>(value => ImportProgress.Value = value);
            report = await Task.Run(() => _importService.Import(options, _currentUser.Id, value => ((IProgress<int>)progress).Report(value)));
            ImportProgress.Value = 100;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Ошибка импорта:\n" + ex.Message, "Импорт", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally
        {
            SetBusy(false);
        }

        Result = report;
        MessageBox.Show(this,
            $"Импорт завершён.\n\nДатасет: {report.DatasetName}\n" +
            $"Всего строк в файле: {report.RowsTotal}\n" +
            $"Импортировано: {report.RowsImported}\n" +
            $"Пропущено пустых: {report.EmptyRowsRemoved}\n" +
            $"Удалено дублей: {report.DuplicatesRemoved}\n" +
            $"Чисел нормализовано: {report.NumbersNormalized}\n" +
            $"Дат нормализовано: {report.DatesNormalized}\n" +
            $"Время импорта: {report.DurationMs} мс",
            "Импорт выполнен", MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }

    private void SetBusy(bool busy)
    {
        BrowseButton.IsEnabled = !busy;
        PreviewButton.IsEnabled = !busy;
        ImportButton.IsEnabled = !busy;
        CancelButton.IsEnabled = !busy;
        DatasetNameBox.IsEnabled = !busy;
        EncodingBox.IsEnabled = !busy;
        DelimiterBox.IsEnabled = !busy;
        CleanModeRadio.IsEnabled = !busy;
        RawModeRadio.IsEnabled = !busy;
        DuplicatesCheckBox.IsEnabled = !busy && CleanModeRadio.IsChecked == true;
        DuplicatesCheckBox.IsEnabled = !busy;
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        var path = files[0];
        if (!File.Exists(path)) return;
        FilePathBox.Text = path;
        DatasetNameBox.Text = Path.GetFileNameWithoutExtension(path);
        UpdatePreview();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();
}