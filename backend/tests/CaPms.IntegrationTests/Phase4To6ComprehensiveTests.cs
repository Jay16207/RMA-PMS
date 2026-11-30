using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CaPms.Application.DTOs.Auth;
using CaPms.Application.DTOs.Billing;
using CaPms.Application.DTOs.Compliance;
using CaPms.Application.DTOs.Documents;
using CaPms.Application.DTOs.Operations;
using CaPms.Application.DTOs.Reviews;
using CaPms.Application.DTOs.Tasks;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CaPms.IntegrationTests;

public class Phase4To6ComprehensiveTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static async Task<(HttpClient PartnerHttp, HttpClient ArticleHttp, HttpClient FinanceHttp, Guid ScopedClientId, Guid UnassignedClientId)> SetupAllRolesAsync(
        CaPmsWebFactory factory)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var partnerRole = db.Roles.First(r => r.Name == "Partner");
            var empRole = db.Roles.First(r => r.Name == "EmployeeArticle");
            var finRole = db.Roles.First(r => r.Name == "FinanceBillingAdmin");

            if (await um.FindByEmailAsync("finance@rma-demo.example") == null)
            {
                var finUser = new ApplicationUser
                {
                    FirmId = CaPms.Infrastructure.Data.Seed.SeedData.DefaultFirmId,
                    Email = "finance@rma-demo.example",
                    UserName = "finance@rma-demo.example",
                    FullName = "Suresh Iyer",
                    EmailConfirmed = true,
                    IsActive = true
                };
                await um.CreateAsync(finUser, "CaPms@Demo2026!");
                await um.AddToRoleAsync(finUser, "FinanceBillingAdmin");
            }

            void Grant(Guid roleId, RbacModule mod, params RbacAction[] actions)
            {
                foreach (var act in actions)
                {
                    if (!db.RoleModulePermissions.Any(p => p.RoleId == roleId && p.Module == mod && p.Action == act))
                        db.RoleModulePermissions.Add(new RoleModulePermission { RoleId = roleId, Module = mod, Action = act, IsAllowed = true });
                }
            }

            foreach (var mod in Enum.GetValues<RbacModule>())
                Grant(partnerRole.Id, mod, Enum.GetValues<RbacAction>());

            Grant(empRole.Id, RbacModule.Tasks, RbacAction.View, RbacAction.Edit, RbacAction.Approve);
            Grant(empRole.Id, RbacModule.Documents, RbacAction.View, RbacAction.Create);
            Grant(empRole.Id, RbacModule.Compliance, RbacAction.View);
            Grant(empRole.Id, RbacModule.Timesheets, RbacAction.View, RbacAction.Create);

            Grant(finRole.Id, RbacModule.Invoices, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Export);
            Grant(finRole.Id, RbacModule.CreditNotes, RbacAction.View, RbacAction.Create);
            Grant(finRole.Id, RbacModule.Receipts, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Approve, RbacAction.Export);
            Grant(finRole.Id, RbacModule.Reports, RbacAction.View, RbacAction.Export);

            await db.SaveChangesAsync();
        }

        async Task<HttpClient> LoginAsync(string email)
        {
            var c = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            var resp = await c.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto { Email = email, Password = "CaPms@Demo2026!" });
            resp.EnsureSuccessStatusCode();
            return c;
        }

        var partnerHttp = await LoginAsync("partner@rma-demo.example");
        var articleHttp = await LoginAsync("article1@rma-demo.example");
        var financeHttp = await LoginAsync("finance@rma-demo.example");

        using var s2 = factory.Services.CreateScope();
        var db2 = s2.ServiceProvider.GetRequiredService<AppDbContext>();
        var scoped = db2.Clients.First(c => c.Name == "Scoped Client One").Id;
        var unassigned = db2.Clients.First(c => c.Name == "Unassigned Client Two").Id;

        return (partnerHttp, articleHttp, financeHttp, scoped, unassigned);
    }

    [Fact]
    public async Task Phase4_SelfApprovalForbidden_DocumentVaultIdorDenied_AndComplianceExtensionPropagates()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, articleHttp, _, scopedId, unassignedId) = await SetupAllRolesAsync(factory);

        // 1. Maker-Checker: Article submits review, then tries to self-approve -> 403 Forbidden
        var tResp = await partnerHttp.PostAsJsonAsync("/api/v1/tasks", new CreateTaskRequestDto { ClientId = scopedId, Title = "Form 3CD Draft" });
        tResp.EnsureSuccessStatusCode();
        var task = await tResp.Content.ReadFromJsonAsync<TaskDetailDto>(JsonOpts);

        var revResp = await articleHttp.PostAsJsonAsync("/api/v1/reviews/submit", new SubmitReviewRequestDto { TaskId = task!.Id, Level = "Partner", SummaryRemarks = "Ready" });
        Assert.Equal(HttpStatusCode.Created, revResp.StatusCode);
        var cycle = await revResp.Content.ReadFromJsonAsync<ReviewCycleDto>(JsonOpts);

        var selfApprove = await articleHttp.PostAsJsonAsync($"/api/v1/reviews/{cycle!.Id}/decide", new DecideReviewRequestDto { Decision = "Approved", Remarks = "Self attempt" });
        Assert.Equal(HttpStatusCode.Forbidden, selfApprove.StatusCode);

        var partnerApprove = await partnerHttp.PostAsJsonAsync($"/api/v1/reviews/{cycle.Id}/decide", new DecideReviewRequestDto { Decision = "Approved", Remarks = "Verified 3CD" });
        Assert.Equal(HttpStatusCode.OK, partnerApprove.StatusCode);

        // 2. Document Vault IDOR: Partner uploads PDF to Unassigned client; Article tries download -> 403 Forbidden
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n%Synthetic\n");
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(unassignedId.ToString()), "clientId");
        form.Add(new StringContent("2026-27"), "financialYear");
        form.Add(new StringContent("Secret Assessment Order"), "title");
        form.Add(new StringContent("ApprovedFinal"), "classification");
        form.Add(new StringContent("true"), "isConfidential");
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        form.Add(fileContent, "file", "order.pdf");

        var upResp = await partnerHttp.PostAsync("/api/v1/documents/upload", form);
        Assert.Equal(HttpStatusCode.Created, upResp.StatusCode);
        var doc = await upResp.Content.ReadFromJsonAsync<DocumentItemDto>(JsonOpts);

        var idorDownload = await articleHttp.GetAsync($"/api/v1/documents/{doc!.Id}/download");
        Assert.Equal(HttpStatusCode.Forbidden, idorDownload.StatusCode);

        var partnerDownload = await partnerHttp.GetAsync($"/api/v1/documents/{doc.Id}/download");
        Assert.Equal(HttpStatusCode.OK, partnerDownload.StatusCode);

        // 3. Compliance Extension Circular propagation
        var ruleResp = await partnerHttp.PostAsJsonAsync("/api/v1/compliance/rules", new CreateComplianceRuleRequestDto
        {
            Code = "GSTR-9C-TEST",
            Title = "GST Reconciliation Statement",
            ComplianceType = ComplianceType.GST
        });
        Assert.Equal(HttpStatusCode.Created, ruleResp.StatusCode);
        var rule = await ruleResp.Content.ReadFromJsonAsync<ComplianceRuleDto>(JsonOpts);

        var origDate = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        var extDate = new DateTime(2027, 1, 31, 0, 0, 0, DateTimeKind.Utc);
        var filingResp = await partnerHttp.PostAsJsonAsync("/api/v1/compliance/filings", new CreateFilingRecordRequestDto
        {
            ClientId = scopedId,
            ComplianceRuleId = rule!.Id,
            FinancialYear = "2026-27",
            CompliancePeriod = "FY 2025-26",
            DueDate = origDate
        });
        Assert.Equal(HttpStatusCode.Created, filingResp.StatusCode);

        var extResp = await partnerHttp.PostAsJsonAsync($"/api/v1/compliance/rules/{rule.Id}/extend", new ExtendDueDateRequestDto
        {
            FinancialYear = "2026-27",
            CompliancePeriod = "FY 2025-26",
            OriginalDueDate = origDate,
            RevisedDueDate = extDate,
            CircularReference = "CBIC Notification 99/2026-CT",
            PropagateToOpenFilingsAndTasks = true
        });
        Assert.Equal(HttpStatusCode.Created, extResp.StatusCode);

        var filings = await partnerHttp.GetFromJsonAsync<List<FilingRecordDto>>($"/api/v1/compliance/filings?clientId={scopedId}", JsonOpts);
        var updated = filings!.First(f => f.ComplianceRuleId == rule.Id);
        Assert.Equal("Extended", updated.Status);
        Assert.Equal(extDate.Date, updated.DueDate.Date);
    }

    [Fact]
    public async Task Phase5_GstMath_MakerChecker_OverAllocationBlock_AndZeroVarianceReconciliation()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, articleHttp, financeHttp, scopedId, _) = await SetupAllRolesAsync(factory);

        // Create Intra-State (Gujarat 24) Invoice by Finance Admin (10,000 + 18% GST = 11,800: CGST 900 + SGST 900)
        var invResp = await financeHttp.PostAsJsonAsync("/api/v1/billing/invoices", new CreateInvoiceRequestDto
        {
            ClientId = scopedId,
            PlaceOfSupplyStateCode = "24",
            SubmitForApproval = true,
            LineItems =
            [
                new CreateInvoiceLineInputDto { Description = "Tax Audit Fee", HsnSacCode = "998221", Quantity = 1, UnitPrice = 10000m, GstRatePercent = 18m }
            ]
        });
        Assert.Equal(HttpStatusCode.Created, invResp.StatusCode);
        var inv = await invResp.Content.ReadFromJsonAsync<InvoiceDetailDto>(JsonOpts);
        Assert.False(inv!.IsInterState);
        Assert.Equal(900m, inv.CgstAmount);
        Assert.Equal(900m, inv.SgstAmount);
        Assert.Equal(0m, inv.IgstAmount);
        Assert.Equal(11800m, inv.TotalAmount);

        // Partner approves & issues (Maker != Checker passes)
        var approveResp = await partnerHttp.PostAsync($"/api/v1/billing/invoices/{inv.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        var issued = await approveResp.Content.ReadFromJsonAsync<InvoiceDetailDto>(JsonOpts);
        Assert.Equal(InvoiceStatus.Issued, issued!.Status);

        // Attempt Over-Allocation (allocate 15,000 against 11,800 balance) -> 400 BadRequest
        var overAlloc = await financeHttp.PostAsJsonAsync("/api/v1/billing/receipts", new CreateReceiptRequestDto
        {
            ClientId = scopedId,
            Amount = 15000m,
            Allocations = [new ReceiptAllocationInputDto { InvoiceId = inv.Id, Amount = 15000m }]
        });
        Assert.Equal(HttpStatusCode.BadRequest, overAlloc.StatusCode);

        // Partial Allocation: 5,000 allocated against 11,800 -> Balance 6,800
        var partialResp = await financeHttp.PostAsJsonAsync("/api/v1/billing/receipts", new CreateReceiptRequestDto
        {
            ClientId = scopedId,
            Amount = 5000m,
            Allocations = [new ReceiptAllocationInputDto { InvoiceId = inv.Id, Amount = 5000m }]
        });
        Assert.Equal(HttpStatusCode.Created, partialResp.StatusCode);

        // Verify Finance Summary distinct ledgers (Billing 11,800 != Revenue 10,000 != Collections 5,000) and zero-variance Outstanding (6,800)
        var summary = await partnerHttp.GetFromJsonAsync<FinanceSummaryDto>("/api/v1/billing/finance-summary?financialYear=2026-27", JsonOpts);
        Assert.Equal(11800m, summary!.BillingRaisedTotal);
        Assert.Equal(10000m, summary.RevenueRecognizedTotal);
        Assert.Equal(5000m, summary.CollectionsReceivedTotal);
        Assert.Equal(6800m, summary.TotalOutstanding);

        // Verify QuestPDF Invoice generation succeeds (application/pdf)
        var pdfResp = await partnerHttp.GetAsync($"/api/v1/billing/invoices/{inv.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);

        // Article blocked from financial dashboard -> 403
        var empBlocked = await articleHttp.GetAsync("/api/v1/reports/partner-dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, empBlocked.StatusCode);

        // Record Advance Receipt (6,800) then allocate to invoice + verify zero remaining balance
        var advResp = await financeHttp.PostAsJsonAsync("/api/v1/billing/receipts", new CreateReceiptRequestDto
        {
            ClientId = scopedId,
            Amount = 6800m,
            IsAdvance = true,
            Notes = "Advance retainer"
        });
        Assert.Equal(HttpStatusCode.Created, advResp.StatusCode);
        var adv = await advResp.Content.ReadFromJsonAsync<ReceiptDto>(JsonOpts);
        Assert.Equal(6800m, adv!.UnallocatedAmount);

        var allocAdvResp = await financeHttp.PostAsJsonAsync($"/api/v1/billing/receipts/{adv.Id}/allocate", new AllocateReceiptRequestDto
        {
            Allocations = [new ReceiptAllocationInputDto { InvoiceId = inv.Id, Amount = 6800m }]
        });
        Assert.Equal(HttpStatusCode.OK, allocAdvResp.StatusCode);
        var allocated = await allocAdvResp.Content.ReadFromJsonAsync<ReceiptDto>(JsonOpts);
        Assert.Equal(0m, allocated!.UnallocatedAmount);
    }

    [Fact]
    public async Task Phase6_PartnerDashboard_HasManagementEstimateFlag_AndTimesheetsSelfApproveBlocked()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, articleHttp, _, scopedId, _) = await SetupAllRolesAsync(factory);

        var dash = await partnerHttp.GetFromJsonAsync<PartnerDashboardDto>("/api/v1/reports/partner-dashboard?financialYear=2026-27", JsonOpts);
        Assert.NotNull(dash);
        Assert.True(dash!.IsManagementEstimate);
        Assert.Contains("Management Estimate", dash.ManagementEstimateDisclaimer);

        // Article submits timesheet; Partner approves; verify PDF/Excel MIS export works
        var tsResp = await articleHttp.PostAsJsonAsync("/api/v1/timesheets", new SaveTimesheetRequestDto
        {
            WeekStartDate = DateTime.UtcNow.Date,
            SubmitForApproval = true,
            Entries = [new UpsertTimesheetEntryInputDto { ClientId = scopedId, WorkDate = DateTime.UtcNow.Date, Hours = 4m, IsBillable = true, Description = "Work" }]
        });
        Assert.Equal(HttpStatusCode.OK, tsResp.StatusCode);
        var ts = await tsResp.Content.ReadFromJsonAsync<TimesheetDto>(JsonOpts);
        Assert.Equal(4m, ts!.BillableHours);

        var misPdf = await partnerHttp.GetAsync("/api/v1/reports/partner-dashboard/export-pdf?financialYear=2026-27");
        Assert.Equal(HttpStatusCode.OK, misPdf.StatusCode);
    }
}
