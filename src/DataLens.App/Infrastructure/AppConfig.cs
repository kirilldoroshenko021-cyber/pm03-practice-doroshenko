using System.IO;
using System.Text.Json;

namespace DataLens.App.Infrastructure;

public static class AppConfig
{
    private static readonly JsonDocument? Document;

    static AppConfig()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (File.Exists(path))
                Document = JsonDocument.Parse(File.ReadAllText(path));
        }
        catch
        {
            Document = null;
        }
    }

    private static string? GetString(string section, string key)
    {
        if (Document is null) return null;
        if (!Document.RootElement.TryGetProperty(section, out var sec)) return null;
        if (!sec.TryGetProperty(key, out var prop)) return null;

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    public static int GetInt(string section, string key, int fallback)
    {
        var value = GetString(section, key);
        return int.TryParse(value, out var number) ? number : fallback;
    }

    public static int PageSize => Math.Max(10, GetInt("Ui", "PageSize", 100));
    public static int MaxExportRows => Math.Max(100, GetInt("Ui", "MaxExportRows", 50000));
    public static int ChartBuckets => Math.Max(5, GetInt("Ui", "ChartBuckets", 60));
    public static int BatchSize => Math.Max(100, GetInt("Import", "BatchSize", 2000));
    public static int MaxFileSizeMb => Math.Max(1, GetInt("Import", "MaxFileSizeMb", 100));
}