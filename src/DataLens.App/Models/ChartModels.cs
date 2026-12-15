namespace DataLens.App.Models;

public class ChartPoint
{
    public string Label { get; set; } = string.Empty;
    public double Value { get; set; }
}

public class Widget
{
    public long Id { get; set; }
    public long DashboardId { get; set; }
    public long? DatasetId { get; set; }
    public string DatasetName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ChartType { get; set; } = "bar";
    public string XColumn { get; set; } = string.Empty;
    public string? YColumn { get; set; }
    public string Aggregate { get; set; } = "count";
    public string? FilterColumn { get; set; }
    public string? FilterValue { get; set; }
    public int Position { get; set; }
    public int Size { get; set; }
}

public class Dashboard
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public long? CreatedBy { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;
}