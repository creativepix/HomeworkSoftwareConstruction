using ApiGateway.Clients;
using ApiGateway.Http;
using ApiGateway.Services;

namespace ApiGateway.Endpoints;

public static class GatewayEndpoints
{
    public static void MapGatewayEndpoints(this WebApplication app)
    {
        app.MapPost("/api/submissions", Submit)
            .DisableAntiforgery()
            .Produces(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status502BadGateway)
            .Produces(StatusCodes.Status503ServiceUnavailable);
        app.MapGet("/api/assignments/{assignmentId}/reports", GetReports);
        app.MapGet("/api/reports/{reportId}", GetReport);
        app.MapGet("/api/artifacts/{artifactId}/content", GetArtifactContent);
        app.MapGet("/api/assignments/{assignmentId}/dashboard", GetDashboard)
            .Produces(StatusCodes.Status200OK, contentType: "text/html");
    }

    private static async Task<IResult> Submit(
        HttpRequest request,
        ISubmissionService service,
        CancellationToken cancellationToken)
    {
        var form = await SafeFormReader.ReadAsync(request, cancellationToken);
        if (form is null)
        {
            throw new InvalidSubmissionException("Valid multipart/form-data is required.");
        }

        var file = form.Files.GetFile("file");
        var result = await service.SubmitAsync(
            file!,
            form["studentName"].ToString(),
            form["assignmentId"].ToString(),
            cancellationToken);
        return Results.Created($"/api/reports/{result.Report.Id}", result);
    }

    private static async Task<IResult> GetReports(
        string assignmentId,
        IBuildServiceClient client,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assignmentId))
        {
            return Results.BadRequest(new { error = "assignmentId is required." });
        }

        return Results.Ok(await client.GetReportsAsync(assignmentId, cancellationToken));
    }

    private static async Task<IResult> GetReport(
        string reportId,
        IBuildServiceClient client,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(reportId, out var id))
        {
            return Results.BadRequest(new { error = "Invalid report id." });
        }

        return Results.Ok(await client.GetReportAsync(id, cancellationToken));
    }

    private static async Task<IResult> GetArtifactContent(
        string artifactId,
        IFileStorageClient client,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(artifactId, out var id))
        {
            return Results.BadRequest(new { error = "Invalid artifact id." });
        }

        var file = await client.GetContentAsync(id, cancellationToken);
        return Results.File(file.Content, file.ContentType, file.FileName);
    }

    private static async Task<IResult> GetDashboard(
        string assignmentId,
        IBuildServiceClient client,
        DashboardRenderer renderer,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assignmentId))
        {
            return Results.BadRequest(new { error = "assignmentId is required." });
        }

        var reports = await client.GetReportsAsync(assignmentId, cancellationToken);
        return Results.Content(renderer.Render(assignmentId, reports), "text/html; charset=utf-8");
    }
}
