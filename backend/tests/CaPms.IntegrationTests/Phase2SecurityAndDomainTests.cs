using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CaPms.Application.DTOs.Auth;
using CaPms.Application.DTOs.Clients;
using CaPms.Application.DTOs.Common;
using CaPms.Application.DTOs.Engagements;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using CaPms.Infrastructure.Data.Seed;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CaPms.IntegrationTests;

public class CaPmsWebFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"CaPmsTest_{Guid.NewGuid()}";

    public CaPmsWebFactory()
    {
        Environment.SetEnvironmentVariable("CAPMS_DISABLE_HANGFIRE", "true");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DisableHangfire"] = "true",
                ["SeedOnStartup"] = "false"
            });
        });

        builder.ConfigureServices(services =>
        {
            var descriptors = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                d.ServiceType == typeof(AppDbContext) ||
                d.ServiceType.FullName?.Contains("IDbContextOptionsConfiguration") == true).ToList();
            foreach (var d in descriptors) services.Remove(d);

            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));
        });
    }

    public async Task SeedAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var rm = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        // Note: SeedData calls MigrateAsync; for InMemory we run EnsureCreated first and skip MigrateAsync
        await db.Database.EnsureCreatedAsync();
        await SeedInMemoryAsync(db, um, rm);
    }

    private static async Task SeedInMemoryAsync(
        AppDbContext db,
        UserManager<ApplicationUser> um,
        RoleManager<ApplicationRole> rm)
    {
        // Use SeedData helpers without MigrateAsync by temporarily avoiding MigrateAsync
        // We seed via a dedicated InMemory-safe call
        if (!await db.Firms.AnyAsync())
        {
            db.Firms.Add(new Domain.Entities.Firm.Firm
            {
                Id = SeedData.DefaultFirmId,
                Name = "RMA & Associates CA",
                StateCode = "24"
            });
            await db.SaveChangesAsync();
        }

        string[] roles = ["SuperAdmin", "Partner", "Manager", "SeniorReviewer", "EmployeeArticle", "FinanceBillingAdmin", "ReadOnlyManagement"];
        var roleMap = new Dictionary<string, ApplicationRole>();
        foreach (var r in roles)
        {
            var role = await rm.FindByNameAsync(r);
            if (role == null)
            {
                role = new ApplicationRole { FirmId = SeedData.DefaultFirmId, Name = r, Slug = r.ToLower() switch { "superadmin" => "super-admin", "seniorreviewer" => "senior-reviewer", "employeearticle" => "employee-article", "financebillingadmin" => "finance-billing-admin", "readonlymanagement" => "read-only-management", var s => s }, IsSystem = true };
                await rm.CreateAsync(role);
            }
            roleMap[r] = role;
        }

        if (!await db.RoleModulePermissions.AnyAsync())
        {
            foreach (var mod in Enum.GetValues<RbacModule>())
                foreach (var act in Enum.GetValues<RbacAction>())
                    db.RoleModulePermissions.Add(new RoleModulePermission { RoleId = roleMap["Partner"].Id, Module = mod, Action = act, IsAllowed = true });

            db.RoleModulePermissions.Add(new RoleModulePermission { RoleId = roleMap["EmployeeArticle"].Id, Module = RbacModule.Clients, Action = RbacAction.View, IsAllowed = true });
            db.RoleModulePermissions.Add(new RoleModulePermission { RoleId = roleMap["Manager"].Id, Module = RbacModule.Engagements, Action = RbacAction.Edit, IsAllowed = true });
            db.RoleModulePermissions.Add(new RoleModulePermission { RoleId = roleMap["Manager"].Id, Module = RbacModule.Engagements, Action = RbacAction.Approve, IsAllowed = true });
            await db.SaveChangesAsync();
        }

        async Task<ApplicationUser> CreateU(string email, string name, string role)
        {
            var u = new ApplicationUser { FirmId = SeedData.DefaultFirmId, Email = email, UserName = email, FullName = name, EmailConfirmed = true, IsActive = true };
            await um.CreateAsync(u, "CaPms@Demo2026!");
            await um.AddToRoleAsync(u, role);
            return u;
        }

        var partner = await CreateU("partner@rma-demo.example", "CA Partner", "Partner");
        var manager = await CreateU("manager@rma-demo.example", "CA Manager", "Manager");
        var article = await CreateU("article1@rma-demo.example", "Article One", "EmployeeArticle");

        var c1 = new Domain.Entities.Client.Client { FirmId = SeedData.DefaultFirmId, Name = "Scoped Client One", ClientType = ClientType.PrivateLimitedCompany, AssignedPartnerId = partner.Id };
        var c2 = new Domain.Entities.Client.Client { FirmId = SeedData.DefaultFirmId, Name = "Unassigned Client Two", ClientType = ClientType.LLP, AssignedPartnerId = partner.Id };
        db.Clients.AddRange(c1, c2);
        db.ClientIdentifiers.Add(new Domain.Entities.Client.ClientIdentifier { ClientId = c1.Id, IdentifierType = IdentifierType.PAN, Value = "AAACT0001A", IsPrimary = true });
        await db.SaveChangesAsync();

        db.UserClientScopes.Add(new UserClientScope { UserId = article.Id, ClientId = c1.Id });
        await db.SaveChangesAsync();
    }
}

public class Phase2SecurityAndDomainTests
{
    private static readonly System.Text.Json.JsonSerializerOptions JsonOpts = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private static async Task<HttpClient> CreateAuthedClientAsync(CaPmsWebFactory factory, string email, string password = "CaPms@Demo2026!")
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto { Email = email, Password = password });
        resp.EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task LoginLockout_AfterFiveFailures_Returns423Locked()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var client = factory.CreateClient();

        for (var i = 0; i < 4; i++)
        {
            var r = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto { Email = "partner@rma-demo.example", Password = "WrongPassword!1" });
            Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        }

        var locked = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto { Email = "partner@rma-demo.example", Password = "WrongPassword!1" });
        Assert.Equal((HttpStatusCode)423, locked.StatusCode);
    }

    [Fact]
    public async Task RbacModuleDenial_ArticleCannotCreateClients_Returns403()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var client = await CreateAuthedClientAsync(factory, "article1@rma-demo.example");

        var resp = await client.PostAsJsonAsync("/api/v1/clients", new CreateClientRequestDto
        {
            Name = "Unauthorized Client",
            ClientType = ClientType.Individual
        });
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task ClientDataIsolation_ArticleCannotAccessUnassignedClient()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();

        var partnerClient = await CreateAuthedClientAsync(factory, "partner@rma-demo.example");
        var allClients = await partnerClient.GetFromJsonAsync<PagedResult<ClientListItemDto>>("/api/v1/clients", JsonOpts);
        Assert.NotNull(allClients);
        Assert.Equal(2, allClients.Total);

        var unassigned = allClients.Data.First(c => c.Name == "Unassigned Client Two");

        var articleClient = await CreateAuthedClientAsync(factory, "article1@rma-demo.example");
        var articleList = await articleClient.GetFromJsonAsync<PagedResult<ClientListItemDto>>("/api/v1/clients", JsonOpts);
        Assert.NotNull(articleList);
        Assert.Single(articleList.Data);
        Assert.Equal("Scoped Client One", articleList.Data[0].Name);

        var directGet = await articleClient.GetAsync($"/api/v1/clients/{unassigned.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, directGet.StatusCode);
    }

    [Fact]
    public async Task DuplicatePan_ShouldReturn409Conflict()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var partnerClient = await CreateAuthedClientAsync(factory, "partner@rma-demo.example");

        var resp = await partnerClient.PostAsJsonAsync("/api/v1/clients", new CreateClientRequestDto
        {
            Name = "Duplicate PAN Entity",
            ClientType = ClientType.PrivateLimitedCompany,
            Pan = "AAACT0001A"
        });
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task ExcelImportValidation_ReturnsRowErrorsWithoutPartialSave()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var partnerClient = await CreateAuthedClientAsync(factory, "partner@rma-demo.example");

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Clients");
        ws.Cell(1, 1).Value = "Name"; ws.Cell(1, 2).Value = "ClientType"; ws.Cell(1, 3).Value = "PAN";
        ws.Cell(2, 1).Value = "Valid Co"; ws.Cell(2, 2).Value = "PrivateLimitedCompany"; ws.Cell(2, 3).Value = "AAACV9999Z";
        ws.Cell(3, 1).Value = "Bad PAN Co"; ws.Cell(3, 2).Value = "LLP"; ws.Cell(3, 3).Value = "BADPAN";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(ms.ToArray());
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(fileContent, "file", "clients.xlsx");

        var resp = await partnerClient.PostAsync("/api/v1/clients/import", form);
        resp.EnsureSuccessStatusCode();
        var result = await resp.Content.ReadFromJsonAsync<ClientImportResultDto>();
        Assert.NotNull(result);
        Assert.Equal(2, result.TotalRows);
        Assert.Equal(0, result.ImportedCount);
        Assert.Equal(1, result.ErrorCount);
        Assert.Equal(3, result.Errors[0].RowNumber);
    }

    [Fact]
    public async Task MakerChecker_CreatorCannotApproveOwnFeeArrangement()
    {
        using var factory = new CaPmsWebFactory();
        await factory.SeedAsync();
        var partnerClient = await CreateAuthedClientAsync(factory, "partner@rma-demo.example");
        var clients = await partnerClient.GetFromJsonAsync<PagedResult<ClientListItemDto>>("/api/v1/clients", JsonOpts);
        var clientId = clients!.Data[0].Id;

        var engResp = await partnerClient.PostAsJsonAsync("/api/v1/engagements", new CreateEngagementRequestDto
        {
            ClientId = clientId,
            Name = "Tax Audit FY 2026-27",
            EngagementType = EngagementType.TaxAudit,
            FinancialYear = "2026-27"
        });
        engResp.EnsureSuccessStatusCode();
        var eng = await engResp.Content.ReadFromJsonAsync<EngagementDto>(JsonOpts);

        var feeResp = await partnerClient.PostAsJsonAsync($"/api/v1/engagements/{eng!.Id}/fee-arrangements", new CreateFeeArrangementRequestDto
        {
            FeeType = FeeType.Fixed,
            TotalAmount = 50000m
        });
        feeResp.EnsureSuccessStatusCode();
        var fee = await feeResp.Content.ReadFromJsonAsync<FeeArrangementDto>(JsonOpts);

        // Partner created it, so Partner cannot approve it
        var selfApprove = await partnerClient.PutAsync($"/api/v1/engagements/fee-arrangements/{fee!.Id}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, selfApprove.StatusCode);

        // Manager (different user with Approve permission) CAN approve it
        var managerClient = await CreateAuthedClientAsync(factory, "manager@rma-demo.example");
        var otherApprove = await managerClient.PutAsync($"/api/v1/engagements/fee-arrangements/{fee.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, otherApprove.StatusCode);
    }
}
