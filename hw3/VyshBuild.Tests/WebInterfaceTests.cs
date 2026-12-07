using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VyshBuild.Tests;

public class WebInterfaceTests
{
    [Fact]
    public async Task RootShowsStudentSubmissionAndTeacherReportsForms()
    {
        using var factory = new WebApplicationFactory<ApiGateway.Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("id=\"submission-form\"", html);
        Assert.Contains("name=\"studentName\"", html);
        Assert.Contains("name=\"assignmentId\"", html);
        Assert.Contains("name=\"file\"", html);
        Assert.Contains("id=\"reports-form\"", html);
    }

    [Fact]
    public async Task StaticAssetsUseExistingGatewayApisWithoutFrameworks()
    {
        using var factory = new WebApplicationFactory<ApiGateway.Program>();
        using var client = factory.CreateClient();

        var scriptResponse = await client.GetAsync("/app.js");
        var script = await scriptResponse.Content.ReadAsStringAsync();
        var stylesResponse = await client.GetAsync("/styles.css");

        Assert.Equal(HttpStatusCode.OK, scriptResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stylesResponse.StatusCode);
        Assert.Contains("/api/submissions", script);
        Assert.Contains("/api/assignments/", script);
        Assert.Contains("/dashboard", script);
        Assert.Contains("textContent", script);
        Assert.DoesNotContain("React", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Vue", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FormHasClientValidationAndAccessibleResultRegion()
    {
        using var factory = new WebApplicationFactory<ApiGateway.Program>();
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync("/");
        var script = await client.GetStringAsync("/app.js");

        Assert.Contains("required", html);
        Assert.Contains("accept=", html);
        Assert.Contains("aria-live=\"polite\"", html);
        Assert.Contains("20 * 1024 * 1024", script);
        Assert.Contains("Проверьте имя", script);
        Assert.Contains("Выберите файл", script);
    }
}
