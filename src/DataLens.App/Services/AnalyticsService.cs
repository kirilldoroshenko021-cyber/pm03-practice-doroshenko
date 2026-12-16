using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Infrastructure;

namespace DataLens.App.Services;

public class AnalyticsService
{
    private readonly Database _db;

    public AnalyticsService(Database db) => _db = db;

    public List<ChartPoint> Aggregate(long datasetId, string chartType, string xColumn,
        string? yColumn, string aggregate, string? filterColumn, string? filterValue)
    {
        using var connection = _db.OpenConnection();

        var columns = connection.Query<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns
              WHERE dataset_id = @datasetId
              ORDER BY ordinal",
            new { datasetId }).ToList();

        var xCol = columns.FirstOrDefault(c => c.Name == xColumn)
            ?? throw new InvalidOperationException("Колонка X не найдена.");
        var xExpr = $"CAST(json_extract(data_json, '$[{xCol.Ordinal}]') AS TEXT)";

        string aggregateExpr;
        if (aggregate is "sum" or "avg")
        {
            if (string.IsNullOrWhiteSpace(yColumn))
                throw new InvalidOperationException("Выберите колонку Y для суммы или среднего.");

            var yCol = columns.FirstOrDefault(c => c.Name == yColumn)
                ?? throw new InvalidOperationException("Колонка Y не найдена.");
            var yExpr = $"CAST(REPLACE(REPLACE(REPLACE(json_extract(data_json, '$[{yCol.Ordinal}]'), ',', '.'), ' ', ''), char(160), '') AS REAL)";

            aggregateExpr = aggregate == "sum"
                ? $"COALESCE(SUM({yExpr}), 0)"
                : $"COALESCE(AVG({yExpr}), 0)";
        }
        else
        {
            aggregateExpr = "CAST(COUNT(*) AS REAL)";
        }

        var where = "dataset_id = @datasetId";
        if (!string.IsNullOrWhiteSpace(filterColumn))
        {
            var filterCol = columns.FirstOrDefault(c => c.Name == filterColumn)
                ?? throw new InvalidOperationException("Колонка фильтра не найдена.");
            where += $" AND CAST(json_extract(data_json, '$[{filterCol.Ordinal}]') AS TEXT) = @filterValue";
        }

        var order = chartType == "line" ? $"{xExpr} ASC" : "Value DESC";
        var limit = chartType == "line" ? AppConfig.ChartBuckets : chartType == "pie" ? 12 : 20;

        var sql = $@"
SELECT COALESCE({xExpr}, '(пусто)') AS Label, CAST({aggregateExpr} AS REAL) AS Value
FROM dataset_rows
WHERE {where}
GROUP BY {xExpr}
ORDER BY {order}
LIMIT {limit}";

        var result = connection.Query<ChartPoint>(sql, new { datasetId, filterValue }).ToList();

        if (chartType == "line")
            result = result.OrderBy(p => p.Label).ToList();
        else if (chartType == "bar" && result.Count > 1)
            result = result.OrderBy(p => p.Label).ToList();

        return result;
    }
}