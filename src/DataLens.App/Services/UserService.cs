using System.Security.Cryptography;
using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;
using DataLens.App.Infrastructure;

namespace DataLens.App.Services;

public class UserService
{
    private readonly Database _db;
    private readonly AuditService _audit;

    public UserService(Database db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public List<UserListItem> GetAll()
    {
        using var connection = _db.OpenConnection();
        return connection.Query<UserListItem>(
            @"SELECT u.id AS Id, u.username AS Username, u.role_id AS RoleId, r.name AS RoleName,
                     u.is_active AS IsActive, u.created_at AS CreatedAt,
                     COALESCE(u.last_login_at, '') AS LastLoginAt
              FROM users u
              JOIN roles r ON r.id = u.role_id
              ORDER BY u.id").ToList();
    }

    public List<RoleItem> GetRoles()
    {
        using var connection = _db.OpenConnection();
        return connection.Query<RoleItem>(
            "SELECT id AS Id, code AS Code, name AS Name FROM roles ORDER BY id").ToList();
    }

    public (bool Ok, string Error) CreateUser(string username, string password, long roleId, long actorId)
    {
        username = username.Trim();
        if (username.Length < 3)
            return (false, "Логин должен содержать минимум 3 символа.");
        var minLength = AppConfig.GetInt("Security", "MinPasswordLength", 8);
        if (minLength < 6) minLength = 6;
        if (password.Length < minLength)
            return (false, $"Пароль должен содержать минимум {minLength} символов.");

        using var connection = _db.OpenConnection();
        var exists = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM users WHERE username = @username COLLATE NOCASE",
            new { username });
        if (exists > 0)
            return (false, "Пользователь с таким логином уже существует.");

        var roleExists = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM roles WHERE id = @roleId", new { roleId });
        if (roleExists == 0)
            return (false, "Роль не найдена.");

        var hash = BCrypt.Net.BCrypt.HashPassword(password, 12);
        connection.Execute(
            @"INSERT INTO users(username, password_hash, role_id, is_active, failed_attempts, created_at)
              VALUES(@username, @hash, @roleId, 1, 0, @createdAt)",
            new { username, hash, roleId, createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") });

        var newId = connection.ExecuteScalar<long>("SELECT last_insert_rowid()");
        _audit.Log(actorId, "create_user", "user", newId, $"Создан пользователь {username}");
        return (true, string.Empty);
    }

    public (bool Ok, string Error) SetActive(long userId, bool active, long actorId)
    {
        if (userId == actorId && !active)
            return (false, "Нельзя отключить собственную учётную запись.");

        using var connection = _db.OpenConnection();
        if (!active)
        {
            var roleCode = connection.QuerySingleOrDefault<string>(
                "SELECT r.code FROM users u JOIN roles r ON r.id = u.role_id WHERE u.id = @userId",
                new { userId });
            if (roleCode == "admin")
            {
                var activeAdmins = connection.ExecuteScalar<int>(
                    @"SELECT COUNT(*) FROM users u JOIN roles r ON r.id = u.role_id
                      WHERE r.code = 'admin' AND u.is_active = 1");
                if (activeAdmins <= 1)
                    return (false, "Нельзя отключить последнего активного администратора.");
            }
        }

        connection.Execute(
            "UPDATE users SET is_active = @activeValue WHERE id = @userId",
            new { activeValue = active ? 1 : 0, userId });
        _audit.Log(actorId, active ? "enable_user" : "disable_user", "user", userId,
            active ? "Учётная запись включена" : "Учётная запись отключена");
        return (true, string.Empty);
    }

    public string ResetPassword(long userId, long actorId)
    {
        var password = GeneratePassword(12);
        var hash = BCrypt.Net.BCrypt.HashPassword(password, 12);

        using var connection = _db.OpenConnection();
        connection.Execute(
            "UPDATE users SET password_hash = @hash, failed_attempts = 0, locked_until = NULL WHERE id = @userId",
            new { hash, userId });
        _audit.Log(actorId, "reset_password", "user", userId, "Пароль сброшен администратором");
        return password;
    }

    public (bool Ok, string Error) ChangeOwnPassword(long userId, string currentPassword, string newPassword)
    {
        using var connection = _db.OpenConnection();
        var hash = connection.QuerySingleOrDefault<string?>(
            "SELECT password_hash FROM users WHERE id = @userId", new { userId });
        if (hash is null)
            return (false, "Пользователь не найден.");
        if (!BCrypt.Net.BCrypt.Verify(currentPassword, hash))
            return (false, "Текущий пароль введён неверно.");

        var minLength = AppConfig.GetInt("Security", "MinPasswordLength", 8);
        if (minLength < 6) minLength = 6;
        if (newPassword.Length < minLength)
            return (false, $"Пароль должен содержать минимум {minLength} символов.");

        var newHash = BCrypt.Net.BCrypt.HashPassword(newPassword, 12);
        connection.Execute("UPDATE users SET password_hash = @newHash WHERE id = @userId",
            new { newHash, userId });
        _audit.Log(userId, "change_password", "user", userId, "Пользователь сменил свой пароль");
        return (true, string.Empty);
    }

    public (bool Ok, string Error) ChangeRole(long userId, long newRoleId, long actorId)
    {
        using var connection = _db.OpenConnection();

        var roleExists = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM roles WHERE id = @newRoleId", new { newRoleId });
        if (roleExists == 0)
            return (false, "Роль не найдена.");

        var currentRoleCode = connection.QuerySingleOrDefault<string?>(
            "SELECT r.code FROM users u JOIN roles r ON r.id = u.role_id WHERE u.id = @userId",
            new { userId });
        if (currentRoleCode is null)
            return (false, "Пользователь не найден.");

        if (currentRoleCode == "admin")
        {
            var activeAdmins = connection.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM users u JOIN roles r ON r.id = u.role_id
                  WHERE r.code = 'admin' AND u.is_active = 1");
            if (activeAdmins <= 1)
                return (false, "Нельзя снять роль с последнего активного администратора.");
        }

        connection.Execute("UPDATE users SET role_id = @newRoleId WHERE id = @userId",
            new { newRoleId, userId });
        _audit.Log(actorId, "change_role", "user", userId, "Роль пользователя изменена");
        return (true, string.Empty);
    }

    private static string GeneratePassword(int length)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%";
        var bytes = new byte[length];
        RandomNumberGenerator.Fill(bytes);
        var result = new char[length];
        for (var i = 0; i < length; i++)
            result[i] = chars[bytes[i] % chars.Length];
        return new string(result);
    }
}