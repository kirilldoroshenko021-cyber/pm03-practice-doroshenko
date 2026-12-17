using System.Windows;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class ImportHistoryWindow : AppWindow
{
    private readonly HistoryService _historyService;

    public ImportHistoryWindow(Database db)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _historyService = new HistoryService(db);
        Refresh();
    }

    private void Refresh() => HistoryGrid.ItemsSource = _historyService.GetImportRuns(300);
    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}