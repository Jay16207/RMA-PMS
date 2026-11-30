namespace CaPms.Domain.Enums;

public enum ClientType
{
    Individual, HUF, PartnershipFirm, LLP,
    PrivateLimitedCompany, PublicLimitedCompany,
    Trust, Society, AOP_BOI, Government, Other
}

public enum ClientStatus { Active, Inactive, OnHold, Closed, Prospective }

public enum IdentifierType { PAN, TAN, GSTIN, CIN, LLPIN, AadhaarRef, UdyamRegistration, IECode, FSSAI, Other }

/// <summary>12-status task workflow.</summary>
public enum TaskStatusEnum
{
    NotStarted, InProgress, AwaitingClientInfo, AwaitingInternalInfo,
    UnderReview, ReworkRequired, Approved, ReadyForFiling,
    FiledDelivered, Completed, OnHold, Cancelled
}

public enum TaskPriority { Low, Medium, High, Critical }

/// <summary>9-status invoice workflow.</summary>
public enum InvoiceStatus
{
    Draft, PendingApproval, Approved, Issued,
    PartiallyPaid, Paid, Cancelled, WrittenOff, Disputed
}

public enum EngagementType
{
    StatutoryAudit, TaxAudit, InternalAudit, ITRFiling,
    GSTCompliance, TDSCompliance, ROCFiling, CompanyIncorporation,
    Advisory, Certification, TransferPricing, ProjectFinance,
    BookkeepingAccounting, Other
}

public enum EngagementStatus { Draft, Active, Completed, OnHold, Cancelled }

public enum FeeType { Fixed, Hourly, Retainer, Milestone, Advance, Reimbursable, Hybrid }

public enum BillingFrequency { OneTime, Monthly, Quarterly, HalfYearly, Annually, OnCompletion, OnMilestone }

public enum PaymentMode { BankTransfer, UPI, Cheque, Cash, CreditCard, DebitCard, DemandDraft, Other }

public enum ComplianceType { GST, IncomeTax, TDS, TCS, ROC_MCA, Audit, Advisory, Other }

public enum EmployeeType { Partner, Manager, Senior, Assistant, ArticleAssistant, Intern, Consultant, Admin }

public enum EmploymentStatus { Active, OnLeave, Resigned, Terminated, Retired }

/// <summary>6 document classifications.</summary>
public enum DocumentClassification
{
    ClientProvided, WorkingPaper, DraftReport,
    UnderReview, ApprovedFinal, FiledAcknowledgement
}

public enum DocumentAccessAction { View, Download, Upload, Delete, Share, VersionCreated }

public enum TimesheetStatus { Draft, Submitted, Approved, Rejected }

public enum NotificationType
{
    TaskAssigned, TaskStatusChanged, TaskOverdue, DeadlineApproaching,
    InvoiceCreated, InvoiceOverdue, InvoiceApprovalNeeded,
    ReceiptRecorded, CreditNoteApprovalNeeded, WriteOffApprovalNeeded,
    ComplianceDeadline, DocumentUploaded, ReviewRequired, SystemAlert
}

/// <summary>Module-level actions for 3-layer RBAC.</summary>
public enum RbacAction { View, Create, Edit, Delete, Approve, Export, Assign, Cancel, Reopen }

/// <summary>Modules for RBAC permission matrix.</summary>
public enum RbacModule
{
    Dashboard, Users, Roles, Clients, Engagements, Tasks,
    Compliance, Documents, Invoices, CreditNotes, DebitNotes,
    Receipts, WriteOffs, Employees, Timesheets, Reports,
    AuditLogs, FirmSettings, Departments, FinancialYears, ServiceMaster
}
