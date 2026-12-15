using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;

namespace DataLens.App.Services;

public class AuthService
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly int _lockoutAttempts;
    private readonly int _lockoutMinutes;

    public AuthService(Database db, AuditService audit, int lockoutAttempts, int lockoutMinutes)
    {
        _db = db;
        _audit = audit;
        _lockoutAttempts = lockoutAttempts;
        _lockoutMinutes = lockoutMinutes;
    }

    public (User? User, string Error) Login(string username, string password)
    {
        using var connection = _db.OpenConnection();
        var row = connection.QuerySingleOrDefault<UserRow>(
            @"SELECT u.id AS Id, u.username AS Username, u.password_hash AS PasswordHash,
                     u.role_id AS RoleId, r.code AS RoleCode, r.name AS RoleName,
                     u.is_active AS IsActive, u.failed_attempts AS FailedAttempts,
                     u.locked_until AS LockedUntil
              FROM users u
              JOIN roles r ON r.id = u.role_id
              WHERE u.username = @username COLLATE NOCASE",
            new { username });

        if (row is null)
            return (null, "Неверный логин или пароль.");

        if (row.IsActive == 0)
            return (null, "Учётная запись отключена администратором.");

        var now = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(row.LockedUntil)
            && DateTime.TryParse(row.LockedUntil, out var lockedUntil)
            && lockedUntil > now)
        {
            return (null, $"Учётная запись заблокирована до {lockedUntil:HH:mm}.");
        }

        if (!BCrypt.Net.BCrypt.Verify(password, row.PasswordHash))
        {
            var failed = row.FailedAttempts + 1;
            if (failed >= _lockoutAttempts)
            {
                connection.Execute(
                    "UPDATE users SET failed_attempts = 0, locked_until = @until WHERE id = @id",
                    new { until = now.AddMinutes(_lockoutMinutes), id = row.Id });
                _audit.Log(row.Id, "login_locked", "user", row.Id, "Превышено число попыток входа");
                return (null, $"Слишком много попыток входа. Повторите через {_lockoutMinutes} мин.");
            }

            connection.Execute(
                "UPDATE users SET failed_attempts = @failed WHERE id = @id",
                new { failed, id = row.Id });
            _audit.Log(row.Id, "login_failed", "user", row.Id, "Неверный пароль");
            return (null, "Неверный логин или пароль.");
        }

        connection.Execute(
            "UPDATE users SET failed_attempts = 0, locked_until = NULL, last_login_at = @now WHERE id = @id",
            new { now, id = row.Id });
        _audit.Log(row.Id, "login", "user", row.Id, $"Вход пользователя {row.Username}");

        return (new User
        {
            Id = row.Id,
            Username = row.Username,
            PasswordHash = row.PasswordHash,
            RoleId = row.RoleId,
            RoleCode = row.RoleCode,
            RoleName = row.RoleName,
            IsActive = row.IsActive != 0,
            FailedAttempts = 0,
            LockedUntil = null,
            LastLoginAt = now
        }, string.Empty);
    }

    private sealed class UserRow
    {
        public long Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public long RoleId { get; set; }
        public string RoleCode { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public int IsActive { get; set; }
        public int FailedAttempts { get; set; }
        public string? LockedUntil { get; set; }
    }
}