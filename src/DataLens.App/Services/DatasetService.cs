using System.Data;
using System.Text.Json;
using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;

namespace DataLens.App.Services;

public class DatasetService
{
    private readonly Database _db;

    public DatasetService(Database db) => _db = db;

    public List<Dataset> GetAll()
    {
        using var connection = _db.OpenConnection();
        return connection.Query<Dataset>(
            @"SELECT id AS Id, name AS Name, original_file_name AS OriginalFileName,
                     rows_count AS RowsCount, columns_count AS ColumnsCount,
                     created_by AS CreatedBy, created_at AS CreatedAt
              FROM datasets
              ORDER BY id DESC").ToList();
    }

    public Dataset? GetById(long id)
    {
        using var connection = _db.OpenConnection();
        return connection.QuerySingleOrDefault<Dataset>(
            @"SELECT id AS Id, name AS Name, original_file_name AS OriginalFileName,
                     rows_count AS RowsCount, columns_count AS ColumnsCount,
                     created_by AS CreatedBy, created_at AS CreatedAt
              FROM datasets WHERE id = @id",
            new { id });
    }

    public List<DatasetColumn> GetColumns(long datasetId)
    {
        using var connection = _db.OpenConnection();
        return connection.Query<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns
              WHERE dataset_id = @datasetId
              ORDER BY ordinal",
            new { datasetId }).ToList();
    }

    public DataTable GetPage(long datasetId, int page, int pageSize, out int totalRows)
    {
        using var connection = _db.OpenConnection();

        var columns = connection.Query<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns
              WHERE dataset_id = @datasetId
              ORDER BY ordinal",
            new { datasetId }).ToList();

        totalRows = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM dataset_rows WHERE dataset_id = @datasetId",
            new { datasetId });

        var offset = Math.Max(0, (page - 1) * pageSize);
        var rows = connection.Query<string>(
            @"SELECT data_json FROM dataset_rows
              WHERE dataset_id = @datasetId
              ORDER BY row_no
              LIMIT @pageSize OFFSET @offset",
            new { datasetId, pageSize, offset }).ToList();

        var table = new DataTable();
        foreach (var column in columns)
            table.Columns.Add(column.Name, typeof(string));

        foreach (var json in rows)
        {
            var values = JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
            var row = table.NewRow();
            for (var i = 0; i < columns.Count; i++)
                row[i] = i < values.Length ? values[i] ?? string.Empty : string.Empty;
            table.Rows.Add(row);
        }

        return table;
    }
}