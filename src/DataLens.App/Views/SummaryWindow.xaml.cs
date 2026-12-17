using System.Windows;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class SummaryWindow : AppWindow
{
    public SummaryWindow(Database db, long datasetId)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        try
        {
            var summary = new DatasetService(db).GetSummary(datasetId);
            TitleText.Text = summary.Name;
            RowsText.Text = summary.RowsCount.ToString("N0");
            ColumnsText.Text = summary.ColumnsCount.ToString();
            MissingText.Text = summary.MissingCells.ToString("N0");
            ColumnsGrid.ItemsSource = summary.Columns;
        }
        catch (Exception ex)
        {
            TitleText.Text = "Сводка";
            AppDialog.Show(this, "Не удалось построить сводку:\n" + ex.Message,
                "Сводка", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}