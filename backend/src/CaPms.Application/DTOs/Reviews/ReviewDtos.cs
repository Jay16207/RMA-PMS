namespace CaPms.Application.DTOs.Reviews;

public record ApprovalRecordDto(
    Guid Id,
    Guid ReviewerId,
    string ReviewerName,
    string Decision,
    string Remarks,
    DateTime DecidedAt);

public record ReviewCycleDto(
    Guid Id,
    Guid TaskId,
    string TaskTitle,
    Guid ClientId,
    string ClientName,
    int CycleNumber,
    string Level,
    Guid PreparerId,
    string PreparerName,
    Guid? AssignedReviewerId,
    string? AssignedReviewerName,
    string Status,
    int ChecklistCompletedCount,
    int ChecklistTotalCount,
    DateTime SubmittedAt,
    DateTime? CompletedAt,
    string? SummaryRemarks,
    IReadOnlyList<ApprovalRecordDto> Approvals);

public class SubmitReviewRequestDto
{
    public Guid TaskId { get; set; }
    public string Level { get; set; } = "Reviewer";
    public Guid? AssignedReviewerId { get; set; }
    public string? SummaryRemarks { get; set; }
}

public class DecideReviewRequestDto
{
    public string Decision { get; set; } = "Approved"; // Approved, ReworkRequested, Rejected
    public string Remarks { get; set; } = string.Empty;
}
