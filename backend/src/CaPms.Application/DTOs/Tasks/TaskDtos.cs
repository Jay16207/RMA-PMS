using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Tasks;

public record SubtaskDto(Guid Id, Guid TaskId, string Title, bool IsCompleted, Guid? AssigneeId, string? AssigneeName, DateTime? DueDate, int SortOrder);
public record TaskChecklistDto(Guid Id, Guid TaskId, string ItemText, bool IsRequired, bool IsCompleted, Guid? CompletedBy, DateTime? CompletedAt, int SortOrder);
public record TaskDependencyDto(Guid Id, Guid TaskId, Guid DependsOnTaskId, string DependsOnTaskTitle, TaskStatusEnum DependsOnStatus, string DependencyType);
public record TaskCommentDto(Guid Id, Guid TaskId, Guid AuthorId, string AuthorName, string Body, bool IsInternalRemark, DateTime CreatedAt);
public record TaskStatusHistoryDto(Guid Id, Guid TaskId, TaskStatusEnum? FromStatus, TaskStatusEnum ToStatus, Guid ChangedById, string ChangedByName, string? Remarks, bool IsReopen, DateTime CreatedAt);

public record TaskListItemDto(
    Guid Id,
    string? TaskCode,
    string Title,
    Guid ClientId,
    string ClientName,
    Guid? EngagementId,
    string? FinancialYear,
    string? CompliancePeriod,
    TaskStatusEnum Status,
    TaskPriority Priority,
    DateTime? DueDate,
    DateTime? StatutoryDueDate,
    decimal EstimatedHours,
    decimal ActualHours,
    Guid? AssigneeId,
    string? AssigneeName,
    Guid? ReviewerId,
    string? ReviewerName,
    Guid? ManagerId,
    string? ManagerName,
    Guid? PartnerId,
    string? PartnerName,
    bool IsEscalated,
    bool IsBlocked,
    Guid? CreatedBy,
    DateTime CreatedAt
);

public record TaskDetailDto(
    Guid Id,
    string? TaskCode,
    string Title,
    string? Description,
    Guid ClientId,
    string ClientName,
    Guid? EngagementId,
    string? EngagementName,
    Guid? ServiceId,
    string? ServiceName,
    string? FinancialYear,
    string? CompliancePeriod,
    TaskStatusEnum Status,
    TaskPriority Priority,
    DateTime? DueDate,
    DateTime? StatutoryDueDate,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    decimal EstimatedHours,
    decimal ActualHours,
    Guid? AssigneeId,
    string? AssigneeName,
    Guid? ReviewerId,
    string? ReviewerName,
    Guid? ManagerId,
    string? ManagerName,
    Guid? PartnerId,
    string? PartnerName,
    string? ClientFollowUpStatus,
    DateTime? NextFollowUpDate,
    string? FilingAckNumber,
    DateTime? FilingDate,
    string? FilingPortalReference,
    bool IsEscalated,
    Guid? CreatedBy,
    DateTime CreatedAt,
    IReadOnlyList<SubtaskDto> Subtasks,
    IReadOnlyList<TaskChecklistDto> Checklists,
    IReadOnlyList<TaskDependencyDto> Dependencies,
    IReadOnlyList<TaskCommentDto> Comments,
    IReadOnlyList<TaskStatusHistoryDto> StatusHistory
);

public record CreateTaskRequestDto
{
    public Guid? TemplateId { get; init; }
    public required Guid ClientId { get; init; }
    public Guid? EngagementId { get; init; }
    public Guid? ServiceId { get; init; }
    public required string Title { get; init; }
    public string? Description { get; init; }
    public string? FinancialYear { get; init; }
    public string? CompliancePeriod { get; init; }
    public TaskPriority Priority { get; init; } = TaskPriority.Medium;
    public DateTime? DueDate { get; init; }
    public DateTime? StatutoryDueDate { get; init; }
    public decimal EstimatedHours { get; init; } = 2m;
    public Guid? AssigneeId { get; init; }
    public Guid? ReviewerId { get; init; }
    public Guid? ManagerId { get; init; }
    public Guid? PartnerId { get; init; }
}

public record UpdateTaskRequestDto
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public TaskPriority? Priority { get; init; }
    public string? CompliancePeriod { get; init; }
    public decimal? EstimatedHours { get; init; }
    public decimal? ActualHours { get; init; }
    public Guid? AssigneeId { get; init; }
    public Guid? ReviewerId { get; init; }
    public Guid? ManagerId { get; init; }
    public Guid? PartnerId { get; init; }
    public string? ClientFollowUpStatus { get; init; }
    public DateTime? NextFollowUpDate { get; init; }
    public string? FilingAckNumber { get; init; }
    public DateTime? FilingDate { get; init; }
    public string? FilingPortalReference { get; init; }
}

public record TransitionTaskStatusRequestDto
{
    public required TaskStatusEnum NewStatus { get; init; }
    public string? Remarks { get; init; }
}

public record ReopenTaskRequestDto
{
    public required string Reason { get; init; }
    public TaskStatusEnum TargetStatus { get; init; } = TaskStatusEnum.InProgress;
}

public record UpdateTaskDeadlineRequestDto
{
    public required DateTime DueDate { get; init; }
    public string? Reason { get; init; }
}

public record BulkAssignTasksRequestDto
{
    public required Guid[] TaskIds { get; init; }
    public Guid? AssigneeId { get; init; }
    public Guid? ReviewerId { get; init; }
    public Guid? ManagerId { get; init; }
}

public record CreateSubtaskRequestDto { public required string Title { get; init; } public Guid? AssigneeId { get; init; } public DateTime? DueDate { get; init; } }
public record ToggleChecklistRequestDto { public bool IsCompleted { get; init; } }
public record AddChecklistItemRequestDto { public required string ItemText { get; init; } public bool IsRequired { get; init; } }
public record AddDependencyRequestDto { public required Guid DependsOnTaskId { get; init; } public string DependencyType { get; init; } = "FinishToStart"; }
public record AddTaskCommentRequestDto { public required string Body { get; init; } public bool IsInternalRemark { get; init; } = true; }

public record TaskTemplateDto(Guid Id, string Name, string? Category, string? CompliancePeriod, TaskPriority DefaultPriority, decimal EstimatedHours, Guid? ServiceId, string? ChecklistJson, bool IsActive);
public record CreateTaskTemplateRequestDto
{
    public required string Name { get; init; }
    public string? Category { get; init; }
    public string? CompliancePeriod { get; init; }
    public TaskPriority DefaultPriority { get; init; } = TaskPriority.Medium;
    public decimal EstimatedHours { get; init; } = 2m;
    public Guid? ServiceId { get; init; }
    public string? ChecklistJson { get; init; }
}

public record RecurringScheduleDto(
    Guid Id, string Name, Guid? TemplateId, string? TemplateName, Guid ClientId, string ClientName,
    string Frequency, int DueDayOfMonth, int LeadDaysBeforeDue, DateTime NextRunDate, DateTime? LastRunDate,
    Guid? DefaultAssigneeId, string? FinancialYear, bool IsActive
);

public record CreateRecurringScheduleRequestDto
{
    public required string Name { get; init; }
    public Guid? TemplateId { get; init; }
    public required Guid ClientId { get; init; }
    public Guid? EngagementId { get; init; }
    public Guid? ServiceId { get; init; }
    public string Frequency { get; init; } = "Monthly";
    public int DueDayOfMonth { get; init; } = 20;
    public int LeadDaysBeforeDue { get; init; } = 15;
    public DateTime NextRunDate { get; init; }
    public Guid? DefaultAssigneeId { get; init; }
    public Guid? DefaultReviewerId { get; init; }
    public Guid? DefaultManagerId { get; init; }
    public Guid? DefaultPartnerId { get; init; }
    public string? FinancialYear { get; init; }
}

public record TaskImportRowErrorDto(int RowNumber, string? Title, string Error);
public record TaskImportResultDto(int TotalRows, int ImportedCount, int ErrorCount, IReadOnlyList<TaskImportRowErrorDto> Errors);

public record EmployeeDashboardDto(
    int MyOpenTasks,
    int DueTodayCount,
    int OverdueCount,
    int AwaitingClientInfoCount,
    int AwaitingReviewCount,
    int ReworkRequiredCount,
    IReadOnlyList<TaskListItemDto> TodayPriorities,
    IReadOnlyList<TaskListItemDto> UpcomingDeadlines,
    IReadOnlyList<TaskListItemDto> ReworkQueue
);
