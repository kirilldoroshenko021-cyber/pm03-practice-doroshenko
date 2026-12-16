using System.IO;

namespace DataLens.App.Infrastructure;

public static class AppPaths
{
    public static string RootDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataLens");

    public static string DataDirectory => Path.Combine(RootDirectory, "data");
    public static string LogsDirectory => Path.Combine(RootDirectory, "logs");
    public static string BackupsDirectory => Path.Combine(RootDirectory, "backups");
}