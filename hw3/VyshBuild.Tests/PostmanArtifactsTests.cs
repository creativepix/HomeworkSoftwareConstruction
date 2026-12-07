using System.Text.Json;

namespace VyshBuild.Tests;

public class PostmanArtifactsTests
{
    [Fact]
    public void CollectionContainsAllGatewayScenariosAndChainingScripts()
    {
        var root = FindProjectRoot();
        var path = Path.Combine(root, "postman", "VyshBuild.postman_collection.json");
        var json = File.ReadAllText(path);
        using var document = JsonDocument.Parse(json);

        Assert.Contains("POST /api/submissions", json);
        Assert.Contains("GET assignment reports", json);
        Assert.Contains("GET report by id", json);
        Assert.Contains("GET artifact content", json);
        Assert.Contains("GET assignment dashboard", json);
        Assert.Contains("GET /health", json);
        Assert.Contains("GET OpenAPI JSON", json);
        Assert.Contains("pm.collectionVariables.set(\\\"artifactId\\\"", json);
        Assert.Contains("pm.collectionVariables.set(\\\"reportId\\\"", json);
        Assert.Contains("multipart/form-data boundary", json);
        Assert.Contains("400", json);
        Assert.Contains("404", json);
        Assert.Contains("502", json);
        Assert.Contains("503", json);
    }

    [Fact]
    public void EnvironmentDefinesOnlyPortableNonSecretVariables()
    {
        var root = FindProjectRoot();
        var path = Path.Combine(root, "postman", "VyshBuild.local.postman_environment.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var values = document.RootElement.GetProperty("values");
        var keys = values.EnumerateArray()
            .Select(item => item.GetProperty("key").GetString())
            .ToList();

        Assert.Contains("baseUrl", keys);
        Assert.Contains("studentName", keys);
        Assert.Contains("assignmentId", keys);
        Assert.Contains("submissionFile", keys);
        Assert.DoesNotContain(keys, key => key!.Contains("password", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(keys, key => key!.Contains("token", StringComparison.OrdinalIgnoreCase));
    }

    private static string FindProjectRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "VyshBuild.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("VyshBuild project root was not found.");
    }
}
