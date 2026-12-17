using System.Windows;
using System.Windows.Controls;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class AuditWindow : AppWindow
{
    private readonly AuditService _auditService;
    private List<AuditEntry> _allEntries = new();

    public AuditWindow(Database db)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _auditService = new AuditService(db);
        Refresh();
    }

    private void Refresh()
    {
        _allEntries = _auditService.GetRecent(1000);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = SearchBox?.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrWhiteSpace(query)
            ? _allEntries
            : _allEntries.Where(e =>
                (e.UserDisplay?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Action?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.EntityDisplay?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Details?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.CreatedAt?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        AuditGrid.ItemsSource = filtered;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}