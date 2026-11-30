namespace CaPms.Domain.Entities.Review;

public class ReviewCycle : FirmScopedEntity
{
    public Guid TaskId { get; set; }
    public Guid ClientId { get; set; }
    public int CycleNumber { get; set; } = 1;
    public string Level { get; set; } = "Reviewer"; // Preparer, Reviewer, Manager, Partner
    public Guid PreparerId { get; set; }
    public Guid? AssignedReviewerId { get; set; }
    public string Status { get; set; } = "PendingReview"; // PendingReview, Approved, ReworkRequested, Rejected
    public int ChecklistCompletedCount { get; set; }
    public int ChecklistTotalCount { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string? SummaryRemarks { get; set; }

    public Task.TaskItem Task { get; set; } = null!;
    public Client.Client Client { get; set; } = null!;
    public Auth.ApplicationUser Preparer { get; set; } = null!;
    public Auth.ApplicationUser? AssignedReviewer { get; set; }
    public ICollection<ApprovalRecord> Approvals { get; set; } = new List<ApprovalRecord>();
}

public class ApprovalRecord : BaseEntity
{
    public Guid ReviewCycleId { get; set; }
    public Guid ReviewerId { get; set; }
    public string Decision { get; set; } = "Approved"; // Approved, ReworkRequested, Rejected
    public string Remarks { get; set; } = string.Empty;
    public DateTime DecidedAt { get; set; } = DateTime.UtcNow;

    public ReviewCycle ReviewCycle { get; set; } = null!;
    public Auth.ApplicationUser Reviewer { get; set; } = null!;
}
