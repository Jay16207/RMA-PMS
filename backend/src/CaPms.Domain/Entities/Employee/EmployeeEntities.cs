using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Employee;

public class EmployeeProfile : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid FirmId { get; set; }
    public EmployeeType EmployeeType { get; set; }
    public string? EmployeeCode { get; set; }
    public string? Department { get; set; }
    public DateTime? JoiningDate { get; set; }
    public string? EnrollmentNo { get; set; }       // CA Membership number
    public DateTime? ArticleshipStart { get; set; }
    public DateTime? ArticleshipEnd { get; set; }
    public Guid? ReportingManagerId { get; set; }
    public Guid? AssignedPartnerId { get; set; }
    public Guid? PrincipalId { get; set; }          // For article assistants
    public decimal? HourlyCostRate { get; set; }     // Management estimate
    public decimal? HourlyBillingRate { get; set; }
    public decimal WeeklyCapacityHours { get; set; } = 40m;
    public bool IsBillable { get; set; } = true;
    public EmploymentStatus EmploymentStatus { get; set; } = EmploymentStatus.Active;
    public string? Skills { get; set; }

    // Navigation
    public Auth.ApplicationUser User { get; set; } = null!;
    public Firm.Firm Firm { get; set; } = null!;
    public Auth.ApplicationUser? ReportingManager { get; set; }
    public Auth.ApplicationUser? AssignedPartner { get; set; }
}
