using ApiGateway.Clients;
using ApiGateway.Models;
using ApiGateway.Services;
using Microsoft.AspNetCore.Http;

namespace VyshBuild.Tests;

public class SubmissionServiceTests
{
    [Fact]
    public async Task SubmitStoresArtifactBeforeCreatingReport()
    {
        var calls = new List<string>();
        var artifactId = Guid.NewGuid();
        var storage = new FakeStorageClient(calls, artifactId);
        var build = new FakeBuildClient(calls);
        var service = new SubmissionService(storage, build);
        var file = CreateFile("Program.cs", "class Program {}");

        var result = await service.SubmitAsync(file, "Иван Иванов", "hw3");

        Assert.Equal(new[] { "store", "build" }, calls);
        Assert.Equal(artifactId, result.ArtifactId);
        Assert.Equal(artifactId, result.Report.ArtifactId);
    }

    [Theory]
    [InlineData("", "hw3")]
    [InlineData("   ", "hw3")]
    [InlineData("Иван", "")]
    [InlineData("Иван", "   ")]
    public async Task SubmitRejectsBlankStudentOrAssignment(string student, string assignment)
    {
        var service = new SubmissionService(
            new FakeStorageClient(new List<string>(), Guid.NewGuid()),
            new FakeBuildClient(new List<string>()));

        await Assert.ThrowsAsync<InvalidSubmissionException>(() =>
            service.SubmitAsync(CreateFile("a.cs", "code"), student, assignment));
    }

    [Fact]
    public async Task SubmitRejectsMissingFile()
    {
        var service = new SubmissionService(
            new FakeStorageClient(new List<string>(), Guid.NewGuid()),
            new FakeBuildClient(new List<string>()));

        await Assert.ThrowsAsync<InvalidSubmissionException>(() =>
            service.SubmitAsync(null!, "Иван", "hw3"));
    }

    [Fact]
    public async Task SubmitRejectsFileOver20Mb()
    {
        var service = new SubmissionService(
            new FakeStorageClient(new List<string>(), Guid.NewGuid()),
            new FakeBuildClient(new List<string>()));
        var stream = new MemoryStream(new byte[20 * 1024 * 1024 + 1]);
        var file = new FormFile(stream, 0, stream.Length, "file", "large.zip");

        await Assert.ThrowsAsync<InvalidSubmissionException>(() =>
            service.SubmitAsync(file, "Иван", "hw3"));
    }

    private static FormFile CreateFile(string name, string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name);
    }

    private sealed class FakeStorageClient : IFileStorageClient
    {
        private readonly List<string> _calls;
        private readonly Guid _artifactId;

        public FakeStorageClient(List<string> calls, Guid artifactId)
        {
            _calls = calls;
            _artifactId = artifactId;
        }

        public Task<ArtifactDto> StoreAsync(IFormFile file, CancellationToken cancellationToken)
        {
            _calls.Add("store");
            return Task.FromResult(new ArtifactDto(
                _artifactId, file.FileName, file.Length, DateTimeOffset.UtcNow));
        }

        public Task<DownloadedFile> GetContentAsync(Guid artifactId, CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }
    }

    private sealed class FakeBuildClient : IBuildServiceClient
    {
        private readonly List<string> _calls;

        public FakeBuildClient(List<string> calls)
        {
            _calls = calls;
        }

        public Task<BuildReportDto> CreateReportAsync(
            Guid artifactId,
            string studentName,
            string assignmentId,
            IFormFile file,
            CancellationToken cancellationToken)
        {
            _calls.Add("build");
            return Task.FromResult(new BuildReportDto(
                Guid.NewGuid(), artifactId, studentName, assignmentId,
                DateTimeOffset.UtcNow, true, "Accepted", "OK"));
        }

        public Task<BuildReportDto> GetReportAsync(Guid reportId, CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }

        public Task<IReadOnlyList<BuildReportDto>> GetReportsAsync(
            string assignmentId,
            CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }
    }
}
