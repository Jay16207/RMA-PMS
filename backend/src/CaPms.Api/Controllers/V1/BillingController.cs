using CaPms.Api.Filters;
using CaPms.Application.DTOs.Billing;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Billing;
using CaPms.Domain.Entities.Desk;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/billing")]
[Authorize]
public class BillingController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IPdfExportService _pdf;

    public BillingController(AppDbContext db, UserManager<ApplicationUser> userManager, IPdfExportService pdf)
    {
        _db = db;
        _userManager = userManager;
        _pdf = pdf;
    }

    // ─── Fee Arrangements ───
    [HttpGet("fees")]
    [RequirePermission(RbacModule.Invoices, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<FeeArrangementListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFeeArrangements([FromQuery] Guid? clientId = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var q = _db.FeeArrangements
            .Include(f => f.Engagement).ThenInclude(e => e.Client)
            .Where(f => f.Engagement.FirmId == user.FirmId);

        if (clientId.HasValue) q = q.Where(f => f.Engagement.ClientId == clientId.Value);

        var items = await q.OrderByDescending(f => f.CreatedAt)
            .Select(f => new FeeArrangementListDto(
                f.Id, f.EngagementId, f.Engagement.Name, f.Engagement.ClientId, f.Engagement.Client.Name,
                f.FeeType, f.BillingFrequency, f.TotalAmount, f.HourlyRate, f.RetainerAmount,
                f.EffectiveFrom, f.EffectiveTo, f.Terms, f.IsApproved, f.ApprovedAt))
            .ToListAsync();

        return Ok(items);
    }

    // ─── Invoices ───
    [HttpGet("invoices")]
    [RequirePermission(RbacModule.Invoices, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<InvoiceListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListInvoices(
        [FromQuery] Guid? clientId = null,
        [FromQuery] InvoiceStatus? status = null,
        [FromQuery] string? financialYear = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var q = _db.Invoices
            .Include(i => i.Client)
            .Include(i => i.Preparer)
            .Include(i => i.Approver)
            .Where(i => i.FirmId == user.FirmId);

        if (clientId.HasValue) q = q.Where(i => i.ClientId == clientId.Value);
        if (status.HasValue) q = q.Where(i => i.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(financialYear)) q = q.Where(i => i.FinancialYear == financialYear);

        var items = await q.OrderByDescending(i => i.InvoiceDate).ThenByDescending(i => i.InvoiceNumber)
            .Select(i => new InvoiceListDto(
                i.Id, i.InvoiceNumber, i.ClientId, i.Client.Name, i.BillToGstin, i.BillToStateCode, i.IsInterState,
                i.InvoiceDate, i.DueDate, i.FinancialYear, i.Status,
                i.SubTotal, i.DiscountAmount, i.TaxableAmount, i.CgstAmount, i.SgstAmount, i.IgstAmount,
                i.TotalAmount, i.PaidAmount, i.AdvanceAdjustedAmount, i.CreditNoteAdjustedAmount, i.WriteOffAmount,
                i.BalanceAmount, i.PreparerId, i.Preparer.FullName, i.ApproverId, i.Approver != null ? i.Approver.FullName : null))
            .ToListAsync();

        return Ok(items);
    }

    [HttpGet("invoices/{id:guid}")]
    [RequirePermission(RbacModule.Invoices, RbacAction.View)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvoice(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var inv = await _db.Invoices
            .Include(i => i.Client)
            .Include(i => i.Preparer)
            .Include(i => i.Approver)
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id && i.FirmId == user.FirmId);
        if (inv == null) return NotFound();

        return Ok(MapDetail(inv));
    }

    [HttpPost("invoices")]
    [RequirePermission(RbacModule.Invoices, RbacAction.Create)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateInvoice([FromBody] CreateInvoiceRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients
            .Include(c => c.Identifiers)
            .FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        if (req.LineItems == null || req.LineItems.Count == 0)
            return BadRequest(new ProblemDetails { Title = "No Line Items", Detail = "At least one invoice line item is required.", Status = 400 });

        var firm = await _db.Firms.FirstOrDefaultAsync(f => f.Id == user.FirmId);
        var firmStateCode = firm?.StateCode ?? "24";
        var posState = string.IsNullOrWhiteSpace(req.PlaceOfSupplyStateCode)
            ? (client.StateCode ?? firmStateCode)
            : req.PlaceOfSupplyStateCode.Trim();
        var isInterState = !string.Equals(posState, firmStateCode, StringComparison.OrdinalIgnoreCase);

        var series = await _db.InvoiceSeries.FirstOrDefaultAsync(s => s.FirmId == user.FirmId && s.FinancialYear == req.FinancialYear && s.IsActive);
        if (series == null)
        {
            series = new InvoiceSeries { FirmId = user.FirmId, FinancialYear = req.FinancialYear, Prefix = $"RMA/{req.FinancialYear}/", NextSequence = 1, IsActive = true };
            _db.InvoiceSeries.Add(series);
        }
        var invNumber = $"{series.Prefix}{series.NextSequence:D3}";
        series.NextSequence++;

        var clientGstin = string.IsNullOrWhiteSpace(req.BillToGstin)
            ? client.Identifiers.FirstOrDefault(i => i.IdentifierType == IdentifierType.GSTIN && i.IsActive)?.Value
            : req.BillToGstin.Trim().ToUpperInvariant();

        var inv = new Invoice
        {
            FirmId = user.FirmId,
            InvoiceNumber = invNumber,
            ClientId = client.Id,
            EngagementId = req.EngagementId,
            TaskId = req.TaskId,
            BillingInstructionId = req.BillingInstructionId,
            BillToName = string.IsNullOrWhiteSpace(req.BillToName) ? client.Name : req.BillToName.Trim(),
            BillToGstin = clientGstin,
            BillToAddress = string.IsNullOrWhiteSpace(req.BillToAddress) ? $"{client.AddressLine1}, {client.City}" : req.BillToAddress.Trim(),
            BillToStateCode = posState,
            FirmStateCode = firmStateCode,
            PlaceOfSupplyCode = posState,
            IsInterState = isInterState,
            InvoiceDate = DateTime.SpecifyKind(req.InvoiceDate, DateTimeKind.Utc),
            DueDate = DateTime.SpecifyKind(req.DueDate, DateTimeKind.Utc),
            FinancialYear = req.FinancialYear,
            Status = req.SubmitForApproval ? InvoiceStatus.PendingApproval : InvoiceStatus.Draft,
            AdvanceAdjustedAmount = Math.Max(0m, Math.Round(req.AdvanceAdjustedAmount, 2)),
            PreparerId = user.Id,
            Notes = req.Notes?.Trim()
        };

        decimal subTotal = 0m, discountTotal = 0m, taxableTotal = 0m, cgstTotal = 0m, sgstTotal = 0m, igstTotal = 0m;
        foreach (var l in req.LineItems)
        {
            var gross = Math.Round(l.Quantity * l.UnitPrice, 2, MidpointRounding.AwayFromZero);
            var disc = Math.Min(gross, Math.Max(0m, Math.Round(l.DiscountAmount, 2, MidpointRounding.AwayFromZero)));
            var taxable = gross - disc;
            var gstAmt = Math.Round(taxable * (l.GstRatePercent / 100m), 2, MidpointRounding.AwayFromZero);
            var cgst = isInterState ? 0m : Math.Round(gstAmt / 2m, 2, MidpointRounding.AwayFromZero);
            var sgst = isInterState ? 0m : gstAmt - cgst;
            var igst = isInterState ? gstAmt : 0m;
            var lineTotal = taxable + gstAmt;

            inv.LineItems.Add(new InvoiceLineItem
            {
                ServiceId = l.ServiceId,
                Description = l.Description.Trim(),
                HsnSacCode = string.IsNullOrWhiteSpace(l.HsnSacCode) ? "998231" : l.HsnSacCode.Trim(),
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountAmount = disc,
                TaxableAmount = taxable,
                GstRatePercent = l.GstRatePercent,
                CgstAmount = cgst,
                SgstAmount = sgst,
                IgstAmount = igst,
                LineTotal = lineTotal
            });

            subTotal += gross;
            discountTotal += disc;
            taxableTotal += taxable;
            cgstTotal += cgst;
            sgstTotal += sgst;
            igstTotal += igst;
        }

        inv.SubTotal = subTotal;
        inv.DiscountAmount = discountTotal;
        inv.TaxableAmount = taxableTotal;
        inv.CgstAmount = cgstTotal;
        inv.SgstAmount = sgstTotal;
        inv.IgstAmount = igstTotal;
        inv.TotalAmount = taxableTotal + cgstTotal + sgstTotal + igstTotal;
        inv.BalanceAmount = Math.Max(0m, inv.TotalAmount - inv.AdvanceAdjustedAmount);

        _db.Invoices.Add(inv);

        if (req.BillingInstructionId.HasValue)
        {
            var bi = await _db.BillingInstructions.FirstOrDefaultAsync(b => b.Id == req.BillingInstructionId.Value);
            if (bi != null) bi.Status = "DraftIssued";
        }

        await _db.SaveChangesAsync();
        await _db.Entry(inv).Reference(i => i.Client).LoadAsync();
        await _db.Entry(inv).Reference(i => i.Preparer).LoadAsync();

        return StatusCode(201, MapDetail(inv));
    }

    [HttpPost("invoices/{id:guid}/submit")]
    [RequirePermission(RbacModule.Invoices, RbacAction.Edit)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitInvoice(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var inv = await _db.Invoices.Include(i => i.Client).Include(i => i.Preparer).Include(i => i.Approver).Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id && i.FirmId == user.FirmId);
        if (inv == null) return NotFound();

        if (inv.Status != InvoiceStatus.Draft)
            return BadRequest(new ProblemDetails { Title = "Invalid Transition", Detail = "Only Draft invoices can be submitted.", Status = 400 });

        inv.Status = InvoiceStatus.PendingApproval;
        await _db.SaveChangesAsync();
        return Ok(MapDetail(inv));
    }

    [HttpPost("invoices/{id:guid}/approve")]
    [RequirePermission(RbacModule.Invoices, RbacAction.Approve)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveAndIssueInvoice(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var inv = await _db.Invoices.Include(i => i.Client).Include(i => i.Preparer).Include(i => i.Approver).Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id && i.FirmId == user.FirmId);
        if (inv == null) return NotFound();

        if (inv.PreparerId == user.Id)
        {
            return StatusCode(403, new ProblemDetails
            {
                Title = "Maker-Checker Violation",
                Detail = "Invoice preparer cannot approve and issue their own invoice.",
                Status = 403
            });
        }

        if (inv.Status != InvoiceStatus.PendingApproval && inv.Status != InvoiceStatus.Draft)
            return BadRequest(new ProblemDetails { Title = "Invalid State", Detail = $"Cannot approve invoice in status {inv.Status}.", Status = 400 });

        inv.Status = inv.BalanceAmount == 0m ? InvoiceStatus.Paid : InvoiceStatus.Issued;
        inv.ApproverId = user.Id;
        inv.ApprovedAt = DateTime.UtcNow;
        inv.IssuedAt = DateTime.UtcNow;

        // Distinct Revenue Recognition Ledger entry (Excl. GST)
        if (!await _db.RevenueRecognitions.AnyAsync(r => r.InvoiceId == inv.Id))
        {
            _db.RevenueRecognitions.Add(new RevenueRecognition
            {
                FirmId = inv.FirmId,
                ClientId = inv.ClientId,
                EngagementId = inv.EngagementId,
                InvoiceId = inv.Id,
                TaskId = inv.TaskId,
                FinancialYear = inv.FinancialYear,
                RecognitionDate = inv.InvoiceDate,
                Amount = inv.TaxableAmount,
                PolicyBasis = "AtIssuance",
                Notes = $"Recognized upon issuance of {inv.InvoiceNumber}",
                RecordedById = user.Id
            });
        }

        // Sync Collection Radar if unpaid
        if (inv.BalanceAmount > 0 && !await _db.CollectionFollowUpItems.AnyAsync(c => c.InvoiceNumber == inv.InvoiceNumber && c.FirmId == inv.FirmId))
        {
            _db.CollectionFollowUpItems.Add(new CollectionFollowUpItem
            {
                FirmId = inv.FirmId,
                ClientId = inv.ClientId,
                InvoiceNumber = inv.InvoiceNumber,
                InvoiceDate = inv.InvoiceDate,
                DueDate = inv.DueDate,
                TotalAmount = inv.TotalAmount,
                OutstandingAmount = inv.BalanceAmount,
                AgeingBucket = ComputeBucket(inv.DueDate)
            });
        }

        await _db.SaveChangesAsync();
        await _db.Entry(inv).Reference(i => i.Approver).LoadAsync();
        return Ok(MapDetail(inv));
    }

    [HttpPost("invoices/{id:guid}/write-off")]
    [RequirePermission(RbacModule.WriteOffs, RbacAction.Approve)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> WriteOffInvoice(Guid id, [FromBody] WriteOffOrCancelInvoiceRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var inv = await _db.Invoices.Include(i => i.Client).Include(i => i.Preparer).Include(i => i.Approver).Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id && i.FirmId == user.FirmId);
        if (inv == null) return NotFound();

        if (inv.PreparerId == user.Id)
            return StatusCode(403, new ProblemDetails { Title = "Maker-Checker Violation", Detail = "Creator cannot write off their own invoice.", Status = 403 });

        inv.WriteOffAmount = inv.BalanceAmount;
        inv.BalanceAmount = 0m;
        inv.Status = InvoiceStatus.WrittenOff;
        inv.CancellationReason = req.Reason.Trim();
        await _db.SaveChangesAsync();
        return Ok(MapDetail(inv));
    }

    [HttpPost("invoices/{id:guid}/cancel")]
    [RequirePermission(RbacModule.Invoices, RbacAction.Cancel)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelInvoice(Guid id, [FromBody] WriteOffOrCancelInvoiceRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var inv = await _db.Invoices.Include(i => i.Client).Include(i => i.Preparer).Include(i => i.Approver).Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id && i.FirmId == user.FirmId);
        if (inv == null) return NotFound();

        if (inv.PaidAmount > 0m)
            return BadRequest(new ProblemDetails { Title = "Payments Recorded", Detail = "Cannot cancel an invoice that already has allocated receipts; raise a Credit Note instead.", Status = 400 });

        if (inv.PreparerId == user.Id && inv.Status != InvoiceStatus.Draft)
            return StatusCode(403, new ProblemDetails { Title = "Maker-Checker Violation", Detail = "Creator cannot cancel an issued invoice.", Status = 403 });

        inv.Status = InvoiceStatus.Cancelled;
        inv.BalanceAmount = 0m;
        inv.CancellationReason = req.Reason.Trim();
        var radar = await _db.CollectionFollowUpItems.FirstOrDefaultAsync(c => c.InvoiceNumber == inv.InvoiceNumber && c.FirmId == user.FirmId);
        if (radar != null) radar.IsSettled = true;

        await _db.SaveChangesAsync();
        return Ok(MapDetail(inv));
    }

    [HttpGet("invoices/{id:guid}/pdf")]
    [RequirePermission(RbacModule.Invoices, RbacAction.Export)]
    public async Task<IActionResult> DownloadInvoicePdf(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var inv = await _db.Invoices.Include(i => i.Client).Include(i => i.Preparer).Include(i => i.Approver).Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id && i.FirmId == user.FirmId);
        if (inv == null) return NotFound();

        var firm = await _db.Firms.FirstOrDefaultAsync(f => f.Id == user.FirmId);
        var bytes = _pdf.GenerateGstInvoicePdf(
            MapDetail(inv),
            firm?.Name ?? "RMA & Associates Chartered Accountants",
            $"{firm?.AddressLine1}, {firm?.City}, {firm?.State} - {firm?.Pincode}",
            firm?.Gstin,
            firm?.Pan);

        return File(bytes, "application/pdf", $"{inv.InvoiceNumber.Replace('/', '-')}.pdf");
    }

    [HttpGet("clients/{clientId:guid}/statement-pdf")]
    [RequirePermission(RbacModule.Invoices, RbacAction.Export)]
    public async Task<IActionResult> DownloadClientStatementPdf(Guid clientId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.Include(c => c.Identifiers)
            .FirstOrDefaultAsync(c => c.Id == clientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var invoices = await _db.Invoices
            .Include(i => i.Preparer)
            .Include(i => i.Approver)
            .Where(i => i.ClientId == clientId && i.Status != InvoiceStatus.Cancelled && i.Status != InvoiceStatus.Draft)
            .OrderBy(i => i.InvoiceDate)
            .Select(i => new InvoiceListDto(
                i.Id, i.InvoiceNumber, i.ClientId, client.Name, i.BillToGstin, i.BillToStateCode, i.IsInterState,
                i.InvoiceDate, i.DueDate, i.FinancialYear, i.Status,
                i.SubTotal, i.DiscountAmount, i.TaxableAmount, i.CgstAmount, i.SgstAmount, i.IgstAmount,
                i.TotalAmount, i.PaidAmount, i.AdvanceAdjustedAmount, i.CreditNoteAdjustedAmount, i.WriteOffAmount,
                i.BalanceAmount, i.PreparerId, i.Preparer.FullName, i.ApproverId, i.Approver != null ? i.Approver.FullName : null))
            .ToListAsync();

        var receipts = await _db.Receipts
            .Include(r => r.RecordedBy)
            .Include(r => r.Allocations).ThenInclude(a => a.Invoice)
            .Where(r => r.ClientId == clientId)
            .OrderBy(r => r.ReceiptDate)
            .Select(r => new ReceiptDto(
                r.Id, r.ReceiptNumber, r.ClientId, client.Name, r.ReceiptDate, r.PaymentMode, r.ReferenceNo, r.BankName,
                r.Amount, r.AllocatedAmount, r.UnallocatedAmount, r.IsAdvance, r.RefundedAmount, r.Notes, r.RecordedBy.FullName,
                r.Allocations.Select(a => new ReceiptAllocationDto(a.Id, a.InvoiceId, a.Invoice.InvoiceNumber, a.AllocatedAmount, a.AllocatedAt)).ToList()))
            .ToListAsync();

        var gstin = client.Identifiers.FirstOrDefault(i => i.IdentifierType == IdentifierType.GSTIN && i.IsActive)?.Value;
        var totalOut = invoices.Sum(i => i.BalanceAmount);
        var bytes = _pdf.GenerateClientStatementPdf(client.Name, gstin, invoices, receipts, totalOut);

        return File(bytes, "application/pdf", $"statement-{client.ClientCode ?? client.Id.ToString()[..8]}.pdf");
    }

    // ─── Credit / Debit Notes ───
    [HttpGet("credit-notes")]
    [RequirePermission(RbacModule.CreditNotes, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<CreditDebitNoteDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCreditDebitNotes()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var items = await _db.CreditDebitNotes
            .Include(n => n.Invoice)
            .Include(n => n.Client)
            .Include(n => n.Preparer)
            .Include(n => n.Approver)
            .Where(n => n.FirmId == user.FirmId)
            .OrderByDescending(n => n.NoteDate)
            .Select(n => new CreditDebitNoteDto(
                n.Id, n.NoteNumber, n.NoteType, n.InvoiceId, n.Invoice.InvoiceNumber, n.ClientId, n.Client.Name,
                n.NoteDate, n.FinancialYear, n.Reason, n.TaxableAmount, n.CgstAmount, n.SgstAmount, n.IgstAmount,
                n.TotalAmount, n.Status, n.PreparerId, n.Preparer.FullName, n.ApproverId, n.Approver != null ? n.Approver.FullName : null))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("credit-notes")]
    [RequirePermission(RbacModule.CreditNotes, RbacAction.Create)]
    [ProducesResponseType(typeof(CreditDebitNoteDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateCreditDebitNote([FromBody] CreateCreditDebitNoteRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var inv = await _db.Invoices.Include(i => i.Client).FirstOrDefaultAsync(i => i.Id == req.InvoiceId && i.FirmId == user.FirmId);
        if (inv == null) return NotFound();

        if (req.TaxableAmount <= 0)
            return BadRequest(new ProblemDetails { Title = "Invalid Amount", Detail = "Taxable amount must be positive.", Status = 400 });

        var gst = Math.Round(req.TaxableAmount * (req.GstRatePercent / 100m), 2, MidpointRounding.AwayFromZero);
        var cgst = inv.IsInterState ? 0m : Math.Round(gst / 2m, 2, MidpointRounding.AwayFromZero);
        var sgst = inv.IsInterState ? 0m : gst - cgst;
        var igst = inv.IsInterState ? gst : 0m;
        var total = req.TaxableAmount + gst;
        var count = await _db.CreditDebitNotes.CountAsync(n => n.FirmId == user.FirmId) + 1;
        var isDebit = string.Equals(req.NoteType, "DebitNote", StringComparison.OrdinalIgnoreCase);

        var note = new CreditDebitNote
        {
            FirmId = user.FirmId,
            NoteNumber = $"{(isDebit ? "DN" : "CN")}/{inv.FinancialYear}/{count:D3}",
            NoteType = isDebit ? "DebitNote" : "CreditNote",
            InvoiceId = inv.Id,
            ClientId = inv.ClientId,
            NoteDate = DateTime.UtcNow,
            FinancialYear = inv.FinancialYear,
            Reason = req.Reason.Trim(),
            TaxableAmount = req.TaxableAmount,
            CgstAmount = cgst,
            SgstAmount = sgst,
            IgstAmount = igst,
            TotalAmount = total,
            Status = InvoiceStatus.PendingApproval,
            PreparerId = user.Id
        };

        _db.CreditDebitNotes.Add(note);
        await _db.SaveChangesAsync();

        return StatusCode(201, new CreditDebitNoteDto(
            note.Id, note.NoteNumber, note.NoteType, inv.Id, inv.InvoiceNumber, inv.ClientId, inv.Client.Name,
            note.NoteDate, note.FinancialYear, note.Reason, note.TaxableAmount, note.CgstAmount, note.SgstAmount, note.IgstAmount,
            note.TotalAmount, note.Status, user.Id, user.FullName, null, null));
    }

    [HttpPost("credit-notes/{id:guid}/approve")]
    [RequirePermission(RbacModule.CreditNotes, RbacAction.Approve)]
    [ProducesResponseType(typeof(CreditDebitNoteDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveCreditDebitNote(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var note = await _db.CreditDebitNotes
            .Include(n => n.Invoice)
            .Include(n => n.Client)
            .Include(n => n.Preparer)
            .FirstOrDefaultAsync(n => n.Id == id && n.FirmId == user.FirmId);
        if (note == null) return NotFound();

        if (note.PreparerId == user.Id)
            return StatusCode(403, new ProblemDetails { Title = "Maker-Checker Violation", Detail = "Preparer cannot approve their own Credit/Debit Note.", Status = 403 });

        note.Status = InvoiceStatus.Issued;
        note.ApproverId = user.Id;
        note.ApprovedAt = DateTime.UtcNow;

        if (note.NoteType == "CreditNote")
        {
            var adj = Math.Min(note.TotalAmount, note.Invoice.BalanceAmount);
            note.Invoice.CreditNoteAdjustedAmount += adj;
            note.Invoice.BalanceAmount -= adj;
            if (note.Invoice.BalanceAmount == 0m && note.Invoice.Status is InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid)
                note.Invoice.Status = InvoiceStatus.Paid;
        }
        else
        {
            note.Invoice.TotalAmount += note.TotalAmount;
            note.Invoice.BalanceAmount += note.TotalAmount;
        }

        await _db.SaveChangesAsync();
        return Ok(new CreditDebitNoteDto(
            note.Id, note.NoteNumber, note.NoteType, note.InvoiceId, note.Invoice.InvoiceNumber, note.ClientId, note.Client.Name,
            note.NoteDate, note.FinancialYear, note.Reason, note.TaxableAmount, note.CgstAmount, note.SgstAmount, note.IgstAmount,
            note.TotalAmount, note.Status, note.PreparerId, note.Preparer.FullName, user.Id, user.FullName));
    }

    // ─── Receipts & Allocations ───
    [HttpGet("receipts")]
    [RequirePermission(RbacModule.Receipts, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<ReceiptDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListReceipts([FromQuery] Guid? clientId = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var q = _db.Receipts
            .Include(r => r.Client)
            .Include(r => r.RecordedBy)
            .Include(r => r.Allocations).ThenInclude(a => a.Invoice)
            .Where(r => r.FirmId == user.FirmId);

        if (clientId.HasValue) q = q.Where(r => r.ClientId == clientId.Value);

        var items = await q.OrderByDescending(r => r.ReceiptDate)
            .Select(r => new ReceiptDto(
                r.Id, r.ReceiptNumber, r.ClientId, r.Client.Name, r.ReceiptDate, r.PaymentMode, r.ReferenceNo, r.BankName,
                r.Amount, r.AllocatedAmount, r.UnallocatedAmount, r.IsAdvance, r.RefundedAmount, r.Notes, r.RecordedBy.FullName,
                r.Allocations.Select(a => new ReceiptAllocationDto(a.Id, a.InvoiceId, a.Invoice.InvoiceNumber, a.AllocatedAmount, a.AllocatedAt)).ToList()))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("receipts")]
    [RequirePermission(RbacModule.Receipts, RbacAction.Create)]
    [ProducesResponseType(typeof(ReceiptDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateReceipt([FromBody] CreateReceiptRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        if (req.Amount <= 0)
            return BadRequest(new ProblemDetails { Title = "Invalid Receipt Amount", Detail = "Receipt amount must be positive.", Status = 400 });

        var requestedAllocSum = req.Allocations.Sum(a => a.Amount);
        if (requestedAllocSum > req.Amount)
            return BadRequest(new ProblemDetails { Title = "Over-Allocation Rejected", Detail = "Total allocated amount cannot exceed receipt amount.", Status = 400 });

        var count = await _db.Receipts.CountAsync(r => r.FirmId == user.FirmId) + 1;
        var rec = new Receipt
        {
            FirmId = user.FirmId,
            ReceiptNumber = $"RCT/26-27/{count:D3}",
            ClientId = client.Id,
            ReceiptDate = DateTime.SpecifyKind(req.ReceiptDate, DateTimeKind.Utc),
            PaymentMode = req.PaymentMode,
            ReferenceNo = req.ReferenceNo?.Trim(),
            BankName = req.BankName?.Trim(),
            Amount = req.Amount,
            AllocatedAmount = 0m,
            UnallocatedAmount = req.Amount,
            IsAdvance = req.IsAdvance || requestedAllocSum == 0m,
            Notes = req.Notes?.Trim(),
            RecordedById = user.Id
        };

        foreach (var alloc in req.Allocations.Where(a => a.Amount > 0))
        {
            var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == alloc.InvoiceId && i.FirmId == user.FirmId && i.ClientId == client.Id);
            if (inv == null)
                return BadRequest(new ProblemDetails { Title = "Invalid Invoice", Detail = $"Invoice {alloc.InvoiceId} not found for client.", Status = 400 });

            if (alloc.Amount > inv.BalanceAmount)
                return BadRequest(new ProblemDetails { Title = "Invoice Over-Allocation Rejected", Detail = $"Cannot allocate ₹{alloc.Amount:N2} to {inv.InvoiceNumber}; remaining balance is ₹{inv.BalanceAmount:N2}.", Status = 400 });

            inv.PaidAmount += alloc.Amount;
            inv.BalanceAmount -= alloc.Amount;
            inv.Status = inv.BalanceAmount == 0m ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;

            var radar = await _db.CollectionFollowUpItems.FirstOrDefaultAsync(c => c.InvoiceNumber == inv.InvoiceNumber && c.FirmId == user.FirmId);
            if (radar != null)
            {
                radar.OutstandingAmount = inv.BalanceAmount;
                radar.IsSettled = inv.BalanceAmount == 0m;
            }

            rec.AllocatedAmount += alloc.Amount;
            rec.UnallocatedAmount -= alloc.Amount;
            rec.Allocations.Add(new ReceiptAllocation
            {
                InvoiceId = inv.Id,
                AllocatedAmount = alloc.Amount,
                AllocatedById = user.Id
            });
        }

        _db.Receipts.Add(rec);
        await _db.SaveChangesAsync();

        var allocDtos = rec.Allocations
            .Select(a => new ReceiptAllocationDto(a.Id, a.InvoiceId, _db.Invoices.Find(a.InvoiceId)?.InvoiceNumber ?? "", a.AllocatedAmount, a.AllocatedAt))
            .ToList();

        return StatusCode(201, new ReceiptDto(
            rec.Id, rec.ReceiptNumber, rec.ClientId, client.Name, rec.ReceiptDate, rec.PaymentMode,
            rec.ReferenceNo, rec.BankName, rec.Amount, rec.AllocatedAmount, rec.UnallocatedAmount,
            rec.IsAdvance, rec.RefundedAmount, rec.Notes, user.FullName, allocDtos));
    }

    [HttpPost("receipts/{id:guid}/allocate")]
    [RequirePermission(RbacModule.Receipts, RbacAction.Edit)]
    [ProducesResponseType(typeof(ReceiptDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllocateExistingReceipt(Guid id, [FromBody] AllocateReceiptRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var rec = await _db.Receipts
            .Include(r => r.Client)
            .Include(r => r.RecordedBy)
            .Include(r => r.Allocations).ThenInclude(a => a.Invoice)
            .FirstOrDefaultAsync(r => r.Id == id && r.FirmId == user.FirmId);
        if (rec == null) return NotFound();

        var requestedSum = req.Allocations.Where(a => a.Amount > 0).Sum(a => a.Amount);
        if (requestedSum <= 0m)
            return BadRequest(new ProblemDetails { Title = "No Allocation", Detail = "Specify a positive amount to allocate.", Status = 400 });

        if (requestedSum > rec.UnallocatedAmount)
            return BadRequest(new ProblemDetails { Title = "Over-Allocation Rejected", Detail = $"Requested ₹{requestedSum:N2} exceeds remaining unallocated balance ₹{rec.UnallocatedAmount:N2}.", Status = 400 });

        foreach (var alloc in req.Allocations.Where(a => a.Amount > 0))
        {
            var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == alloc.InvoiceId && i.FirmId == user.FirmId && i.ClientId == rec.ClientId);
            if (inv == null)
                return BadRequest(new ProblemDetails { Title = "Invalid Invoice", Detail = $"Invoice {alloc.InvoiceId} not found for client.", Status = 400 });

            if (alloc.Amount > inv.BalanceAmount)
                return BadRequest(new ProblemDetails { Title = "Invoice Over-Allocation Rejected", Detail = $"Cannot allocate ₹{alloc.Amount:N2} to {inv.InvoiceNumber}; balance is ₹{inv.BalanceAmount:N2}.", Status = 400 });

            inv.PaidAmount += alloc.Amount;
            inv.BalanceAmount -= alloc.Amount;
            inv.Status = inv.BalanceAmount == 0m ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;

            var radar = await _db.CollectionFollowUpItems.FirstOrDefaultAsync(c => c.InvoiceNumber == inv.InvoiceNumber && c.FirmId == user.FirmId);
            if (radar != null)
            {
                radar.OutstandingAmount = inv.BalanceAmount;
                radar.IsSettled = inv.BalanceAmount == 0m;
            }

            rec.AllocatedAmount += alloc.Amount;
            rec.UnallocatedAmount -= alloc.Amount;
            _db.ReceiptAllocations.Add(new ReceiptAllocation
            {
                ReceiptId = rec.Id,
                InvoiceId = inv.Id,
                AllocatedAmount = alloc.Amount,
                AllocatedById = user.Id
            });
        }

        rec.IsAdvance = rec.UnallocatedAmount > 0m && rec.IsAdvance;
        await _db.SaveChangesAsync();

        await _db.Entry(rec).Collection(r => r.Allocations).Query().Include(a => a.Invoice).LoadAsync();

        var allocDtos = rec.Allocations
            .Select(a => new ReceiptAllocationDto(a.Id, a.InvoiceId, a.Invoice.InvoiceNumber, a.AllocatedAmount, a.AllocatedAt))
            .ToList();

        return Ok(new ReceiptDto(
            rec.Id, rec.ReceiptNumber, rec.ClientId, rec.Client.Name, rec.ReceiptDate, rec.PaymentMode,
            rec.ReferenceNo, rec.BankName, rec.Amount, rec.AllocatedAmount, rec.UnallocatedAmount,
            rec.IsAdvance, rec.RefundedAmount, rec.Notes, rec.RecordedBy.FullName, allocDtos));
    }

    [HttpPost("receipts/{id:guid}/refund")]
    [RequirePermission(RbacModule.Receipts, RbacAction.Approve)]
    [ProducesResponseType(typeof(ReceiptDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RefundAdvance(Guid id, [FromBody] RefundReceiptRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var rec = await _db.Receipts
            .Include(r => r.Client)
            .Include(r => r.RecordedBy)
            .Include(r => r.Allocations).ThenInclude(a => a.Invoice)
            .FirstOrDefaultAsync(r => r.Id == id && r.FirmId == user.FirmId);
        if (rec == null) return NotFound();

        if (req.RefundAmount <= 0m || req.RefundAmount > rec.UnallocatedAmount)
            return BadRequest(new ProblemDetails { Title = "Invalid Refund", Detail = $"Refund amount must be between ₹0.01 and unallocated ₹{rec.UnallocatedAmount:N2}.", Status = 400 });

        rec.RefundedAmount += req.RefundAmount;
        rec.UnallocatedAmount -= req.RefundAmount;
        rec.Notes = string.IsNullOrWhiteSpace(rec.Notes) ? $"Refund: {req.Reason.Trim()}" : $"{rec.Notes} | Refund: {req.Reason.Trim()}";
        await _db.SaveChangesAsync();

        var allocDtos = rec.Allocations
            .Select(a => new ReceiptAllocationDto(a.Id, a.InvoiceId, a.Invoice.InvoiceNumber, a.AllocatedAmount, a.AllocatedAt))
            .ToList();

        return Ok(new ReceiptDto(
            rec.Id, rec.ReceiptNumber, rec.ClientId, rec.Client.Name, rec.ReceiptDate, rec.PaymentMode,
            rec.ReferenceNo, rec.BankName, rec.Amount, rec.AllocatedAmount, rec.UnallocatedAmount,
            rec.IsAdvance, rec.RefundedAmount, rec.Notes, rec.RecordedBy.FullName, allocDtos));
    }

    // ─── Ageing & Separate Financial Ledger Summary ───
    [HttpGet("ageing")]
    [RequirePermission(RbacModule.Invoices, RbacAction.View)]
    [ProducesResponseType(typeof(AgeingReportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAgeingReport()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var openInvoices = await _db.Invoices
            .Include(i => i.Client)
            .Where(i => i.FirmId == user.FirmId
                && i.BalanceAmount > 0m
                && i.Status != InvoiceStatus.Draft
                && i.Status != InvoiceStatus.Cancelled
                && i.Status != InvoiceStatus.WrittenOff)
            .OrderBy(i => i.DueDate)
            .ToListAsync();

        var today = DateTime.UtcNow.Date;
        var rows = openInvoices.Select(i =>
        {
            var daysOver = Math.Max(0, (int)(today - i.DueDate.Date).TotalDays);
            var bucket = ComputeBucket(i.DueDate);
            var adjusted = i.PaidAmount + i.AdvanceAdjustedAmount + i.CreditNoteAdjustedAmount + i.WriteOffAmount;
            return new AgeingRowDto(
                i.Id, i.InvoiceNumber, i.ClientId, i.Client.Name,
                i.InvoiceDate, i.DueDate, daysOver, bucket,
                i.TotalAmount, adjusted, i.BalanceAmount);
        }).ToList();

        var bucketOrder = new[] { "NotDue", "0-30", "31-60", "61-90", "91-180", ">180" };
        var buckets = bucketOrder.Select(b =>
        {
            var matched = rows.Where(r => r.Bucket == b).ToList();
            return new AgeingBucketSummaryDto(b, matched.Count, matched.Sum(r => r.OutstandingAmount));
        }).ToList();

        return Ok(new AgeingReportDto(
            rows.Sum(r => r.OutstandingAmount),
            rows.Where(r => r.DaysOverdue > 0).Sum(r => r.OutstandingAmount),
            buckets,
            rows));
    }

    [HttpGet("finance-summary")]
    [RequirePermission(RbacModule.Reports, RbacAction.View)]
    [ProducesResponseType(typeof(FinanceSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFinanceSummary([FromQuery] string financialYear = "2026-27")
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var invoices = await _db.Invoices
            .Where(i => i.FirmId == user.FirmId && i.FinancialYear == financialYear && i.Status != InvoiceStatus.Cancelled)
            .ToListAsync();

        var nonDraft = invoices.Where(i => i.Status != InvoiceStatus.Draft && i.Status != InvoiceStatus.PendingApproval).ToList();
        var revRecs = await _db.RevenueRecognitions
            .Where(r => r.FirmId == user.FirmId && r.FinancialYear == financialYear)
            .ToListAsync();
        var receipts = await _db.Receipts
            .Where(r => r.FirmId == user.FirmId)
            .ToListAsync();
        var notes = await _db.CreditDebitNotes
            .Where(n => n.FirmId == user.FirmId && n.FinancialYear == financialYear && n.NoteType == "CreditNote" && n.Status == InvoiceStatus.Issued)
            .ToListAsync();

        var today = DateTime.UtcNow.Date;
        var trend = Enumerable.Range(-5, 6).Select(offset =>
        {
            var dt = new DateTime(today.Year, today.Month, 1).AddMonths(offset);
            var mStart = dt;
            var mEnd = dt.AddMonths(1);
            return new MonthlyBillingTrendPoint(
                dt.ToString("MMM yyyy"),
                nonDraft.Where(i => i.InvoiceDate >= mStart && i.InvoiceDate < mEnd).Sum(i => i.TotalAmount),
                revRecs.Where(r => r.RecognitionDate >= mStart && r.RecognitionDate < mEnd).Sum(r => r.Amount),
                receipts.Where(r => r.ReceiptDate >= mStart && r.ReceiptDate < mEnd).Sum(r => r.Amount));
        }).ToList();

        return Ok(new FinanceSummaryDto(
            financialYear,
            BillingRaisedTotal: nonDraft.Sum(i => i.TotalAmount),
            RevenueRecognizedTotal: revRecs.Sum(r => r.Amount),
            CollectionsReceivedTotal: receipts.Sum(r => r.Amount - r.RefundedAmount),
            TotalOutstanding: nonDraft.Sum(i => i.BalanceAmount),
            TotalOverdue: nonDraft.Where(i => i.BalanceAmount > 0 && i.DueDate.Date < today).Sum(i => i.BalanceAmount),
            UnallocatedReceiptsTotal: receipts.Sum(r => r.UnallocatedAmount),
            ClientAdvancesTotal: receipts.Where(r => r.IsAdvance).Sum(r => r.UnallocatedAmount),
            CreditNotesTotal: notes.Sum(n => n.TotalAmount),
            WriteOffsTotal: nonDraft.Sum(i => i.WriteOffAmount),
            IssuedInvoiceCount: nonDraft.Count,
            PendingApprovalCount: invoices.Count(i => i.Status == InvoiceStatus.PendingApproval),
            MonthlyTrend: trend));
    }

    private static string ComputeBucket(DateTime dueDate)
    {
        var days = (int)(DateTime.UtcNow.Date - dueDate.Date).TotalDays;
        if (days <= 0) return "NotDue";
        if (days <= 30) return "0-30";
        if (days <= 60) return "31-60";
        if (days <= 90) return "61-90";
        if (days <= 180) return "91-180";
        return ">180";
    }

    private static InvoiceDetailDto MapDetail(Invoice i) => new(
        i.Id, i.InvoiceNumber, i.ClientId, i.Client?.Name ?? "", i.EngagementId, i.TaskId,
        i.BillToName, i.BillToGstin, i.BillToAddress, i.BillToStateCode, i.FirmStateCode,
        i.PlaceOfSupplyCode, i.IsInterState, i.InvoiceDate, i.DueDate, i.FinancialYear, i.Status,
        i.SubTotal, i.DiscountAmount, i.TaxableAmount, i.CgstAmount, i.SgstAmount, i.IgstAmount,
        i.TotalAmount, i.AdvanceAdjustedAmount, i.PaidAmount, i.CreditNoteAdjustedAmount, i.WriteOffAmount,
        i.BalanceAmount, i.PreparerId, i.Preparer?.FullName ?? "", i.ApproverId, i.Approver?.FullName,
        i.ApprovedAt, i.IssuedAt, i.Notes, i.CancellationReason,
        i.LineItems.Select(l => new InvoiceLineItemDto(
            l.Id, l.ServiceId, l.Description, l.HsnSacCode, l.Quantity, l.UnitPrice, l.DiscountAmount,
            l.TaxableAmount, l.GstRatePercent, l.CgstAmount, l.SgstAmount, l.IgstAmount, l.LineTotal)).ToList());
}
