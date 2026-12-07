using System.Text.Json;
using BuildService.Models;
using BuildService.Repositories;
using FileStorageService.Models;
using FileStorageService.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace VyshBuild.Tests;

public class JsonStorageIntegrityTests
{
    [Theory]
    [InlineData("{bad json")]
    [InlineData("null")]
    [InlineData("[null]")]
    public void ArtifactStorageRejectsInvalidJson(string json)
    {
        var root = CreateDirectory();
        try
        {
            File.WriteAllText(Path.Combine(root, "artifacts.json"), json);

            Assert.Throws<InvalidDataException>(() => CreateArtifactStorage(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ArtifactStorageRejectsDuplicateIds()
    {
        var root = CreateDirectory();
        var id = Guid.NewGuid();
        var items = new[]
        {
            new ArtifactInfo(id, "a.cs", 1, DateTimeOffset.UtcNow),
            new ArtifactInfo(id, "b.cs", 1, DateTimeOffset.UtcNow)
        };
        try
        {
            File.WriteAllText(Path.Combine(root, "artifacts.json"), JsonSerializer.Serialize(items));

            Assert.Throws<InvalidDataException>(() => CreateArtifactStorage(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ArtifactStorageRollsBackFileAndMemoryWhenMetadataWriteFails()
    {
        var root = CreateDirectory();
        try
        {
            var storage = CreateArtifactStorage(root);
            Directory.CreateDirectory(Path.Combine(root, "artifacts.json"));
            var file = CreateFile("Program.cs", "code");

            var exception = await Record.ExceptionAsync(() => storage.SaveAsync(file));
            Assert.True(exception is IOException or UnauthorizedAccessException);

            Assert.Empty(Directory.GetFiles(root, "*.bin"));
            Directory.Delete(Path.Combine(root, "artifacts.json"));
            var saved = await storage.SaveAsync(CreateFile("Main.cs", "ok"));
            Assert.Single(Directory.GetFiles(root, "*.bin"));
            Assert.NotNull(await storage.GetAsync(saved.ArtifactId));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("{bad json")]
    [InlineData("null")]
    [InlineData("[null]")]
    public void ReportRepositoryRejectsInvalidJson(string json)
    {
        var directory = CreateDirectory();
        var path = Path.Combine(directory, "reports.json");
        try
        {
            File.WriteAllText(path, json);

            Assert.Throws<InvalidDataException>(() => CreateReportRepository(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ReportRepositoryRejectsDuplicateIds()
    {
        var directory = CreateDirectory();
        var path = Path.Combine(directory, "reports.json");
        var id = Guid.NewGuid();
        var reports = new[] { CreateReport(id, "hw1"), CreateReport(id, "hw2") };
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(reports));

            Assert.Throws<InvalidDataException>(() => CreateReportRepository(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task ReportRepositoryDoesNotChangeMemoryWhenWriteFails()
    {
        var directory = CreateDirectory();
        var path = Path.Combine(directory, "reports.json");
        try
        {
            var repository = CreateReportRepository(path);
            Directory.CreateDirectory(path);
            var report = CreateReport(Guid.NewGuid(), "hw1");

            var exception = await Record.ExceptionAsync(() => repository.SaveAsync(report));
            Assert.True(exception is IOException or UnauthorizedAccessException);

            Assert.Null(await repository.GetAsync(report.Id));
            Assert.Empty(await repository.GetByAssignmentAsync("hw1"));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static LocalArtifactStorage CreateArtifactStorage(string root)
    {
        return new LocalArtifactStorage(Options.Create(new StorageOptions { RootPath = root }));
    }

    private static JsonBuildReportRepository CreateReportRepository(string path)
    {
        return new JsonBuildReportRepository(
            Options.Create(new BuildReportsOptions { FilePath = path }));
    }

    private static FormFile CreateFile(string name, string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name);
    }

    private static BuildReport CreateReport(Guid id, string assignment)
    {
        return new BuildReport(
            id, Guid.NewGuid(), "Иван", assignment, DateTimeOffset.UtcNow,
            true, "Accepted", "OK");
    }

    private static string CreateDirectory()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestFiles", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
