using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Admin;

public record UserListItemDto(
    Guid Id,
    string Email,
    string FullName,
    string? EmployeeCode,
    string? Designation,
    bool IsActive,
    DateTime? LastLoginAt,
    Guid? BranchId,
    IReadOnlyList<string> Roles
);

public record UserDetailDto(
    Guid Id,
    string Email,
    string FullName,
    string? EmployeeCode,
    string? Designation,
    bool IsActive,
    bool TwoFactorEnabled,
    DateTime? LastLoginAt,
    Guid? BranchId,
    DateTime CreatedAt,
    IReadOnlyList<string> Roles,
    IReadOnlyList<Guid> ScopedClientIds
);

public record CreateUserRequestDto
{
    public required string Email { get; init; }
    public required string Password { get; init; }
    public required string FullName { get; init; }
    public string? EmployeeCode { get; init; }
    public string? Designation { get; init; }
    public Guid? BranchId { get; init; }
    public string[]? Roles { get; init; }
    public EmployeeType? EmployeeType { get; init; }
    public string? Department { get; init; }
    public DateTime? JoiningDate { get; init; }
    public decimal? HourlyCostRate { get; init; }
    public decimal? HourlyBillingRate { get; init; }
}

public record UpdateUserRequestDto
{
    public string? Email { get; init; }
    public string? FullName { get; init; }
    public string? Designation { get; init; }
    public string? EmployeeCode { get; init; }
    public Guid? BranchId { get; init; }
    public bool? IsActive { get; init; }
}

public record ResetUserPasswordRequestDto
{
    public required string NewPassword { get; init; }
}

public record AssignRolesRequestDto
{
    public required string[] Roles { get; init; }
}

public record AssignClientScopesRequestDto
{
    public required Guid[] ClientIds { get; init; }
}

public record RoleDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    bool IsSystem,
    bool IsActive
);

public record CreateRoleRequestDto
{
    public required string Name { get; init; }
    public string? Description { get; init; }
}

public record PermissionMatrixEntryDto(
    RbacModule Module,
    RbacAction Action,
    bool IsAllowed
);

public record UpdateRolePermissionsRequestDto
{
    public required List<PermissionMatrixEntryDto> Permissions { get; init; }
}

public record DepartmentDto(Guid Id, string Name, string? Code, bool IsActive);
public record CreateDepartmentRequestDto { public required string Name { get; init; } public string? Code { get; init; } }
public record UpdateDepartmentRequestDto { public string? Name { get; init; } public string? Code { get; init; } public bool? IsActive { get; init; } }

public record FinancialYearDto(Guid Id, string Label, DateTime StartDate, DateTime EndDate, bool IsCurrent, bool IsLocked);
public record CreateFinancialYearRequestDto { public required string Label { get; init; } public DateTime StartDate { get; init; } public DateTime EndDate { get; init; } public bool IsCurrent { get; init; } }
public record UpdateFinancialYearRequestDto { public bool? IsCurrent { get; init; } public bool? IsLocked { get; init; } }

public record ServiceMasterDto(Guid Id, string Name, string? Code, string? HsnSacCode, string? Description, decimal? DefaultRate, bool IsActive);
public record CreateServiceMasterRequestDto { public required string Name { get; init; } public string? Code { get; init; } public string? HsnSacCode { get; init; } = "998231"; public string? Description { get; init; } public decimal? DefaultRate { get; init; } }
public record UpdateServiceMasterRequestDto { public string? Name { get; init; } public string? Code { get; init; } public string? HsnSacCode { get; init; } public string? Description { get; init; } public decimal? DefaultRate { get; init; } public bool? IsActive { get; init; } }

public record AuditLogDto(
    Guid Id,
    Guid? ActorId,
    string? ActorEmail,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? OldValues,
    string? NewValues,
    string? IpAddress,
    DateTime CreatedAt
);
