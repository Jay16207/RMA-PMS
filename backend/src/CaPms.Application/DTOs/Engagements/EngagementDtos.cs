using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Engagements;

public record FeeArrangementDto(
    Guid Id,
    Guid EngagementId,
    FeeType FeeType,
    decimal? TotalAmount,
    string Currency,
    BillingFrequency BillingFrequency,
    decimal? HourlyRate,
    decimal? RetainerAmount,
    DateTime? EffectiveFrom,
    DateTime? EffectiveTo,
    string? Terms,
    bool IsApproved,
    Guid? ApprovedBy,
    DateTime? ApprovedAt,
    Guid? CreatedBy
);

public record EngagementDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    string? EngagementCode,
    string Name,
    EngagementType EngagementType,
    string? FinancialYear,
    string? AssessmentYear,
    DateTime? PeriodStart,
    DateTime? PeriodEnd,
    EngagementStatus Status,
    Guid? PartnerId,
    string? PartnerName,
    Guid? ManagerId,
    string? ManagerName,
    Guid? ServiceId,
    string? ServiceName,
    IReadOnlyList<FeeArrangementDto> FeeArrangements
);

public record CreateEngagementRequestDto
{
    public required Guid ClientId { get; init; }
    public string? EngagementCode { get; init; }
    public required string Name { get; init; }
    public required EngagementType EngagementType { get; init; }
    public string? FinancialYear { get; init; }
    public string? AssessmentYear { get; init; }
    public DateTime? PeriodStart { get; init; }
    public DateTime? PeriodEnd { get; init; }
    public Guid? PartnerId { get; init; }
    public Guid? ManagerId { get; init; }
    public Guid? ServiceId { get; init; }
}

public record UpdateEngagementRequestDto
{
    public string? Name { get; init; }
    public EngagementStatus? Status { get; init; }
    public Guid? PartnerId { get; init; }
    public Guid? ManagerId { get; init; }
    public Guid? ServiceId { get; init; }
    public DateTime? PeriodStart { get; init; }
    public DateTime? PeriodEnd { get; init; }
}

public record CreateFeeArrangementRequestDto
{
    public required FeeType FeeType { get; init; }
    public decimal? TotalAmount { get; init; }
    public BillingFrequency BillingFrequency { get; init; } = BillingFrequency.OneTime;
    public decimal? HourlyRate { get; init; }
    public decimal? RetainerAmount { get; init; }
    public DateTime? EffectiveFrom { get; init; }
    public DateTime? EffectiveTo { get; init; }
    public string? Terms { get; init; }
}
