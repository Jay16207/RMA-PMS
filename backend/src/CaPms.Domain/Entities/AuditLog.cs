namespace CaPms.Domain.Entities;

/// <summary>
/// Immutable audit log entry. INSERT-only — no UPDATE or DELETE.
/// EF Core SaveChangesInterceptor writes before/after JSONB snapshots.
/// </summary>
public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? FirmId { get; set; }
    public Guid? ActorId { get; set; }
    public string? ActorEmail { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    public string? OldValues { get; set; }  // JSONB
    public string? NewValues { get; set; }  // JSONB
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
