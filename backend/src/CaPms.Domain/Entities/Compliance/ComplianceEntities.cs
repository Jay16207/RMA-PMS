using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Compliance;

public class ComplianceRule : FirmScopedEntity
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public ComplianceType ComplianceType { get; set; }
    public BillingFrequency Frequency { get; set; } = BillingFrequency.Monthly;
    public int BaseDueDay { get; set; } = 20;
    public int? BaseDueMonth { get; set; }
    public TaskPriority DefaultPriority { get; set; } = TaskPriority.High;
    public string? ActSection { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ComplianceRuleRevision> Revisions { get; set; } = new List<ComplianceRuleRevision>();
    public ICollection<ClientComplianceApplicability> ClientApplicabilities { get; set; } = new List<ClientComplianceApplicability>();
    public ICollection<FilingRecord> FilingRecords { get; set; } = new List<FilingRecord>();
}

public class ComplianceRuleRevision : BaseEntity
{
    public Guid ComplianceRuleId { get; set; }
    public string FinancialYear { get; set; } = "2026-27";
    public string CompliancePeriod { get; set; } = string.Empty;
    public DateTime OriginalDueDate { get; set; }
    public DateTime RevisedDueDate { get; set; }
    public string CircularReference { get; set; } = string.Empty;
    public DateTime? CircularDate { get; set; }
    public string? Reason { get; set; }
    public Guid CreatedByUserId { get; set; }

    public ComplianceRule ComplianceRule { get; set; } = null!;
}

public class ClientComplianceApplicability : BaseEntity
{
    public Guid ClientId { get; set; }
    public Guid ComplianceRuleId { get; set; }
    public bool IsApplicable { get; set; } = true;
    public string? ExclusionReason { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public Guid? UpdatedByUserId { get; set; }

    public Client.Client Client { get; set; } = null!;
    public ComplianceRule ComplianceRule { get; set; } = null!;
}

public class FilingRecord : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public Guid ComplianceRuleId { get; set; }
    public Guid? TaskId { get; set; }
    public string FinancialYear { get; set; } = "2026-27";
    public string CompliancePeriod { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = "Pending"; // Pending, InProgress, Filed, Extended, NotApplicable
    public string? AcknowledgementNo { get; set; }
    public string? ChallanNo { get; set; }
    public DateTime? FiledDate { get; set; }
    public decimal TaxPaidAmount { get; set; }
    public decimal LateFeeAmount { get; set; }
    public Guid? FiledByUserId { get; set; }
    public string? Remarks { get; set; }

    public Client.Client Client { get; set; } = null!;
    public ComplianceRule ComplianceRule { get; set; } = null!;
    public Task.TaskItem? Task { get; set; }
    public Auth.ApplicationUser? FiledByUser { get; set; }
}
