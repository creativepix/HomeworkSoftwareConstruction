using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiGateway.Models;
using ApiGateway.Services;

namespace ApiGateway.Clients;

public class FileStorageClient : IFileStorageClient
{
    private readonly HttpClient _client;

    public FileStorageClient(HttpClient client)
    {
        _client = client;
    }

    public async Task<ArtifactDto> StoreAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent();
        await using var input = file.OpenReadStream();
        using var content = new StreamContent(input);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            file.ContentType ?? "application/octet-stream");
        form.Add(content, "file", file.FileName);

        var response = await SendAsync(
            () => _client.PostAsync("artifacts", form, cancellationToken),
            "FileStorageService",
            cancellationToken);
        await EnsureSuccessAsync(response, "FileStorageService", cancellationToken);
        try
        {
            return await response.Content.ReadFromJsonAsync<ArtifactDto>(cancellationToken)
                ?? throw new DownstreamFailureException(
                    "FileStorageService returned an empty artifact response.");
        }
        catch (JsonException exception)
        {
            throw new DownstreamFailureException(
                $"FileStorageService returned invalid JSON: {exception.Message}");
        }
    }

    public async Task<DownloadedFile> GetContentAsync(
        Guid artifactId,
        CancellationToken cancellationToken)
    {
        var response = await SendAsync(
            () => _client.GetAsync($"artifacts/{artifactId}/content", cancellationToken),
            "FileStorageService",
            cancellationToken);
        await EnsureSuccessAsync(response, "FileStorageService", cancellationToken);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.ToString()
            ?? "application/octet-stream";
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName
            ?? "artifact.bin";
        return new DownloadedFile(bytes, contentType, fileName.Trim('"'));
    }

    private static async Task<HttpResponseMessage> SendAsync(
        Func<Task<HttpResponseMessage>> request,
        string serviceName,
        CancellationToken cancellationToken)
    {
        try
        {
            return await request();
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DownstreamUnavailableException(
                $"{serviceName} did not respond in time.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new DownstreamUnavailableException(
                $"{serviceName} is unavailable.", exception);
        }
    }

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        string serviceName,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var details = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new DownstreamNotFoundException("Artifact was not found.");
        }

        throw new DownstreamFailureException(
            $"{serviceName} returned {(int)response.StatusCode}: {details}");
    }
}
