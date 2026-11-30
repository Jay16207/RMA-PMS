using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Billing;

public class InvoiceSeries : FirmScopedEntity
{
    public string FinancialYear { get; set; } = "2026-27";
    public string Prefix { get; set; } = "RMA/26-27/";
    public int NextSequence { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

public class Invoice : FirmScopedEntity
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid ClientId { get; set; }
    public Guid? EngagementId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? BillingInstructionId { get; set; }
    public string BillToName { get; set; } = string.Empty;
    public string? BillToGstin { get; set; }
    public string? BillToAddress { get; set; }
    public string BillToStateCode { get; set; } = "24";
    public string FirmStateCode { get; set; } = "24";
    public string PlaceOfSupplyCode { get; set; } = "24";
    public bool IsInterState { get; set; }
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
    public DateTime DueDate { get; set; } = DateTime.UtcNow.AddDays(15);
    public string FinancialYear { get; set; } = "2026-27";
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AdvanceAdjustedAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal CreditNoteAdjustedAmount { get; set; }
    public decimal WriteOffAmount { get; set; }
    public decimal BalanceAmount { get; set; }

    public Guid PreparerId { get; set; }
    public Guid? ApproverId { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? IssuedAt { get; set; }
    public string? Notes { get; set; }
    public string? CancellationReason { get; set; }

    public Client.Client Client { get; set; } = null!;
    public Engagement.Engagement? Engagement { get; set; }
    public Auth.ApplicationUser Preparer { get; set; } = null!;
    public Auth.ApplicationUser? Approver { get; set; }
    public ICollection<InvoiceLineItem> LineItems { get; set; } = new List<InvoiceLineItem>();
    public ICollection<CreditDebitNote> CreditDebitNotes { get; set; } = new List<CreditDebitNote>();
    public ICollection<ReceiptAllocation> ReceiptAllocations { get; set; } = new List<ReceiptAllocation>();
}

public class InvoiceLineItem : BaseEntity
{
    public Guid InvoiceId { get; set; }
    public Guid? ServiceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string HsnSacCode { get; set; } = "998231";
    public decimal Quantity { get; set; } = 1m;
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal GstRatePercent { get; set; } = 18m;
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal LineTotal { get; set; }

    public Invoice Invoice { get; set; } = null!;
    public Firm.ServiceMaster? Service { get; set; }
}

public class CreditDebitNote : FirmScopedEntity
{
    public string NoteNumber { get; set; } = string.Empty;
    public string NoteType { get; set; } = "CreditNote"; // CreditNote, DebitNote
    public Guid InvoiceId { get; set; }
    public Guid ClientId { get; set; }
    public DateTime NoteDate { get; set; } = DateTime.UtcNow;
    public string FinancialYear { get; set; } = "2026-27";
    public string Reason { get; set; } = string.Empty;
    public decimal TaxableAmount { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.PendingApproval;
    public Guid PreparerId { get; set; }
    public Guid? ApproverId { get; set; }
    public DateTime? ApprovedAt { get; set; }

    public Invoice Invoice { get; set; } = null!;
    public Client.Client Client { get; set; } = null!;
    public Auth.ApplicationUser Preparer { get; set; } = null!;
    public Auth.ApplicationUser? Approver { get; set; }
}

public class Receipt : FirmScopedEntity
{
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid ClientId { get; set; }
    public DateTime ReceiptDate { get; set; } = DateTime.UtcNow;
    public PaymentMode PaymentMode { get; set; } = PaymentMode.BankTransfer;
    public string? ReferenceNo { get; set; }
    public string? BankName { get; set; }
    public decimal Amount { get; set; }
    public decimal AllocatedAmount { get; set; }
    public decimal UnallocatedAmount { get; set; }
    public bool IsAdvance { get; set; }
    public decimal RefundedAmount { get; set; }
    public string? Notes { get; set; }
    public Guid RecordedById { get; set; }

    public Client.Client Client { get; set; } = null!;
    public Auth.ApplicationUser RecordedBy { get; set; } = null!;
    public ICollection<ReceiptAllocation> Allocations { get; set; } = new List<ReceiptAllocation>();
}

public class ReceiptAllocation : BaseEntity
{
    public Guid ReceiptId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal AllocatedAmount { get; set; }
    public DateTime AllocatedAt { get; set; } = DateTime.UtcNow;
    public Guid AllocatedById { get; set; }

    public Receipt Receipt { get; set; } = null!;
    public Invoice Invoice { get; set; } = null!;
    public Auth.ApplicationUser AllocatedBy { get; set; } = null!;
}

public class RevenueRecognition : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public Guid? EngagementId { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? TaskId { get; set; }
    public string FinancialYear { get; set; } = "2026-27";
    public DateTime RecognitionDate { get; set; } = DateTime.UtcNow;
    public decimal Amount { get; set; }
    public string PolicyBasis { get; set; } = "AtIssuance"; // AtIssuance, OnCompletion, Milestone, ProRataTime
    public string? Notes { get; set; }
    public Guid RecordedById { get; set; }

    public Client.Client Client { get; set; } = null!;
    public Invoice? Invoice { get; set; }
}

public class RevenueTarget : FirmScopedEntity
{
    public string FinancialYear { get; set; } = "2026-27";
    public Guid? PartnerId { get; set; }
    public decimal TargetAmount { get; set; }

    public Auth.ApplicationUser? Partner { get; set; }
}
