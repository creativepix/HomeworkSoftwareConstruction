using BuildService.Models;

namespace BuildService.Services;

public interface IBuildAnalyzer
{
    Task<AnalysisResult> AnalyzeAsync(IFormFile file, CancellationToken cancellationToken = default);
}
