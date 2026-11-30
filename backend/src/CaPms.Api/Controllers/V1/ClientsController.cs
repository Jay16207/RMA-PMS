using CaPms.Api.Filters;
using CaPms.Application.DTOs.Clients;
using CaPms.Application.DTOs.Common;
using CaPms.Application.Interfaces;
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
[Route("api/v1/clients")]
[Authorize]
public class ClientsController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly IRbacService _rbacService;
    private readonly IClientExcelService _excelService;

    public ClientsController(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        IRbacService rbacService,
        IClientExcelService excelService)
    {
        _userManager = userManager;
        _db = db;
        _rbacService = rbacService;
        _excelService = excelService;
    }

    [HttpGet]
    [RequirePermission(RbacModule.Clients, RbacAction.View)]
    [ProducesResponseType(typeof(PagedResult<ClientListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] ClientStatus? status = null,
        [FromQuery] ClientType? clientType = null,
        [FromQuery] Guid? partnerId = null,
        [FromQuery] Guid? managerId = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var query = _db.Clients
            .Include(c => c.Identifiers)
            .Include(c => c.AssignedPartner)
            .Include(c => c.AssignedManager)
            .Where(c => c.FirmId == user.FirmId);

        // Layer 2: Client-level data isolation
        var scopedClientIds = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        if (scopedClientIds != null)
            query = query.Where(c => scopedClientIds.Contains(c.Id));

        if (status.HasValue) query = query.Where(c => c.Status == status.Value);
        if (clientType.HasValue) query = query.Where(c => c.ClientType == clientType.Value);
        if (partnerId.HasValue) query = query.Where(c => c.AssignedPartnerId == partnerId.Value);
        if (managerId.HasValue) query = query.Where(c => c.AssignedManagerId == managerId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.Name.ToLower().Contains(term) ||
                (c.ClientCode != null && c.ClientCode.ToLower().Contains(term)) ||
                (c.PrimaryContactEmail != null && c.PrimaryContactEmail.ToLower().Contains(term)) ||
                c.Identifiers.Any(i => i.Value.ToLower().Contains(term)));
        }

        var total = await query.CountAsync();
        var raw = await query
            .OrderBy(c => c.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = raw.Select(c => new ClientListItemDto(
            c.Id, c.ClientCode, c.Name, c.ClientType, c.Status,
            c.PrimaryContactName, c.PrimaryContactEmail,
            c.Identifiers.FirstOrDefault(i => i.IdentifierType == IdentifierType.PAN)?.Value,
            c.Identifiers.FirstOrDefault(i => i.IdentifierType == IdentifierType.GSTIN)?.Value,
            c.City, c.State,
            c.AssignedPartnerId, c.AssignedPartner?.FullName,
            c.AssignedManagerId, c.AssignedManager?.FullName,
            c.CreatedAt
        )).ToList();

        return Ok(new PagedResult<ClientListItemDto>(items, total, page, pageSize));
    }

    [HttpPost]
    [RequirePermission(RbacModule.Clients, RbacAction.Create)]
    [ProducesResponseType(typeof(ClientDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateClientRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (!string.IsNullOrWhiteSpace(req.Pan))
        {
            var normalizedPan = req.Pan.Trim().ToUpperInvariant();
            var panExists = await _db.ClientIdentifiers
                .AnyAsync(ci => ci.IdentifierType == IdentifierType.PAN
                    && ci.Value == normalizedPan
                    && ci.Client.FirmId == user.FirmId
                    && ci.Client.DeletedAt == null);
            if (panExists)
                return Conflict(new ProblemDetails { Title = "Duplicate PAN", Detail = $"A client with PAN {normalizedPan} already exists.", Status = 409 });
        }

        var client = new Client
        {
            FirmId = user.FirmId,
            ClientCode = req.ClientCode,
            Name = req.Name.Trim(),
            ClientType = req.ClientType,
            Constitution = req.Constitution,
            Status = ClientStatus.Active,
            PrimaryContactName = req.PrimaryContactName,
            PrimaryContactEmail = req.PrimaryContactEmail,
            PrimaryContactPhone = req.PrimaryContactPhone,
            AddressLine1 = req.AddressLine1,
            AddressLine2 = req.AddressLine2,
            City = req.City,
            State = req.State,
            StateCode = req.StateCode,
            Pincode = req.Pincode,
            AssignedPartnerId = req.AssignedPartnerId,
            AssignedManagerId = req.AssignedManagerId,
            OnboardedAt = DateTime.UtcNow,
            CreatedBy = user.Id
        };

        _db.Clients.Add(client);

        if (!string.IsNullOrWhiteSpace(req.Pan))
            _db.ClientIdentifiers.Add(new ClientIdentifier { ClientId = client.Id, IdentifierType = IdentifierType.PAN, Value = req.Pan.Trim().ToUpperInvariant(), IsPrimary = true });
        if (!string.IsNullOrWhiteSpace(req.Tan))
            _db.ClientIdentifiers.Add(new ClientIdentifier { ClientId = client.Id, IdentifierType = IdentifierType.TAN, Value = req.Tan.Trim().ToUpperInvariant() });
        if (!string.IsNullOrWhiteSpace(req.Gstin))
            _db.ClientIdentifiers.Add(new ClientIdentifier { ClientId = client.Id, IdentifierType = IdentifierType.GSTIN, Value = req.Gstin.Trim().ToUpperInvariant(), StateCode = req.StateCode, IsPrimary = true });
        if (!string.IsNullOrWhiteSpace(req.Cin))
            _db.ClientIdentifiers.Add(new ClientIdentifier { ClientId = client.Id, IdentifierType = IdentifierType.CIN, Value = req.Cin.Trim().ToUpperInvariant() });

        await _db.SaveChangesAsync();

        var detail = await LoadDetailAsync(client.Id, user.FirmId);
        return CreatedAtAction(nameof(GetById), new { id = client.Id }, detail);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission(RbacModule.Clients, RbacAction.View)]
    [ProducesResponseType(typeof(ClientDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, id))
            return Forbid();

        var detail = await LoadDetailAsync(id, user.FirmId);
        if (detail == null) return NotFound();
        return Ok(detail);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(RbacModule.Clients, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateClientRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, id))
            return Forbid();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == id && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        client.Name = req.Name ?? client.Name;
        client.ClientCode = req.ClientCode ?? client.ClientCode;
        if (req.ClientType.HasValue) client.ClientType = req.ClientType.Value;
        if (req.Status.HasValue) client.Status = req.Status.Value;
        client.Constitution = req.Constitution ?? client.Constitution;
        client.PrimaryContactName = req.PrimaryContactName ?? client.PrimaryContactName;
        client.PrimaryContactEmail = req.PrimaryContactEmail ?? client.PrimaryContactEmail;
        client.PrimaryContactPhone = req.PrimaryContactPhone ?? client.PrimaryContactPhone;
        client.AddressLine1 = req.AddressLine1 ?? client.AddressLine1;
        client.AddressLine2 = req.AddressLine2 ?? client.AddressLine2;
        client.City = req.City ?? client.City;
        client.State = req.State ?? client.State;
        client.StateCode = req.StateCode ?? client.StateCode;
        client.Pincode = req.Pincode ?? client.Pincode;
        client.AssignedPartnerId = req.AssignedPartnerId ?? client.AssignedPartnerId;
        client.AssignedManagerId = req.AssignedManagerId ?? client.AssignedManagerId;
        client.UpdatedBy = user.Id;

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Client updated"));
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission(RbacModule.Clients, RbacAction.Delete)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SoftDelete(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == id && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        client.DeletedAt = DateTime.UtcNow;
        client.Status = ClientStatus.Closed;
        client.UpdatedBy = user.Id;
        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Client deactivated"));
    }

    [HttpPost("{id:guid}/identifiers")]
    [RequirePermission(RbacModule.Clients, RbacAction.Edit)]
    [ProducesResponseType(typeof(ClientIdentifierDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddIdentifier(Guid id, [FromBody] AddIdentifierRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == id && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var val = req.Value.Trim().ToUpperInvariant();
        if (req.IdentifierType == IdentifierType.PAN)
        {
            var exists = await _db.ClientIdentifiers.AnyAsync(ci =>
                ci.IdentifierType == IdentifierType.PAN && ci.Value == val
                && ci.Client.FirmId == user.FirmId && ci.Client.DeletedAt == null && ci.ClientId != id);
            if (exists)
                return Conflict(new ProblemDetails { Title = "Duplicate PAN", Detail = $"PAN {val} is already assigned to another client.", Status = 409 });
        }

        var identifier = new ClientIdentifier
        {
            ClientId = id,
            IdentifierType = req.IdentifierType,
            Value = val,
            StateCode = req.StateCode,
            IsPrimary = req.IsPrimary,
            CreatedBy = user.Id
        };
        _db.ClientIdentifiers.Add(identifier);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id }, new ClientIdentifierDto(identifier.Id, identifier.IdentifierType, identifier.Value, identifier.StateCode, identifier.IsPrimary, identifier.IsActive));
    }

    [HttpPost("{id:guid}/branches")]
    [RequirePermission(RbacModule.Clients, RbacAction.Edit)]
    [ProducesResponseType(typeof(ClientBranchDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddBranch(Guid id, [FromBody] AddClientBranchRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == id && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var branch = new ClientBranch { ClientId = id, Name = req.Name, Gstin = req.Gstin?.ToUpperInvariant(), StateCode = req.StateCode, Address = req.Address, CreatedBy = user.Id };
        _db.ClientBranches.Add(branch);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id }, new ClientBranchDto(branch.Id, branch.Name, branch.Gstin, branch.StateCode, branch.Address, branch.IsActive));
    }

    [HttpPost("{id:guid}/contacts")]
    [RequirePermission(RbacModule.Clients, RbacAction.Edit)]
    [ProducesResponseType(typeof(ClientContactDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddContact(Guid id, [FromBody] AddClientContactRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == id && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var contact = new ClientContact { ClientId = id, Name = req.Name, Designation = req.Designation, Email = req.Email, Phone = req.Phone, IsPrimary = req.IsPrimary, CreatedBy = user.Id };
        _db.ClientContacts.Add(contact);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id }, new ClientContactDto(contact.Id, contact.Name, contact.Designation, contact.Email, contact.Phone, contact.IsPrimary));
    }

    [HttpPost("{id:guid}/notes")]
    [RequirePermission(RbacModule.Clients, RbacAction.Edit)]
    [ProducesResponseType(typeof(ClientNoteDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddNote(Guid id, [FromBody] AddClientNoteRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == id && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var note = new ClientNote { ClientId = id, Content = req.Content, IsPinned = req.IsPinned, CreatedBy = user.Id };
        _db.ClientNotes.Add(note);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id }, new ClientNoteDto(note.Id, note.Content, note.IsPinned, note.CreatedAt, note.CreatedBy));
    }

    [HttpPost("import")]
    [RequirePermission(RbacModule.Clients, RbacAction.Create)]
    [ProducesResponseType(typeof(ClientImportResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportExcel(IFormFile file, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        if (file == null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Empty File", Detail = "Please upload a valid .xlsx file.", Status = 400 });

        await using var stream = file.OpenReadStream();
        var result = await _excelService.ImportClientsAsync(stream, user.FirmId, user.Id, ct);
        return Ok(result);
    }

    [HttpGet("export")]
    [RequirePermission(RbacModule.Clients, RbacAction.Export)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportExcel(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var scoped = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId, ct);
        var bytes = await _excelService.ExportClientsAsync(user.FirmId, scoped, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"clients-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    private async Task<ClientDetailDto?> LoadDetailAsync(Guid id, Guid firmId)
    {
        var c = await _db.Clients
            .Include(x => x.Identifiers)
            .Include(x => x.Contacts)
            .Include(x => x.ClientBranches)
            .Include(x => x.Notes)
            .FirstOrDefaultAsync(x => x.Id == id && x.FirmId == firmId);

        if (c == null) return null;

        return new ClientDetailDto(
            c.Id, c.ClientCode, c.Name, c.ClientType, c.Status, c.Constitution,
            c.PrimaryContactName, c.PrimaryContactEmail, c.PrimaryContactPhone,
            c.AddressLine1, c.AddressLine2, c.City, c.State, c.StateCode, c.Pincode,
            c.AssignedPartnerId, c.AssignedManagerId, c.OnboardedAt,
            c.Identifiers.Select(i => new ClientIdentifierDto(i.Id, i.IdentifierType, i.Value, i.StateCode, i.IsPrimary, i.IsActive)).ToList(),
            c.Contacts.Select(x => new ClientContactDto(x.Id, x.Name, x.Designation, x.Email, x.Phone, x.IsPrimary)).ToList(),
            c.ClientBranches.Select(b => new ClientBranchDto(b.Id, b.Name, b.Gstin, b.StateCode, b.Address, b.IsActive)).ToList(),
            c.Notes.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.CreatedAt)
                .Select(n => new ClientNoteDto(n.Id, n.Content, n.IsPinned, n.CreatedAt, n.CreatedBy)).ToList()
        );
    }
}
