using DocuTrack.Backend.Configuration;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace DocuTrack.Backend.Storage;

/// <summary>
/// Local server-side storage for uploaded document files. The database stores
/// only the generated storage key; user-supplied client paths are never used.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".com", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".js", ".jse",
        ".wsf", ".wsh", ".scr", ".msi", ".msp", ".cpl", ".hta", ".jar", ".sh", ".reg"
    };

    private readonly StorageOptions _options;
    private readonly string _rootPath;

    public LocalFileStorage(IOptions<StorageOptions> options)
    {
        _options = options.Value;
        _rootPath = Path.GetFullPath(_options.RootPath);
    }

    public async Task<StoredFile> SaveAsync(
        int departmentId,
        string documentFolder,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (departmentId <= 0)
        {
            throw new DomainValidationException("A valid department is required for file storage.");
        }

        if (string.IsNullOrWhiteSpace(documentFolder) ||
            documentFolder.Contains("..", StringComparison.Ordinal) ||
            documentFolder.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
        {
            throw new DomainValidationException("The document storage folder is invalid.");
        }

        if (content is null || !content.CanRead)
        {
            throw new DomainValidationException("A readable document file is required.");
        }

        var safeName = Path.GetFileName(originalFileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(safeName))
        {
            throw new DomainValidationException("The uploaded file must have a file name.");
        }

        if (safeName.Length > 255)
        {
            safeName = safeName[..255];
        }

        var extension = Path.GetExtension(safeName);
        if (BlockedExtensions.Contains(extension))
        {
            throw new DomainValidationException("This file type cannot be stored for security reasons.");
        }

        var relativeDirectory = Path.Combine(
            departmentId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            documentFolder);
        var storageName = Guid.NewGuid().ToString("N") + extension.ToLowerInvariant();
        var relativeKey = Path.Combine(relativeDirectory, storageName).Replace('\\', '/');
        var fullPath = ResolveStoragePath(relativeKey);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);

        long total = 0;
        try
        {
            await using var target = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true);

            var buffer = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
            {
                total += read;
                if (total > _options.MaxFileSizeBytes)
                {
                    throw new DomainValidationException(
                        $"The file exceeds the maximum allowed size of {_options.MaxFileSizeBytes / (1024 * 1024)} MB.");
                }

                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            await target.FlushAsync(cancellationToken);
        }
        catch
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }

            throw;
        }

        if (total == 0)
        {
            File.Delete(fullPath);
            throw new DomainValidationException("The uploaded file is empty.");
        }

        return new StoredFile(relativeKey, safeName, total);
    }

    public Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveStoragePath(storageKey);
        if (!File.Exists(fullPath))
        {
            throw new KeyNotFoundException("The stored document file could not be found.");
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            useAsync: true);
        return Task.FromResult(stream);
    }

    public Task<long> GetSizeAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveStoragePath(storageKey);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult(0L);
        }

        return Task.FromResult(new FileInfo(fullPath).Length);
    }

    public Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveStoragePath(storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    private string ResolveStoragePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            throw new DomainValidationException("A storage key is required.");
        }

        var normalizedKey = storageKey.Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalizedKey) || normalizedKey.Contains("..", StringComparison.Ordinal))
        {
            throw new DomainValidationException("The storage key is invalid.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, normalizedKey));
        var rootWithSeparator = _rootPath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException("The storage key is outside the approved storage root.");
        }

        return fullPath;
    }
}
