using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Engagement;

public class Engagement : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public string? EngagementCode { get; set; }
    public string Name { get; set; } = string.Empty;
    public EngagementType EngagementType { get; set; }
    public string? FinancialYear { get; set; }
    public string? AssessmentYear { get; set; }
    public DateTime? PeriodStart { get; set; }
    public DateTime? PeriodEnd { get; set; }
    public EngagementStatus Status { get; set; } = EngagementStatus.Draft;
    public Guid? PartnerId { get; set; }
    public Guid? ManagerId { get; set; }
    public Guid? ServiceId { get; set; }

    // Navigation
    public Client.Client Client { get; set; } = null!;
    public Auth.ApplicationUser? Partner { get; set; }
    public Auth.ApplicationUser? Manager { get; set; }
    public Firm.ServiceMaster? Service { get; set; }
    public ICollection<FeeArrangement> FeeArrangements { get; set; } = new List<FeeArrangement>();
}

public class FeeArrangement : BaseEntity
{
    public Guid EngagementId { get; set; }
    public FeeType FeeType { get; set; }
    public decimal? TotalAmount { get; set; }
    public string Currency { get; set; } = "INR";
    public BillingFrequency BillingFrequency { get; set; } = BillingFrequency.OneTime;
    public decimal? HourlyRate { get; set; }
    public decimal? RetainerAmount { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public string? Terms { get; set; }
    public bool IsApproved { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }

    // Navigation
    public Engagement Engagement { get; set; } = null!;
}
