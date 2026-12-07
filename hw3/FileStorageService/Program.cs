using FileStorageService.Storage;
using FileStorageService.Http;
using Microsoft.AspNetCore.Http.Features;

namespace FileStorageService;

public class Program
{
    private const long MaxFileSize = 20 * 1024 * 1024;

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();
        builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
        builder.Services.Configure<FormOptions>(options =>
            options.MultipartBodyLengthLimit = MaxFileSize);
        builder.WebHost.ConfigureKestrel(options =>
            options.Limits.MaxRequestBodySize = MaxFileSize + 1024 * 1024);
        builder.Services.AddSingleton<IArtifactStorage, LocalArtifactStorage>();

        var app = builder.Build();
        app.MapOpenApi();
        app.MapHealthChecks("/health");

        app.MapPost("/artifacts", SaveArtifact)
            .DisableAntiforgery()
            .Produces(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest);
        app.MapGet("/artifacts/{id}", GetArtifact);
        app.MapGet("/artifacts/{id}/content", GetArtifactContent);
        app.Run();
    }

    private static async Task<IResult> SaveArtifact(
        HttpRequest request,
        IArtifactStorage storage,
        CancellationToken cancellationToken)
    {
        var form = await SafeFormReader.ReadAsync(request, cancellationToken);
        if (form is null)
        {
            return Results.BadRequest(new { error = "Valid multipart/form-data is required." });
        }

        var file = form.Files.GetFile("file");
        if (file is null)
        {
            return Results.BadRequest(new { error = "File is required." });
        }

        if (file.Length > MaxFileSize)
        {
            return Results.BadRequest(new { error = "File exceeds the 20 MB limit." });
        }

        var artifact = await storage.SaveAsync(file, cancellationToken);
        return Results.Created($"/artifacts/{artifact.ArtifactId}", artifact);
    }

    private static async Task<IResult> GetArtifact(
        string id,
        IArtifactStorage storage,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var artifactId))
        {
            return Results.BadRequest(new { error = "Invalid artifact id." });
        }

        var artifact = await storage.GetAsync(artifactId, cancellationToken);
        return artifact is null ? Results.NotFound() : Results.Ok(artifact);
    }

    private static async Task<IResult> GetArtifactContent(
        string id,
        IArtifactStorage storage,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var artifactId))
        {
            return Results.BadRequest(new { error = "Invalid artifact id." });
        }

        var artifact = await storage.GetAsync(artifactId, cancellationToken);
        if (artifact is null)
        {
            return Results.NotFound();
        }

        var content = await storage.OpenContentAsync(artifactId, cancellationToken);
        return content is null
            ? Results.NotFound()
            : Results.File(content, "application/octet-stream", artifact.SafeFileName);
    }
}
