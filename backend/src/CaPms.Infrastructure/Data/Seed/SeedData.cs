using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Billing;
using CaPms.Domain.Entities.Client;
using CaPms.Domain.Entities.Compliance;
using CaPms.Domain.Entities.Desk;
using CaPms.Domain.Entities.Document;
using CaPms.Domain.Entities.Employee;
using CaPms.Domain.Entities.Engagement;
using CaPms.Domain.Entities.Firm;
using CaPms.Domain.Entities.Operations;
using CaPms.Domain.Entities.Review;
using CaPms.Domain.Entities.Task;
using CaPms.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace CaPms.Infrastructure.Data.Seed;

public static class SeedData
{
    public static readonly Guid DefaultFirmId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid DefaultBranchId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    public static async Task InitializeAsync(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        bool? seedDemoData = null)
    {
        var includeDemoData = seedDemoData
            ?? string.Equals(Environment.GetEnvironmentVariable("CAPMS_SEED_DEMO"), "true", StringComparison.OrdinalIgnoreCase);
        if (db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
        {
            if (db.Database.GetMigrations().Any())
                await db.Database.MigrateAsync();
            else
                await EnsureNpgsqlTablesCreatedAsync(db);
        }
        else if (db.Database.IsRelational())
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.EnsureCreatedAsync();

        // 1. Firm & Branch
        if (!await db.Firms.AnyAsync())
        {
            db.Firms.Add(new Firm
            {
                Id = DefaultFirmId,
                Name = "RMA & Associates Chartered Accountants",
                RegistrationNo = "FRN000001W",
                Pan = "AABFR0001Z",
                Gstin = "24AABFR0001Z1Z5",
                AddressLine1 = "401 Commerce House, CG Road",
                City = "Ahmedabad",
                State = "Gujarat",
                StateCode = "24",
                Pincode = "380009",
                ContactEmail = "office@rma-demo.example",
                ContactPhone = "+91-79-00000000"
            });

            db.Branches.Add(new Branch
            {
                Id = DefaultBranchId,
                FirmId = DefaultFirmId,
                Name = "Head Office — Ahmedabad",
                Code = "HO-AMD",
                Gstin = "24AABFR0001Z1Z5",
                StateCode = "24",
                AddressLine1 = "401 Commerce House, CG Road",
                City = "Ahmedabad",
                State = "Gujarat",
                Pincode = "380009",
                IsHeadOffice = true
            });

            db.Departments.AddRange(
                new Department { FirmId = DefaultFirmId, Name = "Statutory & Tax Audit", Code = "AUDIT" },
                new Department { FirmId = DefaultFirmId, Name = "Direct Tax & Litigation", Code = "DTAX" },
                new Department { FirmId = DefaultFirmId, Name = "GST & Indirect Tax", Code = "GST" },
                new Department { FirmId = DefaultFirmId, Name = "ROC & Corporate Law", Code = "ROC" }
            );

            db.FinancialYears.AddRange(
                new FinancialYear
                {
                    FirmId = DefaultFirmId,
                    Label = "2025-26",
                    StartDate = new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc),
                    EndDate = new DateTime(2026, 3, 31, 0, 0, 0, DateTimeKind.Utc),
                    IsCurrent = false,
                    IsLocked = false
                },
                new FinancialYear
                {
                    FirmId = DefaultFirmId,
                    Label = "2026-27",
                    StartDate = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
                    EndDate = new DateTime(2027, 3, 31, 0, 0, 0, DateTimeKind.Utc),
                    IsCurrent = true,
                    IsLocked = false
                }
            );

            db.ServiceMasters.AddRange(
                new ServiceMaster { FirmId = DefaultFirmId, Name = "Statutory Audit (Companies Act)", Code = "SA-CO", HsnSacCode = "998221", DefaultRate = 75000m },
                new ServiceMaster { FirmId = DefaultFirmId, Name = "Tax Audit u/s 44AB (3CA/3CB-3CD)", Code = "TA-44AB", HsnSacCode = "998221", DefaultRate = 45000m },
                new ServiceMaster { FirmId = DefaultFirmId, Name = "GST Monthly Return Retainer (GSTR-1/3B/2B)", Code = "GST-RET", HsnSacCode = "998231", DefaultRate = 8000m },
                new ServiceMaster { FirmId = DefaultFirmId, Name = "Income Tax Return Filing", Code = "ITR-FIL", HsnSacCode = "998231", DefaultRate = 12000m },
                new ServiceMaster { FirmId = DefaultFirmId, Name = "ROC Annual Filing (AOC-4 / MGT-7)", Code = "ROC-ANN", HsnSacCode = "998232", DefaultRate = 15000m }
            );

            await db.SaveChangesAsync();
        }

        // 2. Seed 7 Standard Roles + Permission Matrix
        var rolesSpec = new (string Name, string Slug, string Desc)[]
        {
            ("SuperAdmin", "super-admin", "Full system access, configuration, and administration"),
            ("Partner", "partner", "Firm partner / owner with full practice & approval authority"),
            ("Manager", "manager", "Engagement manager overseeing clients, teams, and reviews"),
            ("SeniorReviewer", "senior-reviewer", "Senior staff / reviewer performing maker-checker reviews"),
            ("EmployeeArticle", "employee-article", "Staff / Article Assistant executing assigned client work"),
            ("FinanceBillingAdmin", "finance-billing-admin", "Finance & billing administrator managing invoices and receipts"),
            ("ReadOnlyManagement", "read-only-management", "Read-only executive/management observer")
        };

        var roleMap = new Dictionary<string, ApplicationRole>();
        foreach (var (name, slug, desc) in rolesSpec)
        {
            var role = await roleManager.FindByNameAsync(name);
            if (role == null)
            {
                role = new ApplicationRole
                {
                    FirmId = DefaultFirmId,
                    Name = name,
                    Slug = slug,
                    Description = desc,
                    IsSystem = true,
                    IsActive = true
                };
                await roleManager.CreateAsync(role);
            }
            roleMap[name] = role;
        }

        if (!await db.RoleModulePermissions.AnyAsync())
        {
            var perms = new List<RoleModulePermission>();

            void Grant(string roleName, RbacModule mod, params RbacAction[] actions)
            {
                var rId = roleMap[roleName].Id;
                foreach (var act in actions)
                    perms.Add(new RoleModulePermission { RoleId = rId, Module = mod, Action = act, IsAllowed = true });
            }

            // Partner — full access across all modules
            foreach (var mod in Enum.GetValues<RbacModule>())
                Grant("Partner", mod, Enum.GetValues<RbacAction>());

            // Manager
            Grant("Manager", RbacModule.Dashboard, RbacAction.View);
            Grant("Manager", RbacModule.Users, RbacAction.View);
            Grant("Manager", RbacModule.Employees, RbacAction.View);
            Grant("Manager", RbacModule.Clients, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Export, RbacAction.Assign);
            Grant("Manager", RbacModule.Engagements, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Assign);
            Grant("Manager", RbacModule.Tasks, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Assign, RbacAction.Export);
            Grant("Manager", RbacModule.Compliance, RbacAction.View, RbacAction.Create, RbacAction.Edit);
            Grant("Manager", RbacModule.Documents, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Delete, RbacAction.Export);
            Grant("Manager", RbacModule.Timesheets, RbacAction.View, RbacAction.Create, RbacAction.Approve);
            Grant("Manager", RbacModule.Reports, RbacAction.View, RbacAction.Export);

            // SeniorReviewer
            Grant("SeniorReviewer", RbacModule.Dashboard, RbacAction.View);
            Grant("SeniorReviewer", RbacModule.Clients, RbacAction.View);
            Grant("SeniorReviewer", RbacModule.Engagements, RbacAction.View);
            Grant("SeniorReviewer", RbacModule.Tasks, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Approve);
            Grant("SeniorReviewer", RbacModule.Compliance, RbacAction.View);
            Grant("SeniorReviewer", RbacModule.Documents, RbacAction.View, RbacAction.Create, RbacAction.Edit);
            Grant("SeniorReviewer", RbacModule.Timesheets, RbacAction.View, RbacAction.Create);

            // EmployeeArticle (basic worklist, creating clients, documents, timesheets — no billing/admin)
            Grant("EmployeeArticle", RbacModule.Dashboard, RbacAction.View);
            Grant("EmployeeArticle", RbacModule.Clients, RbacAction.View, RbacAction.Create);
            Grant("EmployeeArticle", RbacModule.Engagements, RbacAction.View);
            Grant("EmployeeArticle", RbacModule.Tasks, RbacAction.View, RbacAction.Create, RbacAction.Edit);
            Grant("EmployeeArticle", RbacModule.Compliance, RbacAction.View);
            Grant("EmployeeArticle", RbacModule.Documents, RbacAction.View, RbacAction.Create);
            Grant("EmployeeArticle", RbacModule.Timesheets, RbacAction.View, RbacAction.Create);

            // FinanceBillingAdmin
            Grant("FinanceBillingAdmin", RbacModule.Dashboard, RbacAction.View);
            Grant("FinanceBillingAdmin", RbacModule.Clients, RbacAction.View, RbacAction.Export);
            Grant("FinanceBillingAdmin", RbacModule.Engagements, RbacAction.View);
            Grant("FinanceBillingAdmin", RbacModule.Invoices, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Export);
            Grant("FinanceBillingAdmin", RbacModule.CreditNotes, RbacAction.View, RbacAction.Create, RbacAction.Edit);
            Grant("FinanceBillingAdmin", RbacModule.DebitNotes, RbacAction.View, RbacAction.Create, RbacAction.Edit);
            Grant("FinanceBillingAdmin", RbacModule.Receipts, RbacAction.View, RbacAction.Create, RbacAction.Edit, RbacAction.Approve, RbacAction.Export);
            Grant("FinanceBillingAdmin", RbacModule.WriteOffs, RbacAction.View, RbacAction.Create);
            Grant("FinanceBillingAdmin", RbacModule.Reports, RbacAction.View, RbacAction.Export);

            // ReadOnlyManagement
            foreach (var mod in new[] { RbacModule.Dashboard, RbacModule.Clients, RbacModule.Engagements, RbacModule.Tasks, RbacModule.Compliance, RbacModule.Invoices, RbacModule.Receipts, RbacModule.Reports })
                Grant("ReadOnlyManagement", mod, RbacAction.View);

            db.RoleModulePermissions.AddRange(perms);
            await db.SaveChangesAsync();
        }

        // Ensure EmployeeArticle has basic Clients.Create and Tasks.Create even on existing DBs
        var articleRoleId = roleMap["EmployeeArticle"].Id;
        foreach (var (mod, act) in new[] { (RbacModule.Clients, RbacAction.Create), (RbacModule.Tasks, RbacAction.Create) })
        {
            if (!await db.RoleModulePermissions.AnyAsync(p => p.RoleId == articleRoleId && p.Module == mod && p.Action == act))
            {
                db.RoleModulePermissions.Add(new RoleModulePermission
                {
                    RoleId = articleRoleId,
                    Module = mod,
                    Action = act,
                    IsAllowed = true
                });
            }
        }
        await db.SaveChangesAsync();

        // 3. Seed Synthetic Users (Partner, Manager, Senior, 2 Articles, FinanceAdmin + SuperAdmin)
        async Task<ApplicationUser> EnsureUser(string email, string fullName, string empCode, string desig, string role, EmployeeType empType, string dept, decimal costRate, decimal billRate, string password = "CaPms@Demo2026!")
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    FirmId = DefaultFirmId,
                    BranchId = DefaultBranchId,
                    Email = email,
                    UserName = email,
                    FullName = fullName,
                    EmployeeCode = empCode,
                    Designation = desig,
                    EmailConfirmed = true,
                    IsActive = true
                };
                var createResult = await userManager.CreateAsync(user, password);
                if (!createResult.Succeeded)
                {
                    var errs = string.Join("; ", createResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed user {email}: {errs}");
                }
                await userManager.AddToRoleAsync(user, role);

                db.EmployeeProfiles.Add(new EmployeeProfile
                {
                    UserId = user.Id,
                    FirmId = DefaultFirmId,
                    EmployeeType = empType,
                    EmployeeCode = empCode,
                    Department = dept,
                    JoiningDate = new DateTime(2024, 4, 1, 0, 0, 0, DateTimeKind.Utc),
                    HourlyCostRate = costRate,
                    HourlyBillingRate = billRate,
                    WeeklyCapacityHours = 40m,
                    IsBillable = empType != EmployeeType.Admin
                });
            }
            return user;
        }

        // Bootstrap initial Production Admin from environment if supplied (zero hardcoded prod passwords)
        var bootstrapAdminEmail = Environment.GetEnvironmentVariable("CAPMS_ADMIN_EMAIL");
        var bootstrapAdminPass = Environment.GetEnvironmentVariable("CAPMS_ADMIN_PASSWORD");
        if (!string.IsNullOrWhiteSpace(bootstrapAdminEmail) && !string.IsNullOrWhiteSpace(bootstrapAdminPass))
        {
            await EnsureUser(bootstrapAdminEmail.Trim(), "Practice Administrator", "EMP-ADM", "Managing Partner", "Partner", EmployeeType.Partner, "Statutory & Tax Audit", 2500m, 6000m, bootstrapAdminPass);
        }

        // Predefined Work Pack Templates (always available for Assign Work)
        if (!await db.TaskTemplates.AnyAsync())
        {
            var gstSvc = await db.ServiceMasters.FirstOrDefaultAsync(s => s.Code == "GST-RET");
            db.TaskTemplates.AddRange(
                new TaskTemplate
                {
                    FirmId = DefaultFirmId,
                    Name = "Monthly GSTR-1 & GSTR-3B Filing",
                    Category = "GST",
                    CompliancePeriod = "Monthly",
                    DefaultPriority = TaskPriority.High,
                    EstimatedHours = 4m,
                    ServiceId = gstSvc?.Id,
                    ChecklistJson = "[{\"ItemText\":\"Download GSTR-2B & reconcile ITC\",\"IsRequired\":true},{\"ItemText\":\"Verify outward supplies & HSN summary\",\"IsRequired\":true},{\"ItemText\":\"Obtain partner/manager sign-off before offset\",\"IsRequired\":true}]"
                },
                new TaskTemplate
                {
                    FirmId = DefaultFirmId,
                    Name = "Tax Audit u/s 44AB (Form 3CA/3CB-3CD)",
                    Category = "IncomeTax",
                    CompliancePeriod = "Annual",
                    DefaultPriority = TaskPriority.Critical,
                    EstimatedHours = 24m,
                    ChecklistJson = "[{\"ItemText\":\"Trial balance & grouping verification\",\"IsRequired\":true},{\"ItemText\":\"Clause 44 GST expenditure breakup\",\"IsRequired\":true}]"
                });
        }

        await db.SaveChangesAsync();

        if (!includeDemoData)
            return;

        // Prototype / Demo team & synthetic accounts (only when --prototype or CAPMS_SEED_DEMO=true)
        var teamRonak = await EnsureUser("ronak@rma-demo.example", "Ronak", "TEAM-001", "Principal", "SuperAdmin", EmployeeType.Partner, "Statutory & Tax Audit", 2500m, 6000m);
        var teamMihir = await EnsureUser("mihir@rma-demo.example", "Mihir", "TEAM-002", "Manager", "Manager", EmployeeType.Manager, "Statutory & Tax Audit", 1200m, 3000m);
        var teamJay = await EnsureUser("jay@rma-demo.example", "Jay", "TEAM-003", "Article Assistant", "EmployeeArticle", EmployeeType.ArticleAssistant, "Statutory & Tax Audit", 250m, 750m);
        var teamDharm = await EnsureUser("dharm@rma-demo.example", "Dharm", "TEAM-004", "Article Assistant", "EmployeeArticle", EmployeeType.ArticleAssistant, "Statutory & Tax Audit", 250m, 750m);
        var teamRadhe = await EnsureUser("radhe@rma-demo.example", "Radhe", "TEAM-005", "Article Assistant", "EmployeeArticle", EmployeeType.ArticleAssistant, "GST & Indirect Tax", 250m, 750m);
        var teamBhavy = await EnsureUser("bhavy@rma-demo.example", "Bhavy", "TEAM-006", "Article Assistant", "EmployeeArticle", EmployeeType.ArticleAssistant, "GST & Indirect Tax", 250m, 750m);
        var teamParth = await EnsureUser("parth@rma-demo.example", "Parth", "TEAM-007", "Accountant", "FinanceBillingAdmin", EmployeeType.Senior, "Finance", 500m, 1200m);

        var admin = await EnsureUser("admin@rma-demo.example", "System Administrator", "EMP-000", "Super Admin", "SuperAdmin", EmployeeType.Admin, "Administration", 0m, 0m);
        var partner = await EnsureUser("partner@rma-demo.example", "CA Rajesh Mehta", "EMP-001", "Managing Partner", "Partner", EmployeeType.Partner, "Statutory & Tax Audit", 2500m, 6000m);
        var manager = await EnsureUser("manager@rma-demo.example", "CA Priya Nair", "EMP-002", "Audit & Tax Manager", "Manager", EmployeeType.Manager, "Statutory & Tax Audit", 1200m, 3000m);
        var senior = await EnsureUser("senior@rma-demo.example", "CA Vikram Desai", "EMP-003", "Senior Associate", "SeniorReviewer", EmployeeType.Senior, "GST & Indirect Tax", 750m, 1800m);
        var article1 = await EnsureUser("article1@rma-demo.example", "Ananya Joshi", "ART-001", "Article Assistant (3rd Year)", "EmployeeArticle", EmployeeType.ArticleAssistant, "Statutory & Tax Audit", 250m, 750m);
        var article2 = await EnsureUser("article2@rma-demo.example", "Rohan Kulkarni", "ART-002", "Article Assistant (1st Year)", "EmployeeArticle", EmployeeType.ArticleAssistant, "GST & Indirect Tax", 200m, 600m);
        var finance = await EnsureUser("finance@rma-demo.example", "Suresh Iyer", "EMP-004", "Finance & Billing Manager", "FinanceBillingAdmin", EmployeeType.Admin, "Finance", 800m, 0m);

        await db.SaveChangesAsync();

        // 4. Seed 10 Synthetic Clients
        if (!await db.Clients.AnyAsync())
        {
            var syntheticClients = new (string Code, string Name, ClientType Type, string Pan, string? Gstin, string State, string StateCode, string City)[]
            {
                ("CL-001", "Aarav Precision Engineering Pvt Ltd", ClientType.PrivateLimitedCompany, "AAACT0001A", "24AAACT0001A1Z5", "Gujarat", "24", "Ahmedabad"),
                ("CL-002", "Surya Agro Commodities LLP", ClientType.LLP, "AABFS0002B", "27AABFS0002B1Z2", "Maharashtra", "27", "Pune"),
                ("CL-003", "Narmada Healthcare Foundation", ClientType.Trust, "AAATN0003C", null, "Gujarat", "24", "Vadodara"),
                ("CL-004", "Kaveri Textiles & Exports", ClientType.PartnershipFirm, "AAKFK0004D", "24AAKFK0004D1Z8", "Gujarat", "24", "Surat"),
                ("CL-005", "Dr. Kavita Rao (Proprietor)", ClientType.Individual, "ABAPR0005E", "29ABAPR0005E1Z1", "Karnataka", "29", "Bengaluru"),
                ("CL-006", "Vindhya Logistics Solutions Ltd", ClientType.PublicLimitedCompany, "AAACV0006F", "24AAACV0006F1Z4", "Gujarat", "24", "Rajkot"),
                ("CL-007", "Mehta Family HUF", ClientType.HUF, "AAEHM0007G", null, "Gujarat", "24", "Ahmedabad"),
                ("CL-008", "Deccan Renewable Energy Pvt Ltd", ClientType.PrivateLimitedCompany, "AAACD0008H", "36AAACD0008H1Z9", "Telangana", "36", "Hyderabad"),
                ("CL-009", "Sahyadri Foods & Beverages LLP", ClientType.LLP, "AABFS0009J", "27AABFS0009J1Z6", "Maharashtra", "27", "Mumbai"),
                ("CL-010", "Indus Digital Commerce Pvt Ltd", ClientType.PrivateLimitedCompany, "AAACI0010K", "07AAACI0010K1Z3", "Delhi", "07", "New Delhi")
            };

            var createdClients = new List<Client>();
            foreach (var (code, name, type, pan, gstin, state, stateCode, city) in syntheticClients)
            {
                var client = new Client
                {
                    FirmId = DefaultFirmId,
                    ClientCode = code,
                    Name = name,
                    ClientType = type,
                    Status = ClientStatus.Active,
                    PrimaryContactName = $"Contact — {name.Split(' ')[0]}",
                    PrimaryContactEmail = $"{code.ToLower()}@synthetic-client.example",
                    PrimaryContactPhone = "+91-9800000000",
                    City = city,
                    State = state,
                    StateCode = stateCode,
                    AssignedPartnerId = partner.Id,
                    AssignedManagerId = manager.Id,
                    OnboardedAt = new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc)
                };
                db.Clients.Add(client);
                db.ClientIdentifiers.Add(new ClientIdentifier
                {
                    ClientId = client.Id,
                    IdentifierType = IdentifierType.PAN,
                    Value = pan,
                    IsPrimary = true
                });
                if (gstin != null)
                {
                    db.ClientIdentifiers.Add(new ClientIdentifier
                    {
                        ClientId = client.Id,
                        IdentifierType = IdentifierType.GSTIN,
                        Value = gstin,
                        StateCode = stateCode,
                        IsPrimary = true
                    });
                }
                createdClients.Add(client);
            }

            await db.SaveChangesAsync();

            // Assign demo article client scopes (Layer 2 isolation)
            foreach (var c in createdClients.Take(4))
            {
                db.UserClientScopes.Add(new UserClientScope { UserId = article1.Id, ClientId = c.Id, AssignedBy = partner.Id });
                db.UserClientScopes.Add(new UserClientScope { UserId = teamJay.Id, ClientId = c.Id, AssignedBy = teamRonak.Id });
                db.UserClientScopes.Add(new UserClientScope { UserId = teamDharm.Id, ClientId = c.Id, AssignedBy = teamRonak.Id });
            }

            foreach (var c in createdClients.Skip(4).Take(3))
            {
                db.UserClientScopes.Add(new UserClientScope { UserId = article2.Id, ClientId = c.Id, AssignedBy = partner.Id });
                db.UserClientScopes.Add(new UserClientScope { UserId = teamRadhe.Id, ClientId = c.Id, AssignedBy = teamRonak.Id });
                db.UserClientScopes.Add(new UserClientScope { UserId = teamBhavy.Id, ClientId = c.Id, AssignedBy = teamRonak.Id });
            }

            // Sample Engagements
            var serviceAudit = await db.ServiceMasters.FirstAsync(s => s.Code == "SA-CO");
            var eng = new Engagement
            {
                FirmId = DefaultFirmId,
                ClientId = createdClients[0].Id,
                EngagementCode = "ENG-2627-001",
                Name = "Statutory Audit FY 2026-27",
                EngagementType = EngagementType.StatutoryAudit,
                FinancialYear = "2026-27",
                AssessmentYear = "2027-28",
                Status = EngagementStatus.Active,
                PartnerId = partner.Id,
                ManagerId = manager.Id,
                ServiceId = serviceAudit.Id
            };
            db.Engagements.Add(eng);
            db.FeeArrangements.Add(new FeeArrangement
            {
                EngagementId = eng.Id,
                FeeType = FeeType.Fixed,
                TotalAmount = 75000m,
                BillingFrequency = BillingFrequency.OnCompletion,
                IsApproved = true,
                ApprovedBy = partner.Id,
                ApprovedAt = DateTime.UtcNow,
                CreatedBy = manager.Id
            });

            await db.SaveChangesAsync();
        }

        // 5. Seed Synthetic Task Templates, Tasks & Recurring Schedule
        if (!await db.TaskTemplates.AnyAsync())
        {
            var gstSvc = await db.ServiceMasters.FirstOrDefaultAsync(s => s.Code == "GST-RET");
            var tplGst = new TaskTemplate
            {
                FirmId = DefaultFirmId,
                Name = "Monthly GSTR-1 & GSTR-3B Filing",
                Category = "GST",
                CompliancePeriod = "Monthly",
                DefaultPriority = TaskPriority.High,
                EstimatedHours = 4m,
                ServiceId = gstSvc?.Id,
                ChecklistJson = "[{\"ItemText\":\"Download GSTR-2B & reconcile ITC\",\"IsRequired\":true},{\"ItemText\":\"Verify outward supplies & HSN summary\",\"IsRequired\":true},{\"ItemText\":\"Obtain partner/manager sign-off before offset\",\"IsRequired\":true}]"
            };
            var tplAudit = new TaskTemplate
            {
                FirmId = DefaultFirmId,
                Name = "Tax Audit u/s 44AB (Form 3CA/3CB-3CD)",
                Category = "IncomeTax",
                CompliancePeriod = "Annual",
                DefaultPriority = TaskPriority.Critical,
                EstimatedHours = 24m,
                ChecklistJson = "[{\"ItemText\":\"Trial balance & grouping verification\",\"IsRequired\":true},{\"ItemText\":\"Clause 44 GST expenditure breakup\",\"IsRequired\":true}]"
            };
            db.TaskTemplates.AddRange(tplGst, tplAudit);
            await db.SaveChangesAsync();

            var firstClient = await db.Clients.OrderBy(c => c.ClientCode).FirstOrDefaultAsync();
            if (firstClient != null)
            {
                var task1 = new TaskItem
                {
                    FirmId = DefaultFirmId,
                    TemplateId = tplGst.Id,
                    ClientId = firstClient.Id,
                    ServiceId = gstSvc?.Id,
                    TaskCode = "TSK-2627-001",
                    Title = "GSTR-3B & 2B Reconciliation — Oct 2026",
                    FinancialYear = "2026-27",
                    CompliancePeriod = "Oct 2026",
                    Status = TaskStatusEnum.InProgress,
                    Priority = TaskPriority.High,
                    DueDate = DateTime.UtcNow.Date.AddDays(5),
                    StatutoryDueDate = DateTime.UtcNow.Date.AddDays(5),
                    EstimatedHours = 4m,
                    ActualHours = 1.5m,
                    AssigneeId = article1.Id,
                    ReviewerId = senior.Id,
                    ManagerId = manager.Id,
                    PartnerId = partner.Id
                };
                db.Tasks.Add(task1);
                db.TaskChecklists.Add(new TaskChecklist { TaskId = task1.Id, ItemText = "Download GSTR-2B & reconcile ITC", IsRequired = true, IsCompleted = true, SortOrder = 1 });
                db.TaskChecklists.Add(new TaskChecklist { TaskId = task1.Id, ItemText = "Verify outward supplies & HSN summary", IsRequired = true, SortOrder = 2 });

                var extraClients = await db.Clients.OrderBy(c => c.ClientCode).Take(4).ToListAsync();
                db.Tasks.AddRange(
                    new TaskItem
                    {
                        FirmId = DefaultFirmId,
                        TemplateId = tplAudit.Id,
                        ClientId = extraClients.ElementAtOrDefault(1)?.Id ?? firstClient.Id,
                        TaskCode = "TSK-2627-002",
                        Title = "Tax Audit Clause 44 & Form 3CD Review",
                        FinancialYear = "2026-27",
                        CompliancePeriod = "Annual",
                        Status = TaskStatusEnum.UnderReview,
                        Priority = TaskPriority.Critical,
                        DueDate = DateTime.UtcNow.Date.AddDays(2),
                        EstimatedHours = 24m,
                        ActualHours = 18m,
                        AssigneeId = article1.Id,
                        ReviewerId = senior.Id,
                        ManagerId = manager.Id,
                        PartnerId = partner.Id
                    },
                    new TaskItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = extraClients.ElementAtOrDefault(2)?.Id ?? firstClient.Id,
                        TaskCode = "TSK-2627-003",
                        Title = "TDS Return Form 26Q — Q2 FY 2026-27",
                        FinancialYear = "2026-27",
                        CompliancePeriod = "Q2 2026-27",
                        Status = TaskStatusEnum.AwaitingClientInfo,
                        Priority = TaskPriority.High,
                        DueDate = DateTime.UtcNow.Date.AddDays(-2),
                        EstimatedHours = 6m,
                        ActualHours = 2m,
                        IsEscalated = true,
                        AssigneeId = article2.Id,
                        ReviewerId = senior.Id,
                        ManagerId = manager.Id,
                        PartnerId = partner.Id,
                        ClientFollowUpStatus = "Requested bank challans & deductee PANs"
                    },
                    new TaskItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = extraClients.ElementAtOrDefault(3)?.Id ?? firstClient.Id,
                        TaskCode = "TSK-2627-004",
                        Title = "ROC Annual Filing AOC-4 & MGT-7",
                        FinancialYear = "2026-27",
                        CompliancePeriod = "Annual",
                        Status = TaskStatusEnum.NotStarted,
                        Priority = TaskPriority.Medium,
                        DueDate = DateTime.UtcNow.Date.AddDays(10),
                        EstimatedHours = 8m,
                        ActualHours = 0m,
                        AssigneeId = senior.Id,
                        ManagerId = manager.Id,
                        PartnerId = partner.Id
                    },
                    new TaskItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = firstClient.Id,
                        TaskCode = "TSK-2627-005",
                        Title = "Advance Tax Computation — Q3 Instalment",
                        FinancialYear = "2026-27",
                        CompliancePeriod = "Q3 2026-27",
                        Status = TaskStatusEnum.ReworkRequired,
                        Priority = TaskPriority.High,
                        DueDate = DateTime.UtcNow.Date,
                        EstimatedHours = 5m,
                        ActualHours = 4.5m,
                        AssigneeId = article1.Id,
                        ReviewerId = manager.Id,
                        ManagerId = manager.Id,
                        PartnerId = partner.Id
                    }
                );

                db.RecurringSchedules.Add(new RecurringSchedule
                {
                    FirmId = DefaultFirmId,
                    Name = "Monthly GSTR-1 & 3B Retainer",
                    TemplateId = tplGst.Id,
                    ClientId = firstClient.Id,
                    ServiceId = gstSvc?.Id,
                    Frequency = "Monthly",
                    DueDayOfMonth = 20,
                    LeadDaysBeforeDue = 15,
                    NextRunDate = DateTime.UtcNow.Date.AddDays(1),
                    DefaultAssigneeId = article1.Id,
                    DefaultReviewerId = senior.Id,
                    DefaultManagerId = manager.Id,
                    DefaultPartnerId = partner.Id,
                    FinancialYear = "2026-27"
                });

                await db.SaveChangesAsync();
            }
        }

        // 6. Seed Synthetic Collection Radar & Principal Desk Billing Instructions
        if (!await db.CollectionFollowUpItems.AnyAsync())
        {
            var clientsForRadar = await db.Clients.OrderBy(c => c.ClientCode).Take(5).ToListAsync();
            var today = DateTime.UtcNow.Date;
            if (clientsForRadar.Count >= 5)
            {
                db.CollectionFollowUpItems.AddRange(
                    new CollectionFollowUpItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = clientsForRadar[0].Id,
                        InvoiceNumber = "RMA/26-27/014",
                        InvoiceDate = today.AddDays(-115),
                        DueDate = today.AddDays(-95),
                        TotalAmount = 88500m,
                        OutstandingAmount = 88500m,
                        AgeingBucket = ">90",
                        LastRemark = "CFO confirmed RTGS release after board sign-off",
                        NextFollowUpDate = today.AddDays(2)
                    },
                    new CollectionFollowUpItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = clientsForRadar[1].Id,
                        InvoiceNumber = "RMA/26-27/029",
                        InvoiceDate = today.AddDays(-78),
                        DueDate = today.AddDays(-63),
                        TotalAmount = 53100m,
                        OutstandingAmount = 35000m,
                        AgeingBucket = "61-90",
                        LastRemark = "Part payment received; TDS u/s 194J certificate awaited",
                        NextFollowUpDate = today.AddDays(1)
                    },
                    new CollectionFollowUpItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = clientsForRadar[2].Id,
                        InvoiceNumber = "RMA/26-27/041",
                        InvoiceDate = today.AddDays(-52),
                        DueDate = today.AddDays(-37),
                        TotalAmount = 29500m,
                        OutstandingAmount = 29500m,
                        AgeingBucket = "31-60",
                        LastRemark = "Reminder sent to Trust Secretary",
                        NextFollowUpDate = today.AddDays(4)
                    },
                    new CollectionFollowUpItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = clientsForRadar[3].Id,
                        InvoiceNumber = "RMA/26-27/056",
                        InvoiceDate = today.AddDays(-24),
                        DueDate = today.AddDays(-9),
                        TotalAmount = 18880m,
                        OutstandingAmount = 18880m,
                        AgeingBucket = "0-30",
                        LastRemark = "Invoice acknowledged by accounts team"
                    },
                    new CollectionFollowUpItem
                    {
                        FirmId = DefaultFirmId,
                        ClientId = clientsForRadar[4].Id,
                        InvoiceNumber = "RMA/26-27/062",
                        InvoiceDate = today.AddDays(-95),
                        DueDate = today.AddDays(-80),
                        TotalAmount = 42480m,
                        OutstandingAmount = 42480m,
                        AgeingBucket = "61-90",
                        LastRemark = "Follow-up call scheduled"
                    }
                );

                db.BillingInstructions.Add(new BillingInstruction
                {
                    FirmId = DefaultFirmId,
                    ClientId = clientsForRadar[0].Id,
                    BillToName = clientsForRadar[0].Name,
                    Description = "Statutory Audit Interim Progress Billing — FY 2026-27",
                    FeeAmount = 45000m,
                    GstRatePercent = 18m,
                    IsInterState = false,
                    TotalWithTax = 53100m,
                    DelegatedToUserId = finance.Id,
                    Status = "Delegated",
                    CreatedBy = partner.Id
                });

                await db.SaveChangesAsync();
            }
        }

        // 7. Seed Phase 4 Compliance Templates, Extension Circular, Filings, Document Folders & Reviews
        if (!await db.ComplianceRules.AnyAsync())
        {
            var rGstr1 = new ComplianceRule { FirmId = DefaultFirmId, Code = "GSTR-1", Title = "GSTR-1 Outward Supplies Return", ComplianceType = ComplianceType.GST, Frequency = BillingFrequency.Monthly, BaseDueDay = 11, ActSection = "Sec 37 CGST Act" };
            var rGstr3b = new ComplianceRule { FirmId = DefaultFirmId, Code = "GSTR-3B", Title = "GSTR-3B Monthly Summary & ITC Recon (2B)", ComplianceType = ComplianceType.GST, Frequency = BillingFrequency.Monthly, BaseDueDay = 20, ActSection = "Sec 39 CGST Act" };
            var rGstr9 = new ComplianceRule { FirmId = DefaultFirmId, Code = "GSTR-9/9C", Title = "GST Annual Return & Reconciliation Statement", ComplianceType = ComplianceType.GST, Frequency = BillingFrequency.Annually, BaseDueDay = 31, BaseDueMonth = 12, ActSection = "Sec 44 CGST Act" };
            var rTds = new ComplianceRule { FirmId = DefaultFirmId, Code = "TDS-24Q/26Q", Title = "Quarterly TDS Statement (Salary & Non-Salary)", ComplianceType = ComplianceType.TDS, Frequency = BillingFrequency.Quarterly, BaseDueDay = 31, ActSection = "Sec 200(3) Income Tax Act" };
            var rAdvTax = new ComplianceRule { FirmId = DefaultFirmId, Code = "ADV-TAX", Title = "Advance Tax Quarterly Instalment", ComplianceType = ComplianceType.IncomeTax, Frequency = BillingFrequency.Quarterly, BaseDueDay = 15, ActSection = "Sec 211 Income Tax Act" };
            var rTaxAudit = new ComplianceRule { FirmId = DefaultFirmId, Code = "3CA/3CB-3CD", Title = "Income Tax Audit Report u/s 44AB", ComplianceType = ComplianceType.Audit, Frequency = BillingFrequency.Annually, BaseDueDay = 30, BaseDueMonth = 9, ActSection = "Sec 44AB Income Tax Act" };
            var rItr = new ComplianceRule { FirmId = DefaultFirmId, Code = "ITR-FILING", Title = "Income Tax Return (Non-Audit / Audit)", ComplianceType = ComplianceType.IncomeTax, Frequency = BillingFrequency.Annually, BaseDueDay = 31, BaseDueMonth = 10, ActSection = "Sec 139(1) Income Tax Act" };
            var rRoc = new ComplianceRule { FirmId = DefaultFirmId, Code = "AOC-4/MGT-7", Title = "ROC Annual Financial Statements & Return", ComplianceType = ComplianceType.ROC_MCA, Frequency = BillingFrequency.Annually, BaseDueDay = 29, BaseDueMonth = 10, ActSection = "Sec 137 & 92 Companies Act" };

            db.ComplianceRules.AddRange(rGstr1, rGstr3b, rGstr9, rTds, rAdvTax, rTaxAudit, rItr, rRoc);
            await db.SaveChangesAsync();

            var today = DateTime.UtcNow.Date;
            db.ComplianceRuleRevisions.Add(new ComplianceRuleRevision
            {
                ComplianceRuleId = rTaxAudit.Id,
                FinancialYear = "2026-27",
                CompliancePeriod = "AY 2026-27",
                OriginalDueDate = new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc),
                RevisedDueDate = new DateTime(2026, 10, 31, 0, 0, 0, DateTimeKind.Utc),
                CircularReference = "CBDT Circular No. 14/2026 [F.No. 225/112/2026]",
                CircularDate = new DateTime(2026, 9, 25, 0, 0, 0, DateTimeKind.Utc),
                Reason = "Extended statutory due date for furnishing Tax Audit Report u/s 44AB",
                CreatedByUserId = partner.Id
            });

            var activeClients = await db.Clients.OrderBy(c => c.ClientCode).Take(4).ToListAsync();
            if (activeClients.Count >= 4)
            {
                db.FilingRecords.AddRange(
                    new FilingRecord { FirmId = DefaultFirmId, ClientId = activeClients[0].Id, ComplianceRuleId = rGstr3b.Id, FinancialYear = "2026-27", CompliancePeriod = "Nov 2026", DueDate = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc), Status = "InProgress" },
                    new FilingRecord { FirmId = DefaultFirmId, ClientId = activeClients[1].Id, ComplianceRuleId = rGstr1.Id, FinancialYear = "2026-27", CompliancePeriod = "Nov 2026", DueDate = new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc), Status = "Filed", AcknowledgementNo = "AA2411260098412", ChallanNo = "PMT06-88412", FiledDate = today.AddDays(-2), TaxPaidAmount = 148200m, FiledByUserId = senior.Id },
                    new FilingRecord { FirmId = DefaultFirmId, ClientId = activeClients[2].Id, ComplianceRuleId = rTds.Id, FinancialYear = "2026-27", CompliancePeriod = "Q2 2026-27", DueDate = today.AddDays(-2), Status = "Pending", Remarks = "Awaiting challan copy from client" },
                    new FilingRecord { FirmId = DefaultFirmId, ClientId = activeClients[3].Id, ComplianceRuleId = rRoc.Id, FinancialYear = "2026-27", CompliancePeriod = "FY 2025-26", DueDate = today.AddDays(10), Status = "Pending" }
                );

                db.DocumentFolders.AddRange(
                    new DocumentFolder { FirmId = DefaultFirmId, ClientId = activeClients[0].Id, FinancialYear = "2026-27", Name = "Statutory Audit FY 2026-27", PathLabel = $"{activeClients[0].Name} / FY 2026-27 / Statutory Audit" },
                    new DocumentFolder { FirmId = DefaultFirmId, ClientId = activeClients[1].Id, FinancialYear = "2026-27", Name = "GST Returns & 2B Recon", PathLabel = $"{activeClients[1].Name} / FY 2026-27 / GST Compliance" }
                );

                db.DocumentRequests.AddRange(
                    new DocumentRequest { FirmId = DefaultFirmId, ClientId = activeClients[2].Id, Title = "Bank Challan Copies (BIN / CIN) for Q2 26Q", Description = "Provide self-attested TDS challan PDFs for July–Sep 2026", RequestedFromEmail = activeClients[2].PrimaryContactEmail, DueDate = today.AddDays(2), Status = "Pending", RequestedById = senior.Id },
                    new DocumentRequest { FirmId = DefaultFirmId, ClientId = activeClients[0].Id, Title = "Signed Management Representation Letter & Trial Balance", Description = "Audit sign-off packet for FY 2025-26 closeout", RequestedFromEmail = activeClients[0].PrimaryContactEmail, DueDate = today.AddDays(5), Status = "PartiallyReceived", RequestedById = manager.Id }
                );
            }

            var reviewTask = await db.Tasks.FirstOrDefaultAsync(t => t.Status == TaskStatusEnum.UnderReview);
            if (reviewTask != null)
            {
                db.ReviewCycles.Add(new ReviewCycle
                {
                    FirmId = DefaultFirmId,
                    TaskId = reviewTask.Id,
                    ClientId = reviewTask.ClientId,
                    CycleNumber = 1,
                    Level = "Partner",
                    PreparerId = reviewTask.AssigneeId ?? article1.Id,
                    AssignedReviewerId = partner.Id,
                    Status = "PendingReview",
                    ChecklistCompletedCount = 3,
                    ChecklistTotalCount = 3,
                    SubmittedAt = DateTime.UtcNow.AddHours(-6),
                    SummaryRemarks = "Clause 44 breakup reconciled with GSTR-9 & Books; ready for Partner sign-off."
                });
            }

            await db.SaveChangesAsync();
        }

        // 8. Seed Phase 5 Invoices, Receipts, Revenue Ledger matching Collection Radar (₹0.00 variance)
        if (!await db.Invoices.AnyAsync())
        {
            db.InvoiceSeries.Add(new InvoiceSeries { FirmId = DefaultFirmId, FinancialYear = "2026-27", Prefix = "RMA/26-27/", NextSequence = 65, IsActive = true });
            db.RevenueTargets.Add(new RevenueTarget { FirmId = DefaultFirmId, FinancialYear = "2026-27", PartnerId = partner.Id, TargetAmount = 6500000m });

            var radarClients = await db.Clients.OrderBy(c => c.ClientCode).Take(5).ToListAsync();
            var today = DateTime.UtcNow.Date;
            if (radarClients.Count >= 5)
            {
                var specs = new[]
                {
                    (Client: radarClients[0], No: "RMA/26-27/014", InvDt: today.AddDays(-115), DueDt: today.AddDays(-95), Taxable: 75000m, Paid: 0m, Status: InvoiceStatus.Issued, Desc: "Statutory Audit & IFC Reporting — FY 2025-26"),
                    (Client: radarClients[1], No: "RMA/26-27/029", InvDt: today.AddDays(-78), DueDt: today.AddDays(-63), Taxable: 45000m, Paid: 18100m, Status: InvoiceStatus.PartiallyPaid, Desc: "Tax Audit u/s 44AB & GST Annual Recon"),
                    (Client: radarClients[2], No: "RMA/26-27/041", InvDt: today.AddDays(-52), DueDt: today.AddDays(-37), Taxable: 25000m, Paid: 0m, Status: InvoiceStatus.Issued, Desc: "Trust 12AB / 80G Renewal & ITR-7"),
                    (Client: radarClients[3], No: "RMA/26-27/056", InvDt: today.AddDays(-24), DueDt: today.AddDays(-9), Taxable: 16000m, Paid: 0m, Status: InvoiceStatus.Issued, Desc: "Monthly GST Retainer & TDS 26Q Filing"),
                    (Client: radarClients[4], No: "RMA/26-27/062", InvDt: today.AddDays(-95), DueDt: today.AddDays(-80), Taxable: 36000m, Paid: 0m, Status: InvoiceStatus.Issued, Desc: "Income Tax Scrutiny Assessment Appearance")
                };

                foreach (var s in specs)
                {
                    var inter = !string.Equals(s.Client.StateCode ?? "24", "24", StringComparison.OrdinalIgnoreCase);
                    var gst = Math.Round(s.Taxable * 0.18m, 2);
                    var cgst = inter ? 0m : Math.Round(gst / 2m, 2);
                    var sgst = inter ? 0m : gst - cgst;
                    var igst = inter ? gst : 0m;
                    var total = s.Taxable + gst;
                    var inv = new Invoice
                    {
                        FirmId = DefaultFirmId,
                        InvoiceNumber = s.No,
                        ClientId = s.Client.Id,
                        BillToName = s.Client.Name,
                        BillToStateCode = s.Client.StateCode ?? "24",
                        FirmStateCode = "24",
                        PlaceOfSupplyCode = s.Client.StateCode ?? "24",
                        IsInterState = inter,
                        InvoiceDate = s.InvDt,
                        DueDate = s.DueDt,
                        FinancialYear = "2026-27",
                        Status = s.Status,
                        SubTotal = s.Taxable,
                        TaxableAmount = s.Taxable,
                        CgstAmount = cgst,
                        SgstAmount = sgst,
                        IgstAmount = igst,
                        TotalAmount = total,
                        PaidAmount = s.Paid,
                        BalanceAmount = total - s.Paid,
                        PreparerId = finance.Id,
                        ApproverId = partner.Id,
                        ApprovedAt = s.InvDt,
                        IssuedAt = s.InvDt,
                        LineItems =
                        {
                            new InvoiceLineItem
                            {
                                Description = s.Desc,
                                HsnSacCode = "998221",
                                Quantity = 1m,
                                UnitPrice = s.Taxable,
                                TaxableAmount = s.Taxable,
                                GstRatePercent = 18m,
                                CgstAmount = cgst,
                                SgstAmount = sgst,
                                IgstAmount = igst,
                                LineTotal = total
                            }
                        }
                    };
                    db.Invoices.Add(inv);

                    // Distinct Revenue Recognition Ledger
                    db.RevenueRecognitions.Add(new RevenueRecognition
                    {
                        FirmId = DefaultFirmId,
                        ClientId = s.Client.Id,
                        InvoiceId = inv.Id,
                        FinancialYear = "2026-27",
                        RecognitionDate = s.InvDt,
                        Amount = s.Taxable,
                        PolicyBasis = "AtIssuance",
                        Notes = $"Revenue recognized excl. GST on {s.No}",
                        RecordedById = finance.Id
                    });

                    if (s.Paid > 0)
                    {
                        var rec = new Receipt
                        {
                            FirmId = DefaultFirmId,
                            ReceiptNumber = "RCT/26-27/019",
                            ClientId = s.Client.Id,
                            ReceiptDate = today.AddDays(-45),
                            PaymentMode = PaymentMode.BankTransfer,
                            ReferenceNo = "NEFT-HDFC-994120",
                            BankName = "HDFC Bank Current A/C",
                            Amount = s.Paid,
                            AllocatedAmount = s.Paid,
                            UnallocatedAmount = 0m,
                            RecordedById = finance.Id,
                            Allocations =
                            {
                                new ReceiptAllocation
                                {
                                    InvoiceId = inv.Id,
                                    AllocatedAmount = s.Paid,
                                    AllocatedById = finance.Id
                                }
                            }
                        };
                        db.Receipts.Add(rec);
                    }
                }
                await db.SaveChangesAsync();
            }
        }

        // 9. Seed Phase 6 Timesheets & Notifications
        if (!await db.Timesheets.AnyAsync())
        {
            var today = DateTime.UtcNow.Date;
            var diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            var weekStart = today.AddDays(-diff);
            var clientsForTs = await db.Clients.OrderBy(c => c.ClientCode).Take(2).ToListAsync();
            var taskForTs = await db.Tasks.FirstOrDefaultAsync();
            if (clientsForTs.Count >= 2)
            {
                db.Timesheets.Add(new Timesheet
                {
                    FirmId = DefaultFirmId,
                    EmployeeUserId = article1.Id,
                    WeekStartDate = weekStart,
                    WeekEndDate = weekStart.AddDays(6),
                    Status = TimesheetStatus.Submitted,
                    TotalHours = 18.5m,
                    BillableHours = 16.0m,
                    SubmittedAt = DateTime.UtcNow.AddHours(-4),
                    Entries =
                    {
                        new TimesheetEntry { ClientId = clientsForTs[0].Id, TaskId = taskForTs?.Id, WorkDate = weekStart, Hours = 7.5m, IsBillable = true, Description = "Form 3CD Clause 44 GST reconciliation" },
                        new TimesheetEntry { ClientId = clientsForTs[1].Id, WorkDate = weekStart.AddDays(1), Hours = 8.5m, IsBillable = true, Description = "GSTR-2B vs Purchase Register matching" },
                        new TimesheetEntry { ClientId = clientsForTs[0].Id, WorkDate = weekStart.AddDays(2), Hours = 2.5m, IsBillable = false, Description = "Internal partner review briefing" }
                    }
                });
            }

            db.NotificationRules.AddRange(
                new NotificationRule { FirmId = DefaultFirmId, EventKey = "DEADLINE_APPROACHING", Name = "Statutory Due Date Approaching (T-3d)", DaysBeforeDeadline = 3, InAppEnabled = true, EmailEnabled = true, RecipientRole = "Assignee" },
                new NotificationRule { FirmId = DefaultFirmId, EventKey = "INVOICE_OVERDUE", Name = "Receivable Overdue Reminder (30+ Days)", DaysBeforeDeadline = 30, InAppEnabled = true, EmailEnabled = true, RecipientRole = "Partner" },
                new NotificationRule { FirmId = DefaultFirmId, EventKey = "REVIEW_REQUIRED", Name = "Task Ready for Partner/Manager Review", DaysBeforeDeadline = 0, InAppEnabled = true, EmailEnabled = false, RecipientRole = "Reviewer" }
            );

            db.AppNotifications.AddRange(
                new AppNotification { FirmId = DefaultFirmId, UserId = partner.Id, Type = NotificationType.ReviewRequired, Title = "Tax Audit Clause 44 Ready for Review", Message = "Ananya Joshi submitted Form 3CD review cycle #1 for Partner sign-off.", EntityType = "ReviewCycle", ActionUrl = "/reviews" },
                new AppNotification { FirmId = DefaultFirmId, UserId = partner.Id, Type = NotificationType.InvoiceOverdue, Title = "Overdue Receivable > 90 Days", Message = "Aarav Precision Engineering Pvt Ltd (₹88,500.00) is 95 days overdue.", EntityType = "Invoice", ActionUrl = "/billing/ageing" }
            );

            await db.SaveChangesAsync();
        }
    }

    public static async Task EnsureNpgsqlTablesCreatedAsync(AppDbContext db)
    {
        var creator = db.GetService<IRelationalDatabaseCreator>();
        if (!await creator.HasTablesAsync())
        {
            await creator.CreateTablesAsync();
            return;
        }

        // Hangfire creates its own tables before EF Core runs, causing EnsureCreatedAsync/HasTablesAsync
        // to return true even though CA-PMS tables (firms, users, etc.) do not exist yet.
        try
        {
            _ = await db.Firms.AnyAsync();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01")
        {
            await creator.CreateTablesAsync();
        }
    }
}
