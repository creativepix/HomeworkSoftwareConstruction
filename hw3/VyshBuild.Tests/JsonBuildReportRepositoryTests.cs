using BuildService.Models;
using BuildService.Repositories;
using Microsoft.Extensions.Options;

namespace VyshBuild.Tests;

public class JsonBuildReportRepositoryTests
{
    [Fact]
    public async Task SavesLoadsAndFiltersReports()
    {
        var directory = CreateDirectory();
        var path = Path.Combine(directory, "reports.json");
        try
        {
            var repository = CreateRepository(path);
            var first = CreateReport("hw1");
            var second = CreateReport("hw2");
            await repository.SaveAsync(first);
            await repository.SaveAsync(second);

            var loaded = CreateRepository(path);
            var byId = await loaded.GetAsync(first.Id);
            var filtered = await loaded.GetByAssignmentAsync("hw1");

            Assert.Equal(first.StudentName, byId?.StudentName);
            Assert.Single(filtered);
            Assert.Equal(first.Id, filtered[0].Id);
            Assert.True(File.Exists(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static JsonBuildReportRepository CreateRepository(string path)
    {
        return new JsonBuildReportRepository(
            Options.Create(new BuildReportsOptions { FilePath = path }));
    }

    private static BuildReport CreateReport(string assignmentId)
    {
        return new BuildReport(
            Guid.NewGuid(), Guid.NewGuid(), "Иван Иванов", assignmentId,
            DateTimeOffset.UtcNow, true, "Accepted", "Source accepted");
    }

    private static string CreateDirectory()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestFiles", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
