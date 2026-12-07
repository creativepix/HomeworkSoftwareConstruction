using System.Net;
using System.Net.Http.Json;
using FileStorageService.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace VyshBuild.Tests;

public class FileStorageApiTests : IDisposable
{
    private readonly string _root;
    private readonly WebApplicationFactory<FileStorageService.Program> _factory;
    private readonly HttpClient _client;

    public FileStorageApiTests()
    {
        _root = Path.Combine(AppContext.BaseDirectory, "ApiData", Guid.NewGuid().ToString("N"));
        _factory = new WebApplicationFactory<FileStorageService.Program>()
            .WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Storage:RootPath"] = _root
                });
            }));
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task UploadGetAndDownloadArtifact()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent("hello"u8.ToArray()), "file", "Program.cs");

        var response = await _client.PostAsync("/artifacts", content);
        var artifact = await response.Content.ReadFromJsonAsync<ArtifactInfo>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(artifact);
        Assert.Equal(HttpStatusCode.OK,
            (await _client.GetAsync($"/artifacts/{artifact.ArtifactId}")).StatusCode);
        Assert.Equal("hello", await _client.GetStringAsync(
            $"/artifacts/{artifact.ArtifactId}/content"));
    }

    [Fact]
    public async Task InvalidIdAndMissingArtifactReturn400And404()
    {
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.GetAsync("/artifacts/not-guid")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.GetAsync($"/artifacts/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.GetAsync($"/artifacts/{Guid.NewGuid()}/content")).StatusCode);
    }

    [Fact]
    public async Task MissingFileAndBrokenMultipartReturn400()
    {
        using var withoutFile = new MultipartFormDataContent();
        var broken = new ByteArrayContent("broken multipart"u8.ToArray());
        broken.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            "multipart/form-data");
        broken.Headers.ContentType.Parameters.Add(
            new System.Net.Http.Headers.NameValueHeaderValue("boundary", "broken"));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostAsync("/artifacts", withoutFile)).StatusCode);
        var response = await _client.PostAsync("/artifacts", broken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FileOver20MbIsRejected()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(new byte[20 * 1024 * 1024 + 1]), "file", "large.zip");

        var response = await _client.PostAsync("/artifacts", content);

        Assert.Contains(response.StatusCode, new[]
        {
            HttpStatusCode.BadRequest,
            HttpStatusCode.RequestEntityTooLarge
        });
    }

    [Fact]
    public async Task MissingContentFileReturns404()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent("hello"u8.ToArray()), "file", "Program.cs");
        var response = await _client.PostAsync("/artifacts", content);
        var artifact = await response.Content.ReadFromJsonAsync<ArtifactInfo>();
        File.Delete(Path.Combine(_root, $"{artifact!.ArtifactId:N}.bin"));

        var download = await _client.GetAsync($"/artifacts/{artifact.ArtifactId}/content");

        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }
}
