using System.Net;
using System.Net.Http.Json;
using BuildService.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace VyshBuild.Tests;

public class BuildApiTests : IDisposable
{
    private readonly string _directory;
    private readonly WebApplicationFactory<BuildService.Program> _factory;
    private readonly HttpClient _client;

    public BuildApiTests()
    {
        _directory = Path.Combine(AppContext.BaseDirectory, "ApiData", Guid.NewGuid().ToString("N"));
        var reports = Path.Combine(_directory, "reports.json");
        _factory = new WebApplicationFactory<BuildService.Program>()
            .WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["BuildReports:FilePath"] = reports
                });
            }));
        _client = _factory.CreateClient();
    }

    [Theory]
    [InlineData("", "hw1", "00000000-0000-0000-0000-000000000001")]
    [InlineData("Иван", "", "00000000-0000-0000-0000-000000000001")]
    [InlineData("Иван", "hw1", "bad-id")]
    public async Task InvalidReportFieldsReturn400(
        string studentName,
        string assignmentId,
        string artifactId)
    {
        using var content = CreateReportContent(studentName, assignmentId, artifactId);

        var response = await _client.PostAsync("/reports", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateGetAndFilterReport()
    {
        var artifactId = Guid.NewGuid();
        using var content = CreateReportContent("Иван", "hw1", artifactId.ToString());

        var response = await _client.PostAsync("/reports", content);
        var report = await response.Content.ReadFromJsonAsync<BuildReport>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(report);
        Assert.Equal(HttpStatusCode.OK,
            (await _client.GetAsync($"/reports/{report.Id}")).StatusCode);
        var reports = await _client.GetFromJsonAsync<List<BuildReport>>(
            "/assignments/hw1/reports");
        Assert.Single(reports!);
        Assert.Equal(artifactId, reports![0].ArtifactId);
    }

    [Fact]
    public async Task MissingReportAndInvalidReportIdReturn404And400()
    {
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.GetAsync($"/reports/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.GetAsync("/reports/not-guid")).StatusCode);
    }

    [Fact]
    public async Task MissingFileAndBrokenMultipartReturn400()
    {
        using var withoutFile = new MultipartFormDataContent();
        withoutFile.Add(new StringContent(Guid.NewGuid().ToString()), "artifactId");
        withoutFile.Add(new StringContent("Иван"), "studentName");
        withoutFile.Add(new StringContent("hw1"), "assignmentId");
        var broken = new ByteArrayContent("broken multipart"u8.ToArray());
        broken.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            "multipart/form-data");
        broken.Headers.ContentType.Parameters.Add(
            new System.Net.Http.Headers.NameValueHeaderValue("boundary", "broken"));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostAsync("/reports", withoutFile)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostAsync("/reports", broken)).StatusCode);
    }

    [Fact]
    public async Task FileOver20MbIsRejected()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(Guid.NewGuid().ToString()), "artifactId");
        content.Add(new StringContent("Иван"), "studentName");
        content.Add(new StringContent("hw1"), "assignmentId");
        content.Add(new ByteArrayContent(new byte[20 * 1024 * 1024 + 1]), "file", "large.zip");

        var response = await _client.PostAsync("/reports", content);

        Assert.Contains(response.StatusCode, new[]
        {
            HttpStatusCode.BadRequest,
            HttpStatusCode.RequestEntityTooLarge
        });
    }

    [Fact]
    public async Task AssignmentFilterIgnoresCase()
    {
        using var first = CreateReportContent("Иван", "HwCase", Guid.NewGuid().ToString());
        using var second = CreateReportContent("Анна", "other", Guid.NewGuid().ToString());
        await _client.PostAsync("/reports", first);
        await _client.PostAsync("/reports", second);

        var reports = await _client.GetFromJsonAsync<List<BuildReport>>(
            "/assignments/hWcASE/reports");

        Assert.Single(reports!);
        Assert.Equal("HwCase", reports![0].AssignmentId);
    }

    private static MultipartFormDataContent CreateReportContent(
        string studentName,
        string assignmentId,
        string artifactId)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(artifactId), "artifactId");
        content.Add(new StringContent(studentName), "studentName");
        content.Add(new StringContent(assignmentId), "assignmentId");
        content.Add(new ByteArrayContent("print('ok')"u8.ToArray()), "file", "main.py");
        return content;
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
