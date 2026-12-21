
namespace UpaLog.Web.Services;

public interface IUtilityFileStorageService
{
    Task<StoredUtilityFile> SaveAsync(
        IFormFile file,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}

public sealed record StoredUtilityFile(
    string StorageKey,
    string OriginalFileName,
    string ContentType,
    long SizeBytes);
