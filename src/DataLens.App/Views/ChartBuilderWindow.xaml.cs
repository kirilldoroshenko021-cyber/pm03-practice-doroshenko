using System.Windows;
using DataLens.App.Infrastructure;
using MessageBox = DataLens.App.Views.AppDialog;
using System.Windows.Controls;
using DataLens.App.Controls;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class ChartBuilderWindow : Window
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly User _currentUser;
    private readonly PermissionService _permissions;
    private readonly long _datasetId;
    private readonly DatasetService _datasetService;
    private readonly AnalyticsService _analyticsService;
    private readonly DashboardService _dashboardService;
    private readonly ChartCanvas _chartCanvas = new();
    private List<DatasetColumn> _columns = new();
    private List<Dashboard> _dashboards = new();
    private bool _ready;
    private const string NoFilter = "(без фильтра)";

    public ChartBuilderWindow(Database db, AuditService audit, User currentUser,
        PermissionService permissions, long datasetId)
    {
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _permissions = permissions;
        _datasetId = datasetId;
        _datasetService = new DatasetService(db);
        _analyticsService = new AnalyticsService(db);
        _dashboardService = new DashboardService(db, audit);

        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        ChartHost.Child = _chartCanvas;

        LoadColumns();
        LoadDashboards();

        _ready = true;
        if (!_permissions.Has(_currentUser.RoleId, "edit_dashboards"))
            SaveButton.Visibility = Visibility.Collapsed;

        UpdateYEnabled();
        NewDashboardBox.IsEnabled = (DashboardBox.SelectedItem as Dashboard)?.Id == -1;
        UpdateDefaultTitle();
        BuildChart();
    }

    private void LoadColumns()
    {
        _columns = _datasetService.GetColumns(_datasetId);

        XColumnBox.ItemsSource = _columns;
        XColumnBox.DisplayMemberPath = "Name";
        XColumnBox.SelectedValuePath = "Name";

        var numericColumns = _columns.Where(c => c.DataType == "number").ToList();
        YColumnBox.ItemsSource = numericColumns;
        YColumnBox.DisplayMemberPath = "Name";
        YColumnBox.SelectedValuePath = "Name";

        var filterItems = new List<string> { NoFilter };
        filterItems.AddRange(_columns.Select(c => c.Name));
        FilterColumnBox.ItemsSource = filterItems;
        FilterColumnBox.SelectedIndex = 0;

        if (_columns.Count > 0) XColumnBox.SelectedIndex = 0;
        if (numericColumns.Count > 0) YColumnBox.SelectedIndex = 0;
    }

    private void LoadDashboards()
    {
        _dashboards = _dashboardService.GetAll();
        var items = new List<Dashboard>(_dashboards);
        items.Add(new Dashboard { Id = -1, Name = "— Новый дашборд —" });
        DashboardBox.ItemsSource = items;
        DashboardBox.SelectedIndex = 0;
    }

    private void DashboardChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        var selected = DashboardBox.SelectedItem as Dashboard;
        NewDashboardBox.IsEnabled = selected is null || selected.Id == -1;
    }

    private void ControlChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        UpdateYEnabled();
        UpdateDefaultTitle();
    }

    private void UpdateYEnabled()
    {
        YColumnBox.IsEnabled = GetAggregate() != "count";
    }

    private static string? GetTag(ComboBox box) =>
        (box.SelectedItem as ComboBoxItem)?.Tag?.ToString();

    private string GetAggregate() => GetTag(AggregateBox) ?? "count";
    private string GetChartType() => GetTag(ChartTypeBox) ?? "bar";

    private void UpdateDefaultTitle()
    {
        var x = XColumnBox.SelectedValue as string;
        var y = YColumnBox.SelectedValue as string;
        var aggregate = GetAggregate();

        if (aggregate == "count")
            TitleBox.Text = string.IsNullOrWhiteSpace(x) ? "Количество" : $"Количество по «{x}»";
        else if (string.IsNullOrWhiteSpace(y))
            TitleBox.Text = aggregate == "sum" ? $"Сумма по «{x}»" : $"Среднее по «{x}»";
        else
            TitleBox.Text = aggregate == "sum"
                ? $"Сумма «{y}» по «{x}»"
                : $"Среднее «{y}» по «{x}»";
    }

    private void BuildButton_Click(object sender, RoutedEventArgs e) => BuildChart();

    private void BuildChart()
    {
        var x = XColumnBox.SelectedValue as string;
        if (string.IsNullOrWhiteSpace(x))
        {
            StatusText.Text = "Выберите колонку для оси X.";
            _chartCanvas.SetData(Array.Empty<ChartPoint>(), GetChartType(), TitleBox.Text);
            return;
        }

        try
        {
            var aggregate = GetAggregate();
            var y = aggregate == "count" ? null : YColumnBox.SelectedValue as string;
            var filterColumn = FilterColumnBox.SelectedItem as string;
            if (filterColumn == NoFilter || string.IsNullOrWhiteSpace(FilterValueBox.Text))
                filterColumn = null;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var points = _analyticsService.Aggregate(_datasetId, GetChartType(), x, y, aggregate,
                filterColumn, FilterValueBox.Text.Trim());
            stopwatch.Stop();
            Serilog.Log.Information("График {Type}: X={X}, агрегат={Aggregate}, точек={Count}, время={Ms} мс",
                GetChartType(), x, aggregate, points.Count, stopwatch.ElapsedMilliseconds);
            _chartCanvas.SetData(points, GetChartType(), TitleBox.Text);
            StatusText.Text = $"Точек на графике: {points.Count} · время расчёта: {stopwatch.ElapsedMilliseconds} мс";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Ошибка: " + ex.Message;
            _chartCanvas.SetData(Array.Empty<ChartPoint>(), GetChartType(), TitleBox.Text);
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_permissions.Has(_currentUser.RoleId, "edit_dashboards"))
        {
            MessageBox.Show("Недостаточно прав для изменения дашбордов.", "Дашборд",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var x = XColumnBox.SelectedValue as string;
        if (string.IsNullOrWhiteSpace(x))
        {
            MessageBox.Show("Выберите колонку для оси X.", "Дашборд", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (DashboardBox.SelectedItem is not Dashboard dashboard)
        {
            MessageBox.Show("Выберите дашборд.", "Дашборд", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dashboardId = dashboard.Id;
        var dashboardName = dashboard.Name;
        if (dashboardId == -1)
        {
            dashboardName = NewDashboardBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(dashboardName))
            {
                MessageBox.Show("Введите название нового дашборда.", "Дашборд",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            dashboardId = _dashboardService.Create(dashboardName, string.Empty, _currentUser.Id);
        }

        var aggregate = GetAggregate();
        var filterColumn = FilterColumnBox.SelectedItem as string;
        if (filterColumn == NoFilter || string.IsNullOrWhiteSpace(FilterValueBox.Text))
            filterColumn = null;

        var widget = new Widget
        {
            DashboardId = dashboardId,
            DatasetId = _datasetId,
            Title = string.IsNullOrWhiteSpace(TitleBox.Text) ? "Без названия" : TitleBox.Text.Trim(),
            ChartType = GetChartType(),
            XColumn = x,
            YColumn = aggregate == "count" ? null : YColumnBox.SelectedValue as string,
            Aggregate = aggregate,
            FilterColumn = filterColumn,
            FilterValue = filterColumn is null ? null : FilterValueBox.Text.Trim()
        };

        try
        {
            _dashboardService.AddWidget(widget, _currentUser.Id);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось сохранить виджет:\n" + ex.Message, "Дашборд",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        LoadDashboards();
        var target = (DashboardBox.ItemsSource as List<Dashboard>)?.FirstOrDefault(d => d.Id == dashboardId);
        if (target is not null)
        {
            _ready = false;
            DashboardBox.SelectedItem = target;
            _ready = true;
            NewDashboardBox.IsEnabled = false;
        }

        MessageBox.Show($"Виджет добавлен в дашборд «{dashboardName}».", "Дашборд",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}