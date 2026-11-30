using System.Security.Cryptography;
using CaPms.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace CaPms.Infrastructure.Services;

public class DocumentVaultService : IDocumentVaultService
{
    private const long MaxBytes = 25 * 1024 * 1024; // 25 MB
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".xlsx", ".xls", ".csv", ".docx", ".doc", ".png", ".jpg", ".jpeg", ".txt", ".json", ".xml"
    };

    private readonly string _vaultRoot;

    public DocumentVaultService(IConfiguration config)
    {
        var configured = config["Vault:RootPath"];
        _vaultRoot = string.IsNullOrWhiteSpace(configured)
            ? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "data", "vault"))
            : Path.GetFullPath(configured);
        Directory.CreateDirectory(_vaultRoot);
    }

    public async Task<(string StorageFileName, string Sha256Hash, string Extension)> SaveEncryptedOrHashedFileAsync(
        Stream content, string originalFileName, string contentType, long fileSize, CancellationToken ct = default)
    {
        if (fileSize <= 0 || fileSize > MaxBytes)
            throw new InvalidOperationException("File size must be between 1 byte and 25 MB.");

        var ext = Path.GetExtension(originalFileName)?.ToLowerInvariant() ?? string.Empty;
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidOperationException($"Unsupported file extension '{ext}'. Allowed: PDF, Excel, CSV, Word, PNG/JPG, TXT, JSON, XML.");

        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();
        if (bytes.Length == 0 || bytes.Length > MaxBytes)
            throw new InvalidOperationException("Invalid file payload length.");

        ValidateMagicBytes(ext, bytes);

        var hashBytes = SHA256.HashData(bytes);
        var sha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
        var storageFileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(_vaultRoot, storageFileName);

        await File.WriteAllBytesAsync(fullPath, bytes, ct);
        return (storageFileName, sha256, ext);
    }

    public Task<Stream?> OpenReadStreamAsync(string storageFileName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(storageFileName))
            return Task.FromResult<Stream?>(null);

        var safeFileName = Path.GetFileName(storageFileName);
        var fullPath = Path.Combine(_vaultRoot, safeFileName);
        if (!File.Exists(fullPath))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    private static void ValidateMagicBytes(string ext, byte[] bytes)
    {
        if (bytes.Length < 4) return;
        switch (ext)
        {
            case ".pdf":
                if (!(bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46))
                    throw new InvalidOperationException("File header does not match PDF signature.");
                break;
            case ".png":
                if (!(bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47))
                    throw new InvalidOperationException("File header does not match PNG signature.");
                break;
            case ".jpg":
            case ".jpeg":
                if (!(bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF))
                    throw new InvalidOperationException("File header does not match JPEG signature.");
                break;
            case ".xlsx":
            case ".docx":
                if (!(bytes[0] == 0x50 && bytes[1] == 0x4B))
                    throw new InvalidOperationException("File header does not match Office OpenXML archive signature.");
                break;
        }
    }
}
