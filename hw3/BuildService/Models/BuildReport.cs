namespace BuildService.Models;

public sealed record BuildReport(
    Guid Id,
    Guid ArtifactId,
    string StudentName,
    string AssignmentId,
    DateTimeOffset CreatedAt,
    bool Success,
    string Status,
    string Details);

public sealed record AnalysisResult(bool Success, string Status, string Details);
