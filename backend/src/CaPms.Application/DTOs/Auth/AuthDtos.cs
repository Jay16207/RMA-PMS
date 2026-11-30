using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Auth;

public record LoginRequestDto
{
    public required string Email { get; init; }
    public required string Password { get; init; }
}

public record MfaVerifyRequestDto
{
    public required string Code { get; init; }
    public string? Email { get; init; }
}

public record ChangePasswordRequestDto
{
    public required string CurrentPassword { get; init; }
    public required string NewPassword { get; init; }
}

public record ModulePermissionDto(RbacModule Module, RbacAction Action);

public record UserAuthInfoDto(
    Guid Id,
    string Email,
    string FullName,
    string? Designation,
    string? EmployeeCode,
    Guid FirmId,
    Guid? BranchId,
    bool IsActive,
    bool TwoFactorEnabled,
    DateTime? LastLoginAt,
    IReadOnlyList<string> Roles,
    IReadOnlyList<ModulePermissionDto> Permissions
);

public record LoginResponseDto(
    string Message,
    bool RequiresTwoFactor,
    UserAuthInfoDto? User,
    int? RemainingAttempts = null
);

public record MfaSetupResponseDto(
    string SharedKey,
    string AuthenticatorUri
);
