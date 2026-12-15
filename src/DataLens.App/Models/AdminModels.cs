namespace DataLens.App.Models;

public class UserListItem
{
    public long Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public long RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public long IsActive { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string LastLoginAt { get; set; } = string.Empty;
    public string Status => IsActive != 0 ? "Активен" : "Отключён";
}

public class RoleItem
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class AuditEntry
{
    public long Id { get; set; }
    public string? Username { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public long? EntityId { get; set; }
    public string? Details { get; set; }
    public string CreatedAt { get; set; } = string.Empty;

    public string UserDisplay => string.IsNullOrWhiteSpace(Username) ? "—" : Username!;
    public string EntityDisplay => string.IsNullOrWhiteSpace(EntityType)
        ? "—"
        : EntityId.HasValue ? $"{EntityType} #{EntityId}" : EntityType!;
}