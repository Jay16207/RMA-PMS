using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Employees;

public record EmployeeDto(
    Guid Id,
    Guid UserId,
    string FullName,
    string Email,
    EmployeeType EmployeeType,
    string? EmployeeCode,
    string? Department,
    DateTime? JoiningDate,
    string? EnrollmentNo,
    DateTime? ArticleshipStart,
    DateTime? ArticleshipEnd,
    Guid? ReportingManagerId,
    string? ReportingManagerName,
    Guid? AssignedPartnerId,
    string? AssignedPartnerName,
    Guid? PrincipalId,
    decimal? HourlyCostRate,
    bool IsCostRateManagementEstimate,
    decimal? HourlyBillingRate,
    decimal WeeklyCapacityHours,
    bool IsBillable,
    EmploymentStatus EmploymentStatus,
    string? Skills
);

public record CreateEmployeeRequestDto
{
    public required Guid UserId { get; init; }
    public required EmployeeType EmployeeType { get; init; }
    public string? EmployeeCode { get; init; }
    public string? Department { get; init; }
    public DateTime? JoiningDate { get; init; }
    public string? EnrollmentNo { get; init; }
    public DateTime? ArticleshipStart { get; init; }
    public DateTime? ArticleshipEnd { get; init; }
    public Guid? ReportingManagerId { get; init; }
    public Guid? AssignedPartnerId { get; init; }
    public Guid? PrincipalId { get; init; }
    public decimal? HourlyCostRate { get; init; }
    public decimal? HourlyBillingRate { get; init; }
    public decimal WeeklyCapacityHours { get; init; } = 40m;
    public bool IsBillable { get; init; } = true;
    public string? Skills { get; init; }
}

public record UpdateEmployeeRequestDto
{
    public EmployeeType? EmployeeType { get; init; }
    public string? EmployeeCode { get; init; }
    public string? Department { get; init; }
    public DateTime? JoiningDate { get; init; }
    public string? EnrollmentNo { get; init; }
    public DateTime? ArticleshipStart { get; init; }
    public DateTime? ArticleshipEnd { get; init; }
    public Guid? ReportingManagerId { get; init; }
    public Guid? AssignedPartnerId { get; init; }
    public Guid? PrincipalId { get; init; }
    public decimal? HourlyCostRate { get; init; }
    public decimal? HourlyBillingRate { get; init; }
    public decimal? WeeklyCapacityHours { get; init; }
    public bool? IsBillable { get; init; }
    public EmploymentStatus? EmploymentStatus { get; init; }
    public string? Skills { get; init; }
}
