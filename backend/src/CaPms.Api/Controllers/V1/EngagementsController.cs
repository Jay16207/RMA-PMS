using CaPms.Api.Filters;
using CaPms.Application.DTOs.Common;
using CaPms.Application.DTOs.Engagements;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Engagement;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/engagements")]
[Authorize]
public class EngagementsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRbacService _rbacService;

    public EngagementsController(AppDbContext db, UserManager<ApplicationUser> userManager, IRbacService rbacService)
    {
        _db = db;
        _userManager = userManager;
        _rbacService = rbacService;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Engagements, RbacAction.View)]
    [ProducesResponseType(typeof(PagedResult<EngagementDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? clientId = null,
        [FromQuery] string? financialYear = null,
        [FromQuery] EngagementStatus? status = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var query = _db.Engagements
            .Include(e => e.Client)
            .Include(e => e.Partner)
            .Include(e => e.Manager)
            .Include(e => e.Service)
            .Include(e => e.FeeArrangements)
            .Where(e => e.FirmId == user.FirmId);

        var scopedClientIds = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        if (scopedClientIds != null)
            query = query.Where(e => scopedClientIds.Contains(e.ClientId));

        if (clientId.HasValue) query = query.Where(e => e.ClientId == clientId.Value);
        if (!string.IsNullOrWhiteSpace(financialYear)) query = query.Where(e => e.FinancialYear == financialYear);
        if (status.HasValue) query = query.Where(e => e.Status == status.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var dtos = items.Select(MapDto).ToList();
        return Ok(new PagedResult<EngagementDto>(dtos, total, page, pageSize));
    }

    [HttpPost]
    [RequirePermission(RbacModule.Engagements, RbacAction.Create)]
    [ProducesResponseType(typeof(EngagementDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateEngagementRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, req.ClientId))
            return Forbid();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var engagement = new Engagement
        {
            FirmId = user.FirmId,
            ClientId = req.ClientId,
            EngagementCode = req.EngagementCode,
            Name = req.Name,
            EngagementType = req.EngagementType,
            FinancialYear = req.FinancialYear,
            AssessmentYear = req.AssessmentYear,
            PeriodStart = req.PeriodStart.HasValue ? DateTime.SpecifyKind(req.PeriodStart.Value, DateTimeKind.Utc) : null,
            PeriodEnd = req.PeriodEnd.HasValue ? DateTime.SpecifyKind(req.PeriodEnd.Value, DateTimeKind.Utc) : null,
            Status = EngagementStatus.Active,
            PartnerId = req.PartnerId ?? client.AssignedPartnerId,
            ManagerId = req.ManagerId ?? client.AssignedManagerId,
            ServiceId = req.ServiceId,
            CreatedBy = user.Id
        };

        _db.Engagements.Add(engagement);
        await _db.SaveChangesAsync();

        await _db.Entry(engagement).Reference(e => e.Client).LoadAsync();
        return CreatedAtAction(nameof(List), new { clientId = engagement.ClientId }, MapDto(engagement));
    }

    [HttpPost("{id:guid}/fee-arrangements")]
    [RequirePermission(RbacModule.Engagements, RbacAction.Edit)]
    [ProducesResponseType(typeof(FeeArrangementDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddFeeArrangement(Guid id, [FromBody] CreateFeeArrangementRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var engagement = await _db.Engagements.FirstOrDefaultAsync(e => e.Id == id && e.FirmId == user.FirmId);
        if (engagement == null) return NotFound();

        var fee = new FeeArrangement
        {
            EngagementId = id,
            FeeType = req.FeeType,
            TotalAmount = req.TotalAmount,
            BillingFrequency = req.BillingFrequency,
            HourlyRate = req.HourlyRate,
            RetainerAmount = req.RetainerAmount,
            EffectiveFrom = req.EffectiveFrom.HasValue ? DateTime.SpecifyKind(req.EffectiveFrom.Value, DateTimeKind.Utc) : null,
            EffectiveTo = req.EffectiveTo.HasValue ? DateTime.SpecifyKind(req.EffectiveTo.Value, DateTimeKind.Utc) : null,
            Terms = req.Terms,
            IsApproved = false,
            CreatedBy = user.Id
        };
        _db.FeeArrangements.Add(fee);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(List), new FeeArrangementDto(
            fee.Id, fee.EngagementId, fee.FeeType, fee.TotalAmount, fee.Currency,
            fee.BillingFrequency, fee.HourlyRate, fee.RetainerAmount, fee.EffectiveFrom,
            fee.EffectiveTo, fee.Terms, fee.IsApproved, fee.ApprovedBy, fee.ApprovedAt, fee.CreatedBy
        ));
    }

    /// <summary>Maker-Checker: Creator cannot approve their own fee arrangement.</summary>
    [HttpPut("fee-arrangements/{feeId:guid}/approve")]
    [RequirePermission(RbacModule.Engagements, RbacAction.Approve)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ApproveFeeArrangement(Guid feeId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var fee = await _db.FeeArrangements
            .Include(f => f.Engagement)
            .FirstOrDefaultAsync(f => f.Id == feeId && f.Engagement.FirmId == user.FirmId);
        if (fee == null) return NotFound();

        if (fee.CreatedBy == user.Id)
        {
            return StatusCode(403, new ProblemDetails
            {
                Title = "Maker-Checker Violation",
                Detail = "Segregation of duties: the preparer cannot approve their own fee arrangement.",
                Status = 403
            });
        }

        fee.IsApproved = true;
        fee.ApprovedBy = user.Id;
        fee.ApprovedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new MessageResponse("Fee arrangement approved"));
    }

    private static EngagementDto MapDto(Engagement e) => new(
        e.Id, e.ClientId, e.Client.Name, e.EngagementCode, e.Name, e.EngagementType,
        e.FinancialYear, e.AssessmentYear, e.PeriodStart, e.PeriodEnd, e.Status,
        e.PartnerId, e.Partner?.FullName, e.ManagerId, e.Manager?.FullName,
        e.ServiceId, e.Service?.Name,
        e.FeeArrangements.Select(f => new FeeArrangementDto(
            f.Id, f.EngagementId, f.FeeType, f.TotalAmount, f.Currency,
            f.BillingFrequency, f.HourlyRate, f.RetainerAmount, f.EffectiveFrom,
            f.EffectiveTo, f.Terms, f.IsApproved, f.ApprovedBy, f.ApprovedAt, f.CreatedBy
        )).ToList()
    );
}
