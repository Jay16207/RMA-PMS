using CaPms.Api.Filters;
using CaPms.Application.DTOs.Common;
using CaPms.Application.DTOs.Desk;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Desk;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/desk")]
[Authorize]
public class PrincipalDeskController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public PrincipalDeskController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet("billing-instructions")]
    [RequirePermission(RbacModule.Invoices, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<BillingInstructionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListBillingInstructions()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var items = await _db.BillingInstructions
            .Include(b => b.Client)
            .Include(b => b.DelegatedToUser)
            .Where(b => b.FirmId == user.FirmId)
            .OrderByDescending(b => b.CreatedAt)
            .Take(25)
            .Select(b => new BillingInstructionDto(
                b.Id, b.ClientId, b.Client.Name, b.TaskId, b.BillToName, b.Description,
                b.FeeAmount, b.GstRatePercent, b.IsInterState, b.TotalWithTax,
                b.DelegatedToUserId, b.DelegatedToUser != null ? b.DelegatedToUser.FullName : null,
                b.Status, b.CreatedAt
            ))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("billing-instructions")]
    [RequirePermission(RbacModule.Invoices, RbacAction.Create)]
    [ProducesResponseType(typeof(BillingInstructionDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateBillingInstruction([FromBody] CreateBillingInstructionRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        if (req.FeeAmount <= 0)
            return BadRequest(new ProblemDetails { Title = "Invalid Fee", Detail = "Fee amount must be greater than zero.", Status = 400 });

        var tax = Math.Round(req.FeeAmount * (req.GstRatePercent / 100m), 2);
        var entity = new BillingInstruction
        {
            FirmId = user.FirmId,
            ClientId = req.ClientId,
            TaskId = req.TaskId,
            BillToName = string.IsNullOrWhiteSpace(req.BillToName) ? client.Name : req.BillToName.Trim(),
            Description = req.Description.Trim(),
            FeeAmount = req.FeeAmount,
            GstRatePercent = req.GstRatePercent,
            IsInterState = req.IsInterState,
            TotalWithTax = req.FeeAmount + tax,
            DelegatedToUserId = req.DelegatedToUserId,
            Status = req.DelegatedToUserId.HasValue ? "Delegated" : "QueuedForBilling",
            CreatedBy = user.Id
        };

        _db.BillingInstructions.Add(entity);
        await _db.SaveChangesAsync();

        string? delegateName = null;
        if (req.DelegatedToUserId.HasValue)
            delegateName = await _db.Users.Where(u => u.Id == req.DelegatedToUserId.Value).Select(u => u.FullName).FirstOrDefaultAsync();

        var dto = new BillingInstructionDto(
            entity.Id, entity.ClientId, client.Name, entity.TaskId, entity.BillToName, entity.Description,
            entity.FeeAmount, entity.GstRatePercent, entity.IsInterState, entity.TotalWithTax,
            entity.DelegatedToUserId, delegateName, entity.Status, entity.CreatedAt
        );
        return CreatedAtAction(nameof(ListBillingInstructions), dto);
    }

    [HttpGet("collections-radar")]
    [RequirePermission(RbacModule.Receipts, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<CollectionRadarItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCollectionsRadar()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var today = DateTime.UtcNow.Date;
        var raw = await _db.CollectionFollowUpItems
            .Include(c => c.Client)
            .Where(c => c.FirmId == user.FirmId && !c.IsSettled)
            .OrderByDescending(c => c.OutstandingAmount)
            .ToListAsync();

        var items = raw.Select(c => new CollectionRadarItemDto(
            c.Id, c.ClientId, c.Client.Name, c.Client.ClientCode, c.Client.PrimaryContactEmail,
            c.InvoiceNumber, c.InvoiceDate, c.DueDate,
            Math.Max(0, (today - c.DueDate.Date).Days),
            c.TotalAmount, c.OutstandingAmount, c.AgeingBucket, c.LastRemark, c.NextFollowUpDate
        )).ToList();

        return Ok(items);
    }

    [HttpPut("collections-radar/{id:guid}/follow-up")]
    [RequirePermission(RbacModule.Receipts, RbacAction.Edit)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> LogFollowUp(Guid id, [FromBody] LogCollectionFollowUpRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var item = await _db.CollectionFollowUpItems.FirstOrDefaultAsync(c => c.Id == id && c.FirmId == user.FirmId);
        if (item == null) return NotFound();

        item.LastRemark = req.Remark.Trim();
        item.NextFollowUpDate = req.NextFollowUpDate.HasValue
            ? DateTime.SpecifyKind(req.NextFollowUpDate.Value, DateTimeKind.Utc)
            : DateTime.UtcNow.Date.AddDays(7);
        item.UpdatedBy = user.Id;

        await _db.SaveChangesAsync();
        return Ok(new MessageResponse("Follow-up logged"));
    }

    [HttpPost("collections-radar/export")]
    [RequirePermission(RbacModule.Receipts, RbacAction.Export)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportSelectedCollections([FromBody] ExportCollectionRadarRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var query = _db.CollectionFollowUpItems
            .Include(c => c.Client)
            .Where(c => c.FirmId == user.FirmId && !c.IsSettled);

        if (req.ItemIds.Length > 0)
            query = query.Where(c => req.ItemIds.Contains(c.Id));

        var items = await query.OrderByDescending(c => c.OutstandingAmount).ToListAsync();
        var today = DateTime.UtcNow.Date;

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Collection Radar");
        var headers = new[] { "Client Code", "Client Name", "Invoice No", "Invoice Date", "Due Date", "Days Overdue", "Bucket", "Total (INR)", "Outstanding (INR)", "Last Remark", "Next Follow-Up" };
        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        for (var r = 0; r < items.Count; r++)
        {
            var x = items[r];
            var row = r + 2;
            ws.Cell(row, 1).Value = x.Client.ClientCode ?? string.Empty;
            ws.Cell(row, 2).Value = x.Client.Name;
            ws.Cell(row, 3).Value = x.InvoiceNumber;
            ws.Cell(row, 4).Value = x.InvoiceDate.ToString("dd-MMM-yyyy");
            ws.Cell(row, 5).Value = x.DueDate.ToString("dd-MMM-yyyy");
            ws.Cell(row, 6).Value = Math.Max(0, (today - x.DueDate.Date).Days);
            ws.Cell(row, 7).Value = x.AgeingBucket;
            ws.Cell(row, 8).Value = x.TotalAmount;
            ws.Cell(row, 9).Value = x.OutstandingAmount;
            ws.Cell(row, 10).Value = x.LastRemark ?? string.Empty;
            ws.Cell(row, 11).Value = x.NextFollowUpDate?.ToString("dd-MMM-yyyy") ?? string.Empty;
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"collection-radar-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }
}
