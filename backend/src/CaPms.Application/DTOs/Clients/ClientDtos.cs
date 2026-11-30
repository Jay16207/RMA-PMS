using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Clients;

public record ClientListItemDto(
    Guid Id,
    string? ClientCode,
    string Name,
    ClientType ClientType,
    ClientStatus Status,
    string? PrimaryContactName,
    string? PrimaryContactEmail,
    string? PrimaryPan,
    string? PrimaryGstin,
    string? City,
    string? State,
    Guid? AssignedPartnerId,
    string? AssignedPartnerName,
    Guid? AssignedManagerId,
    string? AssignedManagerName,
    DateTime CreatedAt
);

public record ClientIdentifierDto(
    Guid Id,
    IdentifierType IdentifierType,
    string Value,
    string? StateCode,
    bool IsPrimary,
    bool IsActive
);

public record ClientContactDto(
    Guid Id,
    string Name,
    string? Designation,
    string? Email,
    string? Phone,
    bool IsPrimary
);

public record ClientBranchDto(
    Guid Id,
    string Name,
    string? Gstin,
    string? StateCode,
    string? Address,
    bool IsActive
);

public record ClientNoteDto(
    Guid Id,
    string Content,
    bool IsPinned,
    DateTime CreatedAt,
    Guid? CreatedBy
);

public record ClientDetailDto(
    Guid Id,
    string? ClientCode,
    string Name,
    ClientType ClientType,
    ClientStatus Status,
    string? Constitution,
    string? PrimaryContactName,
    string? PrimaryContactEmail,
    string? PrimaryContactPhone,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? StateCode,
    string? Pincode,
    Guid? AssignedPartnerId,
    Guid? AssignedManagerId,
    DateTime? OnboardedAt,
    IReadOnlyList<ClientIdentifierDto> Identifiers,
    IReadOnlyList<ClientContactDto> Contacts,
    IReadOnlyList<ClientBranchDto> Branches,
    IReadOnlyList<ClientNoteDto> Notes
);

public record CreateClientRequestDto
{
    public required string Name { get; init; }
    public required ClientType ClientType { get; init; }
    public string? ClientCode { get; init; }
    public string? Constitution { get; init; }
    public string? PrimaryContactName { get; init; }
    public string? PrimaryContactEmail { get; init; }
    public string? PrimaryContactPhone { get; init; }
    public string? AddressLine1 { get; init; }
    public string? AddressLine2 { get; init; }
    public string? City { get; init; }
    public string? State { get; init; }
    public string? StateCode { get; init; }
    public string? Pincode { get; init; }
    public Guid? AssignedPartnerId { get; init; }
    public Guid? AssignedManagerId { get; init; }
    public string? Pan { get; init; }
    public string? Tan { get; init; }
    public string? Gstin { get; init; }
    public string? Cin { get; init; }
}

public record UpdateClientRequestDto
{
    public string? Name { get; init; }
    public string? ClientCode { get; init; }
    public ClientType? ClientType { get; init; }
    public ClientStatus? Status { get; init; }
    public string? Constitution { get; init; }
    public string? PrimaryContactName { get; init; }
    public string? PrimaryContactEmail { get; init; }
    public string? PrimaryContactPhone { get; init; }
    public string? AddressLine1 { get; init; }
    public string? AddressLine2 { get; init; }
    public string? City { get; init; }
    public string? State { get; init; }
    public string? StateCode { get; init; }
    public string? Pincode { get; init; }
    public Guid? AssignedPartnerId { get; init; }
    public Guid? AssignedManagerId { get; init; }
}

public record AddIdentifierRequestDto
{
    public required IdentifierType IdentifierType { get; init; }
    public required string Value { get; init; }
    public string? StateCode { get; init; }
    public bool IsPrimary { get; init; }
}

public record AddClientBranchRequestDto
{
    public required string Name { get; init; }
    public string? Gstin { get; init; }
    public string? StateCode { get; init; }
    public string? Address { get; init; }
}

public record AddClientContactRequestDto
{
    public required string Name { get; init; }
    public string? Designation { get; init; }
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public bool IsPrimary { get; init; }
}

public record AddClientNoteRequestDto
{
    public required string Content { get; init; }
    public bool IsPinned { get; init; }
}

public record ClientGroupDto(Guid Id, string Name, string? Description, int MemberCount);
public record CreateClientGroupRequestDto { public required string Name { get; init; } public string? Description { get; init; } }
public record AddGroupMemberRequestDto { public required Guid ClientId { get; init; } public string? Relationship { get; init; } }

public record ClientImportRowErrorDto(int RowNumber, string? ClientName, string? Pan, string Error);
public record ClientImportResultDto(int TotalRows, int ImportedCount, int ErrorCount, IReadOnlyList<ClientImportRowErrorDto> Errors);
