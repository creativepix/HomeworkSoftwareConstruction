using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiGateway.Models;
using ApiGateway.Services;

namespace ApiGateway.Clients;

public class BuildServiceClient : IBuildServiceClient
{
    private readonly HttpClient _client;

    public BuildServiceClient(HttpClient client)
    {
        _client = client;
    }

    public async Task<BuildReportDto> CreateReportAsync(
        Guid artifactId,
        string studentName,
        string assignmentId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(artifactId.ToString()), "artifactId");
        form.Add(new StringContent(studentName), "studentName");
        form.Add(new StringContent(assignmentId), "assignmentId");
        await using var input = file.OpenReadStream();
        using var content = new StreamContent(input);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            file.ContentType ?? "application/octet-stream");
        form.Add(content, "file", file.FileName);

        var response = await SendAsync(
            () => _client.PostAsync("reports", form, cancellationToken),
            cancellationToken);
        return await ReadReportAsync(response, cancellationToken);
    }

    public async Task<BuildReportDto> GetReportAsync(
        Guid reportId,
        CancellationToken cancellationToken)
    {
        var response = await SendAsync(
            () => _client.GetAsync($"reports/{reportId}", cancellationToken),
            cancellationToken);
        return await ReadReportAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<BuildReportDto>> GetReportsAsync(
        string assignmentId,
        CancellationToken cancellationToken)
    {
        var encoded = Uri.EscapeDataString(assignmentId);
        var response = await SendAsync(
            () => _client.GetAsync($"assignments/{encoded}/reports", cancellationToken),
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        try
        {
            return await response.Content.ReadFromJsonAsync<List<BuildReportDto>>(cancellationToken)
                ?? throw new DownstreamFailureException(
                    "BuildService returned an empty reports response.");
        }
        catch (JsonException exception)
        {
            throw InvalidJson(exception);
        }
    }

    private static async Task<BuildReportDto> ReadReportAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, cancellationToken);
        try
        {
            return await response.Content.ReadFromJsonAsync<BuildReportDto>(cancellationToken)
                ?? throw new DownstreamFailureException(
                    "BuildService returned an empty report response.");
        }
        catch (JsonException exception)
        {
            throw InvalidJson(exception);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        Func<Task<HttpResponseMessage>> request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await request();
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DownstreamUnavailableException(
                "BuildService did not respond in time.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new DownstreamUnavailableException(
                "BuildService is unavailable.", exception);
        }
    }

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var details = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new DownstreamNotFoundException("Build report was not found.");
        }

        throw new DownstreamFailureException(
            $"BuildService returned {(int)response.StatusCode}: {details}");
    }

    private static DownstreamFailureException InvalidJson(JsonException exception)
    {
        return new DownstreamFailureException(
            $"BuildService returned invalid JSON: {exception.Message}");
    }
}
