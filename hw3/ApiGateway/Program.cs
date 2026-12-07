using ApiGateway.Clients;
using ApiGateway.Endpoints;
using ApiGateway.Middleware;
using ApiGateway.Services;
using Microsoft.AspNetCore.Http.Features;

namespace ApiGateway;

public class Program
{
    private const long MaxFileSize = 20 * 1024 * 1024;

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();
        builder.Services.Configure<FormOptions>(options =>
            options.MultipartBodyLengthLimit = MaxFileSize);
        builder.WebHost.ConfigureKestrel(options =>
            options.Limits.MaxRequestBodySize = MaxFileSize + 1024 * 1024);

        builder.Services.AddHttpClient<IFileStorageClient, FileStorageClient>(client =>
        {
            client.BaseAddress = new Uri(builder.Configuration["Services:FileStorage"]
                ?? "http://localhost:5286/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        builder.Services.AddHttpClient<IBuildServiceClient, BuildServiceClient>(client =>
        {
            client.BaseAddress = new Uri(builder.Configuration["Services:Build"]
                ?? "http://localhost:5054/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        builder.Services.AddScoped<ISubmissionService, SubmissionService>();
        builder.Services.AddSingleton<DashboardRenderer>();

        var app = builder.Build();
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseMiddleware<GatewayExceptionMiddleware>();
        app.MapOpenApi();
        app.MapHealthChecks("/health");
        app.MapGatewayEndpoints();
        app.Run();
    }
}
