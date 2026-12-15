using Dapper;
using DataLens.App.Data;

namespace DataLens.App.Services;

public class AuditService
{
    private readonly Database _db;

    public AuditService(Database db) => _db = db;

    public void Log(long? userId, string action, string? entityType = null,
        long? entityId = null, string? details = null)
    {
        using var connection = _db.OpenConnection();
        connection.Execute(
            @"INSERT INTO audit_log(user_id, action, entity_type, entity_id, details, created_at)
              VALUES(@userId, @action, @entityType, @entityId, @details, @createdAt)",
            new { userId, action, entityType, entityId, details, createdAt = DateTime.Now });
    }
}