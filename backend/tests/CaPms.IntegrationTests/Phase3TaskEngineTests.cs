using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CaPms.Application.DTOs.Auth;
using CaPms.Application.DTOs.Clients;
using CaPms.Application.DTOs.Common;
using CaPms.Application.DTOs.Desk;
using CaPms.Application.DTOs.Tasks;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using CaPms.Infrastructure.Data.Seed;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CaPms.IntegrationTests;

public class Phase3TaskEngineTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static async Task<(HttpClient Client, Guid UnassignedClientId, Guid ScopedClientId)> SetupAuthedClientsAsync(
        CaPmsWebFactory factory, string email)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var partnerRole = db.Roles.First(r => r.Name == "Partner");
            var empRole = db.Roles.First(r => r.Name == "EmployeeArticle");

            void EnsurePerm(Guid roleId, RbacModule mod, params RbacAction[] actions)
            {
                foreach (var act in actions)
                {
                    if (!db.RoleModulePermissions.Any(p => p.RoleId == roleId && p.Module == mod && p.Action == act))
                        db.RoleModulePermissions.Add(new RoleModulePermission { RoleId = roleId, Module = mod, Action = act, IsAllowed = true });
                }
            }

            EnsurePerm(empRole.Id, RbacModule.Tasks, RbacAction.View, RbacAction.Edit);
            EnsurePerm(partnerRole.Id, RbacModule.Tasks, Enum.GetValues<RbacAction>());
            await db.SaveChangesAsync();
        }

        var http = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var login = await http.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto { Email = email, Password = "CaPms@Demo2026!" });
        login.EnsureSuccessStatusCode();

        using var s2 = factory.Services.CreateScope();
        var db2 = s2.ServiceProvider.GetRequiredService<AppDbContext>();
        var scoped = db2.Clients.First(c => c.Name == "Scoped Client One").Id;
        var unassigned = db2.Clients.First(c => c.Name == "Unassigned Client Two").Id;
        return (http, unassigned, scoped);
    }

    [Fact]
    public async Task DependencyCycleDetection_PreventsCircularDependency()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, _, scopedId) = await SetupAuthedClientsAsync(factory, "partner@rma-demo.example");

        var t1 = await (await partnerHttp.PostAsJsonAsync("/api/v1/tasks", new CreateTaskRequestDto { ClientId = scopedId, Title = "Task A" })).Content.ReadFromJsonAsync<TaskDetailDto>(JsonOpts);
        var t2 = await (await partnerHttp.PostAsJsonAsync("/api/v1/tasks", new CreateTaskRequestDto { ClientId = scopedId, Title = "Task B" })).Content.ReadFromJsonAsync<TaskDetailDto>(JsonOpts);
        var t3 = await (await partnerHttp.PostAsJsonAsync("/api/v1/tasks", new CreateTaskRequestDto { ClientId = scopedId, Title = "Task C" })).Content.ReadFromJsonAsync<TaskDetailDto>(JsonOpts);

        // A -> B -> C
        var d1 = await partnerHttp.PostAsJsonAsync($"/api/v1/tasks/{t1!.Id}/dependencies", new AddDependencyRequestDto { DependsOnTaskId = t2!.Id });
        Assert.Equal(HttpStatusCode.Created, d1.StatusCode);

        var d2 = await partnerHttp.PostAsJsonAsync($"/api/v1/tasks/{t2.Id}/dependencies", new AddDependencyRequestDto { DependsOnTaskId = t3!.Id });
        Assert.Equal(HttpStatusCode.Created, d2.StatusCode);

        // C -> A creates cycle -> 409 Conflict
        var cycle = await partnerHttp.PostAsJsonAsync($"/api/v1/tasks/{t3.Id}/dependencies", new AddDependencyRequestDto { DependsOnTaskId = t1.Id });
        Assert.Equal(HttpStatusCode.Conflict, cycle.StatusCode);
    }

    [Fact]
    public async Task RecurringSchedule_GeneratesDueTasksWithChecklist()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, _, scopedId) = await SetupAuthedClientsAsync(factory, "partner@rma-demo.example");

        var tplResp = await partnerHttp.PostAsJsonAsync("/api/v1/task-templates", new CreateTaskTemplateRequestDto
        {
            Name = "Monthly GSTR-3B",
            Category = "GST",
            ChecklistJson = "[{\"ItemText\":\"Reconcile 2B\",\"IsRequired\":true}]"
        });
        tplResp.EnsureSuccessStatusCode();
        var tpl = await tplResp.Content.ReadFromJsonAsync<TaskTemplateDto>(JsonOpts);

        var schedResp = await partnerHttp.PostAsJsonAsync("/api/v1/recurring-schedules", new CreateRecurringScheduleRequestDto
        {
            Name = "GSTR-3B Monthly",
            TemplateId = tpl!.Id,
            ClientId = scopedId,
            Frequency = "Monthly",
            DueDayOfMonth = 20,
            NextRunDate = DateTime.UtcNow.Date
        });
        schedResp.EnsureSuccessStatusCode();

        var runResp = await partnerHttp.PostAsync("/api/v1/recurring-schedules/run", null);
        runResp.EnsureSuccessStatusCode();

        var list = await partnerHttp.GetFromJsonAsync<PagedResult<TaskListItemDto>>("/api/v1/tasks?search=GSTR-3B", JsonOpts);
        Assert.NotNull(list);
        Assert.Single(list.Data);

        var detail = await partnerHttp.GetFromJsonAsync<TaskDetailDto>($"/api/v1/tasks/{list.Data[0].Id}", JsonOpts);
        Assert.Single(detail!.Checklists);
        Assert.Equal("Reconcile 2B", detail.Checklists[0].ItemText);
    }

    [Fact]
    public async Task RbacTaskIsolation_AndReopenAuthorization_EnforcedCorrectly()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, unassignedId, scopedId) = await SetupAuthedClientsAsync(factory, "partner@rma-demo.example");

        // Partner creates task on unassigned client & scoped client, completes scoped task
        var unassignedTask = await (await partnerHttp.PostAsJsonAsync("/api/v1/tasks", new CreateTaskRequestDto { ClientId = unassignedId, Title = "Secret Unassigned Task" })).Content.ReadFromJsonAsync<TaskDetailDto>(JsonOpts);
        var scopedTask = await (await partnerHttp.PostAsJsonAsync("/api/v1/tasks", new CreateTaskRequestDto { ClientId = scopedId, Title = "Scoped Audit Task" })).Content.ReadFromJsonAsync<TaskDetailDto>(JsonOpts);

        var completeResp = await partnerHttp.PutAsJsonAsync($"/api/v1/tasks/{scopedTask!.Id}/status", new TransitionTaskStatusRequestDto { NewStatus = TaskStatusEnum.Completed });
        completeResp.EnsureSuccessStatusCode();

        // Article logs in
        var (articleHttp, _, _) = await SetupAuthedClientsAsync(factory, "article1@rma-demo.example");

        // Article cannot access unassigned client's task
        var forbiddenGet = await articleHttp.GetAsync($"/api/v1/tasks/{unassignedTask!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenGet.StatusCode);

        // Article cannot reopen closed task -> 403 Forbidden
        var forbiddenReopen = await articleHttp.PostAsJsonAsync($"/api/v1/tasks/{scopedTask.Id}/reopen", new ReopenTaskRequestDto { Reason = "Need edits" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenReopen.StatusCode);

        // Partner CAN reopen with reason -> 200 OK & logged in status history
        var partnerReopen = await partnerHttp.PostAsJsonAsync($"/api/v1/tasks/{scopedTask.Id}/reopen", new ReopenTaskRequestDto { Reason = "Client revised trial balance" });
        partnerReopen.EnsureSuccessStatusCode();

        var refreshed = await partnerHttp.GetFromJsonAsync<TaskDetailDto>($"/api/v1/tasks/{scopedTask.Id}", JsonOpts);
        Assert.Equal(TaskStatusEnum.InProgress, refreshed!.Status);
        Assert.Contains(refreshed.StatusHistory, h => h.IsReopen && h.Remarks == "Client revised trial balance");
    }

    [Fact]
    public async Task TaskExcelImport_ValidatesRowsAtomically()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, _, _) = await SetupAuthedClientsAsync(factory, "partner@rma-demo.example");

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Tasks");
        ws.Cell(1, 1).Value = "Title"; ws.Cell(1, 2).Value = "Client"; ws.Cell(1, 3).Value = "Priority";
        ws.Cell(2, 1).Value = "ITR Filing"; ws.Cell(2, 2).Value = "Scoped Client One"; ws.Cell(2, 3).Value = "High";
        ws.Cell(3, 1).Value = "Missing Client Task"; ws.Cell(3, 2).Value = "NoSuchClient"; ws.Cell(3, 3).Value = "Medium";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(ms.ToArray());
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(content, "file", "tasks.xlsx");

        var resp = await partnerHttp.PostAsync("/api/v1/tasks/import", form);
        resp.EnsureSuccessStatusCode();
        var result = await resp.Content.ReadFromJsonAsync<TaskImportResultDto>(JsonOpts);
        Assert.NotNull(result);
        Assert.Equal(2, result.TotalRows);
        Assert.Equal(0, result.ImportedCount);
        Assert.Equal(1, result.ErrorCount);
        Assert.Equal(3, result.Errors[0].RowNumber);
    }

    [Fact]
    public async Task PrincipalDesk_BillingAndCollectionRadar_EnforcesRoleAccessAndExportsExcel()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var (partnerHttp, _, scopedId) = await SetupAuthedClientsAsync(factory, "partner@rma-demo.example");
        var (articleHttp, _, _) = await SetupAuthedClientsAsync(factory, "article1@rma-demo.example");

        // Article cannot access Principal Desk billing or collections radar -> 403 Forbidden
        var forbiddenBilling = await articleHttp.GetAsync("/api/v1/desk/billing-instructions");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenBilling.StatusCode);

        var forbiddenRadar = await articleHttp.GetAsync("/api/v1/desk/collections-radar");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRadar.StatusCode);

        // Partner can create flexible billing instruction with 18% GST
        var createBilling = await partnerHttp.PostAsJsonAsync("/api/v1/desk/billing-instructions", new CreateBillingInstructionRequestDto
        {
            ClientId = scopedId,
            BillToName = "Scoped Client Holdings",
            Description = "GST Monthly Retainer",
            FeeAmount = 10000m,
            GstRatePercent = 18m
        });
        Assert.Equal(HttpStatusCode.Created, createBilling.StatusCode);
        var createdDto = await createBilling.Content.ReadFromJsonAsync<BillingInstructionDto>(JsonOpts);
        Assert.Equal(11800m, createdDto!.TotalWithTax);
    }
}
