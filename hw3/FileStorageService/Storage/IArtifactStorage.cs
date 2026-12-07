using FileStorageService.Models;

namespace FileStorageService.Storage;

public interface IArtifactStorage
{
    Task<ArtifactInfo> SaveAsync(IFormFile file, CancellationToken cancellationToken = default);
    Task<ArtifactInfo?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Stream?> OpenContentAsync(Guid id, CancellationToken cancellationToken = default);
}
