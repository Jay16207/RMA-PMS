using CaPms.Api.Filters;
using CaPms.Application.DTOs.Reviews;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Review;
using CaPms.Domain.Entities.Task;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/reviews")]
[Authorize]
public class ReviewsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRbacService _rbacService;

    public ReviewsController(AppDbContext db, UserManager<ApplicationUser> userManager, IRbacService rbacService)
    {
        _db = db;
        _userManager = userManager;
        _rbacService = rbacService;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Tasks, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<ReviewCycleDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status = null, [FromQuery] string? level = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var scopedClients = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        var q = _db.ReviewCycles
            .Include(r => r.Task)
            .Include(r => r.Client)
            .Include(r => r.Preparer)
            .Include(r => r.AssignedReviewer)
            .Include(r => r.Approvals).ThenInclude(a => a.Reviewer)
            .Where(r => r.FirmId == user.FirmId);

        if (scopedClients != null) q = q.Where(r => scopedClients.Contains(r.ClientId));
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(r => r.Status == status);
        if (!string.IsNullOrWhiteSpace(level)) q = q.Where(r => r.Level == level);

        var items = await q.OrderByDescending(r => r.SubmittedAt)
            .Select(r => new ReviewCycleDto(
                r.Id, r.TaskId, r.Task.Title, r.ClientId, r.Client.Name,
                r.CycleNumber, r.Level, r.PreparerId, r.Preparer.FullName,
                r.AssignedReviewerId, r.AssignedReviewer != null ? r.AssignedReviewer.FullName : null,
                r.Status, r.ChecklistCompletedCount, r.ChecklistTotalCount,
                r.SubmittedAt, r.CompletedAt, r.SummaryRemarks,
                r.Approvals.OrderByDescending(a => a.DecidedAt)
                    .Select(a => new ApprovalRecordDto(a.Id, a.ReviewerId, a.Reviewer.FullName, a.Decision, a.Remarks, a.DecidedAt))
                    .ToList()))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("submit")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Edit)]
    [ProducesResponseType(typeof(ReviewCycleDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitForReview([FromBody] SubmitReviewRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var task = await _db.Tasks
            .Include(t => t.Client)
            .Include(t => t.Checklists)
            .FirstOrDefaultAsync(t => t.Id == req.TaskId && t.FirmId == user.FirmId);
        if (task == null) return NotFound();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, task.ClientId))
            return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = "No client access.", Status = 403 });

        var existingCount = await _db.ReviewCycles.CountAsync(r => r.TaskId == task.Id);
        var prevStatus = task.Status;
        task.Status = TaskStatusEnum.UnderReview;

        var cycle = new ReviewCycle
        {
            FirmId = user.FirmId,
            TaskId = task.Id,
            ClientId = task.ClientId,
            CycleNumber = existingCount + 1,
            Level = string.IsNullOrWhiteSpace(req.Level) ? "Reviewer" : req.Level.Trim(),
            PreparerId = user.Id,
            AssignedReviewerId = req.AssignedReviewerId ?? task.ReviewerId ?? task.PartnerId,
            Status = "PendingReview",
            ChecklistCompletedCount = task.Checklists.Count(c => c.IsCompleted),
            ChecklistTotalCount = task.Checklists.Count,
            SummaryRemarks = req.SummaryRemarks?.Trim()
        };

        _db.ReviewCycles.Add(cycle);
        _db.TaskStatusHistory.Add(new TaskStatusHistory
        {
            TaskId = task.Id,
            FromStatus = prevStatus,
            ToStatus = TaskStatusEnum.UnderReview,
            ChangedById = user.Id,
            Remarks = $"Submitted for {cycle.Level} Review (Cycle #{cycle.CycleNumber})"
        });
        await _db.SaveChangesAsync();

        var reviewerName = cycle.AssignedReviewerId.HasValue
            ? (await _userManager.FindByIdAsync(cycle.AssignedReviewerId.Value.ToString()))?.FullName
            : null;

        return StatusCode(201, new ReviewCycleDto(
            cycle.Id, task.Id, task.Title, task.ClientId, task.Client.Name,
            cycle.CycleNumber, cycle.Level, user.Id, user.FullName,
            cycle.AssignedReviewerId, reviewerName, cycle.Status,
            cycle.ChecklistCompletedCount, cycle.ChecklistTotalCount,
            cycle.SubmittedAt, cycle.CompletedAt, cycle.SummaryRemarks, Array.Empty<ApprovalRecordDto>()));
    }

    [HttpPost("{id:guid}/decide")]
    [RequirePermission(RbacModule.Tasks, RbacAction.Approve)]
    [ProducesResponseType(typeof(ReviewCycleDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Decide(Guid id, [FromBody] DecideReviewRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var cycle = await _db.ReviewCycles
            .Include(r => r.Task)
            .Include(r => r.Client)
            .Include(r => r.Preparer)
            .Include(r => r.AssignedReviewer)
            .Include(r => r.Approvals).ThenInclude(a => a.Reviewer)
            .FirstOrDefaultAsync(r => r.Id == id && r.FirmId == user.FirmId);
        if (cycle == null) return NotFound();

        // STRICT MAKER-CHECKER ENFORCEMENT: Preparer cannot approve their own work
        if (cycle.PreparerId == user.Id)
        {
            return StatusCode(403, new ProblemDetails
            {
                Title = "Maker-Checker Segregation Violation",
                Detail = "Self-approval is forbidden. Another reviewer, manager, or partner must review and sign off.",
                Status = 403
            });
        }

        if (string.IsNullOrWhiteSpace(req.Remarks))
            return BadRequest(new ProblemDetails { Title = "Remarks Required", Detail = "Review decision remarks are mandatory.", Status = 400 });

        var decision = req.Decision is "Approved" or "ReworkRequested" or "Rejected" ? req.Decision : "Approved";
        cycle.Status = decision;
        cycle.CompletedAt = DateTime.UtcNow;

        var approval = new ApprovalRecord
        {
            ReviewCycleId = cycle.Id,
            ReviewerId = user.Id,
            Decision = decision,
            Remarks = req.Remarks.Trim(),
            DecidedAt = DateTime.UtcNow
        };
        _db.ApprovalRecords.Add(approval);

        var prevTaskStatus = cycle.Task.Status;
        cycle.Task.Status = decision == "Approved" ? TaskStatusEnum.Approved : TaskStatusEnum.ReworkRequired;
        _db.TaskStatusHistory.Add(new TaskStatusHistory
        {
            TaskId = cycle.TaskId,
            FromStatus = prevTaskStatus,
            ToStatus = cycle.Task.Status,
            ChangedById = user.Id,
            Remarks = $"Review Cycle #{cycle.CycleNumber} ({decision}): {req.Remarks.Trim()}"
        });

        await _db.SaveChangesAsync();

        var approvals = cycle.Approvals
            .Select(a => new ApprovalRecordDto(a.Id, a.ReviewerId, a.Reviewer?.FullName ?? user.FullName, a.Decision, a.Remarks, a.DecidedAt))
            .OrderByDescending(a => a.DecidedAt)
            .ToList();

        return Ok(new ReviewCycleDto(
            cycle.Id, cycle.TaskId, cycle.Task.Title, cycle.ClientId, cycle.Client.Name,
            cycle.CycleNumber, cycle.Level, cycle.PreparerId, cycle.Preparer.FullName,
            cycle.AssignedReviewerId, cycle.AssignedReviewer?.FullName,
            cycle.Status, cycle.ChecklistCompletedCount, cycle.ChecklistTotalCount,
            cycle.SubmittedAt, cycle.CompletedAt, cycle.SummaryRemarks, approvals));
    }
}
