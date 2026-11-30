using CaPms.Api.Filters;
using CaPms.Application.DTOs.Billing;
using CaPms.Application.DTOs.Operations;
using CaPms.Application.DTOs.Tasks;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/reports")]
[Authorize]
public class ReportsController : ControllerBase
{
    private const string EstimateDisclaimer = "Management Estimate computed from internal employee hourly cost rates; not statutory accounting profit.";

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IPdfExportService _pdf;

    public ReportsController(AppDbContext db, UserManager<ApplicationUser> userManager, IPdfExportService pdf)
    {
        _db = db;
        _userManager = userManager;
        _pdf = pdf;
    }

    [HttpGet("workload")]
    [RequirePermission(RbacModule.Reports, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<EmployeeWorkloadDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWorkload()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var profiles = await _db.EmployeeProfiles
            .Include(e => e.User)
            .Where(e => e.FirmId == user.FirmId && e.User.IsActive)
            .OrderBy(e => e.EmployeeType).ThenBy(e => e.User.FullName)
            .ToListAsync();

        var tasks = await _db.Tasks.Where(t => t.FirmId == user.FirmId).ToListAsync();
        var today = DateTime.UtcNow.Date;

        var list = profiles.Select(p =>
        {
            var empTasks = tasks.Where(t => t.AssigneeId == p.UserId).ToList();
            var active = empTasks.Where(t => t.Status != TaskStatusEnum.Completed && t.Status != TaskStatusEnum.Cancelled && t.Status != TaskStatusEnum.FiledDelivered).ToList();
            var completed = empTasks.Count(t => t.Status == TaskStatusEnum.Completed || t.Status == TaskStatusEnum.FiledDelivered);
            var overdue = active.Count(t => t.DueDate.HasValue && t.DueDate.Value.Date < today);
            var rework = empTasks.Count(t => t.Status == TaskStatusEnum.ReworkRequired);
            var estHours = active.Sum(t => t.EstimatedHours);
            var actHours = empTasks.Sum(t => t.ActualHours);
            var cap = p.WeeklyCapacityHours > 0 ? p.WeeklyCapacityHours : 40m;
            var util = cap > 0 ? Math.Round((estHours / cap) * 100m, 1) : 0m;

            return new EmployeeWorkloadDto(
                p.UserId, p.User.FullName, p.User.Designation ?? "", p.EmployeeType,
                active.Count, completed, overdue, rework, estHours, actHours, cap, util);
        }).ToList();

        return Ok(list);
    }

    [HttpGet("profitability")]
    [RequirePermission(RbacModule.Reports, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<ProfitabilityRowDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfitability([FromQuery] string financialYear = "2026-27")
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var roles = await _userManager.GetRolesAsync(user);
        if (!roles.Any(r => r is "Partner" or "SuperAdmin" or "FinanceBillingAdmin" or "ReadOnlyManagement"))
            return StatusCode(403, new ProblemDetails { Title = "Financial Data Restricted", Detail = "Client profitability is restricted to Partners, Finance, and Management.", Status = 403 });

        var rows = await ComputeProfitabilityRowsAsync(user.FirmId, financialYear);
        return Ok(rows);
    }

    [HttpGet("partner-dashboard")]
    [RequirePermission(RbacModule.Reports, RbacAction.View)]
    [ProducesResponseType(typeof(PartnerDashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPartnerDashboard([FromQuery] string financialYear = "2026-27")
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var roles = await _userManager.GetRolesAsync(user);
        if (!roles.Any(r => r is "Partner" or "SuperAdmin" or "FinanceBillingAdmin" or "ReadOnlyManagement"))
            return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = "Partner executive MIS is restricted.", Status = 403 });

        var dto = await BuildPartnerDashboardAsync(user.FirmId, financialYear);
        return Ok(dto);
    }

    [HttpGet("manager-dashboard")]
    [RequirePermission(RbacModule.Dashboard, RbacAction.View)]
    [ProducesResponseType(typeof(ManagerDashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetManagerDashboard()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var today = DateTime.UtcNow.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var tasks = await _db.Tasks
            .Include(t => t.Client)
            .Include(t => t.Assignee)
            .Include(t => t.Reviewer)
            .Include(t => t.Manager)
            .Include(t => t.Partner)
            .Where(t => t.FirmId == user.FirmId && t.Status != TaskStatusEnum.Cancelled)
            .ToListAsync();

        var active = tasks.Where(t => t.Status != TaskStatusEnum.Completed && t.Status != TaskStatusEnum.FiledDelivered).ToList();
        var hoursThisMonth = await _db.TimesheetEntries
            .Where(e => e.Timesheet.FirmId == user.FirmId && e.WorkDate >= monthStart)
            .SumAsync(e => e.Hours);

        var profiles = await _db.EmployeeProfiles.Include(e => e.User).Where(e => e.FirmId == user.FirmId && e.User.IsActive).ToListAsync();
        var workload = profiles.Select(p =>
        {
            var et = tasks.Where(t => t.AssigneeId == p.UserId).ToList();
            var act = et.Where(t => t.Status != TaskStatusEnum.Completed && t.Status != TaskStatusEnum.FiledDelivered).ToList();
            var cap = p.WeeklyCapacityHours > 0 ? p.WeeklyCapacityHours : 40m;
            var est = act.Sum(t => t.EstimatedHours);
            return new EmployeeWorkloadDto(
                p.UserId, p.User.FullName, p.User.Designation ?? "", p.EmployeeType,
                act.Count, et.Count(t => t.Status is TaskStatusEnum.Completed or TaskStatusEnum.FiledDelivered),
                act.Count(t => t.DueDate.HasValue && t.DueDate.Value.Date < today), et.Count(t => t.Status == TaskStatusEnum.ReworkRequired),
                est, et.Sum(t => t.ActualHours), cap, Math.Round((est / cap) * 100m, 1));
        }).ToList();

        var upcoming = active.Where(t => t.DueDate.HasValue && t.DueDate.Value.Date <= today.AddDays(14))
            .OrderBy(t => t.DueDate)
            .Take(12)
            .Select(t => new TaskListItemDto(
                t.Id, t.TaskCode, t.Title, t.ClientId, t.Client.Name, t.EngagementId, t.FinancialYear,
                t.CompliancePeriod, t.Status, t.Priority, t.DueDate, t.StatutoryDueDate,
                t.EstimatedHours, t.ActualHours, t.AssigneeId, t.Assignee?.FullName,
                t.ReviewerId, t.Reviewer?.FullName, t.ManagerId, t.Manager?.FullName,
                t.PartnerId, t.Partner?.FullName, t.IsEscalated,
                t.Status is TaskStatusEnum.AwaitingClientInfo or TaskStatusEnum.AwaitingInternalInfo or TaskStatusEnum.OnHold,
                t.CreatedBy, t.CreatedAt))
            .ToList();

        return Ok(new ManagerDashboardDto(
            active.Count,
            active.Count(t => t.DueDate.HasValue && t.DueDate.Value.Date < today),
            tasks.Count(t => t.Status == TaskStatusEnum.UnderReview),
            tasks.Count(t => t.Status is TaskStatusEnum.AwaitingInternalInfo or TaskStatusEnum.OnHold),
            tasks.Count(t => t.Status == TaskStatusEnum.AwaitingClientInfo),
            hoursThisMonth,
            workload,
            upcoming));
    }

    [HttpGet("partner-dashboard/export-excel")]
    [RequirePermission(RbacModule.Reports, RbacAction.Export)]
    public async Task<IActionResult> ExportPartnerExcel([FromQuery] string financialYear = "2026-27")
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var dash = await BuildPartnerDashboardAsync(user.FirmId, financialYear);
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Partner MIS");
        ws.Cell(1, 1).Value = $"RMA & Associates — Partner Executive MIS (FY {financialYear})";
        ws.Cell(2, 1).Value = "Ledger Metric";
        ws.Cell(2, 2).Value = "Amount (INR)";
        ws.Row(2).Style.Font.Bold = true;

        var kpis = new (string K, decimal V)[]
        {
            ("Total Billing Raised (Distinct Ledger)", dash.TotalBillingRaised),
            ("Total Revenue Recognized (Distinct Ledger)", dash.TotalRevenueRecognized),
            ("Total Collections Received (Distinct Ledger)", dash.TotalCollectionsReceived),
            ("Total Outstanding Receivables", dash.TotalOutstanding),
            ("Overdue Receivables", dash.OverdueReceivables),
            ("Unbilled Completed Work", dash.UnbilledWorkValue),
            ("Work In Progress (WIP)", dash.WorkInProgressValue),
            ("FY Revenue Target", dash.RevenueTargetAmount),
            ("Collection Efficiency %", dash.CollectionEfficiencyPercent),
            ("Est. Profit Margin % [Management Estimate]", dash.OverallEstimatedProfitMarginPercent)
        };
        for (int i = 0; i < kpis.Length; i++)
        {
            ws.Cell(i + 3, 1).Value = kpis[i].K;
            ws.Cell(i + 3, 2).Value = kpis[i].V;
        }

        var ws2 = wb.Worksheets.Add("Client Profitability");
        ws2.Cell(1, 1).Value = dash.ManagementEstimateDisclaimer;
        var hdrs = new[] { "Client", "Agreed Fees", "Billed", "Collected", "Hours", "Est. Cost*", "Est. Margin*", "Margin %*" };
        for (int c = 0; c < hdrs.Length; c++) ws2.Cell(2, c + 1).Value = hdrs[c];
        ws2.Row(2).Style.Font.Bold = true;
        for (int r = 0; r < dash.ClientProfitability.Count; r++)
        {
            var p = dash.ClientProfitability[r];
            ws2.Cell(r + 3, 1).Value = p.ClientName;
            ws2.Cell(r + 3, 2).Value = p.AgreedFees;
            ws2.Cell(r + 3, 3).Value = p.BilledAmount;
            ws2.Cell(r + 3, 4).Value = p.CollectedAmount;
            ws2.Cell(r + 3, 5).Value = p.HoursSpent;
            ws2.Cell(r + 3, 6).Value = p.EstimatedInternalCost;
            ws2.Cell(r + 3, 7).Value = p.EstimatedMarginAmount;
            ws2.Cell(r + 3, 8).Value = p.EstimatedMarginPercent;
        }
        ws.Columns().AdjustToContents();
        ws2.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Partner-MIS-{financialYear}.xlsx");
    }

    [HttpGet("partner-dashboard/export-pdf")]
    [RequirePermission(RbacModule.Reports, RbacAction.Export)]
    public async Task<IActionResult> ExportPartnerPdf([FromQuery] string financialYear = "2026-27")
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var firm = await _db.Firms.FirstOrDefaultAsync(f => f.Id == user.FirmId);
        var dash = await BuildPartnerDashboardAsync(user.FirmId, financialYear);
        var bytes = _pdf.GeneratePartnerMisPdf(dash, firm?.Name ?? "RMA & Associates Chartered Accountants");
        return File(bytes, "application/pdf", $"Partner-MIS-{financialYear}.pdf");
    }

    private async Task<List<ProfitabilityRowDto>> ComputeProfitabilityRowsAsync(Guid firmId, string financialYear)
    {
        var clients = await _db.Clients.Where(c => c.FirmId == firmId).OrderBy(c => c.Name).ToListAsync();
        var engagements = await _db.Engagements.Include(e => e.FeeArrangements).Where(e => e.FirmId == firmId).ToListAsync();
        var invoices = await _db.Invoices.Where(i => i.FirmId == firmId && i.FinancialYear == financialYear && i.Status != InvoiceStatus.Cancelled && i.Status != InvoiceStatus.Draft).ToListAsync();
        var receipts = await _db.Receipts.Where(r => r.FirmId == firmId).ToListAsync();
        var tasks = await _db.Tasks.Where(t => t.FirmId == firmId && t.FinancialYear == financialYear).ToListAsync();
        var profiles = await _db.EmployeeProfiles.Where(e => e.FirmId == firmId).ToDictionaryAsync(e => e.UserId, e => e.HourlyCostRate ?? 500m);

        return clients.Select(c =>
        {
            var agreed = engagements.Where(e => e.ClientId == c.Id).SelectMany(e => e.FeeArrangements).Sum(f => f.TotalAmount ?? f.RetainerAmount ?? 0m);
            var billed = invoices.Where(i => i.ClientId == c.Id).Sum(i => i.TaxableAmount);
            var collected = receipts.Where(r => r.ClientId == c.Id).Sum(r => r.Amount - r.RefundedAmount);
            var cTasks = tasks.Where(t => t.ClientId == c.Id).ToList();
            var hours = cTasks.Sum(t => t.ActualHours > 0 ? t.ActualHours : t.EstimatedHours * 0.25m);
            var cost = cTasks.Sum(t =>
            {
                var h = t.ActualHours > 0 ? t.ActualHours : t.EstimatedHours * 0.25m;
                var rate = t.AssigneeId.HasValue && profiles.TryGetValue(t.AssigneeId.Value, out var r) ? r : 500m;
                return Math.Round(h * rate, 2);
            });
            var baseRev = Math.Max(billed, agreed);
            var margin = baseRev - cost;
            var marginPct = baseRev > 0 ? Math.Round((margin / baseRev) * 100m, 1) : 0m;

            return new ProfitabilityRowDto(
                c.Id, c.Name, agreed, billed, collected, Math.Round(hours, 1), cost, margin, marginPct, true, EstimateDisclaimer);
        }).ToList();
    }

    private async Task<PartnerDashboardDto> BuildPartnerDashboardAsync(Guid firmId, string financialYear)
    {
        var today = DateTime.UtcNow.Date;
        var invoices = await _db.Invoices
            .Include(i => i.Client).ThenInclude(c => c.AssignedPartner)
            .Include(i => i.LineItems).ThenInclude(l => l.Service)
            .Where(i => i.FirmId == firmId && i.FinancialYear == financialYear && i.Status != InvoiceStatus.Cancelled && i.Status != InvoiceStatus.Draft && i.Status != InvoiceStatus.PendingApproval)
            .ToListAsync();

        var revRecs = await _db.RevenueRecognitions.Where(r => r.FirmId == firmId && r.FinancialYear == financialYear).ToListAsync();
        var receipts = await _db.Receipts.Where(r => r.FirmId == firmId).ToListAsync();
        var target = await _db.RevenueTargets.Where(t => t.FirmId == firmId && t.FinancialYear == financialYear).SumAsync(t => t.TargetAmount);
        if (target <= 0m) target = 6500000m;

        var completedTasks = await _db.Tasks
            .Include(t => t.Service)
            .Where(t => t.FirmId == firmId && t.FinancialYear == financialYear && t.Status != TaskStatusEnum.Cancelled)
            .ToListAsync();

        var billedTaskIds = await _db.Invoices.Where(i => i.FirmId == firmId && i.TaskId.HasValue).Select(i => i.TaskId!.Value).ToHashSetAsync();
        var unbilledCompleted = completedTasks.Where(t => (t.Status == TaskStatusEnum.Completed || t.Status == TaskStatusEnum.Approved) && !billedTaskIds.Contains(t.Id))
            .Sum(t => t.Service?.DefaultRate ?? (t.EstimatedHours * 1000m));
        var wip = completedTasks.Where(t => t.Status is TaskStatusEnum.InProgress or TaskStatusEnum.UnderReview or TaskStatusEnum.ReworkRequired)
            .Sum(t => t.ActualHours * 900m + t.EstimatedHours * 350m);

        var totalBilling = invoices.Sum(i => i.TotalAmount);
        var totalRev = revRecs.Sum(r => r.Amount);
        var totalCollections = receipts.Sum(r => r.Amount - r.RefundedAmount);
        var totalOut = invoices.Sum(i => i.BalanceAmount);
        var overdue = invoices.Where(i => i.BalanceAmount > 0 && i.DueDate.Date < today).Sum(i => i.BalanceAmount);
        var efficiency = totalBilling > 0 ? Math.Round((totalCollections / totalBilling) * 100m, 1) : 0m;

        var prof = await ComputeProfitabilityRowsAsync(firmId, financialYear);
        var totBilledExcl = prof.Sum(p => Math.Max(p.BilledAmount, p.AgreedFees));
        var totMargin = prof.Sum(p => p.EstimatedMarginAmount);
        var overallMarginPct = totBilledExcl > 0 ? Math.Round((totMargin / totBilledExcl) * 100m, 1) : 0m;

        var bucketOrder = new[] { "NotDue", "0-30", "31-60", "61-90", "91-180", ">180" };
        var openInv = invoices.Where(i => i.BalanceAmount > 0).ToList();
        var ageingDist = bucketOrder.Select(b =>
        {
            var matched = openInv.Where(i =>
            {
                var d = (int)(today - i.DueDate.Date).TotalDays;
                var bk = d <= 0 ? "NotDue" : d <= 30 ? "0-30" : d <= 60 ? "31-60" : d <= 90 ? "61-90" : d <= 180 ? "91-180" : ">180";
                return bk == b;
            }).ToList();
            return new AgeingBucketSummaryDto(b, matched.Count, matched.Sum(x => x.BalanceAmount));
        }).ToList();

        var trend = Enumerable.Range(-5, 6).Select(offset =>
        {
            var dt = new DateTime(today.Year, today.Month, 1).AddMonths(offset);
            var mEnd = dt.AddMonths(1);
            return new MonthlyBillingTrendPoint(
                dt.ToString("MMM yyyy"),
                invoices.Where(i => i.InvoiceDate >= dt && i.InvoiceDate < mEnd).Sum(i => i.TotalAmount),
                revRecs.Where(r => r.RecognitionDate >= dt && r.RecognitionDate < mEnd).Sum(r => r.Amount),
                receipts.Where(r => r.ReceiptDate >= dt && r.ReceiptDate < mEnd).Sum(r => r.Amount));
        }).ToList();

        var topBilling = invoices.GroupBy(i => i.Client.Name)
            .Select(g => new KeyAmountDto(g.Key, g.Sum(x => x.TotalAmount)))
            .OrderByDescending(x => x.Amount).Take(5).ToList();
        var topOut = openInv.GroupBy(i => i.Client.Name)
            .Select(g => new KeyAmountDto(g.Key, g.Sum(x => x.BalanceAmount)))
            .OrderByDescending(x => x.Amount).Take(5).ToList();
        var svcRev = invoices.SelectMany(i => i.LineItems)
            .GroupBy(l => l.Service?.Name ?? "Advisory & Audit")
            .Select(g => new KeyAmountDto(g.Key, g.Sum(x => x.TaxableAmount)))
            .OrderByDescending(x => x.Amount).ToList();
        var partnerRev = invoices.GroupBy(i => i.Client.AssignedPartner?.FullName ?? "CA Rajesh Mehta")
            .Select(g => new KeyAmountDto(g.Key, g.Sum(x => x.TaxableAmount)))
            .OrderByDescending(x => x.Amount).ToList();

        return new PartnerDashboardDto(
            financialYear, totalBilling, totalRev, totalCollections, totalOut, overdue,
            Math.Round(unbilledCompleted, 2), Math.Round(wip, 2), target, efficiency, overallMarginPct,
            true, EstimateDisclaimer, ageingDist, trend, topBilling, topOut, svcRev, partnerRev, prof);
    }
}
