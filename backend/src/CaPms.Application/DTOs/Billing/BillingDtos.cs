using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Billing;

public record FeeArrangementListDto(
    Guid Id,
    Guid EngagementId,
    string EngagementName,
    Guid ClientId,
    string ClientName,
    FeeType FeeType,
    BillingFrequency BillingFrequency,
    decimal? TotalAmount,
    decimal? HourlyRate,
    decimal? RetainerAmount,
    DateTime? EffectiveFrom,
    DateTime? EffectiveTo,
    string? Terms,
    bool IsApproved,
    DateTime? ApprovedAt);

public record InvoiceLineItemDto(
    Guid Id,
    Guid? ServiceId,
    string Description,
    string HsnSacCode,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal GstRatePercent,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal LineTotal);

public record InvoiceListDto(
    Guid Id,
    string InvoiceNumber,
    Guid ClientId,
    string ClientName,
    string? BillToGstin,
    string BillToStateCode,
    bool IsInterState,
    DateTime InvoiceDate,
    DateTime DueDate,
    string FinancialYear,
    InvoiceStatus Status,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal AdvanceAdjustedAmount,
    decimal CreditNoteAdjustedAmount,
    decimal WriteOffAmount,
    decimal BalanceAmount,
    Guid PreparerId,
    string PreparerName,
    Guid? ApproverId,
    string? ApproverName);

public record InvoiceDetailDto(
    Guid Id,
    string InvoiceNumber,
    Guid ClientId,
    string ClientName,
    Guid? EngagementId,
    Guid? TaskId,
    string BillToName,
    string? BillToGstin,
    string? BillToAddress,
    string BillToStateCode,
    string FirmStateCode,
    string PlaceOfSupplyCode,
    bool IsInterState,
    DateTime InvoiceDate,
    DateTime DueDate,
    string FinancialYear,
    InvoiceStatus Status,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal TotalAmount,
    decimal AdvanceAdjustedAmount,
    decimal PaidAmount,
    decimal CreditNoteAdjustedAmount,
    decimal WriteOffAmount,
    decimal BalanceAmount,
    Guid PreparerId,
    string PreparerName,
    Guid? ApproverId,
    string? ApproverName,
    DateTime? ApprovedAt,
    DateTime? IssuedAt,
    string? Notes,
    string? CancellationReason,
    IReadOnlyList<InvoiceLineItemDto> LineItems);

public class CreateInvoiceLineInputDto
{
    public Guid? ServiceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string HsnSacCode { get; set; } = "998231";
    public decimal Quantity { get; set; } = 1m;
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal GstRatePercent { get; set; } = 18m;
}

public class CreateInvoiceRequestDto
{
    public Guid ClientId { get; set; }
    public Guid? EngagementId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? BillingInstructionId { get; set; }
    public string? BillToName { get; set; }
    public string? BillToGstin { get; set; }
    public string? BillToAddress { get; set; }
    public string? PlaceOfSupplyStateCode { get; set; }
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
    public DateTime DueDate { get; set; } = DateTime.UtcNow.AddDays(15);
    public string FinancialYear { get; set; } = "2026-27";
    public decimal AdvanceAdjustedAmount { get; set; }
    public string? Notes { get; set; }
    public bool SubmitForApproval { get; set; }
    public List<CreateInvoiceLineInputDto> LineItems { get; set; } = new();
}

public class WriteOffOrCancelInvoiceRequestDto
{
    public string Reason { get; set; } = string.Empty;
}

public record CreditDebitNoteDto(
    Guid Id,
    string NoteNumber,
    string NoteType,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid ClientId,
    string ClientName,
    DateTime NoteDate,
    string FinancialYear,
    string Reason,
    decimal TaxableAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal TotalAmount,
    InvoiceStatus Status,
    Guid PreparerId,
    string PreparerName,
    Guid? ApproverId,
    string? ApproverName);

public class CreateCreditDebitNoteRequestDto
{
    public string NoteType { get; set; } = "CreditNote";
    public Guid InvoiceId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public decimal TaxableAmount { get; set; }
    public decimal GstRatePercent { get; set; } = 18m;
}

public record ReceiptAllocationDto(
    Guid Id,
    Guid InvoiceId,
    string InvoiceNumber,
    decimal AllocatedAmount,
    DateTime AllocatedAt);

public record ReceiptDto(
    Guid Id,
    string ReceiptNumber,
    Guid ClientId,
    string ClientName,
    DateTime ReceiptDate,
    PaymentMode PaymentMode,
    string? ReferenceNo,
    string? BankName,
    decimal Amount,
    decimal AllocatedAmount,
    decimal UnallocatedAmount,
    bool IsAdvance,
    decimal RefundedAmount,
    string? Notes,
    string RecordedByName,
    IReadOnlyList<ReceiptAllocationDto> Allocations);

public class ReceiptAllocationInputDto
{
    public Guid InvoiceId { get; set; }
    public decimal Amount { get; set; }
}

public class CreateReceiptRequestDto
{
    public Guid ClientId { get; set; }
    public DateTime ReceiptDate { get; set; } = DateTime.UtcNow;
    public PaymentMode PaymentMode { get; set; } = PaymentMode.BankTransfer;
    public string? ReferenceNo { get; set; }
    public string? BankName { get; set; }
    public decimal Amount { get; set; }
    public bool IsAdvance { get; set; }
    public string? Notes { get; set; }
    public List<ReceiptAllocationInputDto> Allocations { get; set; } = new();
}

public class AllocateReceiptRequestDto
{
    public List<ReceiptAllocationInputDto> Allocations { get; set; } = new();
}

public class RefundReceiptRequestDto
{
    public decimal RefundAmount { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public record AgeingBucketSummaryDto(
    string Bucket,
    int InvoiceCount,
    decimal OutstandingAmount);

public record AgeingRowDto(
    Guid InvoiceId,
    string InvoiceNumber,
    Guid ClientId,
    string ClientName,
    DateTime InvoiceDate,
    DateTime DueDate,
    int DaysOverdue,
    string Bucket,
    decimal TotalAmount,
    decimal PaidAndAdjusted,
    decimal OutstandingAmount);

public record AgeingReportDto(
    decimal TotalOutstanding,
    decimal TotalOverdue,
    IReadOnlyList<AgeingBucketSummaryDto> Buckets,
    IReadOnlyList<AgeingRowDto> Rows);

public record FinanceSummaryDto(
    string FinancialYear,
    decimal BillingRaisedTotal,
    decimal RevenueRecognizedTotal,
    decimal CollectionsReceivedTotal,
    decimal TotalOutstanding,
    decimal TotalOverdue,
    decimal UnallocatedReceiptsTotal,
    decimal ClientAdvancesTotal,
    decimal CreditNotesTotal,
    decimal WriteOffsTotal,
    int IssuedInvoiceCount,
    int PendingApprovalCount,
    IReadOnlyList<MonthlyBillingTrendPoint> MonthlyTrend);

public record MonthlyBillingTrendPoint(
    string MonthLabel,
    decimal BillingRaised,
    decimal RevenueRecognized,
    decimal CollectionsReceived);
