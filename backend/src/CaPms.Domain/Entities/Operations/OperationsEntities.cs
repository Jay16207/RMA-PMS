using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Operations;

public class Timesheet : FirmScopedEntity
{
    public Guid EmployeeUserId { get; set; }
    public DateTime WeekStartDate { get; set; }
    public DateTime WeekEndDate { get; set; }
    public TimesheetStatus Status { get; set; } = TimesheetStatus.Draft;
    public decimal TotalHours { get; set; }
    public decimal BillableHours { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? ReviewerId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewRemarks { get; set; }

    public Auth.ApplicationUser EmployeeUser { get; set; } = null!;
    public Auth.ApplicationUser? Reviewer { get; set; }
    public ICollection<TimesheetEntry> Entries { get; set; } = new List<TimesheetEntry>();
}

public class TimesheetEntry : BaseEntity
{
    public Guid TimesheetId { get; set; }
    public Guid ClientId { get; set; }
    public Guid? TaskId { get; set; }
    public DateTime WorkDate { get; set; }
    public decimal Hours { get; set; }
    public bool IsBillable { get; set; } = true;
    public string? Description { get; set; }

    public Timesheet Timesheet { get; set; } = null!;
    public Client.Client Client { get; set; } = null!;
    public Task.TaskItem? Task { get; set; }
}

public class AppNotification : FirmScopedEntity
{
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; } = NotificationType.SystemAlert;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public string? ActionUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public bool EmailDispatched { get; set; }
    public DateTime? EmailDispatchedAt { get; set; }

    public Auth.ApplicationUser User { get; set; } = null!;
}

public class NotificationRule : FirmScopedEntity
{
    public string EventKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int DaysBeforeDeadline { get; set; } = 3;
    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; }
    public string RecipientRole { get; set; } = "Assignee";
    public bool IsActive { get; set; } = true;
}
