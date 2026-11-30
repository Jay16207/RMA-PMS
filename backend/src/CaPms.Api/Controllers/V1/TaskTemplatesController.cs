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
[Route("api/v1/task-templates")]
[Authorize]
public class TaskTemplatesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TaskTemplatesController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Tasks, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<TaskTemplateDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var items = await _db.TaskTemplates
            .Where(t => t.FirmId == user.FirmId)
            .OrderBy(t => t.Name)
            .Select(t => new TaskTemplateDto(t.Id, t.Name, t.Category, t.CompliancePeriod, t.DefaultPriority, t.EstimatedHours, t.ServiceId, t.ChecklistJson, t.IsActive))
            .ToListAsync();
        return Ok(items);
    }

    [HttpPost]
    [RequirePermission(RbacModule.Tasks, RbacAction.Create)]
    [ProducesResponseType(typeof(TaskTemplateDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateTaskTemplateRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var tpl = new TaskTemplate
        {
            FirmId = user.FirmId,
            Name = req.Name,
            Category = req.Category,
            CompliancePeriod = req.CompliancePeriod,
            DefaultPriority = req.DefaultPriority,
            EstimatedHours = req.EstimatedHours,
            ServiceId = req.ServiceId,
            ChecklistJson = req.ChecklistJson,
            CreatedBy = user.Id
        };
        _db.TaskTemplates.Add(tpl);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(List), new TaskTemplateDto(tpl.Id, tpl.Name, tpl.Category, tpl.CompliancePeriod, tpl.DefaultPriority, tpl.EstimatedHours, tpl.ServiceId, tpl.ChecklistJson, tpl.IsActive));
    }
}

[ApiController]
[Route("api/v1/recurring-schedules")]
[Authorize]
public class RecurringSchedulesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITaskService _taskService;

    public RecurringSchedulesController(AppDbContext db, UserManager<ApplicationUser> userManager, ITaskService taskService)
    {
        _db = db;
        _userManager = userManager;
        _taskService = taskService;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Tasks, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<RecurringScheduleDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var items = await _db.RecurringSchedules
            .Include(s => s.Template)
            .Include(s => s.Client)
            .Where(s => s.FirmId == user.FirmId)
            .OrderBy(s => s.NextRunDate)
            .Select(s => new RecurringScheduleDto(
                s.Id, s.Name, s.TemplateId, s.Template != null ? s.Template.Name : null,
                s.ClientId, s.Client.Name, s.Frequency, s.DueDayOfMonth, s.LeadDaysBeforeDue,
                s.NextRunDate, s.LastRunDate, s.DefaultAssigneeId, s.FinancialYear, s.IsActive
            ))
            .ToListAsync();
        return Ok(items);
    }

    [HttpPost]
    [RequirePermission(RbacModule.Tasks, RbacAction.Create)]
    [ProducesResponseType(typeof(RecurringScheduleDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateRecurringScheduleRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var sched = new RecurringSchedule
        {
            FirmId = user.FirmId,
            Name = req.Name,
            TemplateId = req.TemplateId,
            ClientId = req.ClientId,
            EngagementId = req.EngagementId,
            ServiceId = req.ServiceId,
            Frequency = req.Frequency,
            DueDayOfMonth = req.DueDayOfMonth,
            LeadDaysBeforeDue = req.LeadDaysBeforeDue,
            NextRunDate = DateTime.SpecifyKind(req.NextRunDate, DateTimeKind.Utc),
            DefaultAssigneeId = req.DefaultAssigneeId,
            DefaultReviewerId = req.DefaultReviewerId,
            DefaultManagerId = req.DefaultManagerId ?? client.AssignedManagerId,
            DefaultPartnerId = req.DefaultPartnerId ?? client.AssignedPartnerId,
            FinancialYear = req.FinancialYear ?? "2026-27",
            CreatedBy = user.Id
        };
        _db.RecurringSchedules.Add(sched);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(List), new RecurringScheduleDto(
            sched.Id, sched.Name, sched.TemplateId, null, sched.ClientId, client.Name,
            sched.Frequency, sched.DueDayOfMonth, sched.LeadDaysBeforeDue, sched.NextRunDate,
            sched.LastRunDate, sched.DefaultAssigneeId, sched.FinancialYear, sched.IsActive
        ));
    }

    [HttpPost("run")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Create)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RunNow(CancellationToken ct)
    {
        var count = await _taskService.GenerateDueRecurringTasksAsync(ct);
        return Ok(new MessageResponse($"Generated {count} recurring task(s)."));
    }
}
