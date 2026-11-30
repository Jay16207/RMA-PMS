using CaPms.Api.Filters;
using CaPms.Application.DTOs.Operations;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Operations;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/timesheets")]
[Authorize]
public class TimesheetsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TimesheetsController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Timesheets, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<TimesheetDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool mineOnly = false, [FromQuery] TimesheetStatus? status = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var roles = await _userManager.GetRolesAsync(user);
        var canSeeAll = roles.Contains("Partner") || roles.Contains("Manager") || roles.Contains("SuperAdmin") || roles.Contains("ReadOnlyManagement");

        var q = _db.Timesheets
            .Include(t => t.EmployeeUser)
            .Include(t => t.Reviewer)
            .Include(t => t.Entries).ThenInclude(e => e.Client)
            .Include(t => t.Entries).ThenInclude(e => e.Task)
            .Where(t => t.FirmId == user.FirmId);

        if (mineOnly || !canSeeAll) q = q.Where(t => t.EmployeeUserId == user.Id);
        if (status.HasValue) q = q.Where(t => t.Status == status.Value);

        var items = await q.OrderByDescending(t => t.WeekStartDate)
            .Select(t => MapDto(t))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost]
    [RequirePermission(RbacModule.Timesheets, RbacAction.Create)]
    [ProducesResponseType(typeof(TimesheetDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveOrSubmit([FromBody] SaveTimesheetRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var weekStart = DateTime.SpecifyKind(req.WeekStartDate.Date, DateTimeKind.Utc);
        var weekEnd = weekStart.AddDays(6);

        var ts = await _db.Timesheets
            .Include(t => t.Entries)
            .FirstOrDefaultAsync(t => t.EmployeeUserId == user.Id && t.WeekStartDate == weekStart);

        if (ts == null)
        {
            ts = new Timesheet
            {
                FirmId = user.FirmId,
                EmployeeUserId = user.Id,
                WeekStartDate = weekStart,
                WeekEndDate = weekEnd
            };
            _db.Timesheets.Add(ts);
        }
        else
        {
            if (ts.Status == TimesheetStatus.Approved)
                return BadRequest(new ProblemDetails { Title = "Locked Timesheet", Detail = "Approved timesheets cannot be modified.", Status = 400 });
            _db.TimesheetEntries.RemoveRange(ts.Entries);
            ts.Entries.Clear();
        }

        foreach (var e in req.Entries.Where(x => x.Hours > 0))
        {
            ts.Entries.Add(new TimesheetEntry
            {
                ClientId = e.ClientId,
                TaskId = e.TaskId,
                WorkDate = DateTime.SpecifyKind(e.WorkDate.Date, DateTimeKind.Utc),
                Hours = Math.Round(e.Hours, 2),
                IsBillable = e.IsBillable,
                Description = e.Description?.Trim()
            });
        }

        ts.TotalHours = ts.Entries.Sum(x => x.Hours);
        ts.BillableHours = ts.Entries.Where(x => x.IsBillable).Sum(x => x.Hours);
        ts.Status = req.SubmitForApproval ? TimesheetStatus.Submitted : TimesheetStatus.Draft;
        if (req.SubmitForApproval) ts.SubmittedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        var loaded = await _db.Timesheets
            .Include(t => t.EmployeeUser)
            .Include(t => t.Reviewer)
            .Include(t => t.Entries).ThenInclude(e => e.Client)
            .Include(t => t.Entries).ThenInclude(e => e.Task)
            .FirstAsync(t => t.Id == ts.Id);

        return Ok(MapDto(loaded));
    }

    [HttpPost("{id:guid}/review")]
    [RequirePermission(RbacModule.Timesheets, RbacAction.Approve)]
    [ProducesResponseType(typeof(TimesheetDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Review(Guid id, [FromBody] ReviewTimesheetRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var ts = await _db.Timesheets
            .Include(t => t.EmployeeUser)
            .Include(t => t.Reviewer)
            .Include(t => t.Entries).ThenInclude(e => e.Client)
            .Include(t => t.Entries).ThenInclude(e => e.Task)
            .FirstOrDefaultAsync(t => t.Id == id && t.FirmId == user.FirmId);
        if (ts == null) return NotFound();

        if (ts.EmployeeUserId == user.Id)
            return StatusCode(403, new ProblemDetails { Title = "Maker-Checker Violation", Detail = "Employee cannot approve their own timesheet.", Status = 403 });

        ts.Status = req.Approve ? TimesheetStatus.Approved : TimesheetStatus.Rejected;
        ts.ReviewerId = user.Id;
        ts.ReviewedAt = DateTime.UtcNow;
        ts.ReviewRemarks = req.Remarks?.Trim();

        if (req.Approve)
        {
            foreach (var grp in ts.Entries.Where(e => e.TaskId.HasValue).GroupBy(e => e.TaskId!.Value))
            {
                var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == grp.Key);
                if (task != null)
                {
                    var totalApprovedTaskHours = await _db.TimesheetEntries
                        .Where(e => e.TaskId == task.Id && (e.Timesheet.Status == TimesheetStatus.Approved || e.TimesheetId == ts.Id))
                        .SumAsync(e => e.Hours);
                    task.ActualHours = totalApprovedTaskHours;
                }
            }
        }

        await _db.SaveChangesAsync();
        await _db.Entry(ts).Reference(t => t.Reviewer).LoadAsync();
        return Ok(MapDto(ts));
    }

    private static TimesheetDto MapDto(Timesheet t) => new(
        t.Id, t.EmployeeUserId, t.EmployeeUser.FullName, t.WeekStartDate, t.WeekEndDate,
        t.Status, t.TotalHours, t.BillableHours, t.SubmittedAt,
        t.Reviewer?.FullName, t.ReviewedAt, t.ReviewRemarks,
        t.Entries.OrderBy(e => e.WorkDate)
            .Select(e => new TimesheetEntryDto(
                e.Id, e.ClientId, e.Client.Name, e.TaskId, e.Task?.Title,
                e.WorkDate, e.Hours, e.IsBillable, e.Description))
            .ToList());
}
