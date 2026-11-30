namespace CaPms.Application.DTOs.Desk;

public record BillingInstructionDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid? TaskId,
    string BillToName,
    string Description,
    decimal FeeAmount,
    decimal GstRatePercent,
    bool IsInterState,
    decimal TotalWithTax,
    Guid? DelegatedToUserId,
    string? DelegatedToName,
    string Status,
    DateTime CreatedAt
);

public record CreateBillingInstructionRequestDto
{
    public required Guid ClientId { get; init; }
    public Guid? TaskId { get; init; }
    public required string BillToName { get; init; }
    public required string Description { get; init; }
    public required decimal FeeAmount { get; init; }
    public decimal GstRatePercent { get; init; } = 18m;
    public bool IsInterState { get; init; }
    public Guid? DelegatedToUserId { get; init; }
}

public record CollectionRadarItemDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    string? ClientCode,
    string? PrimaryContactEmail,
    string InvoiceNumber,
    DateTime InvoiceDate,
    DateTime DueDate,
    int DaysOverdue,
    decimal TotalAmount,
    decimal OutstandingAmount,
    string AgeingBucket,
    string? LastRemark,
    DateTime? NextFollowUpDate
);

public record LogCollectionFollowUpRequestDto
{
    public required string Remark { get; init; }
    public DateTime? NextFollowUpDate { get; init; }
}

public record ExportCollectionRadarRequestDto
{
    public required Guid[] ItemIds { get; init; }
}
