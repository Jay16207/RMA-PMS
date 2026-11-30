namespace CaPms.Application.Interfaces;

public interface IDocumentVaultService
{
    Task<(string StorageFileName, string Sha256Hash, string Extension)> SaveEncryptedOrHashedFileAsync(
        Stream content, string originalFileName, string contentType, long fileSize, CancellationToken ct = default);

    Task<Stream?> OpenReadStreamAsync(string storageFileName, CancellationToken ct = default);
}
