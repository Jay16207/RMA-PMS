using CaPms.Api.Filters;
using CaPms.Application.DTOs.Clients;
using CaPms.Application.DTOs.Common;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Client;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/client-groups")]
[Authorize]
public class ClientGroupsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ClientGroupsController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Clients, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<ClientGroupDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var groups = await _db.ClientGroups
            .Where(g => g.FirmId == user.FirmId)
            .Select(g => new ClientGroupDto(g.Id, g.Name, g.Description, g.Members.Count))
            .ToListAsync();
        return Ok(groups);
    }

    [HttpPost]
    [RequirePermission(RbacModule.Clients, RbacAction.Create)]
    [ProducesResponseType(typeof(ClientGroupDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateClientGroupRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var group = new ClientGroup { FirmId = user.FirmId, Name = req.Name, Description = req.Description, CreatedBy = user.Id };
        _db.ClientGroups.Add(group);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(List), new ClientGroupDto(group.Id, group.Name, group.Description, 0));
    }

    [HttpPost("{id:guid}/members")]
    [RequirePermission(RbacModule.Clients, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> AddMember(Guid id, [FromBody] AddGroupMemberRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var group = await _db.ClientGroups.FirstOrDefaultAsync(g => g.Id == id && g.FirmId == user.FirmId);
        if (group == null) return NotFound();

        if (!await _db.ClientGroupMembers.AnyAsync(m => m.GroupId == id && m.ClientId == req.ClientId))
        {
            _db.ClientGroupMembers.Add(new ClientGroupMember { GroupId = id, ClientId = req.ClientId, Relationship = req.Relationship, CreatedBy = user.Id });
            await _db.SaveChangesAsync();
        }
        return Ok(new MessageResponse("Member added to group"));
    }
}
