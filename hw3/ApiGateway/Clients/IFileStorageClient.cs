using ApiGateway.Models;

namespace ApiGateway.Clients;

public interface IFileStorageClient
{
    Task<ArtifactDto> StoreAsync(IFormFile file, CancellationToken cancellationToken);
    Task<DownloadedFile> GetContentAsync(Guid artifactId, CancellationToken cancellationToken);
}
