using CaPms.Api.Filters;
using CaPms.Application.DTOs.Admin;
using CaPms.Application.DTOs.Common;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Firm;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin")]
[Authorize]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ─── Departments ───

    [HttpGet("departments")]
    [RequirePermission(RbacModule.Departments, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<DepartmentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListDepartments()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var items = await _db.Departments
            .Where(d => d.FirmId == user.FirmId)
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.Code, d.IsActive))
            .ToListAsync();
        return Ok(items);
    }

    [HttpPost("departments")]
    [RequirePermission(RbacModule.Departments, RbacAction.Create)]
    [ProducesResponseType(typeof(DepartmentDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateDepartment([FromBody] CreateDepartmentRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var dept = new Department { FirmId = user.FirmId, Name = req.Name, Code = req.Code, CreatedBy = user.Id };
        _db.Departments.Add(dept);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(ListDepartments), new DepartmentDto(dept.Id, dept.Name, dept.Code, dept.IsActive));
    }

    [HttpPut("departments/{id:guid}")]
    [RequirePermission(RbacModule.Departments, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateDepartment(Guid id, [FromBody] UpdateDepartmentRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == id && d.FirmId == user.FirmId);
        if (dept == null) return NotFound();
        dept.Name = req.Name ?? dept.Name;
        dept.Code = req.Code ?? dept.Code;
        if (req.IsActive.HasValue) dept.IsActive = req.IsActive.Value;
        dept.UpdatedBy = user.Id;
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Department updated"));
    }

    // ─── Financial Years ───

    [HttpGet("financial-years")]
    [RequirePermission(RbacModule.FinancialYears, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<FinancialYearDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFinancialYears()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var items = await _db.FinancialYears
            .Where(f => f.FirmId == user.FirmId)
            .OrderByDescending(f => f.StartDate)
            .Select(f => new FinancialYearDto(f.Id, f.Label, f.StartDate, f.EndDate, f.IsCurrent, f.IsLocked))
            .ToListAsync();
        return Ok(items);
    }

    [HttpPost("financial-years")]
    [RequirePermission(RbacModule.FinancialYears, RbacAction.Create)]
    [ProducesResponseType(typeof(FinancialYearDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateFinancialYear([FromBody] CreateFinancialYearRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        if (req.IsCurrent)
        {
            var currentYears = await _db.FinancialYears.Where(f => f.FirmId == user.FirmId && f.IsCurrent).ToListAsync();
            foreach (var cy in currentYears) cy.IsCurrent = false;
        }
        var fy = new FinancialYear
        {
            FirmId = user.FirmId,
            Label = req.Label,
            StartDate = DateTime.SpecifyKind(req.StartDate, DateTimeKind.Utc),
            EndDate = DateTime.SpecifyKind(req.EndDate, DateTimeKind.Utc),
            IsCurrent = req.IsCurrent,
            CreatedBy = user.Id
        };
        _db.FinancialYears.Add(fy);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(ListFinancialYears), new FinancialYearDto(fy.Id, fy.Label, fy.StartDate, fy.EndDate, fy.IsCurrent, fy.IsLocked));
    }

    [HttpPut("financial-years/{id:guid}")]
    [RequirePermission(RbacModule.FinancialYears, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateFinancialYear(Guid id, [FromBody] UpdateFinancialYearRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var fy = await _db.FinancialYears.FirstOrDefaultAsync(f => f.Id == id && f.FirmId == user.FirmId);
        if (fy == null) return NotFound();
        if (req.IsCurrent == true)
        {
            var others = await _db.FinancialYears.Where(f => f.FirmId == user.FirmId && f.Id != id && f.IsCurrent).ToListAsync();
            foreach (var o in others) o.IsCurrent = false;
        }
        if (req.IsCurrent.HasValue) fy.IsCurrent = req.IsCurrent.Value;
        if (req.IsLocked.HasValue) fy.IsLocked = req.IsLocked.Value;
        fy.UpdatedBy = user.Id;
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Financial year updated"));
    }

    // ─── Service Master ───

    [HttpGet("services")]
    [RequirePermission(RbacModule.ServiceMaster, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceMasterDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListServices()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var items = await _db.ServiceMasters
            .Where(s => s.FirmId == user.FirmId)
            .OrderBy(s => s.Name)
            .Select(s => new ServiceMasterDto(s.Id, s.Name, s.Code, s.HsnSacCode, s.Description, s.DefaultRate, s.IsActive))
            .ToListAsync();
        return Ok(items);
    }

    [HttpPost("services")]
    [RequirePermission(RbacModule.ServiceMaster, RbacAction.Create)]
    [ProducesResponseType(typeof(ServiceMasterDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateService([FromBody] CreateServiceMasterRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var svc = new ServiceMaster
        {
            FirmId = user.FirmId,
            Name = req.Name,
            Code = req.Code,
            HsnSacCode = req.HsnSacCode,
            Description = req.Description,
            DefaultRate = req.DefaultRate,
            CreatedBy = user.Id
        };
        _db.ServiceMasters.Add(svc);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(ListServices), new ServiceMasterDto(svc.Id, svc.Name, svc.Code, svc.HsnSacCode, svc.Description, svc.DefaultRate, svc.IsActive));
    }

    [HttpPut("services/{id:guid}")]
    [RequirePermission(RbacModule.ServiceMaster, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateService(Guid id, [FromBody] UpdateServiceMasterRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var svc = await _db.ServiceMasters.FirstOrDefaultAsync(s => s.Id == id && s.FirmId == user.FirmId);
        if (svc == null) return NotFound();
        svc.Name = req.Name ?? svc.Name;
        svc.Code = req.Code ?? svc.Code;
        svc.HsnSacCode = req.HsnSacCode ?? svc.HsnSacCode;
        svc.Description = req.Description ?? svc.Description;
        svc.DefaultRate = req.DefaultRate ?? svc.DefaultRate;
        if (req.IsActive.HasValue) svc.IsActive = req.IsActive.Value;
        svc.UpdatedBy = user.Id;
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Service updated"));
    }

    // ─── Audit Logs (Read-Only) ───

    [HttpGet("audit-logs")]
    [RequirePermission(RbacModule.AuditLogs, RbacAction.View)]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? entityType = null,
        [FromQuery] string? actorEmail = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var query = _db.AuditLogs.Where(a => a.FirmId == user.FirmId || a.FirmId == null);
        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(a => a.EntityType == entityType);
        if (!string.IsNullOrWhiteSpace(actorEmail))
            query = query.Where(a => a.ActorEmail != null && a.ActorEmail.Contains(actorEmail));
        if (fromDate.HasValue)
            query = query.Where(a => a.CreatedAt >= DateTime.SpecifyKind(fromDate.Value, DateTimeKind.Utc));
        if (toDate.HasValue)
            query = query.Where(a => a.CreatedAt <= DateTime.SpecifyKind(toDate.Value, DateTimeKind.Utc));

        var total = await query.CountAsync();
        var logs = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto(a.Id, a.ActorId, a.ActorEmail, a.Action, a.EntityType, a.EntityId, a.OldValues, a.NewValues, a.IpAddress, a.CreatedAt))
            .ToListAsync();

        return Ok(new PagedResult<AuditLogDto>(logs, total, page, pageSize));
    }
}
