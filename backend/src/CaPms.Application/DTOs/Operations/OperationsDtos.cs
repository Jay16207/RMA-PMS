using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Operations;

public record TimesheetEntryDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid? TaskId,
    string? TaskTitle,
    DateTime WorkDate,
    decimal Hours,
    bool IsBillable,
    string? Description);

public record TimesheetDto(
    Guid Id,
    Guid EmployeeUserId,
    string EmployeeName,
    DateTime WeekStartDate,
    DateTime WeekEndDate,
    TimesheetStatus Status,
    decimal TotalHours,
    decimal BillableHours,
    DateTime? SubmittedAt,
    string? ReviewerName,
    DateTime? ReviewedAt,
    string? ReviewRemarks,
    IReadOnlyList<TimesheetEntryDto> Entries);

public class UpsertTimesheetEntryInputDto
{
    public Guid ClientId { get; set; }
    public Guid? TaskId { get; set; }
    public DateTime WorkDate { get; set; }
    public decimal Hours { get; set; }
    public bool IsBillable { get; set; } = true;
    public string? Description { get; set; }
}

public class SaveTimesheetRequestDto
{
    public DateTime WeekStartDate { get; set; }
    public bool SubmitForApproval { get; set; }
    public List<UpsertTimesheetEntryInputDto> Entries { get; set; } = new();
}

public class ReviewTimesheetRequestDto
{
    public bool Approve { get; set; }
    public string? Remarks { get; set; }
}

public record EmployeeWorkloadDto(
    Guid EmployeeUserId,
    string EmployeeName,
    string Designation,
    EmployeeType EmployeeType,
    int ActiveTaskCount,
    int CompletedTaskCount,
    int OverdueTaskCount,
    int ReworkTaskCount,
    decimal EstimatedAssignedHours,
    decimal LoggedActualHours,
    decimal WeeklyCapacityHours,
    decimal UtilizationPercent);

public record ProfitabilityRowDto(
    Guid ClientId,
    string ClientName,
    decimal AgreedFees,
    decimal BilledAmount,
    decimal CollectedAmount,
    decimal HoursSpent,
    decimal EstimatedInternalCost,
    decimal EstimatedMarginAmount,
    decimal EstimatedMarginPercent,
    bool IsManagementEstimate,
    string EstimateDisclaimer);

public record KeyAmountDto(string Label, decimal Amount, decimal SecondaryAmount = 0m);

public record PartnerDashboardDto(
    string FinancialYear,
    // 16 Financial & Operational KPIs
    decimal TotalBillingRaised,
    decimal TotalRevenueRecognized,
    decimal TotalCollectionsReceived,
    decimal TotalOutstanding,
    decimal OverdueReceivables,
    decimal UnbilledWorkValue,
    decimal WorkInProgressValue,
    decimal RevenueTargetAmount,
    decimal CollectionEfficiencyPercent,
    decimal OverallEstimatedProfitMarginPercent,
    bool IsManagementEstimate,
    string ManagementEstimateDisclaimer,
    IReadOnlyList<CaPms.Application.DTOs.Billing.AgeingBucketSummaryDto> AgeingDistribution,
    IReadOnlyList<CaPms.Application.DTOs.Billing.MonthlyBillingTrendPoint> MonthlyBillingTrends,
    IReadOnlyList<KeyAmountDto> TopClientsByBilling,
    IReadOnlyList<KeyAmountDto> TopClientsByOutstanding,
    IReadOnlyList<KeyAmountDto> ServiceWiseRevenue,
    IReadOnlyList<KeyAmountDto> PartnerWiseRevenue,
    IReadOnlyList<ProfitabilityRowDto> ClientProfitability);

public record ManagerDashboardDto(
    int TotalTeamTasks,
    int OverdueTasks,
    int PendingReviews,
    int BlockedTasks,
    int AwaitingClientFollowUps,
    decimal TeamHoursLoggedThisMonth,
    IReadOnlyList<EmployeeWorkloadDto> TeamWorkload,
    IReadOnlyList<CaPms.Application.DTOs.Tasks.TaskListItemDto> UpcomingDeadlines);

public record AppNotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    string? EntityType,
    Guid? EntityId,
    string? ActionUrl,
    bool IsRead,
    DateTime? ReadAt,
    DateTime CreatedAt);

public record NotificationRuleDto(
    Guid Id,
    string EventKey,
    string Name,
    int DaysBeforeDeadline,
    bool InAppEnabled,
    bool EmailEnabled,
    string RecipientRole,
    bool IsActive);

public class UpdateNotificationRuleRequestDto
{
    public int DaysBeforeDeadline { get; set; }
    public bool InAppEnabled { get; set; }
    public bool EmailEnabled { get; set; }
    public bool IsActive { get; set; }
}

public record GlobalSearchResultItemDto(
    string Category, // Client, Task, Invoice, Employee
    Guid Id,
    string Title,
    string Subtitle,
    string Route);

public record GlobalSearchResponseDto(
    string Query,
    IReadOnlyList<GlobalSearchResultItemDto> Items);
