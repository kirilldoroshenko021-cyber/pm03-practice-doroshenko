using Dapper;
using DataLens.App.Data;

namespace DataLens.App.Services;

public class PermissionService
{
    private readonly Database _db;

    public PermissionService(Database db) => _db = db;

    public bool Has(long roleId, string permissionCode)
    {
        using var connection = _db.OpenConnection();
        return connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM role_permissions WHERE role_id = @roleId AND permission_code = @code",
            new { roleId, code = permissionCode }) > 0;
    }
}