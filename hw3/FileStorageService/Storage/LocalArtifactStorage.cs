using System.Text.Json;
using FileStorageService.Models;
using Microsoft.Extensions.Options;

namespace FileStorageService.Storage;

public class LocalArtifactStorage : IArtifactStorage
{
    private readonly string _rootPath;
    private readonly string _metadataPath;
    private readonly List<ArtifactInfo> _artifacts;
    private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

    public LocalArtifactStorage(IOptions<StorageOptions> options)
    {
        _rootPath = Path.GetFullPath(options.Value.RootPath);
        _metadataPath = Path.Combine(_rootPath, "artifacts.json");
        Directory.CreateDirectory(_rootPath);
        _artifacts = LoadMetadata();
    }

    public async Task<ArtifactInfo> SaveAsync(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        var artifact = new ArtifactInfo(
            Guid.NewGuid(), MakeSafeFileName(file.FileName), file.Length, DateTimeOffset.UtcNow);
        var contentPath = GetContentPath(artifact.ArtifactId);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            await using (var output = new FileStream(
                contentPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous))
            {
                await file.CopyToAsync(output, cancellationToken);
            }

            var updated = new List<ArtifactInfo>(_artifacts) { artifact };
            try
            {
                await WriteMetadataAsync(updated, cancellationToken);
            }
            catch
            {
                File.Delete(contentPath);
                throw;
            }

            _artifacts.Add(artifact);
            return artifact;
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task<ArtifactInfo?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var artifact = _artifacts.FirstOrDefault(item => item.ArtifactId == id);
        return Task.FromResult(artifact);
    }

    public Task<Stream?> OpenContentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (_artifacts.All(item => item.ArtifactId != id))
        {
            return Task.FromResult<Stream?>(null);
        }

        var path = GetContentPath(id);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous);
        return Task.FromResult<Stream?>(stream);
    }

    private List<ArtifactInfo> LoadMetadata()
    {
        if (!File.Exists(_metadataPath))
        {
            return new List<ArtifactInfo>();
        }

        try
        {
            var json = File.ReadAllText(_metadataPath);
            var loaded = JsonSerializer.Deserialize<List<ArtifactInfo?>>(json);
            if (loaded is null || loaded.Any(item => item is null))
            {
                throw new InvalidDataException("Artifact metadata must be a JSON array without null items.");
            }

            var artifacts = loaded.Select(item => item!).ToList();
            if (artifacts.Select(item => item.ArtifactId).Distinct().Count() != artifacts.Count)
            {
                throw new InvalidDataException("Artifact metadata contains duplicate identifiers.");
            }

            return artifacts;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Artifact metadata JSON is invalid.", exception);
        }
    }

    private async Task WriteMetadataAsync(
        List<ArtifactInfo> artifacts,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(artifacts, new JsonSerializerOptions
        {
            WriteIndented = true
        });
        await File.WriteAllTextAsync(_metadataPath, json, cancellationToken);
    }

    private string GetContentPath(Guid id)
    {
        return Path.Combine(_rootPath, $"{id:N}.bin");
    }

    private static string MakeSafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName);
        foreach (var character in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(character, '_');
        }

        return string.IsNullOrWhiteSpace(name) ? "artifact.bin" : name;
    }
}
