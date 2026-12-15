using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;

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

    public List<AuditEntry> GetRecent(int limit = 300)
    {
        using var connection = _db.OpenConnection();
        return connection.Query<AuditEntry>(
            @"SELECT a.id AS Id, u.username AS Username, a.action AS Action,
                     a.entity_type AS EntityType, a.entity_id AS EntityId,
                     a.details AS Details, a.created_at AS CreatedAt
              FROM audit_log a
              LEFT JOIN users u ON u.id = a.user_id
              ORDER BY a.id DESC
              LIMIT @limit",
            new { limit }).ToList();
    }
}