using System.Net;
using System.Net.Http.Json;
using ApiGateway.Clients;
using ApiGateway.Models;
using ApiGateway.Services;
using Microsoft.AspNetCore.Http;

namespace VyshBuild.Tests;

public class GatewayHttpClientTests
{
    [Fact]
    public async Task FileStorageClientStoresAndDownloads()
    {
        var artifact = new ArtifactDto(
            Guid.NewGuid(), "Program.cs", 4, DateTimeOffset.UtcNow);
        var handler = new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = JsonContent.Create(artifact)
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = CreateDownloadContent()
            });
        var client = new FileStorageClient(CreateHttpClient(handler));

        var stored = await client.StoreAsync(CreateFile(), CancellationToken.None);
        var downloaded = await client.GetContentAsync(artifact.ArtifactId, CancellationToken.None);

        Assert.Equal(artifact.ArtifactId, stored.ArtifactId);
        Assert.Equal("code", System.Text.Encoding.UTF8.GetString(downloaded.Content));
        Assert.Equal("Program.cs", downloaded.FileName);
    }

    [Fact]
    public async Task FileStorageClientMaps404And502()
    {
        var notFound = new FileStorageClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.NotFound))));
        var badGateway = new FileStorageClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("bad")
            })));

        await Assert.ThrowsAsync<DownstreamNotFoundException>(() =>
            notFound.GetContentAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            badGateway.GetContentAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task FileStorageClientMapsUnavailableAndTimeout()
    {
        var unavailable = new FileStorageClient(CreateHttpClient(
            new ThrowingHandler(new HttpRequestException("offline"))));
        var timeout = new FileStorageClient(CreateHttpClient(
            new ThrowingHandler(new TaskCanceledException("timeout"))));

        await Assert.ThrowsAsync<DownstreamUnavailableException>(() =>
            unavailable.StoreAsync(CreateFile(), CancellationToken.None));
        await Assert.ThrowsAsync<DownstreamUnavailableException>(() =>
            timeout.StoreAsync(CreateFile(), CancellationToken.None));
    }

    [Fact]
    public async Task FileStorageClientUsesDownloadDefaultsAndRejectsEmptyResponse()
    {
        var defaults = new FileStorageClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("x"u8.ToArray())
            })));
        var empty = new FileStorageClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json")
            })));

        var file = await defaults.GetContentAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal("application/octet-stream", file.ContentType);
        Assert.Equal("artifact.bin", file.FileName);
        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            empty.StoreAsync(CreateFile(), CancellationToken.None));
    }

    [Fact]
    public async Task FileStorageClientMapsMalformedJsonToDownstreamFailure()
    {
        var client = new FileStorageClient(CreateHttpClient(new QueueHandler(
            MalformedJsonResponse())));

        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            client.StoreAsync(CreateFile(), CancellationToken.None));
    }

    [Fact]
    public async Task BuildClientCreatesGetsAndListsReports()
    {
        var report = CreateReport();
        var handler = new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = JsonContent.Create(report)
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(report)
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new[] { report })
            });
        var client = new BuildServiceClient(CreateHttpClient(handler));

        var created = await client.CreateReportAsync(
            report.ArtifactId, "Иван", "hw3", CreateFile(), CancellationToken.None);
        var loaded = await client.GetReportAsync(report.Id, CancellationToken.None);
        var reports = await client.GetReportsAsync("hw3 / special", CancellationToken.None);

        Assert.Equal(report.Id, created.Id);
        Assert.Equal(report.Id, loaded.Id);
        Assert.Single(reports);
    }

    [Fact]
    public async Task BuildClientMaps404502And503()
    {
        var missing = new BuildServiceClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.NotFound))));
        var failed = new BuildServiceClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("broken")
            })));
        var unavailable = new BuildServiceClient(CreateHttpClient(
            new ThrowingHandler(new HttpRequestException("offline"))));

        await Assert.ThrowsAsync<DownstreamNotFoundException>(() =>
            missing.GetReportAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            failed.GetReportsAsync("hw3", CancellationToken.None));
        await Assert.ThrowsAsync<DownstreamUnavailableException>(() =>
            unavailable.GetReportAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task BuildClientMapsTimeoutAndEmptyResponses()
    {
        var timeout = new BuildServiceClient(CreateHttpClient(
            new ThrowingHandler(new TaskCanceledException("timeout"))));
        var emptyReport = new BuildServiceClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json")
            })));
        var emptyList = new BuildServiceClient(CreateHttpClient(new QueueHandler(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json")
            })));

        await Assert.ThrowsAsync<DownstreamUnavailableException>(() =>
            timeout.GetReportAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            emptyReport.GetReportAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            emptyList.GetReportsAsync("hw3", CancellationToken.None));
    }

    [Fact]
    public async Task BuildClientMapsMalformedReportAndListJsonToDownstreamFailure()
    {
        var reportClient = new BuildServiceClient(CreateHttpClient(new QueueHandler(
            MalformedJsonResponse())));
        var listClient = new BuildServiceClient(CreateHttpClient(new QueueHandler(
            MalformedJsonResponse())));

        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            reportClient.GetReportAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<DownstreamFailureException>(() =>
            listClient.GetReportsAsync("hw3", CancellationToken.None));
    }

    private static HttpClient CreateHttpClient(HttpMessageHandler handler)
    {
        return new HttpClient(handler) { BaseAddress = new Uri("http://service/") };
    }

    private static FormFile CreateFile()
    {
        var bytes = "code"u8.ToArray();
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "Program.cs")
        {
            Headers = new HeaderDictionary(),
            ContentType = "text/plain"
        };
    }

    private static HttpContent CreateDownloadContent()
    {
        var content = new ByteArrayContent("code"u8.ToArray());
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
        content.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("attachment")
        {
            FileName = "Program.cs"
        };
        return content;
    }

    private static BuildReportDto CreateReport()
    {
        return new BuildReportDto(
            Guid.NewGuid(), Guid.NewGuid(), "Иван", "hw3", DateTimeOffset.UtcNow,
            true, "Accepted", "OK");
    }

    private static HttpResponseMessage MalformedJsonResponse()
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{broken json", System.Text.Encoding.UTF8, "application/json")
        };
    }

    private sealed class QueueHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses;

        public QueueHandler(params HttpResponseMessage[] responses)
        {
            _responses = new Queue<HttpResponseMessage>(responses);
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(_responses.Dequeue());
        }
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        private readonly Exception _exception;

        public ThrowingHandler(Exception exception)
        {
            _exception = exception;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromException<HttpResponseMessage>(_exception);
        }
    }
}
