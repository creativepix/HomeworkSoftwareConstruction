using System.Net;
using System.Text.Json;
using ApiGateway.Services;

namespace ApiGateway.Middleware;

public class GatewayExceptionMiddleware
{
    private readonly RequestDelegate _next;

    public GatewayExceptionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (InvalidSubmissionException exception)
        {
            await WriteErrorAsync(context, HttpStatusCode.BadRequest, exception.Message);
        }
        catch (DownstreamNotFoundException exception)
        {
            await WriteErrorAsync(context, HttpStatusCode.NotFound, exception.Message);
        }
        catch (DownstreamFailureException exception)
        {
            await WriteErrorAsync(context, HttpStatusCode.BadGateway, exception.Message);
        }
        catch (DownstreamUnavailableException exception)
        {
            await WriteErrorAsync(context, HttpStatusCode.ServiceUnavailable, exception.Message);
        }
    }

    private static async Task WriteErrorAsync(
        HttpContext context,
        HttpStatusCode status,
        string message)
    {
        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = message }));
    }
}
