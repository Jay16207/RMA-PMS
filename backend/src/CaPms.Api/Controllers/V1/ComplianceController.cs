using CaPms.Api.Filters;
using CaPms.Application.DTOs.Compliance;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Compliance;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/compliance")]
[Authorize]
public class ComplianceController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRbacService _rbacService;

    public ComplianceController(AppDbContext db, UserManager<ApplicationUser> userManager, IRbacService rbacService)
    {
        _db = db;
        _userManager = userManager;
        _rbacService = rbacService;
    }

    [HttpGet("rules")]
    [RequirePermission(RbacModule.Compliance, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<ComplianceRuleDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListRules([FromQuery] ComplianceType? type = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var q = _db.ComplianceRules
            .Include(r => r.Revisions)
            .Where(r => r.FirmId == user.FirmId);
        if (type.HasValue) q = q.Where(r => r.ComplianceType == type.Value);

        var items = await q.OrderBy(r => r.ComplianceType).ThenBy(r => r.Code)
            .Select(r => new ComplianceRuleDto(
                r.Id, r.Code, r.Title, r.ComplianceType, r.Frequency,
                r.BaseDueDay, r.BaseDueMonth, r.DefaultPriority, r.ActSection, r.Description, r.IsActive,
                r.Revisions.OrderByDescending(rev => rev.CreatedAt)
                    .Select(rev => new ComplianceRevisionDto(
                        rev.Id, rev.FinancialYear, rev.CompliancePeriod,
                        rev.OriginalDueDate, rev.RevisedDueDate,
                        rev.CircularReference, rev.CircularDate, rev.Reason, rev.CreatedAt))
                    .ToList()))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("rules")]
    [RequirePermission(RbacModule.Compliance, RbacAction.Create)]
    [ProducesResponseType(typeof(ComplianceRuleDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateRule([FromBody] CreateComplianceRuleRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var code = req.Code.Trim().ToUpperInvariant();
        if (await _db.ComplianceRules.AnyAsync(r => r.FirmId == user.FirmId && r.Code == code))
            return Conflict(new ProblemDetails { Title = "Duplicate Rule Code", Detail = $"Rule '{code}' already exists.", Status = 409 });

        var rule = new ComplianceRule
        {
            FirmId = user.FirmId,
            Code = code,
            Title = req.Title.Trim(),
            ComplianceType = req.ComplianceType,
            Frequency = req.Frequency,
            BaseDueDay = req.BaseDueDay,
            BaseDueMonth = req.BaseDueMonth,
            DefaultPriority = req.DefaultPriority,
            ActSection = req.ActSection?.Trim(),
            Description = req.Description?.Trim()
        };
        _db.ComplianceRules.Add(rule);
        await _db.SaveChangesAsync();

        return StatusCode(201, new ComplianceRuleDto(
            rule.Id, rule.Code, rule.Title, rule.ComplianceType, rule.Frequency,
            rule.BaseDueDay, rule.BaseDueMonth, rule.DefaultPriority, rule.ActSection, rule.Description,
            rule.IsActive, Array.Empty<ComplianceRevisionDto>()));
    }

    [HttpPost("rules/{id:guid}/extend")]
    [RequirePermission(RbacModule.Compliance, RbacAction.Edit)]
    [ProducesResponseType(typeof(ComplianceRevisionDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> ExtendDueDate(Guid id, [FromBody] ExtendDueDateRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var rule = await _db.ComplianceRules.FirstOrDefaultAsync(r => r.Id == id && r.FirmId == user.FirmId);
        if (rule == null) return NotFound();

        var rev = new ComplianceRuleRevision
        {
            ComplianceRuleId = rule.Id,
            FinancialYear = req.FinancialYear,
            CompliancePeriod = req.CompliancePeriod.Trim(),
            OriginalDueDate = DateTime.SpecifyKind(req.OriginalDueDate, DateTimeKind.Utc),
            RevisedDueDate = DateTime.SpecifyKind(req.RevisedDueDate, DateTimeKind.Utc),
            CircularReference = req.CircularReference.Trim(),
            CircularDate = req.CircularDate.HasValue ? DateTime.SpecifyKind(req.CircularDate.Value, DateTimeKind.Utc) : null,
            Reason = req.Reason?.Trim(),
            CreatedByUserId = user.Id
        };
        _db.ComplianceRuleRevisions.Add(rev);

        if (req.PropagateToOpenFilingsAndTasks)
        {
            var openFilings = await _db.FilingRecords
                .Where(f => f.ComplianceRuleId == rule.Id
                    && f.FinancialYear == req.FinancialYear
                    && f.Status != "Filed" && f.Status != "NotApplicable"
                    && (string.IsNullOrEmpty(req.CompliancePeriod) || f.CompliancePeriod == req.CompliancePeriod))
                .ToListAsync();

            foreach (var f in openFilings)
            {
                f.DueDate = rev.RevisedDueDate;
                f.Status = "Extended";
                f.Remarks = string.IsNullOrWhiteSpace(f.Remarks)
                    ? $"Extended via {rev.CircularReference}"
                    : $"{f.Remarks} | Extended via {rev.CircularReference}";

                if (f.TaskId.HasValue)
                {
                    var linkedTask = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == f.TaskId.Value);
                    if (linkedTask != null && linkedTask.Status != TaskStatusEnum.Completed && linkedTask.Status != TaskStatusEnum.FiledDelivered)
                    {
                        linkedTask.DueDate = rev.RevisedDueDate;
                    }
                }
            }
        }

        await _db.SaveChangesAsync();
        return StatusCode(201, new ComplianceRevisionDto(
            rev.Id, rev.FinancialYear, rev.CompliancePeriod,
            rev.OriginalDueDate, rev.RevisedDueDate,
            rev.CircularReference, rev.CircularDate, rev.Reason, rev.CreatedAt));
    }

    [HttpGet("applicability")]
    [RequirePermission(RbacModule.Compliance, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<ClientApplicabilityDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListApplicability([FromQuery] Guid? clientId = null, [FromQuery] Guid? ruleId = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var scopedClients = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        var q = _db.ClientComplianceApplicabilities
            .Include(a => a.Client)
            .Include(a => a.ComplianceRule)
            .Where(a => a.Client.FirmId == user.FirmId);

        if (scopedClients != null) q = q.Where(a => scopedClients.Contains(a.ClientId));
        if (clientId.HasValue) q = q.Where(a => a.ClientId == clientId.Value);
        if (ruleId.HasValue) q = q.Where(a => a.ComplianceRuleId == ruleId.Value);

        var items = await q.Select(a => new ClientApplicabilityDto(
            a.ClientId, a.Client.Name, a.ComplianceRuleId,
            a.ComplianceRule.Code, a.ComplianceRule.Title,
            a.IsApplicable, a.ExclusionReason)).ToListAsync();

        return Ok(items);
    }

    [HttpPost("applicability")]
    [RequirePermission(RbacModule.Compliance, RbacAction.Edit)]
    [ProducesResponseType(typeof(ClientApplicabilityDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetApplicability([FromBody] SetClientApplicabilityRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        var rule = await _db.ComplianceRules.FirstOrDefaultAsync(r => r.Id == req.ComplianceRuleId && r.FirmId == user.FirmId);
        if (client == null || rule == null) return NotFound();

        var existing = await _db.ClientComplianceApplicabilities
            .FirstOrDefaultAsync(a => a.ClientId == req.ClientId && a.ComplianceRuleId == req.ComplianceRuleId);

        if (existing == null)
        {
            existing = new ClientComplianceApplicability
            {
                ClientId = req.ClientId,
                ComplianceRuleId = req.ComplianceRuleId,
                IsApplicable = req.IsApplicable,
                ExclusionReason = req.ExclusionReason?.Trim(),
                UpdatedByUserId = user.Id
            };
            _db.ClientComplianceApplicabilities.Add(existing);
        }
        else
        {
            existing.IsApplicable = req.IsApplicable;
            existing.ExclusionReason = req.ExclusionReason?.Trim();
            existing.UpdatedByUserId = user.Id;
        }

        await _db.SaveChangesAsync();
        return Ok(new ClientApplicabilityDto(
            client.Id, client.Name, rule.Id, rule.Code, rule.Title,
            existing.IsApplicable, existing.ExclusionReason));
    }

    [HttpGet("filings")]
    [RequirePermission(RbacModule.Compliance, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<FilingRecordDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFilings(
        [FromQuery] ComplianceType? type = null,
        [FromQuery] string? financialYear = null,
        [FromQuery] string? status = null,
        [FromQuery] Guid? clientId = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var scopedClients = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        var q = _db.FilingRecords
            .Include(f => f.Client)
            .Include(f => f.ComplianceRule)
            .Where(f => f.FirmId == user.FirmId);

        if (scopedClients != null) q = q.Where(f => scopedClients.Contains(f.ClientId));
        if (type.HasValue) q = q.Where(f => f.ComplianceRule.ComplianceType == type.Value);
        if (!string.IsNullOrWhiteSpace(financialYear)) q = q.Where(f => f.FinancialYear == financialYear);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(f => f.Status == status);
        if (clientId.HasValue) q = q.Where(f => f.ClientId == clientId.Value);

        var list = await q.OrderBy(f => f.DueDate)
            .Select(f => new FilingRecordDto(
                f.Id, f.ClientId, f.Client.Name, f.ComplianceRuleId,
                f.ComplianceRule.Code, f.ComplianceRule.Title, f.ComplianceRule.ComplianceType,
                f.FinancialYear, f.CompliancePeriod, f.DueDate, f.Status,
                f.AcknowledgementNo, f.ChallanNo, f.FiledDate,
                f.TaxPaidAmount, f.LateFeeAmount, f.Remarks, f.TaskId))
            .ToListAsync();

        return Ok(list);
    }

    [HttpPost("filings")]
    [RequirePermission(RbacModule.Compliance, RbacAction.Create)]
    [ProducesResponseType(typeof(FilingRecordDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateFiling([FromBody] CreateFilingRecordRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        var rule = await _db.ComplianceRules.FirstOrDefaultAsync(r => r.Id == req.ComplianceRuleId && r.FirmId == user.FirmId);
        if (client == null || rule == null) return NotFound();

        var rec = new FilingRecord
        {
            FirmId = user.FirmId,
            ClientId = client.Id,
            ComplianceRuleId = rule.Id,
            FinancialYear = req.FinancialYear,
            CompliancePeriod = req.CompliancePeriod.Trim(),
            DueDate = DateTime.SpecifyKind(req.DueDate, DateTimeKind.Utc),
            TaskId = req.TaskId,
            Status = "Pending"
        };
        _db.FilingRecords.Add(rec);
        await _db.SaveChangesAsync();

        return StatusCode(201, new FilingRecordDto(
            rec.Id, client.Id, client.Name, rule.Id, rule.Code, rule.Title, rule.ComplianceType,
            rec.FinancialYear, rec.CompliancePeriod, rec.DueDate, rec.Status,
            rec.AcknowledgementNo, rec.ChallanNo, rec.FiledDate, rec.TaxPaidAmount, rec.LateFeeAmount, rec.Remarks, rec.TaskId));
    }

    [HttpPost("filings/{id:guid}/acknowledgement")]
    [RequirePermission(RbacModule.Compliance, RbacAction.Edit)]
    [ProducesResponseType(typeof(FilingRecordDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordAcknowledgement(Guid id, [FromBody] RecordFilingAcknowledgementRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var rec = await _db.FilingRecords
            .Include(f => f.Client)
            .Include(f => f.ComplianceRule)
            .FirstOrDefaultAsync(f => f.Id == id && f.FirmId == user.FirmId);
        if (rec == null) return NotFound();

        rec.Status = req.Status;
        rec.AcknowledgementNo = req.AcknowledgementNo.Trim();
        rec.ChallanNo = req.ChallanNo?.Trim();
        rec.FiledDate = DateTime.SpecifyKind(req.FiledDate, DateTimeKind.Utc);
        rec.TaxPaidAmount = req.TaxPaidAmount;
        rec.LateFeeAmount = req.LateFeeAmount;
        rec.Remarks = req.Remarks?.Trim();
        rec.FiledByUserId = user.Id;

        await _db.SaveChangesAsync();

        return Ok(new FilingRecordDto(
            rec.Id, rec.ClientId, rec.Client.Name, rec.ComplianceRuleId,
            rec.ComplianceRule.Code, rec.ComplianceRule.Title, rec.ComplianceRule.ComplianceType,
            rec.FinancialYear, rec.CompliancePeriod, rec.DueDate, rec.Status,
            rec.AcknowledgementNo, rec.ChallanNo, rec.FiledDate, rec.TaxPaidAmount, rec.LateFeeAmount, rec.Remarks, rec.TaskId));
    }
}
