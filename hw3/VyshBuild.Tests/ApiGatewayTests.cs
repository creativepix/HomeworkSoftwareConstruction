using System.Net;
using System.Net.Http.Json;
using ApiGateway.Clients;
using ApiGateway.Models;
using ApiGateway.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace VyshBuild.Tests;

public class ApiGatewayTests
{
    [Fact]
    public async Task SubmissionReturnsArtifactAndReport()
    {
        var state = new GatewayState();
        using var factory = CreateFactory(state);
        using var client = factory.CreateClient();
        using var content = CreateSubmission("Иван Иванов", "hw3");

        var response = await client.PostAsync("/api/submissions", content);
        var result = await response.Content.ReadFromJsonAsync<SubmissionResult>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(result);
        Assert.Equal(state.ArtifactId, result.ArtifactId);
        Assert.Equal(state.ArtifactId, result.Report.ArtifactId);
        Assert.Equal(new[] { "store", "build" }, state.Calls);
    }

    [Fact]
    public async Task InvalidSubmissionReturns400()
    {
        using var factory = CreateFactory(new GatewayState());
        using var client = factory.CreateClient();
        using var content = CreateSubmission("   ", "hw3");

        var response = await client.PostAsync("/api/submissions", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("studentName", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MissingFileAndWrongContentTypeReturn400()
    {
        using var factory = CreateFactory(new GatewayState());
        using var client = factory.CreateClient();
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("Иван"), "studentName");
        form.Add(new StringContent("hw3"), "assignmentId");

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/submissions", form)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/submissions", new StringContent("bad"))).StatusCode);
    }

    [Fact]
    public async Task BrokenMultipartReturns400WithJsonError()
    {
        using var factory = CreateFactory(new GatewayState());
        using var client = factory.CreateClient();
        var broken = new ByteArrayContent("incomplete multipart"u8.ToArray());
        broken.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            "multipart/form-data");
        broken.Headers.ContentType.Parameters.Add(
            new System.Net.Http.Headers.NameValueHeaderValue("boundary", "broken"));

        var response = await client.PostAsync("/api/submissions", broken);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("error", body);
    }

    [Fact]
    public async Task MissingReportAndArtifactReturn404()
    {
        var state = new GatewayState { NotFound = true };
        using var factory = CreateFactory(state);
        using var client = factory.CreateClient();

        var report = await client.GetAsync($"/api/reports/{Guid.NewGuid()}");
        var artifact = await client.GetAsync($"/api/artifacts/{Guid.NewGuid()}/content");

        Assert.Equal(HttpStatusCode.NotFound, report.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, artifact.StatusCode);
    }

    [Fact]
    public async Task DownstreamFailureReturns502WithMessage()
    {
        var state = new GatewayState { Failure = true };
        using var factory = CreateFactory(state);
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/reports/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("bad response", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MalformedBuildServiceJsonReturns502InsteadOf500()
    {
        using var factory = new WebApplicationFactory<ApiGateway.Program>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IBuildServiceClient>();
                var httpClient = new HttpClient(new MalformedJsonHandler())
                {
                    BaseAddress = new Uri("http://build-service/")
                };
                services.AddSingleton<IBuildServiceClient>(new BuildServiceClient(httpClient));
            }));
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/reports/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("invalid JSON", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UnavailableStorageReturns503WithMessage()
    {
        var state = new GatewayState { Unavailable = true };
        using var factory = CreateFactory(state);
        using var client = factory.CreateClient();
        using var content = CreateSubmission("Иван", "hw3");

        var response = await client.PostAsync("/api/submissions", content);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("unavailable", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task InvalidRouteIdsReturn400()
    {
        using var factory = CreateFactory(new GatewayState());
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/reports/not-guid")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/artifacts/not-guid/content")).StatusCode);
    }

    [Fact]
    public async Task DashboardEncodesDataAndUsesResultColors()
    {
        var state = new GatewayState
        {
            Reports = new List<BuildReportDto>
            {
                new(Guid.NewGuid(), Guid.NewGuid(), "<script>alert(1)</script>", "hw3",
                    DateTimeOffset.UtcNow, true, "Accepted", "Looks <good>"),
                new(Guid.NewGuid(), Guid.NewGuid(), "Анна", "hw3",
                    DateTimeOffset.UtcNow, false, "Rejected", "Only README")
            }
        };
        using var factory = CreateFactory(state);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync("/api/assignments/hw3/dashboard");

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("card ok", html);
        Assert.Contains("Rejected", html);
    }

    [Fact]
    public async Task EmptyDashboardShowsHumanMessage()
    {
        var state = new GatewayState { Reports = Array.Empty<BuildReportDto>() };
        using var factory = CreateFactory(state);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync("/api/assignments/hw3/dashboard");

        Assert.Contains("Сдач пока нет", html);
    }

    [Fact]
    public async Task BlankAssignmentRouteReturns400()
    {
        using var factory = CreateFactory(new GatewayState());
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/assignments/%20/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/assignments/%20/dashboard")).StatusCode);
    }

    [Fact]
    public async Task ReportsAndArtifactContentAreProxied()
    {
        var state = new GatewayState();
        using var factory = CreateFactory(state);
        using var client = factory.CreateClient();

        var reports = await client.GetFromJsonAsync<List<BuildReportDto>>(
            "/api/assignments/hw3/reports");
        var content = await client.GetStringAsync(
            $"/api/artifacts/{state.ArtifactId}/content");

        Assert.Single(reports!);
        Assert.Equal("file-content", content);
    }

    private static WebApplicationFactory<ApiGateway.Program> CreateFactory(GatewayState state)
    {
        return new WebApplicationFactory<ApiGateway.Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IFileStorageClient>();
                services.RemoveAll<IBuildServiceClient>();
                services.AddSingleton(state);
                services.AddSingleton<IFileStorageClient, FakeStorageClient>();
                services.AddSingleton<IBuildServiceClient, FakeBuildClient>();
            }));
    }

    private static MultipartFormDataContent CreateSubmission(string student, string assignment)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(student), "studentName");
        content.Add(new StringContent(assignment), "assignmentId");
        content.Add(new ByteArrayContent("code"u8.ToArray()), "file", "Program.cs");
        return content;
    }

    private sealed class GatewayState
    {
        public Guid ArtifactId { get; } = Guid.NewGuid();
        public List<string> Calls { get; } = new List<string>();
        public bool NotFound { get; init; }
        public bool Failure { get; init; }
        public bool Unavailable { get; init; }
        public IReadOnlyList<BuildReportDto>? Reports { get; init; }
    }

    private sealed class FakeStorageClient : IFileStorageClient
    {
        private readonly GatewayState _state;

        public FakeStorageClient(GatewayState state)
        {
            _state = state;
        }

        public Task<ArtifactDto> StoreAsync(IFormFile file, CancellationToken cancellationToken)
        {
            if (_state.Unavailable)
            {
                throw new DownstreamUnavailableException("FileStorageService is unavailable.");
            }

            _state.Calls.Add("store");
            return Task.FromResult(new ArtifactDto(
                _state.ArtifactId, file.FileName, file.Length, DateTimeOffset.UtcNow));
        }

        public Task<DownloadedFile> GetContentAsync(Guid artifactId, CancellationToken cancellationToken)
        {
            if (_state.NotFound)
            {
                throw new DownstreamNotFoundException("Artifact was not found.");
            }

            return Task.FromResult(new DownloadedFile(
                "file-content"u8.ToArray(), "text/plain", "file.txt"));
        }
    }

    private sealed class FakeBuildClient : IBuildServiceClient
    {
        private readonly GatewayState _state;

        public FakeBuildClient(GatewayState state)
        {
            _state = state;
        }

        public Task<BuildReportDto> CreateReportAsync(
            Guid artifactId,
            string studentName,
            string assignmentId,
            IFormFile file,
            CancellationToken cancellationToken)
        {
            _state.Calls.Add("build");
            return Task.FromResult(CreateReport(artifactId, studentName, assignmentId));
        }

        public Task<BuildReportDto> GetReportAsync(Guid reportId, CancellationToken cancellationToken)
        {
            if (_state.NotFound)
            {
                throw new DownstreamNotFoundException("Build report was not found.");
            }

            if (_state.Failure)
            {
                throw new DownstreamFailureException("BuildService returned a bad response.");
            }

            return Task.FromResult(CreateReport(_state.ArtifactId, "Иван", "hw3"));
        }

        public Task<IReadOnlyList<BuildReportDto>> GetReportsAsync(
            string assignmentId,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<BuildReportDto> reports = _state.Reports
                ?? new[] { CreateReport(_state.ArtifactId, "Иван", assignmentId) };
            return Task.FromResult(reports);
        }

        private static BuildReportDto CreateReport(
            Guid artifactId,
            string student,
            string assignment)
        {
            return new BuildReportDto(
                Guid.NewGuid(), artifactId, student, assignment,
                DateTimeOffset.UtcNow, true, "Accepted", "OK");
        }
    }

    private sealed class MalformedJsonHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{broken json", System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
