using BuildService.Models;

namespace BuildService.Repositories;

public interface IBuildReportRepository
{
    Task SaveAsync(BuildReport report, CancellationToken cancellationToken = default);
    Task<BuildReport?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BuildReport>> GetByAssignmentAsync(
        string assignmentId,
        CancellationToken cancellationToken = default);
}
