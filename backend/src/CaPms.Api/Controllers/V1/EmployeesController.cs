using CaPms.Api.Filters;
using CaPms.Application.DTOs.Common;
using CaPms.Application.DTOs.Employees;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Employee;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/employees")]
[Authorize]
public class EmployeesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public EmployeesController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Employees, RbacAction.View)]
    [ProducesResponseType(typeof(PagedResult<EmployeeDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] EmployeeType? employeeType = null,
        [FromQuery] EmploymentStatus? status = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var query = _db.EmployeeProfiles
            .Include(e => e.User)
            .Include(e => e.ReportingManager)
            .Include(e => e.AssignedPartner)
            .Where(e => e.FirmId == currentUser.FirmId);

        if (employeeType.HasValue) query = query.Where(e => e.EmployeeType == employeeType.Value);
        if (status.HasValue) query = query.Where(e => e.EmploymentStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(e =>
                e.User.FullName.ToLower().Contains(term) ||
                (e.EmployeeCode != null && e.EmployeeCode.ToLower().Contains(term)) ||
                (e.Department != null && e.Department.ToLower().Contains(term)));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(e => e.User.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new EmployeeDto(
                e.Id, e.UserId, e.User.FullName, e.User.Email ?? string.Empty,
                e.EmployeeType, e.EmployeeCode, e.Department, e.JoiningDate,
                e.EnrollmentNo, e.ArticleshipStart, e.ArticleshipEnd,
                e.ReportingManagerId, e.ReportingManager != null ? e.ReportingManager.FullName : null,
                e.AssignedPartnerId, e.AssignedPartner != null ? e.AssignedPartner.FullName : null,
                e.PrincipalId, e.HourlyCostRate, true, e.HourlyBillingRate,
                e.WeeklyCapacityHours, e.IsBillable, e.EmploymentStatus, e.Skills
            ))
            .ToListAsync();

        return Ok(new PagedResult<EmployeeDto>(items, total, page, pageSize));
    }

    [HttpGet("{id:guid}")]
    [RequirePermission(RbacModule.Employees, RbacAction.View)]
    [ProducesResponseType(typeof(EmployeeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var e = await _db.EmployeeProfiles
            .Include(x => x.User)
            .Include(x => x.ReportingManager)
            .Include(x => x.AssignedPartner)
            .FirstOrDefaultAsync(x => x.Id == id && x.FirmId == currentUser.FirmId);
        if (e == null) return NotFound();

        return Ok(new EmployeeDto(
            e.Id, e.UserId, e.User.FullName, e.User.Email ?? string.Empty,
            e.EmployeeType, e.EmployeeCode, e.Department, e.JoiningDate,
            e.EnrollmentNo, e.ArticleshipStart, e.ArticleshipEnd,
            e.ReportingManagerId, e.ReportingManager?.FullName,
            e.AssignedPartnerId, e.AssignedPartner?.FullName,
            e.PrincipalId, e.HourlyCostRate, true, e.HourlyBillingRate,
            e.WeeklyCapacityHours, e.IsBillable, e.EmploymentStatus, e.Skills
        ));
    }

    [HttpPost]
    [RequirePermission(RbacModule.Employees, RbacAction.Create)]
    [ProducesResponseType(typeof(EmployeeDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateEmployeeRequestDto req)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == req.UserId && u.FirmId == currentUser.FirmId);
        if (user == null) return NotFound(new ProblemDetails { Title = "User Not Found", Detail = "Target user does not exist in this firm.", Status = 404 });

        if (await _db.EmployeeProfiles.AnyAsync(e => e.UserId == req.UserId))
            return Conflict(new ProblemDetails { Title = "Duplicate Profile", Detail = "Employee profile already exists for this user.", Status = 409 });

        var profile = new EmployeeProfile
        {
            UserId = req.UserId,
            FirmId = currentUser.FirmId,
            EmployeeType = req.EmployeeType,
            EmployeeCode = req.EmployeeCode,
            Department = req.Department,
            JoiningDate = req.JoiningDate.HasValue ? DateTime.SpecifyKind(req.JoiningDate.Value, DateTimeKind.Utc) : null,
            EnrollmentNo = req.EnrollmentNo,
            ArticleshipStart = req.ArticleshipStart.HasValue ? DateTime.SpecifyKind(req.ArticleshipStart.Value, DateTimeKind.Utc) : null,
            ArticleshipEnd = req.ArticleshipEnd.HasValue ? DateTime.SpecifyKind(req.ArticleshipEnd.Value, DateTimeKind.Utc) : null,
            ReportingManagerId = req.ReportingManagerId,
            AssignedPartnerId = req.AssignedPartnerId,
            PrincipalId = req.PrincipalId,
            HourlyCostRate = req.HourlyCostRate,
            HourlyBillingRate = req.HourlyBillingRate,
            WeeklyCapacityHours = req.WeeklyCapacityHours,
            IsBillable = req.IsBillable,
            Skills = req.Skills,
            CreatedBy = currentUser.Id
        };
        _db.EmployeeProfiles.Add(profile);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = profile.Id }, new EmployeeDto(
            profile.Id, profile.UserId, user.FullName, user.Email ?? string.Empty,
            profile.EmployeeType, profile.EmployeeCode, profile.Department, profile.JoiningDate,
            profile.EnrollmentNo, profile.ArticleshipStart, profile.ArticleshipEnd,
            profile.ReportingManagerId, null, profile.AssignedPartnerId, null,
            profile.PrincipalId, profile.HourlyCostRate, true, profile.HourlyBillingRate,
            profile.WeeklyCapacityHours, profile.IsBillable, profile.EmploymentStatus, profile.Skills
        ));
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(RbacModule.Employees, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateEmployeeRequestDto req)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var e = await _db.EmployeeProfiles.FirstOrDefaultAsync(x => x.Id == id && x.FirmId == currentUser.FirmId);
        if (e == null) return NotFound();

        if (req.EmployeeType.HasValue) e.EmployeeType = req.EmployeeType.Value;
        e.EmployeeCode = req.EmployeeCode ?? e.EmployeeCode;
        e.Department = req.Department ?? e.Department;
        if (req.JoiningDate.HasValue) e.JoiningDate = DateTime.SpecifyKind(req.JoiningDate.Value, DateTimeKind.Utc);
        e.EnrollmentNo = req.EnrollmentNo ?? e.EnrollmentNo;
        if (req.ArticleshipStart.HasValue) e.ArticleshipStart = DateTime.SpecifyKind(req.ArticleshipStart.Value, DateTimeKind.Utc);
        if (req.ArticleshipEnd.HasValue) e.ArticleshipEnd = DateTime.SpecifyKind(req.ArticleshipEnd.Value, DateTimeKind.Utc);
        e.ReportingManagerId = req.ReportingManagerId ?? e.ReportingManagerId;
        e.AssignedPartnerId = req.AssignedPartnerId ?? e.AssignedPartnerId;
        e.PrincipalId = req.PrincipalId ?? e.PrincipalId;
        if (req.HourlyCostRate.HasValue) e.HourlyCostRate = req.HourlyCostRate;
        if (req.HourlyBillingRate.HasValue) e.HourlyBillingRate = req.HourlyBillingRate;
        if (req.WeeklyCapacityHours.HasValue) e.WeeklyCapacityHours = req.WeeklyCapacityHours.Value;
        if (req.IsBillable.HasValue) e.IsBillable = req.IsBillable.Value;
        if (req.EmploymentStatus.HasValue) e.EmploymentStatus = req.EmploymentStatus.Value;
        e.Skills = req.Skills ?? e.Skills;
        e.UpdatedBy = currentUser.Id;

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Employee profile updated"));
    }
}
