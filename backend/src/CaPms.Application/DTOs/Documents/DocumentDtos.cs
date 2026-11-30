using CaPms.Domain.Enums;

namespace CaPms.Application.DTOs.Documents;

public record DocumentFolderDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid? ParentFolderId,
    Guid? TaskId,
    string FinancialYear,
    string Name,
    string PathLabel,
    int DocumentCount);

public class CreateDocumentFolderRequestDto
{
    public Guid ClientId { get; set; }
    public Guid? ParentFolderId { get; set; }
    public Guid? TaskId { get; set; }
    public string FinancialYear { get; set; } = "2026-27";
    public string Name { get; set; } = string.Empty;
}

public record DocumentVersionDto(
    Guid Id,
    int VersionNo,
    string OriginalFileName,
    string MimeType,
    long FileSizeBytes,
    string Sha256Hash,
    Guid UploadedById,
    string UploadedByName,
    string? ChangeNote,
    DateTime CreatedAt);

public record DocumentItemDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid? FolderId,
    string? FolderName,
    Guid? TaskId,
    string FinancialYear,
    string Title,
    string OriginalFileName,
    DocumentClassification Classification,
    int CurrentVersionNo,
    string MimeType,
    string FileExtension,
    long FileSizeBytes,
    string Sha256Hash,
    Guid UploadedById,
    string UploadedByName,
    bool IsConfidential,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record DocumentRequestDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid? TaskId,
    string Title,
    string? Description,
    string? RequestedFromEmail,
    DateTime? DueDate,
    string Status,
    Guid? FulfilledDocumentId,
    string RequestedByName,
    DateTime CreatedAt);

public class CreateDocumentRequestDto
{
    public Guid ClientId { get; set; }
    public Guid? TaskId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? RequestedFromEmail { get; set; }
    public DateTime? DueDate { get; set; }
}

public class UpdateDocumentRequestStatusDto
{
    public string Status { get; set; } = "Received";
    public Guid? FulfilledDocumentId { get; set; }
}
