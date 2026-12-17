using System.Data;
using System.Globalization;
using System.Text.Json;
using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;

namespace DataLens.App.Services;

public class DatasetService
{
    private readonly Database _db;
    private readonly AuditService _audit;

    public DatasetService(Database db)
    {
        _db = db;
        _audit = new AuditService(db);
    }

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

    public DataTable GetPage(long datasetId, int page, int pageSize,
        string? search, int? sortOrdinal, bool sortAscending, out int totalRows)
    {
        using var connection = _db.OpenConnection();

        var columns = connection.Query<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns
              WHERE dataset_id = @datasetId
              ORDER BY ordinal",
            new { datasetId }).ToList();

        connection.CreateFunction<string?, string?, int>("contains_ci",
            (text, needle) =>
            {
                if (string.IsNullOrEmpty(needle)) return 1;
                if (string.IsNullOrEmpty(text)) return 0;
                return text!.IndexOf(needle!, StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
            });

        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var where = "dataset_id = @datasetId";
        if (searchValue is not null && columns.Count > 0)
        {
            var conditions = columns.Select(c =>
                $"contains_ci(CAST(json_extract(data_json, '$[{c.Ordinal}]') AS TEXT), @search) = 1");
            where += " AND (" + string.Join(" OR ", conditions) + ")";
        }

        var orderBy = "row_no ASC";
        if (sortOrdinal.HasValue)
        {
            var sortColumn = columns.FirstOrDefault(c => c.Ordinal == sortOrdinal.Value);
            if (sortColumn is not null)
            {
                var sortExpr = sortColumn.DataType == "number"
                    ? $"CAST(REPLACE(REPLACE(REPLACE(json_extract(data_json, '$[{sortColumn.Ordinal}]'), ',', '.'), ' ', ''), char(160), '') AS REAL)"
                    : $"CAST(json_extract(data_json, '$[{sortColumn.Ordinal}]') AS TEXT)";
                orderBy = $"{sortExpr} {(sortAscending ? "ASC" : "DESC")}, row_no ASC";
            }
        }

        totalRows = connection.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM dataset_rows WHERE {where}",
            new { datasetId, search = searchValue });

        var offset = Math.Max(0, (page - 1) * pageSize);
        var rows = connection.Query<RowData>(
            $@"SELECT row_no AS RowNo, data_json AS DataJson
               FROM dataset_rows
               WHERE {where}
               ORDER BY {orderBy}
               LIMIT @pageSize OFFSET @offset",
            new { datasetId, search = searchValue, pageSize, offset }).ToList();

        var table = new DataTable();
        table.Columns.Add("__row_no", typeof(int));
        foreach (var column in columns)
            table.Columns.Add(column.Name, typeof(string));

        foreach (var dbRow in rows)
        {
            var values = JsonSerializer.Deserialize<string[]>(dbRow.DataJson) ?? Array.Empty<string>();
            var row = table.NewRow();
            row["__row_no"] = dbRow.RowNo;
            for (var i = 0; i < columns.Count; i++)
                row[columns[i].Name] = i < values.Length ? values[i] ?? string.Empty : string.Empty;
            table.Rows.Add(row);
        }

        return table;
    }

    public string UpdateCell(long datasetId, int rowNo, int columnOrdinal, string? newValue, long actorId)
    {
        using var connection = _db.OpenConnection();

        var column = connection.QuerySingleOrDefault<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns
              WHERE dataset_id = @datasetId AND ordinal = @columnOrdinal",
            new { datasetId, columnOrdinal });
        if (column is null)
            throw new InvalidOperationException("Колонка не найдена.");

        var json = connection.QuerySingleOrDefault<string>(
            "SELECT data_json FROM dataset_rows WHERE dataset_id = @datasetId AND row_no = @rowNo",
            new { datasetId, rowNo });
        if (json is null)
            throw new InvalidOperationException("Строка не найдена.");

        var values = JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
        var previous = columnOrdinal < values.Length ? values[columnOrdinal] ?? string.Empty : string.Empty;
        if (values.Length < columnOrdinal + 1)
            Array.Resize(ref values, columnOrdinal + 1);

        values[columnOrdinal] = NormalizeEditedValue(newValue ?? string.Empty, column.DataType);

        connection.Execute(
            "UPDATE dataset_rows SET data_json = @json WHERE dataset_id = @datasetId AND row_no = @rowNo",
            new { json = JsonSerializer.Serialize(values), datasetId, rowNo });

        _audit.Log(actorId, "edit_cell", "dataset", datasetId,
            $"Изменена ячейка: строка {rowNo}, колонка «{column.Name}»");
        return previous;
    }

    public int AddRow(long datasetId, long actorId)
    {
        using var connection = _db.OpenConnection();
        var columnsCount = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM dataset_columns WHERE dataset_id = @datasetId", new { datasetId });
        var nextRowNo = connection.ExecuteScalar<int>(
            "SELECT COALESCE(MAX(row_no), 0) + 1 FROM dataset_rows WHERE dataset_id = @datasetId",
            new { datasetId });

        var values = new string[columnsCount];
        for (var i = 0; i < values.Length; i++) values[i] = string.Empty;

        connection.Execute(
            "INSERT INTO dataset_rows(dataset_id, row_no, data_json) VALUES(@datasetId, @rowNo, @dataJson)",
            new { datasetId, rowNo = nextRowNo, dataJson = JsonSerializer.Serialize(values) });

        var total = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM dataset_rows WHERE dataset_id = @datasetId", new { datasetId });
        connection.Execute(
            "UPDATE datasets SET rows_count = @total WHERE id = @datasetId",
            new { total, datasetId });

        _audit.Log(actorId, "add_row", "dataset", datasetId, $"Добавлена строка {nextRowNo}");
        return total;
    }

    public int DeleteRow(long datasetId, int rowNo, long actorId)
    {
        using var connection = _db.OpenConnection();
        using var transaction = connection.BeginTransaction();

        connection.Execute(
            "DELETE FROM dataset_rows WHERE dataset_id = @datasetId AND row_no = @rowNo",
            new { datasetId, rowNo }, transaction);
        connection.Execute(
            "UPDATE dataset_rows SET row_no = row_no - 1 WHERE dataset_id = @datasetId AND row_no > @rowNo",
            new { datasetId, rowNo }, transaction);

        var total = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM dataset_rows WHERE dataset_id = @datasetId",
            new { datasetId }, transaction);
        connection.Execute(
            "UPDATE datasets SET rows_count = @total WHERE id = @datasetId",
            new { total, datasetId }, transaction);

        transaction.Commit();
        _audit.Log(actorId, "delete_row", "dataset", datasetId, $"Удалена строка {rowNo}");
        return total;
    }

    public void AddColumn(long datasetId, string name, string dataType, long actorId)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Введите название колонки.");
        if (name.StartsWith("__", StringComparison.Ordinal))
            throw new InvalidOperationException("Название не должно начинаться с двух подчёркиваний.");
        if (dataType is not ("text" or "number" or "date"))
            throw new InvalidOperationException("Неизвестный тип данных.");

        using var connection = _db.OpenConnection();
        var existing = connection.Query<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns WHERE dataset_id = @datasetId",
            new { datasetId }).ToList();

        if (existing.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Колонка с таким названием уже существует.");

        var ordinal = existing.Count == 0 ? 0 : existing.Max(c => c.Ordinal) + 1;

        using var transaction = connection.BeginTransaction();
        connection.Execute(
            @"INSERT INTO dataset_columns(dataset_id, name, data_type, ordinal)
              VALUES(@datasetId, @name, @dataType, @ordinal)",
            new { datasetId, name, dataType, ordinal }, transaction);
        connection.Execute(
            "UPDATE dataset_rows SET data_json = json_insert(data_json, '$[#]', '') WHERE dataset_id = @datasetId",
            new { datasetId }, transaction);
        connection.Execute(
            "UPDATE datasets SET columns_count = @count WHERE id = @datasetId",
            new { count = existing.Count + 1, datasetId }, transaction);
        transaction.Commit();

        _audit.Log(actorId, "add_column", "dataset", datasetId,
            $"Добавлена колонка «{name}» ({dataType})");
    }

    public void DeleteColumn(long datasetId, int ordinal, long actorId)
    {
        using var connection = _db.OpenConnection();
        var column = connection.QuerySingleOrDefault<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns
              WHERE dataset_id = @datasetId AND ordinal = @columnOrdinal",
            new { datasetId, columnOrdinal = ordinal });
        if (column is null)
            throw new InvalidOperationException("Колонка не найдена.");

        using var transaction = connection.BeginTransaction();
        connection.Execute(
            "UPDATE dataset_rows SET data_json = json_remove(data_json, @path) WHERE dataset_id = @datasetId",
            new { path = $"$[{ordinal}]", datasetId }, transaction);
        connection.Execute(
            "DELETE FROM dataset_columns WHERE id = @id",
            new { id = column.Id }, transaction);
        connection.Execute(
            "UPDATE dataset_columns SET ordinal = ordinal - 1 WHERE dataset_id = @datasetId AND ordinal > @ordinal",
            new { datasetId, ordinal }, transaction);
        var count = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM dataset_columns WHERE dataset_id = @datasetId",
            new { datasetId }, transaction);
        connection.Execute(
            "UPDATE datasets SET columns_count = @count WHERE id = @datasetId",
            new { count, datasetId }, transaction);
        transaction.Commit();

        _audit.Log(actorId, "delete_column", "dataset", datasetId,
            $"Удалена колонка «{column.Name}»");
    }

    public void RenameDataset(long datasetId, string newName, long actorId)
    {
        newName = newName.Trim();
        if (string.IsNullOrWhiteSpace(newName))
            throw new InvalidOperationException("Введите название датасета.");

        using var connection = _db.OpenConnection();
        connection.Execute("UPDATE datasets SET name = @newName WHERE id = @datasetId",
            new { newName, datasetId });
        _audit.Log(actorId, "rename_dataset", "dataset", datasetId,
            $"Датасет переименован в «{newName}»");
    }

    public void DeleteDataset(long datasetId, long actorId)
    {
        using var connection = _db.OpenConnection();
        var name = connection.QuerySingleOrDefault<string?>(
            "SELECT name FROM datasets WHERE id = @datasetId", new { datasetId });
        if (name is null)
            throw new InvalidOperationException("Датасет не найден.");

        using var transaction = connection.BeginTransaction();
        connection.Execute("DELETE FROM widgets WHERE dataset_id = @datasetId",
            new { datasetId }, transaction);
        connection.Execute("DELETE FROM datasets WHERE id = @datasetId",
            new { datasetId }, transaction);
        transaction.Commit();

        _audit.Log(actorId, "delete_dataset", "dataset", datasetId, $"Удалён датасет «{name}»");
    }

    public DatasetSummary GetSummary(long datasetId)
    {
        using var connection = _db.OpenConnection();

        var dataset = connection.QuerySingleOrDefault<Dataset>(
            @"SELECT id AS Id, name AS Name, original_file_name AS OriginalFileName,
                     rows_count AS RowsCount, columns_count AS ColumnsCount,
                     created_by AS CreatedBy, created_at AS CreatedAt
              FROM datasets WHERE id = @datasetId",
            new { datasetId });
        if (dataset is null)
            throw new InvalidOperationException("Датасет не найден.");

        var columns = GetColumns(datasetId);
        var summary = new DatasetSummary
        {
            DatasetId = datasetId,
            Name = dataset.Name,
            RowsCount = dataset.RowsCount,
            ColumnsCount = dataset.ColumnsCount
        };

        long missingTotal = 0;
        foreach (var col in columns)
        {
            var expr = $"CAST(json_extract(data_json, '$[{col.Ordinal}]') AS TEXT)";
            var nonEmpty = $"TRIM(COALESCE({expr}, '')) <> ''";

            var missing = connection.ExecuteScalar<long>(
                $@"SELECT COALESCE(SUM(CASE WHEN TRIM(COALESCE({expr}, '')) = '' THEN 1 ELSE 0 END), 0)
                   FROM dataset_rows WHERE dataset_id = @datasetId",
                new { datasetId });

            var unique = connection.ExecuteScalar<long>(
                $@"SELECT COUNT(DISTINCT CASE WHEN {nonEmpty} THEN {expr} END)
                   FROM dataset_rows WHERE dataset_id = @datasetId",
                new { datasetId });

            var top = connection.Query<TopRow>(
                $@"SELECT {expr} AS Value, COUNT(*) AS Cnt
                   FROM dataset_rows
                   WHERE dataset_id = @datasetId AND {nonEmpty}
                   GROUP BY {expr}
                   ORDER BY Cnt DESC
                   LIMIT 3",
                new { datasetId }).ToList();

            var topText = string.Join("; ", top.Select(t => $"{t.Value} ({t.Cnt})"));

            var extra = string.Empty;
            if (col.DataType == "number")
            {
                var numExpr = $"CAST(REPLACE(REPLACE(REPLACE(json_extract(data_json, '$[{col.Ordinal}]'), ',', '.'), ' ', ''), char(160), '') AS REAL)";
                var stats = connection.QuerySingle<NumStats>(
                    $@"SELECT MIN({numExpr}) AS Min, MAX({numExpr}) AS Max, AVG({numExpr}) AS Avg
                       FROM dataset_rows
                       WHERE dataset_id = @datasetId AND {nonEmpty}",
                    new { datasetId });
                if (stats.Min.HasValue)
                    extra = $"мин {stats.Min:0.##} · макс {stats.Max:0.##} · среднее {stats.Avg:0.##}";
            }

            missingTotal += missing;
            summary.Columns.Add(new ColumnSummary
            {
                Name = col.Name,
                DataType = col.DataType,
                MissingCount = missing,
                UniqueCount = unique,
                TopValues = topText,
                Extra = extra
            });
        }

        summary.MissingCells = missingTotal;
        return summary;
    }

    private sealed class TopRow
    {
        public string Value { get; set; } = string.Empty;
        public long Cnt { get; set; }
    }

    private sealed class NumStats
    {
        public double? Min { get; set; }
        public double? Max { get; set; }
        public double? Avg { get; set; }
    }

    private static string NormalizeEditedValue(string value, string dataType)
    {
        var trimmed = value.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return string.Empty;

        if (dataType == "number")
        {
            var cleaned = trimmed.Replace(" ", "").Replace("\u00A0", "").Replace(",", ".");
            if (!decimal.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                throw new InvalidOperationException("Введите корректное число.");
            return number.ToString(CultureInfo.InvariantCulture);
        }

        if (dataType == "date")
        {
            var formats = new[]
            {
                "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "yyyy-MM-dd HH:mm:ss",
                "dd.MM.yyyy HH:mm", "dd.MM.yyyy HH:mm:ss", "dd/MM/yyyy"
            };
            if (!DateTime.TryParseExact(trimmed, formats, CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces, out var date))
                throw new InvalidOperationException("Некорректная дата. Используйте ДД.ММ.ГГГГ или ГГГГ-ММ-ДД.");
            return date.TimeOfDay == TimeSpan.Zero
                ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        return trimmed;
    }

    private sealed class RowData
    {
        public int RowNo { get; set; }
        public string DataJson { get; set; } = string.Empty;
    }
}