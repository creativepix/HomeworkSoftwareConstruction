using ApiGateway.Clients;
using ApiGateway.Models;

namespace ApiGateway.Services;

public class SubmissionService : ISubmissionService
{
    private const long MaxFileSize = 20 * 1024 * 1024;
    private readonly IFileStorageClient _storageClient;
    private readonly IBuildServiceClient _buildClient;

    public SubmissionService(
        IFileStorageClient storageClient,
        IBuildServiceClient buildClient)
    {
        _storageClient = storageClient;
        _buildClient = buildClient;
    }

    public async Task<SubmissionResult> SubmitAsync(
        IFormFile file,
        string studentName,
        string assignmentId,
        CancellationToken cancellationToken = default)
    {
        if (file is null)
        {
            throw new InvalidSubmissionException("File is required.");
        }

        if (file.Length > MaxFileSize)
        {
            throw new InvalidSubmissionException("File exceeds the 20 MB limit.");
        }

        if (string.IsNullOrWhiteSpace(studentName))
        {
            throw new InvalidSubmissionException("studentName is required.");
        }

        if (string.IsNullOrWhiteSpace(assignmentId))
        {
            throw new InvalidSubmissionException("assignmentId is required.");
        }

        var artifact = await _storageClient.StoreAsync(file, cancellationToken);
        var report = await _buildClient.CreateReportAsync(
            artifact.ArtifactId,
            studentName.Trim(),
            assignmentId.Trim(),
            file,
            cancellationToken);
        return new SubmissionResult(artifact.ArtifactId, report);
    }
}
