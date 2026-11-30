using CaPms.Api.Filters;
using CaPms.Application.DTOs.Admin;
using CaPms.Application.DTOs.Common;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/roles")]
[Authorize]
public class RolesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;

    public RolesController(AppDbContext db, UserManager<ApplicationUser> userManager, RoleManager<ApplicationRole> roleManager)
    {
        _db = db;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Roles, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<RoleDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var roles = await _db.Roles
            .Where(r => r.FirmId == currentUser.FirmId)
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Name ?? string.Empty, r.Slug, r.Description, r.IsSystem, r.IsActive))
            .ToListAsync();

        return Ok(roles);
    }

    [HttpPost]
    [RequirePermission(RbacModule.Roles, RbacAction.Create)]
    [ProducesResponseType(typeof(RoleDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateRoleRequestDto request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var slug = request.Name.Trim().ToLower().Replace(" ", "-");
        var role = new ApplicationRole
        {
            FirmId = currentUser.FirmId,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description,
            IsSystem = false,
            IsActive = true
        };

        var result = await _roleManager.CreateAsync(role);
        if (!result.Succeeded)
            return BadRequest(new ProblemDetails { Title = "Role Creation Failed", Detail = string.Join("; ", result.Errors.Select(e => e.Description)), Status = 400 });

        return CreatedAtAction(nameof(List), new RoleDto(role.Id, role.Name!, role.Slug, role.Description, role.IsSystem, role.IsActive));
    }

    [HttpGet("{id:guid}/permissions")]
    [RequirePermission(RbacModule.Roles, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<PermissionMatrixEntryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPermissions(Guid id)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Id == id && r.FirmId == currentUser.FirmId);
        if (role == null) return NotFound();

        var perms = await _db.RoleModulePermissions
            .Where(p => p.RoleId == id)
            .Select(p => new PermissionMatrixEntryDto(p.Module, p.Action, p.IsAllowed))
            .ToListAsync();

        return Ok(perms);
    }

    [HttpPut("{id:guid}/permissions")]
    [RequirePermission(RbacModule.Roles, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePermissions(Guid id, [FromBody] UpdateRolePermissionsRequestDto request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Id == id && r.FirmId == currentUser.FirmId);
        if (role == null) return NotFound();

        var existing = await _db.RoleModulePermissions.Where(p => p.RoleId == id).ToListAsync();
        _db.RoleModulePermissions.RemoveRange(existing);

        foreach (var entry in request.Permissions.Where(p => p.IsAllowed))
        {
            _db.RoleModulePermissions.Add(new RoleModulePermission
            {
                RoleId = id,
                Module = entry.Module,
                Action = entry.Action,
                IsAllowed = true
            });
        }

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Role permissions updated"));
    }
}
