namespace FileStorageService.Models;

public sealed record ArtifactInfo(
    Guid ArtifactId,
    string SafeFileName,
    long Size,
    DateTimeOffset SavedAt);
