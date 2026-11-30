using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Compliance;

public record ComplianceRuleDto(
    Guid Id,
    string Code,
    string Title,
    ComplianceType ComplianceType,
    BillingFrequency Frequency,
    int BaseDueDay,
    int? BaseDueMonth,
    TaskPriority DefaultPriority,
    string? ActSection,
    string? Description,
    bool IsActive,
    IReadOnlyList<ComplianceRevisionDto> Revisions);

public record ComplianceRevisionDto(
    Guid Id,
    string FinancialYear,
    string CompliancePeriod,
    DateTime OriginalDueDate,
    DateTime RevisedDueDate,
    string CircularReference,
    DateTime? CircularDate,
    string? Reason,
    DateTime CreatedAt);

public class CreateComplianceRuleRequestDto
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
}

public class ExtendDueDateRequestDto
{
    public string FinancialYear { get; set; } = "2026-27";
    public string CompliancePeriod { get; set; } = string.Empty;
    public DateTime OriginalDueDate { get; set; }
    public DateTime RevisedDueDate { get; set; }
    public string CircularReference { get; set; } = string.Empty;
    public DateTime? CircularDate { get; set; }
    public string? Reason { get; set; }
    public bool PropagateToOpenFilingsAndTasks { get; set; } = true;
}

public record ClientApplicabilityDto(
    Guid ClientId,
    string ClientName,
    Guid ComplianceRuleId,
    string RuleCode,
    string RuleTitle,
    bool IsApplicable,
    string? ExclusionReason);

public class SetClientApplicabilityRequestDto
{
    public Guid ClientId { get; set; }
    public Guid ComplianceRuleId { get; set; }
    public bool IsApplicable { get; set; }
    public string? ExclusionReason { get; set; }
}

public record FilingRecordDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid ComplianceRuleId,
    string RuleCode,
    string RuleTitle,
    ComplianceType ComplianceType,
    string FinancialYear,
    string CompliancePeriod,
    DateTime DueDate,
    string Status,
    string? AcknowledgementNo,
    string? ChallanNo,
    DateTime? FiledDate,
    decimal TaxPaidAmount,
    decimal LateFeeAmount,
    string? Remarks,
    Guid? TaskId);

public class CreateFilingRecordRequestDto
{
    public Guid ClientId { get; set; }
    public Guid ComplianceRuleId { get; set; }
    public string FinancialYear { get; set; } = "2026-27";
    public string CompliancePeriod { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public Guid? TaskId { get; set; }
}

public class RecordFilingAcknowledgementRequestDto
{
    public string Status { get; set; } = "Filed";
    public string AcknowledgementNo { get; set; } = string.Empty;
    public string? ChallanNo { get; set; }
    public DateTime FiledDate { get; set; } = DateTime.UtcNow;
    public decimal TaxPaidAmount { get; set; }
    public decimal LateFeeAmount { get; set; }
    public string? Remarks { get; set; }
}
