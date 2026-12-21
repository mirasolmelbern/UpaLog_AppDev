
using Microsoft.AspNetCore.Hosting;

namespace UpaLog.Web.Services;

public sealed class UtilityFileStorageService : IUtilityFileStorageService
{
    private const long MaxFileSize = 5 * 1024 * 1024;

    private readonly string _storageDirectory;

    public UtilityFileStorageService(IWebHostEnvironment environment)
    {
        _storageDirectory = Path.Combine(
            environment.ContentRootPath,
            "App_Data",
            "utility-bills");
    }

    public async Task<StoredUtilityFile> SaveAsync(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length <= 0)
            throw new InvalidOperationException("Please attach a bill file.");

        if (file.Length > MaxFileSize)
            throw new InvalidOperationException("The bill file must not exceed 5 MB.");

        var originalFileName = Path.GetFileName(file.FileName);

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();

        var contentType = extension switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => throw new InvalidOperationException(
                "Only PDF, JPG, JPEG, and PNG files are allowed.")
        };

        await using var input = file.OpenReadStream();

        var signature = new byte[8];
        var bytesRead = await input.ReadAsync(
            signature.AsMemory(0, signature.Length),
            cancellationToken);

        if (!HasValidSignature(extension, signature, bytesRead))
            throw new InvalidOperationException(
                "The uploaded file does not appear to be a valid PDF or image.");

        input.Position = 0;

        Directory.CreateDirectory(_storageDirectory);

        var storageKey = $"{Guid.NewGuid():N}{extension}";
        var finalPath = GetSafePath(storageKey);
        var temporaryPath = Path.Combine(
            _storageDirectory,
            $"{Guid.NewGuid():N}.tmp");

        long actualSize = 0;

        try
        {
            await using (var output = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                options: FileOptions.Asynchronous))
            {
                var buffer = new byte[81920];
                int read;

                while ((read = await input.ReadAsync(
                    buffer.AsMemory(),
                    cancellationToken)) > 0)
                {
                    actualSize += read;

                    if (actualSize > MaxFileSize)
                        throw new InvalidOperationException(
                            "The bill file must not exceed 5 MB.");

                    await output.WriteAsync(
                        buffer.AsMemory(0, read),
                        cancellationToken);
                }
            }

            if (actualSize == 0)
                throw new InvalidOperationException("The uploaded file is empty.");

            File.Move(temporaryPath, finalPath);

            return new StoredUtilityFile(
                storageKey,
                originalFileName,
                contentType,
                actualSize);
        }
        catch
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);

            throw;
        }
    }

    public Task<Stream?> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = GetSafePath(storageKey);

        if (!File.Exists(path))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            options: FileOptions.Asynchronous);

        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = GetSafePath(storageKey);

        if (File.Exists(path))
            File.Delete(path);

        return Task.CompletedTask;
    }

    private string GetSafePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) ||
            storageKey != Path.GetFileName(storageKey) ||
            storageKey.Contains("..") ||
            storageKey.Contains('/') ||
            storageKey.Contains('\\'))
        {
            throw new InvalidOperationException("Invalid file storage key.");
        }

        var extension = Path.GetExtension(storageKey).ToLowerInvariant();

        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
            throw new InvalidOperationException("Invalid file storage key.");

        return Path.Combine(_storageDirectory, storageKey);
    }

    private static bool HasValidSignature(
        string extension,
        byte[] signature,
        int bytesRead)
    {
        return extension switch
        {
            ".pdf" => bytesRead >= 5 &&
                      signature[0] == 0x25 &&
                      signature[1] == 0x50 &&
                      signature[2] == 0x44 &&
                      signature[3] == 0x46 &&
                      signature[4] == 0x2D,

            ".png" => bytesRead >= 8 &&
                      signature[0] == 0x89 &&
                      signature[1] == 0x50 &&
                      signature[2] == 0x4E &&
                      signature[3] == 0x47 &&
                      signature[4] == 0x0D &&
                      signature[5] == 0x0A &&
                      signature[6] == 0x1A &&
                      signature[7] == 0x0A,

            ".jpg" or ".jpeg" => bytesRead >= 3 &&
                                 signature[0] == 0xFF &&
                                 signature[1] == 0xD8 &&
                                 signature[2] == 0xFF,

            _ => false
        };
    }
}
