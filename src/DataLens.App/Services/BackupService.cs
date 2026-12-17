using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using Microsoft.Data.Sqlite;

namespace DataLens.App.Services;

public class BackupService
{
    private readonly Database _db;
    private readonly AuditService? _audit;

    public BackupService(Database db, AuditService? audit = null)
    {
        _db = db;
        _audit = audit;
    }

    public string BackupDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DataLensBackups");

    private string AutoBackupFile => Path.Combine(AppPaths.DataDirectory, "auto-backup.txt");

    public bool IsAutoBackupEnabled
    {
        get
        {
            try
            {
                return File.Exists(AutoBackupFile) &&
                       File.ReadAllText(AutoBackupFile).Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    public void SetAutoBackup(bool enabled)
    {
        Directory.CreateDirectory(AppPaths.DataDirectory);
        File.WriteAllText(AutoBackupFile, enabled ? "true" : "false");
    }

    public string CreateBackup(long? userId = null)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var tempDir = Path.Combine(Path.GetTempPath(), "datalens-backup-" + stamp);
        Directory.CreateDirectory(tempDir);

        try
        {
            var dbCopy = Path.Combine(tempDir, "datalens.db");
            using (var source = _db.OpenConnection())
            using (var destination = new SqliteConnection($"Data Source={dbCopy};Pooling=False"))
            {
                destination.Open();
                source.BackupDatabase(destination);
            }

            var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (File.Exists(configPath))
                File.Copy(configPath, Path.Combine(tempDir, "appsettings.json"), true);

            File.WriteAllText(
                Path.Combine(tempDir, "backup-info.txt"),
                $"Backup created: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\nComputer: {Environment.MachineName}\nUser: {Environment.UserName}\nSource: {_db.DatabasePath}\n",
                new System.Text.UTF8Encoding(false));

            Directory.CreateDirectory(BackupDirectory);
            var archive = Path.Combine(BackupDirectory, $"datalens-backup-{stamp}.zip");
            if (File.Exists(archive)) File.Delete(archive);
            ZipFile.CreateFromDirectory(tempDir, archive);

            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(archive)));
            File.AppendAllText(
                Path.Combine(BackupDirectory, "backup-log.txt"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss};{archive};{hash}{Environment.NewLine}");

            foreach (var old in Directory.GetFiles(BackupDirectory, "datalens-backup-*.zip")
                         .OrderByDescending(File.GetLastWriteTime)
                         .Skip(8))
            {
                try { File.Delete(old); } catch { }
            }

            if (userId.HasValue && _audit is not null)
                _audit.Log(userId, "backup", "database", null,
                    $"Создана резервная копия {Path.GetFileName(archive)}");

            return archive;
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    public List<FileInfo> GetBackups()
    {
        if (!Directory.Exists(BackupDirectory))
            return new List<FileInfo>();
        return new DirectoryInfo(BackupDirectory)
            .GetFiles("datalens-backup-*.zip")
            .OrderByDescending(f => f.LastWriteTime)
            .ToList();
    }
}