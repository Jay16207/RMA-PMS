using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Client;

public class Client : FirmScopedEntity
{
    public string? ClientCode { get; set; }
    public string Name { get; set; } = string.Empty;
    public ClientType ClientType { get; set; }
    public string? Constitution { get; set; }
    public ClientStatus Status { get; set; } = ClientStatus.Active;
    public string? PrimaryContactName { get; set; }
    public string? PrimaryContactEmail { get; set; }
    public string? PrimaryContactPhone { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? StateCode { get; set; }
    public string? Pincode { get; set; }
    public Guid? AssignedPartnerId { get; set; }
    public Guid? AssignedManagerId { get; set; }
    public DateTime? OnboardedAt { get; set; }

    // Navigation
    public Firm.Firm Firm { get; set; } = null!;
    public Auth.ApplicationUser? AssignedPartner { get; set; }
    public Auth.ApplicationUser? AssignedManager { get; set; }
    public ICollection<ClientIdentifier> Identifiers { get; set; } = new List<ClientIdentifier>();
    public ICollection<ClientGroupMember> GroupMemberships { get; set; } = new List<ClientGroupMember>();
    public ICollection<ClientContact> Contacts { get; set; } = new List<ClientContact>();
    public ICollection<ClientBranch> ClientBranches { get; set; } = new List<ClientBranch>();
    public ICollection<ClientNote> Notes { get; set; } = new List<ClientNote>();
}

/// <summary>Client tax/registration identifiers: PAN, TAN, GSTIN, CIN, LLPIN, etc.</summary>
public class ClientIdentifier : BaseEntity
{
    public Guid ClientId { get; set; }
    public IdentifierType IdentifierType { get; set; }
    public string Value { get; set; } = string.Empty;
    public string? StateCode { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public Client Client { get; set; } = null!;
}

public class ClientGroup : FirmScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ICollection<ClientGroupMember> Members { get; set; } = new List<ClientGroupMember>();
}

public class ClientGroupMember : BaseEntity
{
    public Guid GroupId { get; set; }
    public Guid ClientId { get; set; }
    public string? Relationship { get; set; }
    public ClientGroup Group { get; set; } = null!;
    public Client Client { get; set; } = null!;
}

public class ClientContact : BaseEntity
{
    public Guid ClientId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Designation { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool IsPrimary { get; set; }
    public Client Client { get; set; } = null!;
}

/// <summary>Client branch/registration (e.g., multiple GSTIN registrations).</summary>
public class ClientBranch : BaseEntity
{
    public Guid ClientId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Gstin { get; set; }
    public string? StateCode { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public Client Client { get; set; } = null!;
}

public class ClientNote : BaseEntity
{
    public Guid ClientId { get; set; }
    public string Content { get; set; } = string.Empty;
    public bool IsPinned { get; set; }
    public Client Client { get; set; } = null!;
}
