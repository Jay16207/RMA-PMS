using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Task;

public class TaskTemplate : FirmScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? CompliancePeriod { get; set; }
    public TaskPriority DefaultPriority { get; set; } = TaskPriority.Medium;
    public decimal EstimatedHours { get; set; } = 2m;
    public Guid? ServiceId { get; set; }
    public string? ChecklistJson { get; set; } // JSON array of { itemText, isRequired }
    public bool IsActive { get; set; } = true;
}

public class TaskItem : FirmScopedEntity
{
    public Guid? TemplateId { get; set; }
    public Guid ClientId { get; set; }
    public Guid? EngagementId { get; set; }
    public Guid? ServiceId { get; set; }
    public Guid? RecurringScheduleId { get; set; }
    public string? TaskCode { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? FinancialYear { get; set; }
    public string? CompliancePeriod { get; set; }
    public TaskStatusEnum Status { get; set; } = TaskStatusEnum.NotStarted;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public DateTime? DueDate { get; set; }
    public DateTime? StatutoryDueDate { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public decimal EstimatedHours { get; set; }
    public decimal ActualHours { get; set; }

    public Guid? AssigneeId { get; set; }
    public Guid? ReviewerId { get; set; }
    public Guid? ManagerId { get; set; }
    public Guid? PartnerId { get; set; }

    public string? ClientFollowUpStatus { get; set; }
    public DateTime? NextFollowUpDate { get; set; }
    public string? FilingAckNumber { get; set; }
    public DateTime? FilingDate { get; set; }
    public string? FilingPortalReference { get; set; }
    public bool IsEscalated { get; set; }

    // Navigation
    public Client.Client Client { get; set; } = null!;
    public Engagement.Engagement? Engagement { get; set; }
    public Firm.ServiceMaster? Service { get; set; }
    public Auth.ApplicationUser? Assignee { get; set; }
    public Auth.ApplicationUser? Reviewer { get; set; }
    public Auth.ApplicationUser? Manager { get; set; }
    public Auth.ApplicationUser? Partner { get; set; }
    public ICollection<Subtask> Subtasks { get; set; } = new List<Subtask>();
    public ICollection<TaskChecklist> Checklists { get; set; } = new List<TaskChecklist>();
    public ICollection<TaskComment> Comments { get; set; } = new List<TaskComment>();
    public ICollection<TaskStatusHistory> StatusHistory { get; set; } = new List<TaskStatusHistory>();
    public ICollection<TaskDependency> Dependencies { get; set; } = new List<TaskDependency>();
    public ICollection<TaskDependency> Dependents { get; set; } = new List<TaskDependency>();
}

public class Subtask : BaseEntity
{
    public Guid TaskId { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public Guid? AssigneeId { get; set; }
    public DateTime? DueDate { get; set; }
    public int SortOrder { get; set; }

    public TaskItem Task { get; set; } = null!;
    public Auth.ApplicationUser? Assignee { get; set; }
}

public class TaskDependency : BaseEntity
{
    public Guid TaskId { get; set; }
    public Guid DependsOnTaskId { get; set; }
    public string DependencyType { get; set; } = "FinishToStart";

    public TaskItem Task { get; set; } = null!;
    public TaskItem DependsOnTask { get; set; } = null!;
}

public class TaskChecklist : BaseEntity
{
    public Guid TaskId { get; set; }
    public string ItemText { get; set; } = string.Empty;
    public bool IsRequired { get; set; }
    public bool IsCompleted { get; set; }
    public Guid? CompletedBy { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int SortOrder { get; set; }

    public TaskItem Task { get; set; } = null!;
}

public class TaskComment : BaseEntity
{
    public Guid TaskId { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
    public bool IsInternalRemark { get; set; } = true;

    public TaskItem Task { get; set; } = null!;
    public Auth.ApplicationUser Author { get; set; } = null!;
}

public class TaskStatusHistory : BaseEntity
{
    public Guid TaskId { get; set; }
    public TaskStatusEnum? FromStatus { get; set; }
    public TaskStatusEnum ToStatus { get; set; }
    public Guid ChangedById { get; set; }
    public string? Remarks { get; set; }
    public bool IsReopen { get; set; }

    public TaskItem Task { get; set; } = null!;
    public Auth.ApplicationUser ChangedBy { get; set; } = null!;
}

public class RecurringSchedule : FirmScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public Guid? TemplateId { get; set; }
    public Guid ClientId { get; set; }
    public Guid? EngagementId { get; set; }
    public Guid? ServiceId { get; set; }
    public string Frequency { get; set; } = "Monthly"; // Monthly, Quarterly, Annually
    public int DueDayOfMonth { get; set; } = 20;
    public int LeadDaysBeforeDue { get; set; } = 15;
    public DateTime NextRunDate { get; set; }
    public DateTime? LastRunDate { get; set; }
    public Guid? DefaultAssigneeId { get; set; }
    public Guid? DefaultReviewerId { get; set; }
    public Guid? DefaultManagerId { get; set; }
    public Guid? DefaultPartnerId { get; set; }
    public string? FinancialYear { get; set; }
    public bool IsActive { get; set; } = true;

    public TaskTemplate? Template { get; set; }
    public Client.Client Client { get; set; } = null!;
}
