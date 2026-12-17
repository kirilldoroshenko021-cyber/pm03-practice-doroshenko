using System.Text.Json;
using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;

namespace DataLens.App.Services;

public class DashboardService
{
    private readonly Database _db;
    private readonly AuditService _audit;

    public DashboardService(Database db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public List<Dashboard> GetAll()
    {
        using var connection = _db.OpenConnection();
        return connection.Query<Dashboard>(
            @"SELECT id AS Id, name AS Name, COALESCE(description, '') AS Description,
                     created_by AS CreatedBy, created_at AS CreatedAt, updated_at AS UpdatedAt
              FROM dashboards
              ORDER BY id DESC").ToList();
    }

    public long Create(string name, string description, long userId)
    {
        using var connection = _db.OpenConnection();
        var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        connection.Execute(
            @"INSERT INTO dashboards(name, description, created_by, created_at, updated_at)
              VALUES(@name, @description, @userId, @now, @now)",
            new { name, description, userId, now });

        var id = connection.ExecuteScalar<long>("SELECT last_insert_rowid()");
        _audit.Log(userId, "create_dashboard", "dashboard", id, $"Создан дашборд «{name}»");
        return id;
    }

    public void AddWidget(Widget widget, long userId)
    {
        using var connection = _db.OpenConnection();
        var filterJson = string.IsNullOrWhiteSpace(widget.FilterColumn)
            ? null
            : JsonSerializer.Serialize(new { Column = widget.FilterColumn, Value = widget.FilterValue });

        connection.Execute(
            @"INSERT INTO widgets(dashboard_id, dataset_id, title, chart_type, x_column, y_column,
                  aggregate, filter_json, position, size)
              VALUES(@DashboardId, @DatasetId, @Title, @ChartType, @XColumn, @YColumn,
                  @Aggregate, @FilterJson, @Position, @Size)",
            new
            {
                widget.DashboardId,
                widget.DatasetId,
                widget.Title,
                widget.ChartType,
                widget.XColumn,
                widget.YColumn,
                widget.Aggregate,
                FilterJson = filterJson,
                widget.Position,
                widget.Size
            });

        connection.Execute(
            "UPDATE dashboards SET updated_at = @now WHERE id = @id",
            new { now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), id = widget.DashboardId });

        var widgetId = connection.ExecuteScalar<long>("SELECT last_insert_rowid()");
        _audit.Log(userId, "add_widget", "widget", widgetId, $"Добавлен виджет «{widget.Title}»");
    }

    public List<Widget> GetWidgets(long dashboardId)
    {
        using var connection = _db.OpenConnection();
        var rows = connection.Query<WidgetRow>(
            @"SELECT w.id AS Id, w.dashboard_id AS DashboardId, w.dataset_id AS DatasetId,
                     COALESCE(d.name, '') AS DatasetName, w.title AS Title, w.chart_type AS ChartType,
                     w.x_column AS XColumn, w.y_column AS YColumn, w.aggregate AS Aggregate,
                     w.filter_json AS FilterJson, w.position AS Position, w.size AS Size
              FROM widgets w
              LEFT JOIN datasets d ON d.id = w.dataset_id
              WHERE w.dashboard_id = @dashboardId
              ORDER BY w.id",
            new { dashboardId }).ToList();

        var result = new List<Widget>();
        foreach (var row in rows)
        {
            var widget = new Widget
            {
                Id = row.Id,
                DashboardId = row.DashboardId,
                DatasetId = row.DatasetId,
                DatasetName = row.DatasetName,
                Title = row.Title,
                ChartType = row.ChartType,
                XColumn = row.XColumn,
                YColumn = row.YColumn,
                Aggregate = row.Aggregate,
                Position = row.Position,
                Size = row.Size
            };

            if (!string.IsNullOrWhiteSpace(row.FilterJson))
            {
                try
                {
                    var filter = JsonSerializer.Deserialize<FilterJsonModel>(row.FilterJson);
                    if (filter is not null)
                    {
                        widget.FilterColumn = filter.Column;
                        widget.FilterValue = filter.Value;
                    }
                }
                catch
                {
                    // некорректный JSON фильтра игнорируем
                }
            }

            result.Add(widget);
        }

        return result;
    }

    public void DeleteWidget(long widgetId, long actorId)
    {
        using var connection = _db.OpenConnection();

        var dashboardId = connection.QuerySingleOrDefault<long?>(
            "SELECT dashboard_id FROM widgets WHERE id = @widgetId", new { widgetId });

        connection.Execute("DELETE FROM widgets WHERE id = @widgetId", new { widgetId });

        if (dashboardId.HasValue)
        {
            connection.Execute(
                "UPDATE dashboards SET updated_at = @now WHERE id = @id",
                new { now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), id = dashboardId.Value });
        }

        _audit.Log(actorId, "delete_widget", "widget", widgetId, "Виджет удалён");
    }

    public void RenameDashboard(long dashboardId, string newName, long actorId)
    {
        newName = newName.Trim();
        if (string.IsNullOrWhiteSpace(newName))
            throw new InvalidOperationException("Введите название дашборда.");

        using var connection = _db.OpenConnection();
        connection.Execute(
            "UPDATE dashboards SET name = @newName, updated_at = @now WHERE id = @id",
            new { newName, now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), id = dashboardId });
        _audit.Log(actorId, "rename_dashboard", "dashboard", dashboardId,
            $"Дашборд переименован в «{newName}»");
    }

    public void DeleteDashboard(long dashboardId, long actorId)
    {
        using var connection = _db.OpenConnection();
        var name = connection.QuerySingleOrDefault<string?>(
            "SELECT name FROM dashboards WHERE id = @id", new { id = dashboardId });
        if (name is null)
            throw new InvalidOperationException("Дашборд не найден.");

        using var transaction = connection.BeginTransaction();
        connection.Execute("DELETE FROM widgets WHERE dashboard_id = @dashboardId",
            new { dashboardId }, transaction);
        connection.Execute("DELETE FROM dashboards WHERE id = @dashboardId",
            new { dashboardId }, transaction);
        transaction.Commit();

        _audit.Log(actorId, "delete_dashboard", "dashboard", dashboardId,
            $"Удалён дашборд «{name}»");
    }

    private sealed class WidgetRow
    {
        public long Id { get; set; }
        public long DashboardId { get; set; }
        public long? DatasetId { get; set; }
        public string DatasetName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string ChartType { get; set; } = string.Empty;
        public string XColumn { get; set; } = string.Empty;
        public string? YColumn { get; set; }
        public string Aggregate { get; set; } = string.Empty;
        public string? FilterJson { get; set; }
        public int Position { get; set; }
        public int Size { get; set; }
    }

    private sealed class FilterJsonModel
    {
        public string? Column { get; set; }
        public string? Value { get; set; }
    }
}