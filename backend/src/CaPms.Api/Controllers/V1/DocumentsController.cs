using CaPms.Api.Filters;
using CaPms.Application.DTOs.Documents;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Domain.Entities.Document;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/documents")]
[Authorize]
public class DocumentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRbacService _rbacService;
    private readonly IDocumentVaultService _vault;

    public DocumentsController(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        IRbacService rbacService,
        IDocumentVaultService vault)
    {
        _db = db;
        _userManager = userManager;
        _rbacService = rbacService;
        _vault = vault;
    }

    [HttpGet("folders")]
    [RequirePermission(RbacModule.Documents, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentFolderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFolders([FromQuery] Guid? clientId = null, [FromQuery] string? financialYear = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var scopedClients = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        var q = _db.DocumentFolders
            .Include(f => f.Client)
            .Include(f => f.Documents)
            .Where(f => f.FirmId == user.FirmId);

        if (scopedClients != null) q = q.Where(f => scopedClients.Contains(f.ClientId));
        if (clientId.HasValue) q = q.Where(f => f.ClientId == clientId.Value);
        if (!string.IsNullOrWhiteSpace(financialYear)) q = q.Where(f => f.FinancialYear == financialYear);

        var items = await q.OrderBy(f => f.Client.Name).ThenBy(f => f.Name)
            .Select(f => new DocumentFolderDto(
                f.Id, f.ClientId, f.Client.Name, f.ParentFolderId, f.TaskId,
                f.FinancialYear, f.Name, f.PathLabel, f.Documents.Count))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("folders")]
    [RequirePermission(RbacModule.Documents, RbacAction.Create)]
    [ProducesResponseType(typeof(DocumentFolderDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateFolder([FromBody] CreateDocumentFolderRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, client.Id))
            return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = "No client scope access.", Status = 403 });

        var folder = new DocumentFolder
        {
            FirmId = user.FirmId,
            ClientId = client.Id,
            ParentFolderId = req.ParentFolderId,
            TaskId = req.TaskId,
            FinancialYear = req.FinancialYear,
            Name = req.Name.Trim(),
            PathLabel = $"{client.Name} / FY {req.FinancialYear} / {req.Name.Trim()}"
        };
        _db.DocumentFolders.Add(folder);
        await _db.SaveChangesAsync();

        return StatusCode(201, new DocumentFolderDto(
            folder.Id, client.Id, client.Name, folder.ParentFolderId, folder.TaskId,
            folder.FinancialYear, folder.Name, folder.PathLabel, 0));
    }

    [HttpGet]
    [RequirePermission(RbacModule.Documents, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListDocuments(
        [FromQuery] Guid? clientId = null,
        [FromQuery] Guid? folderId = null,
        [FromQuery] Guid? taskId = null,
        [FromQuery] DocumentClassification? classification = null,
        [FromQuery] string? financialYear = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var scopedClients = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        var q = _db.DocumentItems
            .Include(d => d.Client)
            .Include(d => d.Folder)
            .Include(d => d.UploadedBy)
            .Where(d => d.FirmId == user.FirmId);

        if (scopedClients != null) q = q.Where(d => scopedClients.Contains(d.ClientId));
        if (clientId.HasValue) q = q.Where(d => d.ClientId == clientId.Value);
        if (folderId.HasValue) q = q.Where(d => d.FolderId == folderId.Value);
        if (taskId.HasValue) q = q.Where(d => d.TaskId == taskId.Value);
        if (classification.HasValue) q = q.Where(d => d.Classification == classification.Value);
        if (!string.IsNullOrWhiteSpace(financialYear)) q = q.Where(d => d.FinancialYear == financialYear);

        var items = await q.OrderByDescending(d => d.UpdatedAt)
            .Select(d => new DocumentItemDto(
                d.Id, d.ClientId, d.Client.Name, d.FolderId, d.Folder != null ? d.Folder.Name : null,
                d.TaskId, d.FinancialYear, d.Title, d.OriginalFileName, d.Classification,
                d.CurrentVersionNo, d.MimeType, d.FileExtension, d.FileSizeBytes, d.Sha256Hash,
                d.UploadedById, d.UploadedBy.FullName, d.IsConfidential, d.CreatedAt, d.UpdatedAt))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("upload")]
    [RequirePermission(RbacModule.Documents, RbacAction.Create)]
    [ProducesResponseType(typeof(DocumentItemDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> UploadDocument(
        [FromForm] Guid clientId,
        [FromForm] Guid? folderId,
        [FromForm] Guid? taskId,
        [FromForm] string financialYear,
        [FromForm] string title,
        [FromForm] DocumentClassification classification,
        [FromForm] bool isConfidential,
        IFormFile file)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == clientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, clientId))
            return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = "No access to this client's documents.", Status = 403 });

        if (file == null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Missing File", Detail = "No file was uploaded.", Status = 400 });

        string storageName, sha, ext;
        try
        {
            using var stream = file.OpenReadStream();
            (storageName, sha, ext) = await _vault.SaveEncryptedOrHashedFileAsync(stream, file.FileName, file.ContentType, file.Length);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid Upload", Detail = ex.Message, Status = 400 });
        }

        var doc = new DocumentItem
        {
            FirmId = user.FirmId,
            ClientId = clientId,
            FolderId = folderId,
            TaskId = taskId,
            FinancialYear = string.IsNullOrWhiteSpace(financialYear) ? "2026-27" : financialYear,
            Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(file.FileName) : title.Trim(),
            OriginalFileName = Path.GetFileName(file.FileName),
            Classification = classification,
            CurrentVersionNo = 1,
            MimeType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileExtension = ext,
            FileSizeBytes = file.Length,
            Sha256Hash = sha,
            StorageFileName = storageName,
            UploadedById = user.Id,
            IsConfidential = isConfidential
        };
        doc.Versions.Add(new DocumentVersion
        {
            VersionNo = 1,
            StorageFileName = storageName,
            OriginalFileName = doc.OriginalFileName,
            MimeType = doc.MimeType,
            FileSizeBytes = doc.FileSizeBytes,
            Sha256Hash = sha,
            UploadedById = user.Id,
            ChangeNote = "Initial upload"
        });
        doc.AccessLogs.Add(new DocumentAccessLog
        {
            UserId = user.Id,
            Action = DocumentAccessAction.Upload,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        });

        _db.DocumentItems.Add(doc);
        await _db.SaveChangesAsync();

        var folderName = folderId.HasValue ? (await _db.DocumentFolders.FindAsync(folderId.Value))?.Name : null;
        return StatusCode(201, new DocumentItemDto(
            doc.Id, client.Id, client.Name, doc.FolderId, folderName,
            doc.TaskId, doc.FinancialYear, doc.Title, doc.OriginalFileName, doc.Classification,
            doc.CurrentVersionNo, doc.MimeType, doc.FileExtension, doc.FileSizeBytes, doc.Sha256Hash,
            user.Id, user.FullName, doc.IsConfidential, doc.CreatedAt, doc.UpdatedAt));
    }

    [HttpPost("{id:guid}/versions")]
    [RequirePermission(RbacModule.Documents, RbacAction.Edit)]
    [ProducesResponseType(typeof(DocumentVersionDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> UploadNewVersion(Guid id, [FromForm] string? changeNote, IFormFile file)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var doc = await _db.DocumentItems.FirstOrDefaultAsync(d => d.Id == id && d.FirmId == user.FirmId);
        if (doc == null) return NotFound();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, doc.ClientId))
            return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = "No client access.", Status = 403 });

        if (file == null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Missing File", Detail = "File required.", Status = 400 });

        string storageName, sha, ext;
        try
        {
            using var stream = file.OpenReadStream();
            (storageName, sha, ext) = await _vault.SaveEncryptedOrHashedFileAsync(stream, file.FileName, file.ContentType, file.Length);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid File", Detail = ex.Message, Status = 400 });
        }

        var nextVer = doc.CurrentVersionNo + 1;
        doc.CurrentVersionNo = nextVer;
        doc.OriginalFileName = Path.GetFileName(file.FileName);
        doc.MimeType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;
        doc.FileExtension = ext;
        doc.FileSizeBytes = file.Length;
        doc.Sha256Hash = sha;
        doc.StorageFileName = storageName;
        doc.UpdatedAt = DateTime.UtcNow;

        var ver = new DocumentVersion
        {
            DocumentId = doc.Id,
            VersionNo = nextVer,
            StorageFileName = storageName,
            OriginalFileName = doc.OriginalFileName,
            MimeType = doc.MimeType,
            FileSizeBytes = doc.FileSizeBytes,
            Sha256Hash = sha,
            UploadedById = user.Id,
            ChangeNote = string.IsNullOrWhiteSpace(changeNote) ? $"Uploaded v{nextVer}" : changeNote.Trim()
        };
        _db.DocumentVersions.Add(ver);
        _db.DocumentAccessLogs.Add(new DocumentAccessLog
        {
            DocumentId = doc.Id,
            UserId = user.Id,
            Action = DocumentAccessAction.VersionCreated,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
        await _db.SaveChangesAsync();

        return StatusCode(201, new DocumentVersionDto(
            ver.Id, ver.VersionNo, ver.OriginalFileName, ver.MimeType, ver.FileSizeBytes,
            ver.Sha256Hash, user.Id, user.FullName, ver.ChangeNote, ver.CreatedAt));
    }

    [HttpGet("{id:guid}/versions")]
    [RequirePermission(RbacModule.Documents, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentVersionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListVersions(Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var doc = await _db.DocumentItems.FirstOrDefaultAsync(d => d.Id == id && d.FirmId == user.FirmId);
        if (doc == null) return NotFound();

        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, doc.ClientId))
            return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = "No client access.", Status = 403 });

        var versions = await _db.DocumentVersions
            .Include(v => v.UploadedBy)
            .Where(v => v.DocumentId == id)
            .OrderByDescending(v => v.VersionNo)
            .Select(v => new DocumentVersionDto(
                v.Id, v.VersionNo, v.OriginalFileName, v.MimeType, v.FileSizeBytes,
                v.Sha256Hash, v.UploadedById, v.UploadedBy.FullName, v.ChangeNote, v.CreatedAt))
            .ToListAsync();

        return Ok(versions);
    }

    [HttpGet("{id:guid}/download")]
    [RequirePermission(RbacModule.Documents, RbacAction.View)]
    public async Task<IActionResult> Download(Guid id, [FromQuery] int? versionNo = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var doc = await _db.DocumentItems
            .Include(d => d.Versions)
            .FirstOrDefaultAsync(d => d.Id == id && d.FirmId == user.FirmId);
        if (doc == null) return NotFound();

        // IDOR prevention via client scoping
        if (!await _rbacService.CanAccessClientAsync(user.Id, user.FirmId, doc.ClientId))
            return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = "Unauthorized access to client document.", Status = 403 });

        var ver = versionNo.HasValue
            ? doc.Versions.FirstOrDefault(v => v.VersionNo == versionNo.Value)
            : doc.Versions.OrderByDescending(v => v.VersionNo).FirstOrDefault();

        var storageName = ver?.StorageFileName ?? doc.StorageFileName;
        var downloadName = ver?.OriginalFileName ?? doc.OriginalFileName;
        var mime = ver?.MimeType ?? doc.MimeType;

        var stream = await _vault.OpenReadStreamAsync(storageName);
        if (stream == null) return NotFound(new ProblemDetails { Title = "File Missing", Detail = "Vault file not found on disk.", Status = 404 });

        _db.DocumentAccessLogs.Add(new DocumentAccessLog
        {
            DocumentId = doc.Id,
            UserId = user.Id,
            Action = DocumentAccessAction.Download,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
        await _db.SaveChangesAsync();

        return File(stream, mime, downloadName);
    }

    [HttpGet("requests")]
    [RequirePermission(RbacModule.Documents, RbacAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListRequests([FromQuery] Guid? clientId = null, [FromQuery] string? status = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var scopedClients = await _rbacService.GetAccessibleClientIdsAsync(user.Id, user.FirmId);
        var q = _db.DocumentRequests
            .Include(r => r.Client)
            .Include(r => r.RequestedBy)
            .Where(r => r.FirmId == user.FirmId);

        if (scopedClients != null) q = q.Where(r => scopedClients.Contains(r.ClientId));
        if (clientId.HasValue) q = q.Where(r => r.ClientId == clientId.Value);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(r => r.Status == status);

        var items = await q.OrderByDescending(r => r.CreatedAt)
            .Select(r => new DocumentRequestDto(
                r.Id, r.ClientId, r.Client.Name, r.TaskId, r.Title, r.Description,
                r.RequestedFromEmail, r.DueDate, r.Status, r.FulfilledDocumentId,
                r.RequestedBy.FullName, r.CreatedAt))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("requests")]
    [RequirePermission(RbacModule.Documents, RbacAction.Create)]
    [ProducesResponseType(typeof(DocumentRequestDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateRequest([FromBody] CreateDocumentRequestDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId && c.FirmId == user.FirmId);
        if (client == null) return NotFound();

        var entity = new DocumentRequest
        {
            FirmId = user.FirmId,
            ClientId = client.Id,
            TaskId = req.TaskId,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim(),
            RequestedFromEmail = req.RequestedFromEmail?.Trim() ?? client.PrimaryContactEmail,
            DueDate = req.DueDate.HasValue ? DateTime.SpecifyKind(req.DueDate.Value, DateTimeKind.Utc) : null,
            Status = "Pending",
            RequestedById = user.Id
        };
        _db.DocumentRequests.Add(entity);
        await _db.SaveChangesAsync();

        return StatusCode(201, new DocumentRequestDto(
            entity.Id, client.Id, client.Name, entity.TaskId, entity.Title, entity.Description,
            entity.RequestedFromEmail, entity.DueDate, entity.Status, entity.FulfilledDocumentId,
            user.FullName, entity.CreatedAt));
    }

    [HttpPatch("requests/{id:guid}")]
    [RequirePermission(RbacModule.Documents, RbacAction.Edit)]
    [ProducesResponseType(typeof(DocumentRequestDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateRequestStatus(Guid id, [FromBody] UpdateDocumentRequestStatusDto req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var entity = await _db.DocumentRequests
            .Include(r => r.Client)
            .Include(r => r.RequestedBy)
            .FirstOrDefaultAsync(r => r.Id == id && r.FirmId == user.FirmId);
        if (entity == null) return NotFound();

        entity.Status = req.Status;
        entity.FulfilledDocumentId = req.FulfilledDocumentId;
        await _db.SaveChangesAsync();

        return Ok(new DocumentRequestDto(
            entity.Id, entity.ClientId, entity.Client.Name, entity.TaskId, entity.Title, entity.Description,
            entity.RequestedFromEmail, entity.DueDate, entity.Status, entity.FulfilledDocumentId,
            entity.RequestedBy.FullName, entity.CreatedAt));
    }
}
