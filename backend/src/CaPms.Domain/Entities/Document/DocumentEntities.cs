using CaPms.Domain.Enums;

namespace CaPms.Domain.Entities.Document;

public class DocumentFolder : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public Guid? ParentFolderId { get; set; }
    public Guid? TaskId { get; set; }
    public string FinancialYear { get; set; } = "2026-27";
    public string Name { get; set; } = string.Empty;
    public string PathLabel { get; set; } = string.Empty;

    public Client.Client Client { get; set; } = null!;
    public DocumentFolder? ParentFolder { get; set; }
    public ICollection<DocumentItem> Documents { get; set; } = new List<DocumentItem>();
}

public class DocumentItem : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public Guid? FolderId { get; set; }
    public Guid? TaskId { get; set; }
    public string FinancialYear { get; set; } = "2026-27";
    public string Title { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public DocumentClassification Classification { get; set; } = DocumentClassification.WorkingPaper;
    public int CurrentVersionNo { get; set; } = 1;
    public string MimeType { get; set; } = "application/octet-stream";
    public string FileExtension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public string StorageFileName { get; set; } = string.Empty;
    public Guid UploadedById { get; set; }
    public bool IsConfidential { get; set; }

    public Client.Client Client { get; set; } = null!;
    public DocumentFolder? Folder { get; set; }
    public Task.TaskItem? Task { get; set; }
    public Auth.ApplicationUser UploadedBy { get; set; } = null!;
    public ICollection<DocumentVersion> Versions { get; set; } = new List<DocumentVersion>();
    public ICollection<DocumentAccessLog> AccessLogs { get; set; } = new List<DocumentAccessLog>();
}

public class DocumentVersion : BaseEntity
{
    public Guid DocumentId { get; set; }
    public int VersionNo { get; set; }
    public string StorageFileName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public Guid UploadedById { get; set; }
    public string? ChangeNote { get; set; }

    public DocumentItem Document { get; set; } = null!;
    public Auth.ApplicationUser UploadedBy { get; set; } = null!;
}

public class DocumentAccessLog : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Guid UserId { get; set; }
    public DocumentAccessAction Action { get; set; }
    public string? IpAddress { get; set; }
    public DateTime AccessedAt { get; set; } = DateTime.UtcNow;

    public DocumentItem Document { get; set; } = null!;
    public Auth.ApplicationUser User { get; set; } = null!;
}

public class DocumentRequest : FirmScopedEntity
{
    public Guid ClientId { get; set; }
    public Guid? TaskId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? RequestedFromEmail { get; set; }
    public DateTime? DueDate { get; set; }
    public string Status { get; set; } = "Pending"; // Pending, PartiallyReceived, Received, Waived
    public Guid? FulfilledDocumentId { get; set; }
    public Guid RequestedById { get; set; }

    public Client.Client Client { get; set; } = null!;
    public Task.TaskItem? Task { get; set; }
    public Auth.ApplicationUser RequestedBy { get; set; } = null!;
}
