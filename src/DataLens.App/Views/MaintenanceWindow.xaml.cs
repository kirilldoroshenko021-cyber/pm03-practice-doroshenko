using System.Windows;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class MaintenanceWindow : AppWindow
{
    private readonly BackupService _backupService;
    private readonly User _currentUser;

    public MaintenanceWindow(Database db, AuditService audit, User currentUser)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _backupService = new BackupService(db, audit);
        _currentUser = currentUser;
        AutoBackupCheckBox.IsChecked = _backupService.IsAutoBackupEnabled;
        RefreshList();
    }

    private void RefreshList()
    {
        var items = _backupService.GetBackups()
            .Select(f => new BackupItem
            {
                Name = f.Name,
                SizeMb = Math.Round(f.Length / 1024.0 / 1024.0, 2),
                Created = f.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")
            }).ToList();

        BackupsGrid.ItemsSource = items;
        LastBackupText.Text = items.Count > 0
            ? $"Последняя копия: {items[0].Created} · {items[0].Name} · {items[0].SizeMb} МБ"
            : "Резервных копий пока нет";
    }

    private void CreateBackupButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            CreateBackupButton.IsEnabled = false;
            var path = _backupService.CreateBackup(_currentUser.Id);
            RefreshList();
            ToastService.Show(Owner as Window, $"Копия создана: {System.IO.Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Не удалось создать резервную копию:\n" + ex.Message,
                "Обслуживание", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            CreateBackupButton.IsEnabled = true;
        }
    }

    private void AutoBackupCheckBox_Click(object sender, RoutedEventArgs e)
    {
        _backupService.SetAutoBackup(AutoBackupCheckBox.IsChecked == true);
        ToastService.Show(Owner as Window,
            AutoBackupCheckBox.IsChecked == true ? "Автокопирование включено" : "Автокопирование выключено");
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshList();
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private sealed class BackupItem
    {
        public string Name { get; set; } = string.Empty;
        public double SizeMb { get; set; }
        public string Created { get; set; } = string.Empty;
    }
}