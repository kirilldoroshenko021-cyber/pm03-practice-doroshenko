namespace DataLens.App.Models;

public class DatasetColumn
{
    public long Id { get; set; }
    public long DatasetId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DataType { get; set; } = "text";
    public int Ordinal { get; set; }
}