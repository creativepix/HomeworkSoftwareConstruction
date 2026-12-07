using System.Text.Json;
using BuildService.Models;
using Microsoft.Extensions.Options;

namespace BuildService.Repositories;

public class JsonBuildReportRepository : IBuildReportRepository
{
    private readonly string _filePath;
    private readonly List<BuildReport> _reports;
    private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

    public JsonBuildReportRepository(IOptions<BuildReportsOptions> options)
    {
        if (string.IsNullOrWhiteSpace(options.Value.FilePath))
        {
            throw new ArgumentException("Build reports file path cannot be empty.");
        }

        _filePath = Path.GetFullPath(options.Value.FilePath);
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _reports = Load();
    }

    public async Task SaveAsync(BuildReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var updated = new List<BuildReport>(_reports) { report };
            var json = JsonSerializer.Serialize(updated, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            await File.WriteAllTextAsync(_filePath, json, cancellationToken);
            _reports.Add(report);
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task<BuildReport?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_reports.FirstOrDefault(report => report.Id == id));
    }

    public Task<IReadOnlyList<BuildReport>> GetByAssignmentAsync(
        string assignmentId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BuildReport> result = _reports
            .Where(report => string.Equals(
                report.AssignmentId, assignmentId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return Task.FromResult(result);
    }

    private List<BuildReport> Load()
    {
        if (!File.Exists(_filePath))
        {
            return new List<BuildReport>();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            var loaded = JsonSerializer.Deserialize<List<BuildReport?>>(json);
            if (loaded is null || loaded.Any(report => report is null))
            {
                throw new InvalidDataException("Build reports must be a JSON array without null items.");
            }

            var reports = loaded.Select(report => report!).ToList();
            if (reports.Select(report => report.Id).Distinct().Count() != reports.Count)
            {
                throw new InvalidDataException("Build reports contain duplicate identifiers.");
            }

            return reports;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Build reports JSON is invalid.", exception);
        }
    }
}
