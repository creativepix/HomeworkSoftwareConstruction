using BuildService.Models;
using BuildService.Http;
using BuildService.Repositories;
using BuildService.Services;
using Microsoft.AspNetCore.Http.Features;

namespace BuildService;

public class Program
{
    private const long MaxFileSize = 20 * 1024 * 1024;

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();
        builder.Services.Configure<BuildReportsOptions>(
            builder.Configuration.GetSection("BuildReports"));
        builder.Services.Configure<FormOptions>(options =>
            options.MultipartBodyLengthLimit = MaxFileSize);
        builder.WebHost.ConfigureKestrel(options =>
            options.Limits.MaxRequestBodySize = MaxFileSize + 1024 * 1024);
        builder.Services.AddSingleton<IBuildAnalyzer, BuildAnalyzer>();
        builder.Services.AddSingleton<IBuildReportRepository, JsonBuildReportRepository>();

        var app = builder.Build();
        app.MapOpenApi();
        app.MapHealthChecks("/health");

        app.MapPost("/reports", CreateReport)
            .DisableAntiforgery()
            .Produces(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest);
        app.MapGet("/reports/{id}", GetReport);
        app.MapGet("/assignments/{assignmentId}/reports", GetAssignmentReports);
        app.Run();
    }

    private static async Task<IResult> CreateReport(
        HttpRequest request,
        IBuildAnalyzer analyzer,
        IBuildReportRepository repository,
        CancellationToken cancellationToken)
    {
        var form = await SafeFormReader.ReadAsync(request, cancellationToken);
        if (form is null)
        {
            return Results.BadRequest(new { error = "Valid multipart/form-data is required." });
        }

        var file = form.Files.GetFile("file");
        var artifactText = form["artifactId"].ToString();
        var studentName = form["studentName"].ToString();
        var assignmentId = form["assignmentId"].ToString();

        if (!Guid.TryParse(artifactText, out var artifactId))
        {
            return Results.BadRequest(new { error = "Invalid artifactId." });
        }

        if (string.IsNullOrWhiteSpace(studentName))
        {
            return Results.BadRequest(new { error = "studentName is required." });
        }

        if (string.IsNullOrWhiteSpace(assignmentId))
        {
            return Results.BadRequest(new { error = "assignmentId is required." });
        }

        if (file is null)
        {
            return Results.BadRequest(new { error = "File is required." });
        }

        if (file.Length > MaxFileSize)
        {
            return Results.BadRequest(new { error = "File exceeds the 20 MB limit." });
        }

        var analysis = await analyzer.AnalyzeAsync(file, cancellationToken);
        var report = new BuildReport(
            Guid.NewGuid(), artifactId, studentName.Trim(), assignmentId.Trim(),
            DateTimeOffset.UtcNow, analysis.Success, analysis.Status, analysis.Details);
        await repository.SaveAsync(report, cancellationToken);
        return Results.Created($"/reports/{report.Id}", report);
    }

    private static async Task<IResult> GetReport(
        string id,
        IBuildReportRepository repository,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var reportId))
        {
            return Results.BadRequest(new { error = "Invalid report id." });
        }

        var report = await repository.GetAsync(reportId, cancellationToken);
        return report is null ? Results.NotFound() : Results.Ok(report);
    }

    private static async Task<IResult> GetAssignmentReports(
        string assignmentId,
        IBuildReportRepository repository,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assignmentId))
        {
            return Results.BadRequest(new { error = "assignmentId is required." });
        }

        var reports = await repository.GetByAssignmentAsync(assignmentId, cancellationToken);
        return Results.Ok(reports);
    }
}
