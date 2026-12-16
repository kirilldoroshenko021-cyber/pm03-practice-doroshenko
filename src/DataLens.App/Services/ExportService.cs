using System.IO;
using System.Text;
using System.Text.Json;
using Dapper;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;

namespace DataLens.App.Services;

public class ExportService
{
    private readonly Database _db;
    private readonly AuditService _audit;

    public ExportService(Database db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public int ExportDatasetCsv(long datasetId, string filePath, long userId)
    {
        using var connection = _db.OpenConnection();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var columns = connection.Query<DatasetColumn>(
            @"SELECT id AS Id, dataset_id AS DatasetId, name AS Name,
                     data_type AS DataType, ordinal AS Ordinal
              FROM dataset_columns
              WHERE dataset_id = @datasetId
              ORDER BY ordinal",
            new { datasetId }).ToList();

        if (columns.Count == 0)
            throw new InvalidOperationException("В датасете нет колонок.");

        var exported = 0;
        var maxRows = AppConfig.MaxExportRows;

        using var writer = new StreamWriter(filePath, false, new UTF8Encoding(true));
        writer.WriteLine(string.Join(";", columns.Select(c => Escape(c.Name))));

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT data_json FROM dataset_rows WHERE dataset_id = @datasetId ORDER BY row_no";
        command.Parameters.AddWithValue("@datasetId", datasetId);

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (exported >= maxRows) break;

            var values = JsonSerializer.Deserialize<string[]>(reader.GetString(0)) ?? Array.Empty<string>();
            var line = new string[columns.Count];
            for (var i = 0; i < columns.Count; i++)
                line[i] = Escape(i < values.Length ? values[i] : string.Empty);

            writer.WriteLine(string.Join(";", line));
            exported++;
        }

        stopwatch.Stop();
        Serilog.Log.Information("Экспорт CSV {File}: {Rows} строк за {Ms} мс",
            Path.GetFileName(filePath), exported, stopwatch.ElapsedMilliseconds);
        _audit.Log(userId, "export_csv", "dataset", datasetId,
            $"Экспорт {exported} строк в CSV");
        return exported;
    }

    private static string Escape(string? value)
    {
        var text = value ?? string.Empty;

        // защита от формул Excel (CSV-инъекций)
        if (text.Length > 0 && (text[0] == '=' || text[0] == '+' || text[0] == '-' || text[0] == '@'))
            text = "'" + text;

        if (text.Contains(';') || text.Contains('"') || text.Contains('\n') || text.Contains('\r'))
            text = "\"" + text.Replace("\"", "\"\"") + "\"";

        return text;
    }
}