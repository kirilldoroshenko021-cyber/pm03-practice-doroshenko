using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;

namespace DataLens.App.Services;

public class HistoryService
{
    private readonly Database _db;

    public HistoryService(Database db) => _db = db;

    public List<ImportRunItem> GetImportRuns(int limit = 300)
    {
        using var connection = _db.OpenConnection();
        return connection.Query<ImportRunItem>(
            @"SELECT r.id AS Id,
                     COALESCE(d.name, '(удалён)') AS DatasetName,
                     COALESCE(u.username, '—') AS Username,
                     r.file_name AS FileName,
                     r.file_size AS FileSize,
                     r.rows_total AS RowsTotal,
                     r.rows_imported AS RowsImported,
                     r.rows_fixed AS RowsFixed,
                     r.status AS Status,
                     r.started_at AS StartedAt,
                     COALESCE(r.finished_at, '') AS FinishedAt,
                     r.report_json AS ReportJson
              FROM import_runs r
              LEFT JOIN datasets d ON d.id = r.dataset_id
              LEFT JOIN users u ON u.id = r.user_id
              ORDER BY r.id DESC
              LIMIT @limit",
            new { limit }).ToList();
    }
}