using ApiGateway.Models;

namespace ApiGateway.Clients;

public interface IBuildServiceClient
{
    Task<BuildReportDto> CreateReportAsync(
        Guid artifactId,
        string studentName,
        string assignmentId,
        IFormFile file,
        CancellationToken cancellationToken);
    Task<BuildReportDto> GetReportAsync(Guid reportId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BuildReportDto>> GetReportsAsync(
        string assignmentId,
        CancellationToken cancellationToken);
}
