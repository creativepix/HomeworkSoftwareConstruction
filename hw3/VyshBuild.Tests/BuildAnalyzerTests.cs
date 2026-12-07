using System.IO.Compression;
using BuildService.Services;
using Microsoft.AspNetCore.Http;

namespace VyshBuild.Tests;

public class BuildAnalyzerTests
{
    private readonly BuildAnalyzer _analyzer = new BuildAnalyzer();

    [Theory]
    [InlineData("")]
    [InlineData("   \r\n\t")]
    public async Task EmptyOrWhitespaceFileFails(string content)
    {
        var result = await _analyzer.AnalyzeAsync(CreateFile("Program.cs", content));

        Assert.False(result.Success);
        Assert.Contains("empty", result.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnsupportedExtensionFails()
    {
        var result = await _analyzer.AnalyzeAsync(CreateFile("answer.txt", "code"));

        Assert.False(result.Success);
        Assert.Contains("extension", result.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Program.cs")]
    [InlineData("Main.java")]
    [InlineData("Main.kt")]
    [InlineData("main.go")]
    [InlineData("main.py")]
    [InlineData("main.c")]
    [InlineData("main.cpp")]
    [InlineData("main.asm")]
    public async Task SupportedSourceFilePasses(string name)
    {
        var result = await _analyzer.AnalyzeAsync(CreateFile(name, "source code"));

        Assert.True(result.Success);
        Assert.Equal("Accepted", result.Status);
    }

    [Fact]
    public async Task SuitableZipPasses()
    {
        var zip = CreateZip(("src/Program.cs", "class Program {}"), ("App.csproj", "<Project />"));

        var result = await _analyzer.AnalyzeAsync(CreateFile("solution.zip", zip));

        Assert.True(result.Success);
        Assert.Contains("dotnet build", result.Details);
    }

    [Theory]
    [InlineData("Program.cs", "App.csproj", "dotnet build")]
    [InlineData("Main.java", "pom.xml", "mvn compile")]
    [InlineData("Main.kt", "build.gradle.kts", "gradle build")]
    [InlineData("main.go", "go.mod", "go build")]
    [InlineData("main.py", "pyproject.toml", "python -m py_compile")]
    [InlineData("main.c", "CMakeLists.txt", "cmake --build")]
    [InlineData("main.cpp", "Makefile", "make")]
    [InlineData("main.asm", "Makefile", "nasm")]
    public async Task ZipWithMarkerForEachLanguagePasses(
        string sourceName,
        string markerName,
        string expectedCommand)
    {
        var zip = CreateZip((sourceName, "source code"), (markerName, "project"));

        var result = await _analyzer.AnalyzeAsync(CreateFile("solution.zip", zip));

        Assert.True(result.Success);
        Assert.Contains(expectedCommand, result.Details);
    }

    [Fact]
    public async Task ZipWithoutSourceFails()
    {
        var zip = CreateZip(("App.csproj", "<Project />"));

        var result = await _analyzer.AnalyzeAsync(CreateFile("solution.zip", zip));

        Assert.False(result.Success);
        Assert.Contains("source", result.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ZipWithoutProjectMarkerFails()
    {
        var zip = CreateZip(("Program.cs", "class Program {}"));

        var result = await _analyzer.AnalyzeAsync(CreateFile("solution.zip", zip));

        Assert.False(result.Success);
        Assert.Contains("project", result.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ZipWithEmptySourceFails()
    {
        var zip = CreateZip(("Program.cs", " \r\n\t"), ("App.csproj", "project"));

        var result = await _analyzer.AnalyzeAsync(CreateFile("solution.zip", zip));

        Assert.False(result.Success);
        Assert.Contains("empty", result.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MarkerForAnotherLanguageDoesNotMatch()
    {
        var zip = CreateZip(("Program.cs", "class Program {}"), ("go.mod", "module app"));

        var result = await _analyzer.AnalyzeAsync(CreateFile("solution.zip", zip));

        Assert.False(result.Success);
        Assert.Contains("project", result.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BrokenZipFails()
    {
        var result = await _analyzer.AnalyzeAsync(CreateFile("solution.zip", "not a zip"));

        Assert.False(result.Success);
        Assert.Contains("broken", result.Details, StringComparison.OrdinalIgnoreCase);
    }

    private static FormFile CreateFile(string name, string content)
    {
        return CreateFile(name, System.Text.Encoding.UTF8.GetBytes(content));
    }

    private static FormFile CreateFile(string name, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "file", name);
    }

    private static byte[] CreateZip(params (string Name, string Content)[] files)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            foreach (var file in files)
            {
                var entry = archive.CreateEntry(file.Name);
                using var writer = new StreamWriter(entry.Open());
                writer.Write(file.Content);
            }
        }

        return stream.ToArray();
    }
}
