namespace ApiGateway.Models;

public sealed record ArtifactDto(
    Guid ArtifactId,
    string SafeFileName,
    long Size,
    DateTimeOffset SavedAt);

public sealed record BuildReportDto(
    Guid Id,
    Guid ArtifactId,
    string StudentName,
    string AssignmentId,
    DateTimeOffset CreatedAt,
    bool Success,
    string Status,
    string Details);

public sealed record SubmissionResult(Guid ArtifactId, BuildReportDto Report);

public sealed record DownloadedFile(byte[] Content, string ContentType, string FileName);
