namespace DataLens.App.Models;

public class Dataset
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public int RowsCount { get; set; }
    public int ColumnsCount { get; set; }
    public long? CreatedBy { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
}