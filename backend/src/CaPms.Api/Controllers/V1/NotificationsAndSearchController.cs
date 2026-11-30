using CaPms.Api.Filters;
using CaPms.Application.DTOs.Operations;
using CaPms.Application.Interfaces;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CaPms.Domain.Entities.Auth;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1")]
[Authorize]
public class NotificationsAndSearchController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRbacService _rbacService;

    public NotificationsAndSearchController(AppDbContext db, UserManager<ApplicationUser> userManager, IRbacService rbacService)
    {
        _db = db;
        _userManager = userManager;
        _rbacService = rbacService;
    }

    [HttpGet("notifications")]
    [ProducesResponseType(typeof(IReadOnlyList<AppNotificationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMyNotifications([FromQuery] bool unreadOnly = false)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var q = _db.AppNotifications.Where(n => n.FirmId == user.FirmId && n.UserId == user.Id);
        if (unreadOnly) q = q.Where(n => !n.IsRead);

        var items = await q.OrderByDescending(n => n.CreatedAt).Take(30)
            .Select(n => new AppNotificationDto(n.Id, n.Type, n.Title, n.Message, n.EntityType, n.EntityId, n.ActionUrl, n.IsRead, n.ReadAt, n.CreatedAt))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("notifications/{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var n = await _db.AppNotifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == user.Id);
        if (n == null) return NotFound();
        n.IsRead = true;
        n.ReadAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok();
    }

    [HttpPost("notifications/read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var items = await _db.AppNotifications.Where(x => x.UserId == user.Id && !x.IsRead).ToListAsync();
        foreach (var n in items)
        {
            n.IsRead = true;
            n.ReadAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();
        return Ok();
    }

    [HttpGet("notifications/rules")]
    [RequirePermission(RbacModule.FirmSettings, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationRuleDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListRules()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var rules = await _db.NotificationRules
            .Where(r => r.FirmId == user.FirmId)
            .Select(r => new NotificationRuleDto(r.Id, r.EventKey, r.Name, r.DaysBeforeDeadline, r.InAppEnabled, r.EmailEnabled, r.RecipientRole, r.IsActive))
            .ToListAsync();
        return Ok(rules);
    }

    [HttpPut("notifications/rules/{id:guid}")]
    [RequirePermission(RbacModule.FirmSettings, RbacAction.Edit)]
    public async Task<IActionResult> UpdateRule(Guid id, [FromBody] UpdateNotificationRuleRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var rule = await _db.NotificationRules.FirstOrDefaultAsync(r => r.Id == id && r.FirmId == user.FirmId);
        if (rule == null) return NotFound();

        rule.DaysBeforeDeadline = req.DaysBeforeDeadline;
        rule.InAppEnabled = req.InAppEnabled;
        rule.EmailEnabled = req.EmailEnabled;
        rule.IsActive = req.IsActive;
        await _db.SaveChangesAsync();
        return Ok(new NotificationRuleDto(rule.Id, rule.EventKey, rule.Name, rule.DaysBeforeDeadline, rule.InAppEnabled, rule.EmailEnabled, rule.RecipientRole, rule.IsActive));
    }

    [HttpGet("search")]
    [ProducesResponseType(typeof(GlobalSearchResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GlobalSearch([FromQuery] string q = "")
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var term = q.Trim();
        if (term.Length < 2) return Ok(new GlobalSearchResponseDto(term, Array.Empty<GlobalSearchResultItemDto>()));

        var termLower = term.ToLowerInvariant();
        var results = new List<GlobalSearchResultItemDto>();
        var scoped = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);

        if (await _rbacService.HasPermissionAsync(user.Id, RbacModule.Clients, RbacAction.View))
        {
            var cq = _db.Clients.Where(c => c.FirmId == user.FirmId);
            if (scoped != null) cq = cq.Where(c => scoped.Contains(c.Id));
            var clients = await cq.Where(c => c.Name.ToLower().Contains(termLower) || (c.ClientCode != null && c.ClientCode.ToLower().Contains(termLower)))
                .Take(5).ToListAsync();
            results.AddRange(clients.Select(c => new GlobalSearchResultItemDto("Client", c.Id, c.Name, $"{c.ClientType} • {c.ClientCode}", $"/clients/{c.Id}")));
        }

        if (await _rbacService.HasPermissionAsync(user.Id, RbacModule.Tasks, RbacAction.View))
        {
            var tq = _db.Tasks.Include(t => t.Client).Where(t => t.FirmId == user.FirmId);
            if (scoped != null) tq = tq.Where(t => scoped.Contains(t.ClientId));
            var tasks = await tq.Where(t => t.Title.ToLower().Contains(termLower) || (t.TaskCode != null && t.TaskCode.ToLower().Contains(termLower)))
                .Take(5).ToListAsync();
            results.AddRange(tasks.Select(t => new GlobalSearchResultItemDto("Task", t.Id, t.Title, $"{t.Client.Name} • {t.Status}", $"/tasks/{t.Id}")));
        }

        if (await _rbacService.HasPermissionAsync(user.Id, RbacModule.Invoices, RbacAction.View))
        {
            var invoices = await _db.Invoices.Include(i => i.Client)
                .Where(i => i.FirmId == user.FirmId && (i.InvoiceNumber.ToLower().Contains(termLower) || i.BillToName.ToLower().Contains(termLower)))
                .Take(5).ToListAsync();
            results.AddRange(invoices.Select(i => new GlobalSearchResultItemDto("Invoice", i.Id, i.InvoiceNumber, $"{i.Client.Name} • ₹{i.TotalAmount:N2}", "/billing/invoices")));
        }

        if (await _rbacService.HasPermissionAsync(user.Id, RbacModule.Employees, RbacAction.View))
        {
            var emps = await _db.Users.Where(u => u.FirmId == user.FirmId && u.FullName.ToLower().Contains(termLower))
                .Take(5).ToListAsync();
            results.AddRange(emps.Select(e => new GlobalSearchResultItemDto("Employee", e.Id, e.FullName, e.Designation ?? e.Email ?? "", "/employees")));
        }

        return Ok(new GlobalSearchResponseDto(term, results));
    }
}
