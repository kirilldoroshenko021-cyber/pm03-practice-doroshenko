using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DataLens.App.Controls;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;
using DataLens.App.Services;
using Microsoft.Win32;

namespace DataLens.App.Views;

public partial class DashboardWindow : AppWindow
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly User _currentUser;
    private readonly PermissionService _permissions;
    private readonly DashboardService _dashboardService;
    private readonly AnalyticsService _analyticsService;
    private readonly long _dashboardId;
    private List<Widget> _widgets = new();

    public DashboardWindow(Database db, AuditService audit, User currentUser,
        PermissionService permissions, long dashboardId)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _permissions = permissions;
        _dashboardId = dashboardId;
        _dashboardService = new DashboardService(db, audit);
        _analyticsService = new AnalyticsService(db);
        DarkBackgroundCheckBox.IsChecked = ThemeManager.IsDark;

        if (!_permissions.Has(_currentUser.RoleId, "export_data"))
            ExportPanel.Visibility = Visibility.Collapsed;

        LoadDashboard();
    }

    private void LoadDashboard()
    {
        var dashboard = _dashboardService.GetAll().FirstOrDefault(d => d.Id == _dashboardId);
        if (dashboard is null)
        {
            AppDialog.Show(this, "Дашборд не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        Title = $"DataLens 1.0 — {dashboard.Name}";
        TitleText.Text = dashboard.Name;
        DescriptionText.Text = string.IsNullOrWhiteSpace(dashboard.Description)
            ? "Без описания"
            : dashboard.Description;

        WidgetsPanel.Children.Clear();
        _widgets = _dashboardService.GetWidgets(_dashboardId);

        if (_widgets.Count == 0)
        {
            var emptyText = new TextBlock
            {
                Text = "В дашборде пока нет виджетов. Добавьте график из окна датасета.",
                Margin = new Thickness(8),
                FontSize = 14
            };
            emptyText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            WidgetsPanel.Children.Add(emptyText);
            return;
        }

        foreach (var widget in _widgets)
            WidgetsPanel.Children.Add(BuildWidgetCard(widget));
    }

    private Border BuildWidgetCard(Widget widget)
    {
        var card = new Border
        {
            Width = 520,
            Margin = new Thickness(6),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12)
        };
        card.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var panel = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };

        var title = new TextBlock
        {
            Text = widget.Title,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        header.Children.Add(title);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Right);

        if (_permissions.Has(_currentUser.RoleId, "export_data"))
        {
            var exportButton = new Button
            {
                Content = "PNG",
                Style = (Style)FindResource("SmallButton"),
                Margin = new Thickness(4, 0, 0, 0)
            };
            exportButton.Click += (_, _) => ExportWidgetPng(widget);
            buttons.Children.Add(exportButton);
        }

        if (_permissions.Has(_currentUser.RoleId, "edit_dashboards"))
        {
            var deleteButton = new Button
            {
                Content = "Удалить",
                Style = (Style)FindResource("SmallButton"),
                Margin = new Thickness(4, 0, 0, 0)
            };
            deleteButton.SetResourceReference(Control.ForegroundProperty, "DangerBrush");
            deleteButton.Click += (_, _) => DeleteWidget(widget);
            buttons.Children.Add(deleteButton);
        }

        header.Children.Add(buttons);
        panel.Children.Add(header);

        var info = new TextBlock
        {
            Text = $"{widget.DatasetName} · {widget.XColumn} · {AggregateLabel(widget.Aggregate)}" +
                   (string.IsNullOrWhiteSpace(widget.FilterColumn)
                       ? ""
                       : $" · фильтр: {widget.FilterColumn} = {widget.FilterValue}"),
            FontSize = 11,
            Margin = new Thickness(0, 0, 0, 6),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        info.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        panel.Children.Add(info);

        var chart = new ChartCanvas { Width = 490, Height = 290 };
        try
        {
            if (widget.DatasetId.HasValue)
            {
                var points = _analyticsService.Aggregate(widget.DatasetId.Value, widget.ChartType,
                    widget.XColumn, widget.YColumn, widget.Aggregate,
                    widget.FilterColumn, widget.FilterValue);
                chart.SetData(points, widget.ChartType, widget.Title);
            }
            else
            {
                chart.SetData(Array.Empty<ChartPoint>(), widget.ChartType, widget.Title);
            }
        }
        catch (Exception ex)
        {
            chart.SetData(Array.Empty<ChartPoint>(), widget.ChartType, "Ошибка: " + ex.Message);
        }

        panel.Children.Add(chart);
        card.Child = panel;
        return card;
    }

    private List<BitmapSource> BuildDashboardImages(bool dark)
    {
        var images = new List<BitmapSource>();
        foreach (var widget in _widgets)
        {
            List<ChartPoint> points;
            try
            {
                points = widget.DatasetId.HasValue
                    ? _analyticsService.Aggregate(widget.DatasetId.Value, widget.ChartType,
                        widget.XColumn, widget.YColumn, widget.Aggregate,
                        widget.FilterColumn, widget.FilterValue)
                    : new List<ChartPoint>();
            }
            catch
            {
                points = new List<ChartPoint>();
            }

            var canvas = new ChartCanvas();
            canvas.SetData(points, widget.ChartType, widget.Title);
            images.Add(canvas.RenderToBitmap(900, 500, dark));
        }
        return images;
    }

    private void ExportWidgetPng(Widget widget)
    {
        if (!widget.DatasetId.HasValue)
        {
            AppDialog.Show(this, "У виджета не указан датасет.", "Экспорт", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            FileName = SanitizeFileName(widget.Title) + ".png",
            Filter = "PNG (*.png)|*.png",
            Title = "Экспорт графика в PNG"
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var points = _analyticsService.Aggregate(widget.DatasetId.Value, widget.ChartType,
                widget.XColumn, widget.YColumn, widget.Aggregate, widget.FilterColumn, widget.FilterValue);
            var chart = new ChartCanvas();
            chart.SetData(points, widget.ChartType, widget.Title);
            var dark = DarkBackgroundCheckBox.IsChecked == true;
            chart.SavePng(dialog.FileName, darkOverride: dark);
            _audit.Log(_currentUser.Id, "export_png", "widget", widget.Id,
                $"Экспорт виджета «{widget.Title}» в PNG");
            ToastService.Show(this, "PNG сохранён");
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Ошибка экспорта:\n" + ex.Message, "Экспорт", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportDashboardPngButton_Click(object sender, RoutedEventArgs e)
    {
        if (_widgets.Count == 0)
        {
            AppDialog.Show(this, "В дашборде нет виджетов для экспорта.", "Экспорт",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var dialog = new SaveFileDialog
        {
            FileName = SanitizeFileName(TitleText.Text) + ".png",
            Filter = "PNG (*.png)|*.png",
            Title = "Экспорт дашборда в PNG"
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var dark = DarkBackgroundCheckBox.IsChecked == true;
            var images = BuildDashboardImages(dark);
            new DashboardExportService().ExportPng(dialog.FileName, TitleText.Text, images, dark);
            _audit.Log(_currentUser.Id, "export_dashboard_png", "dashboard", _dashboardId,
                "Экспорт дашборда в PNG");
            ToastService.Show(this, "Дашборд экспортирован в PNG");
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Ошибка экспорта PNG:\n" + ex.Message, "Экспорт", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportDashboardPdfButton_Click(object sender, RoutedEventArgs e)
    {
        if (_widgets.Count == 0)
        {
            AppDialog.Show(this, "В дашборде нет виджетов для экспорта.", "Экспорт",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var dialog = new SaveFileDialog
        {
            FileName = SanitizeFileName(TitleText.Text) + ".pdf",
            Filter = "PDF (*.pdf)|*.pdf",
            Title = "Экспорт дашборда в PDF"
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var dark = DarkBackgroundCheckBox.IsChecked == true;
            var images = BuildDashboardImages(dark);
            new DashboardExportService().ExportPdf(dialog.FileName, TitleText.Text, images);
            _audit.Log(_currentUser.Id, "export_dashboard_pdf", "dashboard", _dashboardId,
                "Экспорт дашборда в PDF");
            ToastService.Show(this, "Дашборд экспортирован в PDF");
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Ошибка экспорта PDF:\n" + ex.Message, "Экспорт", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteWidget(Widget widget)
    {
        if (AppDialog.Show(this, $"Удалить виджет «{widget.Title}»?", "DataLens 1.0",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _dashboardService.DeleteWidget(widget.Id, _currentUser.Id);
        ToastService.Show(this, "Виджет удалён");
        LoadDashboard();
    }

    private static string AggregateLabel(string aggregate) => aggregate switch
    {
        "sum" => "сумма",
        "avg" => "среднее",
        _ => "количество"
    };

    private static string SanitizeFileName(string name)
    {
        foreach (var ch in Path.GetInvalidFileNameChars())
            name = name.Replace(ch, '_');
        return string.IsNullOrWhiteSpace(name) ? "chart" : name;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}