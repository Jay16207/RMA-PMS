namespace CaPms.Domain.Entities.Desk;

public class BillingInstruction : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public Guid? TaskId { get; set; }
    public string BillToName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal FeeAmount { get; set; }
    public decimal GstRatePercent { get; set; } = 18m;
    public bool IsInterState { get; set; }
    public decimal TotalWithTax { get; set; }
    public Guid? DelegatedToUserId { get; set; }
    public string Status { get; set; } = "QueuedForBilling"; // QueuedForBilling, Delegated, DraftIssued

    public Client.Client Client { get; set; } = null!;
    public Auth.ApplicationUser? DelegatedToUser { get; set; }
}

public class CollectionFollowUpItem : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public string AgeingBucket { get; set; } = "31-60"; // 0-30, 31-60, 61-90, >90
    public string? LastRemark { get; set; }
    public DateTime? NextFollowUpDate { get; set; }
    public bool IsSettled { get; set; }

    public Client.Client Client { get; set; } = null!;
}
