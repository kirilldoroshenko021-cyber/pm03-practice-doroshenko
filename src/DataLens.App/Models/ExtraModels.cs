namespace DataLens.App.Models;

public class ImportRunItem
{
    public long Id { get; set; }
    public string DatasetName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public int RowsTotal { get; set; }
    public int RowsImported { get; set; }
    public int RowsFixed { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StartedAt { get; set; } = string.Empty;
    public string FinishedAt { get; set; } = string.Empty;
    public string? ReportJson { get; set; }

    public long DurationMs
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ReportJson)) return 0;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(ReportJson);
                if (doc.RootElement.TryGetProperty("DurationMs", out var el))
                    return el.GetInt64();
            }
            catch
            {
            }
            return 0;
        }
    }
}

public class DatasetSummary
{
    public long DatasetId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int RowsCount { get; set; }
    public int ColumnsCount { get; set; }
    public long MissingCells { get; set; }
    public List<ColumnSummary> Columns { get; set; } = new();
}

public class ColumnSummary
{
    public string Name { get; set; } = string.Empty;
    public string DataType { get; set; } = "text";
    public string DataTypeDisplay => DataType switch
    {
        "number" => "Число",
        "date" => "Дата",
        _ => "Текст"
    };
    public long MissingCount { get; set; }
    public long UniqueCount { get; set; }
    public string TopValues { get; set; } = string.Empty;
    public string Extra { get; set; } = string.Empty;
}