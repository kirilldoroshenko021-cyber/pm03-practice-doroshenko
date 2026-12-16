using System.Windows;
using DataLens.App.Infrastructure;
using DataLens.App.Data;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class AuditWindow : Window
{
    private readonly AuditService _auditService;

    public AuditWindow(Database db)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _auditService = new AuditService(db);
        Refresh();
    }

    private void Refresh() => AuditGrid.ItemsSource = _auditService.GetRecent(300);
    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}