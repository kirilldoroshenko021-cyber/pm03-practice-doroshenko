using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DataLens.App.Controls;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;
using Microsoft.Win32;

namespace DataLens.App.Views;

public partial class DashboardWindow : Window
{
    private readonly AuditService _audit;
    private readonly User _currentUser;
    private readonly PermissionService _permissions;
    private readonly DashboardService _dashboardService;
    private readonly AnalyticsService _analyticsService;
    private readonly long _dashboardId;

    public DashboardWindow(Database db, AuditService audit, User currentUser,
        PermissionService permissions, long dashboardId)
    {
        InitializeComponent();
        _audit = audit;
        _currentUser = currentUser;
        _permissions = permissions;
        _dashboardId = dashboardId;
        _dashboardService = new DashboardService(db, audit);
        _analyticsService = new AnalyticsService(db);
        LoadDashboard();
    }

    private void LoadDashboard()
    {
        var dashboard = _dashboardService.GetAll().FirstOrDefault(d => d.Id == _dashboardId);
        if (dashboard is null)
        {
            MessageBox.Show("Дашборд не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        Title = $"DataLens 1.0 — {dashboard.Name}";
        TitleText.Text = dashboard.Name;
        DescriptionText.Text = string.IsNullOrWhiteSpace(dashboard.Description)
            ? "Без описания"
            : dashboard.Description;

        WidgetsPanel.Children.Clear();
        var widgets = _dashboardService.GetWidgets(_dashboardId);

        if (widgets.Count == 0)
        {
            WidgetsPanel.Children.Add(new TextBlock
            {
                Text = "В дашборде пока нет виджетов. Добавьте график из окна датасета.",
                Foreground = BrushFromHex("#6B7280"),
                Margin = new Thickness(8),
                FontSize = 14
            });
            return;
        }

        foreach (var widget in widgets)
            WidgetsPanel.Children.Add(BuildWidgetCard(widget));
    }

    private Border BuildWidgetCard(Widget widget)
    {
        var card = new Border
        {
            Width = 500,
            Margin = new Thickness(6),
            Background = Brushes.White,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10)
        };

        var panel = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 11, 0, 6) };

        var title = new TextBlock
        {
            Text = widget.Title,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = BrushFromHex("#111827"),
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Right);

        if (_permissions.Has(_currentUser.RoleId, "export_data"))
        {
            var exportButton = new Button
            {
                Content = "PNG",
                Padding = new Thickness(8, 2, 8, 2),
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
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(4, 0, 0, 0)
            };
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
            Foreground = BrushFromHex("#6B7280"),
            Margin = new Thickness(0, 0, 0, 6),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        panel.Children.Add(info);

        var chart = new ChartCanvas { Width = 470, Height = 280 };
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

    private void ExportWidgetPng(Widget widget)
    {
        if (!widget.DatasetId.HasValue)
        {
            MessageBox.Show("У виджета не указан датасет.", "Экспорт", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            chart.SavePng(dialog.FileName);
            _audit.Log(_currentUser.Id, "export_png", "widget", widget.Id,
                $"Экспорт виджета «{widget.Title}» в PNG");
            MessageBox.Show("Сохранено:\n" + dialog.FileName, "Экспорт",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка экспорта:\n" + ex.Message, "Экспорт", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteWidget(Widget widget)
    {
        if (MessageBox.Show($"Удалить виджет «{widget.Title}»?", "Дашборд",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _dashboardService.DeleteWidget(widget.Id, _currentUser.Id);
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

    private static Brush BrushFromHex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}