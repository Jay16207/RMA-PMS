using CaPms.Api.Filters;
using CaPms.Application.DTOs.Admin;
using CaPms.Application.DTOs.Common;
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
[Route("api/v1/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;

    public UsersController(UserManager<ApplicationUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Users, RbacAction.View)]
    [ProducesResponseType(typeof(PagedResult<UserListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var query = _db.Users
            .Where(u => u.FirmId == currentUser.FirmId && u.DeletedAt == null);

        if (isActive.HasValue)
            query = query.Where(u => u.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                (u.Email != null && u.Email.ToLower().Contains(term)) ||
                (u.EmployeeCode != null && u.EmployeeCode.ToLower().Contains(term)));
        }

        var total = await query.CountAsync();
        var rawUsers = await query
            .OrderBy(u => u.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .ToListAsync();

        var items = rawUsers.Select(u => new UserListItemDto(
            u.Id,
            u.Email ?? string.Empty,
            u.FullName,
            u.EmployeeCode,
            u.Designation,
            u.IsActive,
            u.LastLoginAt,
            u.BranchId,
            u.UserRoles.Select(ur => ur.Role.Name ?? string.Empty).ToList()
        )).ToList();

        return Ok(new PagedResult<UserListItemDto>(items, total, page, pageSize));
    }

    [HttpPost]
    [RequirePermission(RbacModule.Users, RbacAction.Create)]
    [ProducesResponseType(typeof(UserDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequestDto request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var existing = await _db.Users
            .AnyAsync(u => u.FirmId == currentUser.FirmId && u.Email == request.Email && u.DeletedAt == null);
        if (existing)
            return Conflict(new ProblemDetails { Title = "Duplicate Email", Detail = "A user with this email already exists.", Status = 409 });

        var user = new ApplicationUser
        {
            FirmId = currentUser.FirmId,
            BranchId = request.BranchId,
            Email = request.Email,
            UserName = request.Email,
            FullName = request.FullName,
            EmployeeCode = request.EmployeeCode,
            Designation = request.Designation,
            EmailConfirmed = true,
            IsActive = true,
            CreatedBy = currentUser.Id
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return BadRequest(new ProblemDetails
            {
                Title = "User Creation Failed",
                Detail = string.Join("; ", result.Errors.Select(e => e.Description)),
                Status = 400
            });

        if (request.Roles?.Any() == true)
            await _userManager.AddToRolesAsync(user, request.Roles);

        if (request.EmployeeType != null)
        {
            _db.EmployeeProfiles.Add(new EmployeeProfile
            {
                UserId = user.Id,
                FirmId = currentUser.FirmId,
                EmployeeType = request.EmployeeType.Value,
                EmployeeCode = request.EmployeeCode,
                Department = request.Department,
                JoiningDate = request.JoiningDate,
                HourlyCostRate = request.HourlyCostRate,
                HourlyBillingRate = request.HourlyBillingRate,
                CreatedBy = currentUser.Id
            });
            await _db.SaveChangesAsync();
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var detail = new UserDetailDto(user.Id, user.Email!, user.FullName, user.EmployeeCode, user.Designation, user.IsActive, user.TwoFactorEnabled, user.LastLoginAt, user.BranchId, user.CreatedAt, roles, []);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, detail);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission(RbacModule.Users, RbacAction.View)]
    [ProducesResponseType(typeof(UserDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id && u.FirmId == currentUser.FirmId && u.DeletedAt == null);
        if (user == null) return NotFound();

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var scopes = await _db.UserClientScopes.Where(s => s.UserId == id).Select(s => s.ClientId).ToListAsync();

        return Ok(new UserDetailDto(
            user.Id, user.Email ?? string.Empty, user.FullName, user.EmployeeCode, user.Designation,
            user.IsActive, user.TwoFactorEnabled, user.LastLoginAt, user.BranchId, user.CreatedAt,
            roles, scopes
        ));
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(RbacModule.Users, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUserRequestDto request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.FirmId == currentUser.FirmId && u.DeletedAt == null);
        if (user == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var nextEmail = request.Email.Trim();
            if (!string.Equals(user.Email, nextEmail, StringComparison.OrdinalIgnoreCase))
            {
                var dup = await _db.Users.AnyAsync(u => u.Id != id && u.FirmId == currentUser.FirmId && u.Email == nextEmail && u.DeletedAt == null);
                if (dup)
                    return Conflict(new ProblemDetails { Title = "Duplicate Email", Detail = "Another user already uses this email.", Status = 409 });

                var emailRes = await _userManager.SetEmailAsync(user, nextEmail);
                if (!emailRes.Succeeded)
                    return BadRequest(new ProblemDetails { Title = "Email Update Failed", Detail = string.Join("; ", emailRes.Errors.Select(e => e.Description)), Status = 400 });
                await _userManager.SetUserNameAsync(user, nextEmail);
                user.EmailConfirmed = true;
            }
        }

        user.FullName = request.FullName ?? user.FullName;
        user.Designation = request.Designation ?? user.Designation;
        user.EmployeeCode = request.EmployeeCode ?? user.EmployeeCode;
        user.BranchId = request.BranchId ?? user.BranchId;
        user.IsActive = request.IsActive ?? user.IsActive;
        user.UpdatedBy = currentUser.Id;
        user.UpdatedAt = DateTime.UtcNow;

        await _userManager.UpdateAsync(user);
        return Ok(new MessageResponse("User updated"));
    }

    [HttpPost("{id:guid}/reset-password")]
    [RequirePermission(RbacModule.Users, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] ResetUserPasswordRequestDto request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.FirmId == currentUser.FirmId && u.DeletedAt == null);
        if (user == null) return NotFound();

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Password Reset Failed",
                Detail = string.Join("; ", result.Errors.Select(e => e.Description)),
                Status = 400
            });
        }

        user.PasswordChangedAt = DateTime.UtcNow;
        user.UpdatedBy = currentUser.Id;
        user.UpdatedAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        return Ok(new MessageResponse("Password reset successfully"));
    }

    [HttpPost("{id:guid}/roles")]
    [RequirePermission(RbacModule.Users, RbacAction.Assign)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> AssignRoles(Guid id, [FromBody] AssignRolesRequestDto request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user == null || user.FirmId != currentUser.FirmId) return NotFound();

        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRolesAsync(user, request.Roles);

        return Ok(new MessageResponse("Roles updated"));
    }

    [HttpPut("{id:guid}/client-scopes")]
    [RequirePermission(RbacModule.Users, RbacAction.Assign)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetClientScopes(Guid id, [FromBody] AssignClientScopesRequestDto request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.FirmId == currentUser.FirmId);
        if (user == null) return NotFound();

        var existing = await _db.UserClientScopes.Where(s => s.UserId == id).ToListAsync();
        _db.UserClientScopes.RemoveRange(existing);

        foreach (var clientId in request.ClientIds.Distinct())
        {
            _db.UserClientScopes.Add(new UserClientScope
            {
                UserId = id,
                ClientId = clientId,
                AssignedBy = currentUser.Id
            });
        }

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Client scopes updated"));
    }
}
