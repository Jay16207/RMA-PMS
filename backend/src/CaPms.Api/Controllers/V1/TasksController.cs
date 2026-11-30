using System.Text.Json;
using CaPms.Api.Filters;
using CaPms.Application.DTOs.Common;
using CaPms.Application.DTOs.Tasks;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Task;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/tasks")]
[Authorize]
public class TasksController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRbacService _rbacService;
    private readonly ITaskService _taskService;

    public TasksController(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        IRbacService rbacService,
        ITaskService taskService)
    {
        _db = db;
        _userManager = userManager;
        _rbacService = rbacService;
        _taskService = taskService;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Tasks, RbacAction.View)]
    [ProducesResponseType(typeof(PagedResult<TaskListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? view = null, // My, Team, Client, Partner, Manager, Overdue, Upcoming, Blocked, AwaitingReview, Completed, Kanban, Calendar, Table
        [FromQuery] Guid? clientId = null,
        [FromQuery] Guid? serviceId = null,
        [FromQuery] string? financialYear = null,
        [FromQuery] string? compliancePeriod = null,
        [FromQuery] Guid? assigneeId = null,
        [FromQuery] Guid? reviewerId = null,
        [FromQuery] Guid? managerId = null,
        [FromQuery] Guid? partnerId = null,
        [FromQuery] TaskPriority? priority = null,
        [FromQuery] TaskStatusEnum? status = null,
        [FromQuery] DateTime? dueFrom = null,
        [FromQuery] DateTime? dueTo = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = "dueDate",
        [FromQuery] bool sortDesc = false)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var query = _db.Tasks
            .Include(t => t.Client)
            .Include(t => t.Assignee)
            .Include(t => t.Reviewer)
            .Include(t => t.Manager)
            .Include(t => t.Partner)
            .Include(t => t.Dependencies).ThenInclude(d => d.DependsOnTask)
            .Where(t => t.FirmId == user.FirmId);

        // Layer 2: Client/Team scope isolation
        var scopedClients = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        if (scopedClients != null)
        {
            query = query.Where(t =>
                scopedClients.Contains(t.ClientId) ||
                t.AssigneeId == user.Id ||
                t.ReviewerId == user.Id);
        }

        var today = DateTime.UtcNow.Date;
        switch (view?.Trim().ToLowerInvariant())
        {
            case "my":
                query = query.Where(t => t.AssigneeId == user.Id);
                break;
            case "overdue":
                query = query.Where(t => t.DueDate.HasValue && t.DueDate.Value < today &&
                    t.Status != TaskStatusEnum.Completed && t.Status != TaskStatusEnum.Cancelled && t.Status != TaskStatusEnum.FiledDelivered);
                break;
            case "upcoming":
                var next7 = today.AddDays(7);
                query = query.Where(t => t.DueDate.HasValue && t.DueDate.Value >= today && t.DueDate.Value <= next7 &&
                    t.Status != TaskStatusEnum.Completed && t.Status != TaskStatusEnum.Cancelled);
                break;
            case "blocked":
                query = query.Where(t => t.Status == TaskStatusEnum.AwaitingClientInfo ||
                    t.Status == TaskStatusEnum.AwaitingInternalInfo ||
                    t.Status == TaskStatusEnum.OnHold ||
                    t.Dependencies.Any(d => d.DependsOnTask.Status != TaskStatusEnum.Completed && d.DependsOnTask.Status != TaskStatusEnum.FiledDelivered));
                break;
            case "awaitingreview":
                query = query.Where(t => t.Status == TaskStatusEnum.UnderReview);
                break;
            case "completed":
                query = query.Where(t => t.Status == TaskStatusEnum.Completed || t.Status == TaskStatusEnum.FiledDelivered);
                break;
            case "partner":
                if (!partnerId.HasValue) query = query.Where(t => t.PartnerId == user.Id || t.PartnerId != null);
                break;
            case "manager":
                if (!managerId.HasValue) query = query.Where(t => t.ManagerId == user.Id || t.ManagerId != null);
                break;
        }

        if (clientId.HasValue) query = query.Where(t => t.ClientId == clientId.Value);
        if (serviceId.HasValue) query = query.Where(t => t.ServiceId == serviceId.Value);
        if (!string.IsNullOrWhiteSpace(financialYear)) query = query.Where(t => t.FinancialYear == financialYear);
        if (!string.IsNullOrWhiteSpace(compliancePeriod)) query = query.Where(t => t.CompliancePeriod == compliancePeriod);
        if (assigneeId.HasValue) query = query.Where(t => t.AssigneeId == assigneeId.Value);
        if (reviewerId.HasValue) query = query.Where(t => t.ReviewerId == reviewerId.Value);
        if (managerId.HasValue) query = query.Where(t => t.ManagerId == managerId.Value);
        if (partnerId.HasValue) query = query.Where(t => t.PartnerId == partnerId.Value);
        if (priority.HasValue) query = query.Where(t => t.Priority == priority.Value);
        if (status.HasValue) query = query.Where(t => t.Status == status.Value);
        if (dueFrom.HasValue) query = query.Where(t => t.DueDate >= DateTime.SpecifyKind(dueFrom.Value, DateTimeKind.Utc));
        if (dueTo.HasValue) query = query.Where(t => t.DueDate <= DateTime.SpecifyKind(dueTo.Value, DateTimeKind.Utc));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t =>
                t.Title.ToLower().Contains(term) ||
                (t.TaskCode != null && t.TaskCode.ToLower().Contains(term)) ||
                t.Client.Name.ToLower().Contains(term));
        }

        query = (sortBy?.ToLowerInvariant(), sortDesc) switch
        {
            ("priority", true) => query.OrderByDescending(t => t.Priority),
            ("priority", false) => query.OrderBy(t => t.Priority),
            ("title", true) => query.OrderByDescending(t => t.Title),
            ("title", false) => query.OrderBy(t => t.Title),
            ("duedate", true) => query.OrderByDescending(t => t.DueDate),
            _ => query.OrderBy(t => t.DueDate ?? DateTime.MaxValue)
        };

        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return Ok(new PagedResult<TaskListItemDto>(items.Select(MapListItem).ToList(), total, page, pageSize));
    }

    [HttpGet("dashboard/employee")]
    [RequirePermission(RbacModule.Tasks, RbacAction.View)]
    [ProducesResponseType(typeof(EmployeeDashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> EmployeeDashboard()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var today = DateTime.UtcNow.Date;
        var next7 = today.AddDays(7);

        var myTasks = await _db.Tasks
            .Include(t => t.Client)
            .Include(t => t.Assignee)
            .Include(t => t.Dependencies).ThenInclude(d => d.DependsOnTask)
            .Where(t => t.FirmId == user.FirmId && (t.AssigneeId == user.Id || t.ReviewerId == user.Id))
            .ToListAsync();

        var open = myTasks.Where(t => t.Status != TaskStatusEnum.Completed && t.Status != TaskStatusEnum.Cancelled && t.Status != TaskStatusEnum.FiledDelivered).ToList();
        var dueToday = open.Where(t => t.DueDate.HasValue && t.DueDate.Value.Date == today).ToList();
        var overdue = open.Where(t => t.DueDate.HasValue && t.DueDate.Value.Date < today).ToList();
        var awaitingClient = open.Where(t => t.Status == TaskStatusEnum.AwaitingClientInfo).ToList();
        var awaitingReview = myTasks.Where(t => t.Status == TaskStatusEnum.UnderReview && t.ReviewerId == user.Id).ToList();
        var rework = open.Where(t => t.Status == TaskStatusEnum.ReworkRequired && t.AssigneeId == user.Id).ToList();
        var upcoming = open.Where(t => t.DueDate.HasValue && t.DueDate.Value.Date >= today && t.DueDate.Value.Date <= next7)
            .OrderBy(t => t.DueDate).Take(10).ToList();

        return Ok(new EmployeeDashboardDto(
            open.Count,
            dueToday.Count,
            overdue.Count,
            awaitingClient.Count,
            awaitingReview.Count,
            rework.Count,
            dueToday.Concat(overdue).DistinctBy(t => t.Id).OrderBy(t => t.DueDate).Take(10).Select(MapListItem).ToList(),
            upcoming.Select(MapListItem).ToList(),
            rework.Select(MapListItem).ToList()
        ));
    }

    [HttpPost]
    [RequirePermission(RbacModule.Tasks, RbacAction.Create)]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateTaskRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, req.ClientId))
            return Forbid();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound(new ProblemDetails { Title = "Client Not Found", Detail = "Client not found.", Status = 404 });

        TaskTemplate? template = null;
        if (req.TemplateId.HasValue)
            template = await _db.TaskTemplates.FirstOrDefaultAsync(t => t.Id == req.TemplateId.Value && t.FirmId == user.FirmId);

        var task = new TaskItem
        {
            FirmId = user.FirmId,
            TemplateId = req.TemplateId,
            ClientId = req.ClientId,
            EngagementId = req.EngagementId,
            ServiceId = req.ServiceId ?? template?.ServiceId,
            Title = req.Title.Trim(),
            Description = req.Description,
            FinancialYear = req.FinancialYear ?? "2026-27",
            CompliancePeriod = req.CompliancePeriod ?? template?.CompliancePeriod,
            Priority = req.Priority,
            Status = TaskStatusEnum.NotStarted,
            DueDate = req.DueDate.HasValue ? DateTime.SpecifyKind(req.DueDate.Value, DateTimeKind.Utc) : null,
            StatutoryDueDate = req.StatutoryDueDate.HasValue ? DateTime.SpecifyKind(req.StatutoryDueDate.Value, DateTimeKind.Utc) : null,
            EstimatedHours = req.EstimatedHours > 0 ? req.EstimatedHours : (template?.EstimatedHours ?? 2m),
            AssigneeId = req.AssigneeId,
            ReviewerId = req.ReviewerId,
            ManagerId = req.ManagerId ?? client.AssignedManagerId,
            PartnerId = req.PartnerId ?? client.AssignedPartnerId,
            CreatedBy = user.Id
        };

        _db.Tasks.Add(task);
        _db.TaskStatusHistory.Add(new TaskStatusHistory
        {
            TaskId = task.Id,
            FromStatus = null,
            ToStatus = TaskStatusEnum.NotStarted,
            ChangedById = user.Id,
            Remarks = "Task created"
        });

        if (!string.IsNullOrWhiteSpace(template?.ChecklistJson))
        {
            try
            {
                var items = JsonSerializer.Deserialize<List<ChecklistSeedItem>>(template.ChecklistJson);
                if (items != null)
                {
                    var order = 1;
                    foreach (var item in items)
                        _db.TaskChecklists.Add(new TaskChecklist { TaskId = task.Id, ItemText = item.ItemText, IsRequired = item.IsRequired, SortOrder = order++ });
                }
            }
            catch { /* ignore malformed template checklist */ }
        }

        await _db.SaveChangesAsync();
        var detail = await LoadDetailAsync(task.Id, user.FirmId);
        return CreatedAtAction(nameof(GetById), new { id = task.Id }, detail);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission(RbacModule.Tasks, RbacAction.View)]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (task == null) return NotFound();

        if (!await CanAccessTaskAsync(user.Id, user.FirmId, task))
            return Forbid();

        return Ok(await LoadDetailAsync(id, user.FirmId));
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTaskRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (task == null) return NotFound();
        if (!await CanAccessTaskAsync(user.Id, user.FirmId, task)) return Forbid();

        task.Title = req.Title ?? task.Title;
        task.Description = req.Description ?? task.Description;
        if (req.Priority.HasValue) task.Priority = req.Priority.Value;
        task.CompliancePeriod = req.CompliancePeriod ?? task.CompliancePeriod;
        if (req.EstimatedHours.HasValue) task.EstimatedHours = req.EstimatedHours.Value;
        if (req.ActualHours.HasValue) task.ActualHours = req.ActualHours.Value;
        task.AssigneeId = req.AssigneeId ?? task.AssigneeId;
        task.ReviewerId = req.ReviewerId ?? task.ReviewerId;
        task.ManagerId = req.ManagerId ?? task.ManagerId;
        task.PartnerId = req.PartnerId ?? task.PartnerId;
        task.ClientFollowUpStatus = req.ClientFollowUpStatus ?? task.ClientFollowUpStatus;
        if (req.NextFollowUpDate.HasValue) task.NextFollowUpDate = DateTime.SpecifyKind(req.NextFollowUpDate.Value, DateTimeKind.Utc);
        task.FilingAckNumber = req.FilingAckNumber ?? task.FilingAckNumber;
        if (req.FilingDate.HasValue) task.FilingDate = DateTime.SpecifyKind(req.FilingDate.Value, DateTimeKind.Utc);
        task.FilingPortalReference = req.FilingPortalReference ?? task.FilingPortalReference;
        task.UpdatedBy = user.Id;

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Task updated"));
    }

    [HttpPut("{id:guid}/status")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TransitionStatus(Guid id, [FromBody] TransitionTaskStatusRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var task = await _db.Tasks
            .Include(t => t.Dependencies).ThenInclude(d => d.DependsOnTask)
            .FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (task == null) return NotFound();
        if (!await CanAccessTaskAsync(user.Id, user.FirmId, task)) return Forbid();

        if (task.Status is TaskStatusEnum.Completed or TaskStatusEnum.Cancelled)
        {
            return StatusCode(409, new ProblemDetails
            {
                Title = "Task Closed",
                Detail = "Closed/Cancelled tasks require authorized Reopen action.",
                Status = 409
            });
        }

        if (req.NewStatus == TaskStatusEnum.Approved)
        {
            if (!await _rbacService.HasPermissionAsync(user.Id, RbacModule.Tasks, RbacAction.Approve))
                return Forbid();
            if (task.AssigneeId == user.Id || task.CreatedBy == user.Id && task.AssigneeId == null)
                return StatusCode(403, new ProblemDetails { Title = "Maker-Checker Violation", Detail = "Preparer cannot approve their own task.", Status = 403 });
        }

        if (req.NewStatus is TaskStatusEnum.Completed or TaskStatusEnum.FiledDelivered)
        {
            var blocking = task.Dependencies.FirstOrDefault(d =>
                d.DependencyType == "FinishToStart" &&
                d.DependsOnTask.Status != TaskStatusEnum.Completed &&
                d.DependsOnTask.Status != TaskStatusEnum.FiledDelivered);
            if (blocking != null)
            {
                return Conflict(new ProblemDetails
                {
                    Title = "Blocked by Dependency",
                    Detail = $"Cannot complete while prerequisite '{blocking.DependsOnTask.Title}' is in status {blocking.DependsOnTask.Status}.",
                    Status = 409
                });
            }
        }

        var prev = task.Status;
        task.Status = req.NewStatus;
        if (req.NewStatus == TaskStatusEnum.InProgress && !task.StartedAt.HasValue)
            task.StartedAt = DateTime.UtcNow;
        if (req.NewStatus == TaskStatusEnum.Completed)
            task.CompletedAt = DateTime.UtcNow;
        task.UpdatedBy = user.Id;

        _db.TaskStatusHistory.Add(new TaskStatusHistory
        {
            TaskId = task.Id,
            FromStatus = prev,
            ToStatus = req.NewStatus,
            ChangedById = user.Id,
            Remarks = req.Remarks
        });

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse($"Task moved from {prev} to {req.NewStatus}"));
    }

    [HttpPost("{id:guid}/reopen")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Reopen)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reopen(Guid id, [FromBody] ReopenTaskRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (task == null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.Reason))
            return BadRequest(new ProblemDetails { Title = "Reason Required", Detail = "Reopening a closed task requires an explicit reason.", Status = 400 });

        var prev = task.Status;
        task.Status = req.TargetStatus;
        task.CompletedAt = null;
        task.UpdatedBy = user.Id;

        _db.TaskStatusHistory.Add(new TaskStatusHistory
        {
            TaskId = task.Id,
            FromStatus = prev,
            ToStatus = req.TargetStatus,
            ChangedById = user.Id,
            Remarks = req.Reason,
            IsReopen = true
        });

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Task reopened with audit history"));
    }

    [HttpPut("{id:guid}/deadline")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateDeadline(Guid id, [FromBody] UpdateTaskDeadlineRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (task == null) return NotFound();

        var oldDue = task.DueDate?.ToString("dd-MMM-yyyy") ?? "None";
        task.DueDate = DateTime.SpecifyKind(req.DueDate, DateTimeKind.Utc);
        task.IsEscalated = false;
        task.UpdatedBy = user.Id;

        _db.TaskStatusHistory.Add(new TaskStatusHistory
        {
            TaskId = task.Id,
            FromStatus = task.Status,
            ToStatus = task.Status,
            ChangedById = user.Id,
            Remarks = $"Deadline updated from {oldDue} to {task.DueDate:dd-MMM-yyyy}. {req.Reason}".Trim()
        });

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Deadline updated"));
    }

    [HttpPost("{id:guid}/clone")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Create)]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Clone(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var source = await _db.Tasks
            .Include(t => t.Checklists)
            .Include(t => t.Subtasks)
            .FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (source == null) return NotFound();

        var clone = new TaskItem
        {
            FirmId = user.FirmId,
            TemplateId = source.TemplateId,
            ClientId = source.ClientId,
            EngagementId = source.EngagementId,
            ServiceId = source.ServiceId,
            Title = $"{source.Title} (Copy)",
            Description = source.Description,
            FinancialYear = source.FinancialYear,
            CompliancePeriod = source.CompliancePeriod,
            Priority = source.Priority,
            Status = TaskStatusEnum.NotStarted,
            DueDate = source.DueDate,
            StatutoryDueDate = source.StatutoryDueDate,
            EstimatedHours = source.EstimatedHours,
            AssigneeId = source.AssigneeId,
            ReviewerId = source.ReviewerId,
            ManagerId = source.ManagerId,
            PartnerId = source.PartnerId,
            CreatedBy = user.Id
        };

        _db.Tasks.Add(clone);
        foreach (var ch in source.Checklists)
            _db.TaskChecklists.Add(new TaskChecklist { TaskId = clone.Id, ItemText = ch.ItemText, IsRequired = ch.IsRequired, SortOrder = ch.SortOrder });
        foreach (var sub in source.Subtasks)
            _db.Subtasks.Add(new Subtask { TaskId = clone.Id, Title = sub.Title, AssigneeId = sub.AssigneeId, SortOrder = sub.SortOrder });

        _db.TaskStatusHistory.Add(new TaskStatusHistory
        {
            TaskId = clone.Id,
            FromStatus = null,
            ToStatus = TaskStatusEnum.NotStarted,
            ChangedById = user.Id,
            Remarks = $"Cloned from task {source.Id}"
        });

        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = clone.Id }, await LoadDetailAsync(clone.Id, user.FirmId));
    }

    [HttpPost("bulk-assign")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Assign)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkAssign([FromBody] BulkAssignTasksRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var tasks = await _db.Tasks
            .Where(t => t.FirmId == user.FirmId && req.TaskIds.Contains(t.Id))
            .ToListAsync();

        foreach (var t in tasks)
        {
            if (req.AssigneeId.HasValue) t.AssigneeId = req.AssigneeId.Value;
            if (req.ReviewerId.HasValue) t.ReviewerId = req.ReviewerId.Value;
            if (req.ManagerId.HasValue) t.ManagerId = req.ManagerId.Value;
            t.UpdatedBy = user.Id;
        }
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse($"Updated assignment for {tasks.Count} tasks"));
    }

    [HttpPost("{id:guid}/subtasks")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(SubtaskDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddSubtask(Guid id, [FromBody] CreateSubtaskRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (task == null) return NotFound();

        var sub = new Subtask
        {
            TaskId = id,
            Title = req.Title,
            AssigneeId = req.AssigneeId,
            DueDate = req.DueDate.HasValue ? DateTime.SpecifyKind(req.DueDate.Value, DateTimeKind.Utc) : null,
            CreatedBy = user.Id
        };
        _db.Subtasks.Add(sub);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id }, new SubtaskDto(sub.Id, sub.TaskId, sub.Title, sub.IsCompleted, sub.AssigneeId, null, sub.DueDate, sub.SortOrder));
    }

    [HttpPut("{id:guid}/subtasks/{subtaskId:guid}/toggle")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ToggleSubtask(Guid id, Guid subtaskId)
    {
        var sub = await _db.Subtasks.FirstOrDefaultAsync(s => s.Id == subtaskId && s.TaskId == id);
        if (sub == null) return NotFound();
        sub.IsCompleted = !sub.IsCompleted;
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Subtask toggled"));
    }

    [HttpPost("{id:guid}/checklists")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(TaskChecklistDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddChecklist(Guid id, [FromBody] AddChecklistItemRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var ch = new TaskChecklist { TaskId = id, ItemText = req.ItemText, IsRequired = req.IsRequired, CreatedBy = user.Id };
        _db.TaskChecklists.Add(ch);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id }, new TaskChecklistDto(ch.Id, ch.TaskId, ch.ItemText, ch.IsRequired, ch.IsCompleted, ch.CompletedBy, ch.CompletedAt, ch.SortOrder));
    }

    [HttpPut("{id:guid}/checklists/{itemId:guid}")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ToggleChecklist(Guid id, Guid itemId, [FromBody] ToggleChecklistRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var ch = await _db.TaskChecklists.FirstOrDefaultAsync(c => c.Id == itemId && c.TaskId == id);
        if (ch == null) return NotFound();
        ch.IsCompleted = req.IsCompleted;
        ch.CompletedBy = req.IsCompleted ? user.Id : null;
        ch.CompletedAt = req.IsCompleted ? DateTime.UtcNow : null;
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Checklist updated"));
    }

    [HttpPost("{id:guid}/dependencies")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(TaskDependencyDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddDependency(Guid id, [FromBody] AddDependencyRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        var depTask = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == req.DependsOnTaskId && t.FirmId == user.FirmId);
        if (task == null || depTask == null) return NotFound();

        if (await _taskService.WouldCreateCycleAsync(id, req.DependsOnTaskId))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Dependency Cycle Detected",
                Detail = "Adding this dependency would create a circular dependency chain.",
                Status = 409
            });
        }

        if (await _db.TaskDependencies.AnyAsync(d => d.TaskId == id && d.DependsOnTaskId == req.DependsOnTaskId))
            return Conflict(new ProblemDetails { Title = "Duplicate Dependency", Detail = "Dependency already exists.", Status = 409 });

        var dep = new TaskDependency { TaskId = id, DependsOnTaskId = req.DependsOnTaskId, DependencyType = req.DependencyType, CreatedBy = user.Id };
        _db.TaskDependencies.Add(dep);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id }, new TaskDependencyDto(dep.Id, dep.TaskId, dep.DependsOnTaskId, depTask.Title, depTask.Status, dep.DependencyType));
    }

    [HttpDelete("{id:guid}/dependencies/{depId:guid}")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RemoveDependency(Guid id, Guid depId)
    {
        var dep = await _db.TaskDependencies.FirstOrDefaultAsync(d => d.Id == depId && d.TaskId == id);
        if (dep == null) return NotFound();
        _db.TaskDependencies.Remove(dep);
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Dependency removed"));
    }

    [HttpPost("{id:guid}/comments")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(TaskCommentDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddComment(Guid id, [FromBody] AddTaskCommentRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (task == null) return NotFound();

        var comment = new TaskComment { TaskId = id, AuthorId = user.Id, Body = req.Body, IsInternalRemark = req.IsInternalRemark, CreatedBy = user.Id };
        _db.TaskComments.Add(comment);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id }, new TaskCommentDto(comment.Id, comment.TaskId, comment.AuthorId, user.FullName, comment.Body, comment.IsInternalRemark, comment.CreatedAt));
    }

    [HttpPost("import")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Create)]
    [ProducesResponseType(typeof(TaskImportResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportExcel(IFormFile file, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        if (file == null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Empty File", Detail = "Upload a valid .xlsx file.", Status = 400 });

        await using var stream = file.OpenReadStream();
        return Ok(await _taskService.ImportTasksAsync(stream, user.FirmId, user.Id, ct));
    }

    [HttpGet("export")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Export)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportExcel(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var scoped = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId, ct);
        var bytes = await _taskService.ExportTasksAsync(user.FirmId, scoped, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"tasks-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    private async Task<bool> CanAccessTaskAsync(Guid userId, Guid firmId, TaskItem task)
    {
        if (task.AssigneeId == userId || task.ReviewerId == userId || task.ManagerId == userId || task.PartnerId == userId)
            return true;
        return await _rbacService.CanAccessClientAsync(userId, firmId, task.ClientId);
    }

    private async Task<TaskDetailDto?> LoadDetailAsync(Guid id, Guid firmId)
    {
        var t = await _db.Tasks
            .Include(x => x.Client)
            .Include(x => x.Engagement)
            .Include(x => x.Service)
            .Include(x => x.Assignee)
            .Include(x => x.Reviewer)
            .Include(x => x.Manager)
            .Include(x => x.Partner)
            .Include(x => x.Subtasks).ThenInclude(s => s.Assignee)
            .Include(x => x.Checklists)
            .Include(x => x.Dependencies).ThenInclude(d => d.DependsOnTask)
            .Include(x => x.Comments).ThenInclude(c => c.Author)
            .Include(x => x.StatusHistory).ThenInclude(h => h.ChangedBy)
            .FirstOrDefaultAsync(x => x.Id == id && x.FirmId == firmId);

        if (t == null) return null;

        return new TaskDetailDto(
            t.Id, t.TaskCode, t.Title, t.Description, t.ClientId, t.Client.Name,
            t.EngagementId, t.Engagement?.Name, t.ServiceId, t.Service?.Name,
            t.FinancialYear, t.CompliancePeriod, t.Status, t.Priority,
            t.DueDate, t.StatutoryDueDate, t.StartedAt, t.CompletedAt,
            t.EstimatedHours, t.ActualHours,
            t.AssigneeId, t.Assignee?.FullName,
            t.ReviewerId, t.Reviewer?.FullName,
            t.ManagerId, t.Manager?.FullName,
            t.PartnerId, t.Partner?.FullName,
            t.ClientFollowUpStatus, t.NextFollowUpDate,
            t.FilingAckNumber, t.FilingDate, t.FilingPortalReference,
            t.IsEscalated, t.CreatedBy, t.CreatedAt,
            t.Subtasks.OrderBy(s => s.SortOrder).Select(s => new SubtaskDto(s.Id, s.TaskId, s.Title, s.IsCompleted, s.AssigneeId, s.Assignee?.FullName, s.DueDate, s.SortOrder)).ToList(),
            t.Checklists.OrderBy(c => c.SortOrder).Select(c => new TaskChecklistDto(c.Id, c.TaskId, c.ItemText, c.IsRequired, c.IsCompleted, c.CompletedBy, c.CompletedAt, c.SortOrder)).ToList(),
            t.Dependencies.Select(d => new TaskDependencyDto(d.Id, d.TaskId, d.DependsOnTaskId, d.DependsOnTask.Title, d.DependsOnTask.Status, d.DependencyType)).ToList(),
            t.Comments.OrderByDescending(c => c.CreatedAt).Select(c => new TaskCommentDto(c.Id, c.TaskId, c.AuthorId, c.Author.FullName, c.Body, c.IsInternalRemark, c.CreatedAt)).ToList(),
            t.StatusHistory.OrderByDescending(h => h.CreatedAt).Select(h => new TaskStatusHistoryDto(h.Id, h.TaskId, h.FromStatus, h.ToStatus, h.ChangedById, h.ChangedBy.FullName, h.Remarks, h.IsReopen, h.CreatedAt)).ToList()
        );
    }

    private static TaskListItemDto MapListItem(TaskItem t) => new(
        t.Id, t.TaskCode, t.Title, t.ClientId, t.Client.Name, t.EngagementId,
        t.FinancialYear, t.CompliancePeriod, t.Status, t.Priority,
        t.DueDate, t.StatutoryDueDate, t.EstimatedHours, t.ActualHours,
        t.AssigneeId, t.Assignee?.FullName, t.ReviewerId, t.Reviewer?.FullName,
        t.ManagerId, t.Manager?.FullName, t.PartnerId, t.Partner?.FullName,
        t.IsEscalated,
        t.Dependencies.Any(d => d.DependsOnTask.Status != TaskStatusEnum.Completed && d.DependsOnTask.Status != TaskStatusEnum.FiledDelivered),
        t.CreatedBy, t.CreatedAt
    );

    private record ChecklistSeedItem(string ItemText, bool IsRequired);
}
