using CaPms.Domain.Entities;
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
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Infrastructure.Data;

/// <summary>
/// Main EF Core DbContext with ASP.NET Core Identity.
/// Uses Guid as the key type for all Identity entities.
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid,
    Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>,
    ApplicationUserRole,
    Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>,
    Microsoft.AspNetCore.Identity.IdentityRoleClaim<Guid>,
    Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Firm & Organization
    public DbSet<Firm> Firms => Set<Firm>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<FinancialYear> FinancialYears => Set<FinancialYear>();
    public DbSet<ServiceMaster> ServiceMasters => Set<ServiceMaster>();

    // Auth & RBAC
    public DbSet<RoleModulePermission> RoleModulePermissions => Set<RoleModulePermission>();
    public DbSet<UserClientScope> UserClientScopes => Set<UserClientScope>();

    // Client
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ClientIdentifier> ClientIdentifiers => Set<ClientIdentifier>();
    public DbSet<ClientGroup> ClientGroups => Set<ClientGroup>();
    public DbSet<ClientGroupMember> ClientGroupMembers => Set<ClientGroupMember>();
    public DbSet<ClientContact> ClientContacts => Set<ClientContact>();
    public DbSet<ClientBranch> ClientBranches => Set<ClientBranch>();
    public DbSet<ClientNote> ClientNotes => Set<ClientNote>();

    // Engagement
    public DbSet<Engagement> Engagements => Set<Engagement>();
    public DbSet<FeeArrangement> FeeArrangements => Set<FeeArrangement>();

    // Employee
    public DbSet<EmployeeProfile> EmployeeProfiles => Set<EmployeeProfile>();

    // Tasks & Assignments (Phase 3)
    public DbSet<TaskTemplate> TaskTemplates => Set<TaskTemplate>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<Subtask> Subtasks => Set<Subtask>();
    public DbSet<TaskDependency> TaskDependencies => Set<TaskDependency>();
    public DbSet<TaskChecklist> TaskChecklists => Set<TaskChecklist>();
    public DbSet<TaskComment> TaskComments => Set<TaskComment>();
    public DbSet<TaskStatusHistory> TaskStatusHistory => Set<TaskStatusHistory>();
    public DbSet<RecurringSchedule> RecurringSchedules => Set<RecurringSchedule>();

    // Principal's Desk (Quick Billing Instructions & Collection Radar)
    public DbSet<BillingInstruction> BillingInstructions => Set<BillingInstruction>();
    public DbSet<CollectionFollowUpItem> CollectionFollowUpItems => Set<CollectionFollowUpItem>();

    // Phase 4: Compliance, Document Vault & Maker-Checker Reviews
    public DbSet<ComplianceRule> ComplianceRules => Set<ComplianceRule>();
    public DbSet<ComplianceRuleRevision> ComplianceRuleRevisions => Set<ComplianceRuleRevision>();
    public DbSet<ClientComplianceApplicability> ClientComplianceApplicabilities => Set<ClientComplianceApplicability>();
    public DbSet<FilingRecord> FilingRecords => Set<FilingRecord>();
    public DbSet<DocumentFolder> DocumentFolders => Set<DocumentFolder>();
    public DbSet<DocumentItem> DocumentItems => Set<DocumentItem>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<DocumentAccessLog> DocumentAccessLogs => Set<DocumentAccessLog>();
    public DbSet<DocumentRequest> DocumentRequests => Set<DocumentRequest>();
    public DbSet<ReviewCycle> ReviewCycles => Set<ReviewCycle>();
    public DbSet<ApprovalRecord> ApprovalRecords => Set<ApprovalRecord>();

    // Phase 5: Billing, GST Invoicing, Receipts & Revenue Ledger
    public DbSet<InvoiceSeries> InvoiceSeries => Set<InvoiceSeries>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<CreditDebitNote> CreditDebitNotes => Set<CreditDebitNote>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<ReceiptAllocation> ReceiptAllocations => Set<ReceiptAllocation>();
    public DbSet<RevenueRecognition> RevenueRecognitions => Set<RevenueRecognition>();
    public DbSet<RevenueTarget> RevenueTargets => Set<RevenueTarget>();

    // Phase 6: Timesheets & Notifications
    public DbSet<Timesheet> Timesheets => Set<Timesheet>();
    public DbSet<TimesheetEntry> TimesheetEntries => Set<TimesheetEntry>();
    public DbSet<AppNotification> AppNotifications => Set<AppNotification>();
    public DbSet<NotificationRule> NotificationRules => Set<NotificationRule>();

    // Audit
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Use snake_case table names
        builder.Entity<ApplicationUser>(b => b.ToTable("users"));
        builder.Entity<ApplicationRole>(b => b.ToTable("roles"));
        builder.Entity<ApplicationUserRole>(b =>
        {
            b.ToTable("user_roles");
            b.HasOne(ur => ur.User).WithMany(u => u.UserRoles).HasForeignKey(ur => ur.UserId);
            b.HasOne(ur => ur.Role).WithMany(r => r.UserRoles).HasForeignKey(ur => ur.RoleId);
        });
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>>(b => b.ToTable("user_claims"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>(b => b.ToTable("user_logins"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<Guid>>(b => b.ToTable("role_claims"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>(b => b.ToTable("user_tokens"));

        // Firm
        builder.Entity<Firm>(b =>
        {
            b.ToTable("firms");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(255);
            b.Property(e => e.Pan).HasMaxLength(10);
            b.Property(e => e.Gstin).HasMaxLength(15);
            b.Property(e => e.StateCode).HasMaxLength(5);
        });

        builder.Entity<Branch>(b =>
        {
            b.ToTable("branches");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(255);
            b.HasOne(e => e.Firm).WithMany(f => f.Branches).HasForeignKey(e => e.FirmId);
            b.HasIndex(e => new { e.FirmId, e.Code }).IsUnique().HasFilter("\"Code\" IS NOT NULL");
        });

        builder.Entity<Department>(b =>
        {
            b.ToTable("departments");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(255);
            b.HasOne(e => e.Firm).WithMany().HasForeignKey(e => e.FirmId);
        });

        builder.Entity<FinancialYear>(b =>
        {
            b.ToTable("financial_years");
            b.HasKey(e => e.Id);
            b.Property(e => e.Label).IsRequired().HasMaxLength(10);
            b.HasOne(e => e.Firm).WithMany().HasForeignKey(e => e.FirmId);
        });

        builder.Entity<ServiceMaster>(b =>
        {
            b.ToTable("service_masters");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(255);
            b.Property(e => e.DefaultRate).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Firm).WithMany().HasForeignKey(e => e.FirmId);
        });

        // RBAC
        builder.Entity<RoleModulePermission>(b =>
        {
            b.ToTable("role_module_permissions");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Role).WithMany(r => r.ModulePermissions).HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(e => new { e.RoleId, e.Module, e.Action }).IsUnique();
            b.Property(e => e.Module).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.Action).HasConversion<string>().HasMaxLength(50);
        });

        builder.Entity<UserClientScope>(b =>
        {
            b.ToTable("user_client_scopes");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(e => new { e.UserId, e.ClientId }).IsUnique();
        });

        // Client
        builder.Entity<Client>(b =>
        {
            b.ToTable("clients");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(500);
            b.Property(e => e.ClientType).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.Status).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.StateCode).HasMaxLength(5);
            b.HasOne(e => e.Firm).WithMany().HasForeignKey(e => e.FirmId);
            b.HasOne(e => e.AssignedPartner).WithMany().HasForeignKey(e => e.AssignedPartnerId);
            b.HasOne(e => e.AssignedManager).WithMany().HasForeignKey(e => e.AssignedManagerId);
            b.HasIndex(e => new { e.FirmId, e.ClientCode }).IsUnique().HasFilter("\"ClientCode\" IS NOT NULL");
            b.HasIndex(e => new { e.FirmId, e.Status }).HasFilter("\"DeletedAt\" IS NULL");
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<ClientIdentifier>(b =>
        {
            b.ToTable("client_identifiers");
            b.HasKey(e => e.Id);
            b.Property(e => e.Value).IsRequired().HasMaxLength(50);
            b.Property(e => e.IdentifierType).HasConversion<string>().HasMaxLength(20);
            b.HasOne(e => e.Client).WithMany(c => c.Identifiers).HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(e => new { e.ClientId, e.IdentifierType, e.Value }).IsUnique();
            b.HasIndex(e => new { e.IdentifierType, e.Value });
        });

        builder.Entity<ClientGroup>(b =>
        {
            b.ToTable("client_groups");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(255);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<ClientGroupMember>(b =>
        {
            b.ToTable("client_group_members");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Group).WithMany(g => g.Members).HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Client).WithMany(c => c.GroupMemberships).HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(e => new { e.GroupId, e.ClientId }).IsUnique();
        });

        builder.Entity<ClientContact>(b =>
        {
            b.ToTable("client_contacts");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(255);
            b.HasOne(e => e.Client).WithMany(c => c.Contacts).HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ClientBranch>(b =>
        {
            b.ToTable("client_branches");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(500);
            b.Property(e => e.Gstin).HasMaxLength(15);
            b.HasOne(e => e.Client).WithMany(c => c.ClientBranches).HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ClientNote>(b =>
        {
            b.ToTable("client_notes");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Client).WithMany(c => c.Notes).HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        // Engagement
        builder.Entity<Engagement>(b =>
        {
            b.ToTable("engagements");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(500);
            b.Property(e => e.EngagementType).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.Status).HasConversion<string>().HasMaxLength(50);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Partner).WithMany().HasForeignKey(e => e.PartnerId);
            b.HasOne(e => e.Manager).WithMany().HasForeignKey(e => e.ManagerId);
            b.HasOne(e => e.Service).WithMany().HasForeignKey(e => e.ServiceId);
            b.HasIndex(e => new { e.FirmId, e.EngagementCode }).IsUnique().HasFilter("\"EngagementCode\" IS NOT NULL");
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<FeeArrangement>(b =>
        {
            b.ToTable("fee_arrangements");
            b.HasKey(e => e.Id);
            b.Property(e => e.FeeType).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.BillingFrequency).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.TotalAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.HourlyRate).HasColumnType("numeric(18,2)");
            b.Property(e => e.RetainerAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Engagement).WithMany(en => en.FeeArrangements).HasForeignKey(e => e.EngagementId).OnDelete(DeleteBehavior.Cascade);
        });

        // Employee
        builder.Entity<EmployeeProfile>(b =>
        {
            b.ToTable("employee_profiles");
            b.HasKey(e => e.Id);
            b.Property(e => e.EmployeeType).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.EmploymentStatus).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.HourlyCostRate).HasColumnType("numeric(18,2)");
            b.Property(e => e.HourlyBillingRate).HasColumnType("numeric(18,2)");
            b.Property(e => e.WeeklyCapacityHours).HasColumnType("numeric(5,1)");
            b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId);
            b.HasOne(e => e.Firm).WithMany().HasForeignKey(e => e.FirmId);
            b.HasOne(e => e.ReportingManager).WithMany().HasForeignKey(e => e.ReportingManagerId);
            b.HasOne(e => e.AssignedPartner).WithMany().HasForeignKey(e => e.AssignedPartnerId);
            b.HasIndex(e => e.UserId).IsUnique();
        });

        // Audit Log (immutable)
        builder.Entity<AuditLog>(b =>
        {
            b.ToTable("audit_logs");
            b.HasKey(e => e.Id);
            b.Property(e => e.Action).IsRequired().HasMaxLength(100);
            b.Property(e => e.EntityType).IsRequired().HasMaxLength(100);
            b.Property(e => e.OldValues).HasColumnType("jsonb");
            b.Property(e => e.NewValues).HasColumnType("jsonb");
            b.HasIndex(e => new { e.EntityType, e.EntityId, e.CreatedAt });
            b.HasIndex(e => new { e.ActorId, e.CreatedAt });
            b.HasIndex(e => new { e.FirmId, e.CreatedAt });
        });

        // Tasks & Assignments (Phase 3)
        builder.Entity<TaskTemplate>(b =>
        {
            b.ToTable("task_templates");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(500);
            b.Property(e => e.DefaultPriority).HasConversion<string>().HasMaxLength(20);
            b.Property(e => e.EstimatedHours).HasColumnType("numeric(10,2)");
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<TaskItem>(b =>
        {
            b.ToTable("tasks");
            b.HasKey(e => e.Id);
            b.Property(e => e.Title).IsRequired().HasMaxLength(500);
            b.Property(e => e.Status).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.Priority).HasConversion<string>().HasMaxLength(20);
            b.Property(e => e.EstimatedHours).HasColumnType("numeric(10,2)");
            b.Property(e => e.ActualHours).HasColumnType("numeric(10,2)");
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Engagement).WithMany().HasForeignKey(e => e.EngagementId);
            b.HasOne(e => e.Service).WithMany().HasForeignKey(e => e.ServiceId);
            b.HasOne(e => e.Assignee).WithMany().HasForeignKey(e => e.AssigneeId);
            b.HasOne(e => e.Reviewer).WithMany().HasForeignKey(e => e.ReviewerId);
            b.HasOne(e => e.Manager).WithMany().HasForeignKey(e => e.ManagerId);
            b.HasOne(e => e.Partner).WithMany().HasForeignKey(e => e.PartnerId);
            b.HasIndex(e => new { e.FirmId, e.Status }).HasFilter("\"DeletedAt\" IS NULL");
            b.HasIndex(e => new { e.FirmId, e.DueDate }).HasFilter("\"DeletedAt\" IS NULL");
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<Subtask>(b =>
        {
            b.ToTable("subtasks");
            b.HasKey(e => e.Id);
            b.Property(e => e.Title).IsRequired().HasMaxLength(500);
            b.HasOne(e => e.Task).WithMany(t => t.Subtasks).HasForeignKey(e => e.TaskId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Assignee).WithMany().HasForeignKey(e => e.AssigneeId);
        });

        builder.Entity<TaskDependency>(b =>
        {
            b.ToTable("task_dependencies");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Task).WithMany(t => t.Dependencies).HasForeignKey(e => e.TaskId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.DependsOnTask).WithMany(t => t.Dependents).HasForeignKey(e => e.DependsOnTaskId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(e => new { e.TaskId, e.DependsOnTaskId }).IsUnique();
        });

        builder.Entity<TaskChecklist>(b =>
        {
            b.ToTable("task_checklists");
            b.HasKey(e => e.Id);
            b.Property(e => e.ItemText).IsRequired().HasMaxLength(500);
            b.HasOne(e => e.Task).WithMany(t => t.Checklists).HasForeignKey(e => e.TaskId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TaskComment>(b =>
        {
            b.ToTable("task_comments");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Task).WithMany(t => t.Comments).HasForeignKey(e => e.TaskId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Author).WithMany().HasForeignKey(e => e.AuthorId);
        });

        builder.Entity<TaskStatusHistory>(b =>
        {
            b.ToTable("task_status_history");
            b.HasKey(e => e.Id);
            b.Property(e => e.FromStatus).HasConversion<string>().HasMaxLength(50);
            b.Property(e => e.ToStatus).HasConversion<string>().HasMaxLength(50);
            b.HasOne(e => e.Task).WithMany(t => t.StatusHistory).HasForeignKey(e => e.TaskId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.ChangedBy).WithMany().HasForeignKey(e => e.ChangedById);
        });

        builder.Entity<RecurringSchedule>(b =>
        {
            b.ToTable("recurring_schedules");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(500);
            b.HasOne(e => e.Template).WithMany().HasForeignKey(e => e.TemplateId);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<BillingInstruction>(b =>
        {
            b.ToTable("billing_instructions");
            b.HasKey(e => e.Id);
            b.Property(e => e.FeeAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.GstRatePercent).HasColumnType("numeric(5,2)");
            b.Property(e => e.TotalWithTax).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.DelegatedToUser).WithMany().HasForeignKey(e => e.DelegatedToUserId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<CollectionFollowUpItem>(b =>
        {
            b.ToTable("collection_follow_up_items");
            b.HasKey(e => e.Id);
            b.Property(e => e.TotalAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.OutstandingAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        // Phase 4: Compliance
        builder.Entity<ComplianceRule>(b =>
        {
            b.ToTable("compliance_rules");
            b.HasKey(e => e.Id);
            b.Property(e => e.Code).IsRequired().HasMaxLength(50);
            b.Property(e => e.Title).IsRequired().HasMaxLength(300);
            b.Property(e => e.ComplianceType).HasConversion<string>().HasMaxLength(30);
            b.Property(e => e.Frequency).HasConversion<string>().HasMaxLength(30);
            b.Property(e => e.DefaultPriority).HasConversion<string>().HasMaxLength(20);
            b.HasIndex(e => new { e.FirmId, e.Code }).IsUnique();
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<ComplianceRuleRevision>(b =>
        {
            b.ToTable("compliance_rule_revisions");
            b.HasKey(e => e.Id);
            b.Property(e => e.CircularReference).IsRequired().HasMaxLength(200);
            b.HasOne(e => e.ComplianceRule).WithMany(r => r.Revisions).HasForeignKey(e => e.ComplianceRuleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ClientComplianceApplicability>(b =>
        {
            b.ToTable("client_compliance_applicability");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.ComplianceRule).WithMany(r => r.ClientApplicabilities).HasForeignKey(e => e.ComplianceRuleId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(e => new { e.ClientId, e.ComplianceRuleId }).IsUnique();
        });

        builder.Entity<FilingRecord>(b =>
        {
            b.ToTable("filing_records");
            b.HasKey(e => e.Id);
            b.Property(e => e.TaxPaidAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.LateFeeAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.ComplianceRule).WithMany(r => r.FilingRecords).HasForeignKey(e => e.ComplianceRuleId);
            b.HasOne(e => e.Task).WithMany().HasForeignKey(e => e.TaskId);
            b.HasOne(e => e.FiledByUser).WithMany().HasForeignKey(e => e.FiledByUserId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        // Phase 4: Document Vault
        builder.Entity<DocumentFolder>(b =>
        {
            b.ToTable("document_folders");
            b.HasKey(e => e.Id);
            b.Property(e => e.Name).IsRequired().HasMaxLength(255);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.ParentFolder).WithMany().HasForeignKey(e => e.ParentFolderId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<DocumentItem>(b =>
        {
            b.ToTable("documents");
            b.HasKey(e => e.Id);
            b.Property(e => e.Title).IsRequired().HasMaxLength(300);
            b.Property(e => e.Classification).HasConversion<string>().HasMaxLength(40);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Folder).WithMany(f => f.Documents).HasForeignKey(e => e.FolderId);
            b.HasOne(e => e.Task).WithMany().HasForeignKey(e => e.TaskId);
            b.HasOne(e => e.UploadedBy).WithMany().HasForeignKey(e => e.UploadedById);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<DocumentVersion>(b =>
        {
            b.ToTable("document_versions");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Document).WithMany(d => d.Versions).HasForeignKey(e => e.DocumentId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.UploadedBy).WithMany().HasForeignKey(e => e.UploadedById);
        });

        builder.Entity<DocumentAccessLog>(b =>
        {
            b.ToTable("document_access_logs");
            b.HasKey(e => e.Id);
            b.Property(e => e.Action).HasConversion<string>().HasMaxLength(30);
            b.HasOne(e => e.Document).WithMany(d => d.AccessLogs).HasForeignKey(e => e.DocumentId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId);
        });

        builder.Entity<DocumentRequest>(b =>
        {
            b.ToTable("document_requests");
            b.HasKey(e => e.Id);
            b.Property(e => e.Title).IsRequired().HasMaxLength(300);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Task).WithMany().HasForeignKey(e => e.TaskId);
            b.HasOne(e => e.RequestedBy).WithMany().HasForeignKey(e => e.RequestedById);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        // Phase 4: Reviews
        builder.Entity<ReviewCycle>(b =>
        {
            b.ToTable("review_cycles");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.Task).WithMany().HasForeignKey(e => e.TaskId);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Preparer).WithMany().HasForeignKey(e => e.PreparerId);
            b.HasOne(e => e.AssignedReviewer).WithMany().HasForeignKey(e => e.AssignedReviewerId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<ApprovalRecord>(b =>
        {
            b.ToTable("approvals");
            b.HasKey(e => e.Id);
            b.HasOne(e => e.ReviewCycle).WithMany(r => r.Approvals).HasForeignKey(e => e.ReviewCycleId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Reviewer).WithMany().HasForeignKey(e => e.ReviewerId);
        });

        // Phase 5: Billing & GST Invoicing
        builder.Entity<InvoiceSeries>(b =>
        {
            b.ToTable("invoice_series");
            b.HasKey(e => e.Id);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<Invoice>(b =>
        {
            b.ToTable("invoices");
            b.HasKey(e => e.Id);
            b.Property(e => e.InvoiceNumber).IsRequired().HasMaxLength(60);
            b.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
            b.Property(e => e.SubTotal).HasColumnType("numeric(18,2)");
            b.Property(e => e.DiscountAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.TaxableAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.CgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.SgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.IgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.TotalAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.AdvanceAdjustedAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.PaidAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.CreditNoteAdjustedAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.WriteOffAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.BalanceAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Engagement).WithMany().HasForeignKey(e => e.EngagementId);
            b.HasOne(e => e.Preparer).WithMany().HasForeignKey(e => e.PreparerId);
            b.HasOne(e => e.Approver).WithMany().HasForeignKey(e => e.ApproverId);
            b.HasIndex(e => new { e.FirmId, e.InvoiceNumber }).IsUnique();
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<InvoiceLineItem>(b =>
        {
            b.ToTable("invoice_line_items");
            b.HasKey(e => e.Id);
            b.Property(e => e.Quantity).HasColumnType("numeric(10,2)");
            b.Property(e => e.UnitPrice).HasColumnType("numeric(18,2)");
            b.Property(e => e.DiscountAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.TaxableAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.GstRatePercent).HasColumnType("numeric(5,2)");
            b.Property(e => e.CgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.SgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.IgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.LineTotal).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Invoice).WithMany(i => i.LineItems).HasForeignKey(e => e.InvoiceId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Service).WithMany().HasForeignKey(e => e.ServiceId);
        });

        builder.Entity<CreditDebitNote>(b =>
        {
            b.ToTable("credit_debit_notes");
            b.HasKey(e => e.Id);
            b.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
            b.Property(e => e.TaxableAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.CgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.SgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.IgstAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.TotalAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Invoice).WithMany(i => i.CreditDebitNotes).HasForeignKey(e => e.InvoiceId);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Preparer).WithMany().HasForeignKey(e => e.PreparerId);
            b.HasOne(e => e.Approver).WithMany().HasForeignKey(e => e.ApproverId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<Receipt>(b =>
        {
            b.ToTable("receipts");
            b.HasKey(e => e.Id);
            b.Property(e => e.PaymentMode).HasConversion<string>().HasMaxLength(30);
            b.Property(e => e.Amount).HasColumnType("numeric(18,2)");
            b.Property(e => e.AllocatedAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.UnallocatedAmount).HasColumnType("numeric(18,2)");
            b.Property(e => e.RefundedAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.RecordedBy).WithMany().HasForeignKey(e => e.RecordedById);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<ReceiptAllocation>(b =>
        {
            b.ToTable("receipt_allocations");
            b.HasKey(e => e.Id);
            b.Property(e => e.AllocatedAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Receipt).WithMany(r => r.Allocations).HasForeignKey(e => e.ReceiptId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Invoice).WithMany(i => i.ReceiptAllocations).HasForeignKey(e => e.InvoiceId);
            b.HasOne(e => e.AllocatedBy).WithMany().HasForeignKey(e => e.AllocatedById);
        });

        builder.Entity<RevenueRecognition>(b =>
        {
            b.ToTable("revenue_recognitions");
            b.HasKey(e => e.Id);
            b.Property(e => e.Amount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Invoice).WithMany().HasForeignKey(e => e.InvoiceId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<RevenueTarget>(b =>
        {
            b.ToTable("revenue_targets");
            b.HasKey(e => e.Id);
            b.Property(e => e.TargetAmount).HasColumnType("numeric(18,2)");
            b.HasOne(e => e.Partner).WithMany().HasForeignKey(e => e.PartnerId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        // Phase 6: Timesheets & Notifications
        builder.Entity<Timesheet>(b =>
        {
            b.ToTable("timesheets");
            b.HasKey(e => e.Id);
            b.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            b.Property(e => e.TotalHours).HasColumnType("numeric(8,2)");
            b.Property(e => e.BillableHours).HasColumnType("numeric(8,2)");
            b.HasOne(e => e.EmployeeUser).WithMany().HasForeignKey(e => e.EmployeeUserId);
            b.HasOne(e => e.Reviewer).WithMany().HasForeignKey(e => e.ReviewerId);
            b.HasIndex(e => new { e.EmployeeUserId, e.WeekStartDate }).IsUnique();
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<TimesheetEntry>(b =>
        {
            b.ToTable("timesheet_entries");
            b.HasKey(e => e.Id);
            b.Property(e => e.Hours).HasColumnType("numeric(6,2)");
            b.HasOne(e => e.Timesheet).WithMany(t => t.Entries).HasForeignKey(e => e.TimesheetId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId);
            b.HasOne(e => e.Task).WithMany().HasForeignKey(e => e.TaskId);
        });

        builder.Entity<AppNotification>(b =>
        {
            b.ToTable("notifications");
            b.HasKey(e => e.Id);
            b.Property(e => e.Type).HasConversion<string>().HasMaxLength(40);
            b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });

        builder.Entity<NotificationRule>(b =>
        {
            b.ToTable("notification_rules");
            b.HasKey(e => e.Id);
            b.HasQueryFilter(e => e.DeletedAt == null);
        });
    }
}
