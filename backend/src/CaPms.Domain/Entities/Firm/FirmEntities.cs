namespace CaPms.Domain.Entities.Firm;

public class Firm : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? RegistrationNo { get; set; }     // ICAI Firm Registration Number
    public string? Pan { get; set; }
    public string? Gstin { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? StateCode { get; set; }           // 2-digit state code for GST
    public string? Pincode { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? LogoPath { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation
    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
}

public class Branch : BaseEntity
{
    public Guid FirmId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Gstin { get; set; }
    public string? StateCode { get; set; }
    public string? AddressLine1 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Pincode { get; set; }
    public bool IsHeadOffice { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation
    public Firm Firm { get; set; } = null!;
}

public class Department : BaseEntity
{
    public Guid FirmId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public bool IsActive { get; set; } = true;
    public Firm Firm { get; set; } = null!;
}

/// <summary>Indian Financial Year (April 1 – March 31).</summary>
public class FinancialYear : BaseEntity
{
    public Guid FirmId { get; set; }
    public string Label { get; set; } = string.Empty;  // e.g., "2025-26"
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsLocked { get; set; }
    public Firm Firm { get; set; } = null!;
}

/// <summary>Master list of services offered by the firm.</summary>
public class ServiceMaster : BaseEntity
{
    public Guid FirmId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? HsnSacCode { get; set; } = "998231"; // Accounting & auditing
    public string? Description { get; set; }
    public decimal? DefaultRate { get; set; }
    public bool IsActive { get; set; } = true;
    public Firm Firm { get; set; } = null!;
}
