namespace DataLens.App.Models;

public class ImportOptions
{
    public string FilePath { get; set; } = string.Empty;
    public string DatasetName { get; set; } = string.Empty;
    public string Delimiter { get; set; } = "auto";       // "auto", ";", ",", "\t"
    public string EncodingName { get; set; } = "auto";    // "auto", "utf-8", "windows-1251"
    public bool CleanData { get; set; } = true;
    public bool RemoveDuplicates { get; set; } = true;
}

public class ImportPreview
{
    public List<string> Headers { get; set; } = new();
    public List<string[]> Rows { get; set; } = new();
    public string DetectedDelimiter { get; set; } = string.Empty;
    public string DetectedEncoding { get; set; } = string.Empty;
    public int TotalRowsInFile { get; set; }
    public string Error { get; set; } = string.Empty;
}

public class ImportReport
{
    public long DatasetId { get; set; }
    public string DatasetName { get; set; } = string.Empty;
    public int RowsTotal { get; set; }
    public int RowsImported { get; set; }
    public int RowsSkipped { get; set; }
    public int EmptyRowsRemoved { get; set; }
    public int DuplicatesRemoved { get; set; }
    public int CellsTrimmed { get; set; }
    public int NumbersNormalized { get; set; }
    public int DatesNormalized { get; set; }
    public long DurationMs { get; set; }
    public List<string> Columns { get; set; } = new();
}