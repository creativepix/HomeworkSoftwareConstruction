using ApiGateway.Models;

namespace ApiGateway.Services;

public interface ISubmissionService
{
    Task<SubmissionResult> SubmitAsync(
        IFormFile file,
        string studentName,
        string assignmentId,
        CancellationToken cancellationToken = default);
}
