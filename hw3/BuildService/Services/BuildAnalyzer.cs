using System.IO.Compression;
using BuildService.Models;

namespace BuildService.Services;

public class BuildAnalyzer : IBuildAnalyzer
{
    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".java", ".kt", ".go", ".py", ".c", ".cpp", ".asm"
    };

    private static readonly Dictionary<string, LanguageRule> Rules =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".cs"] = new(new[] { ".sln", ".slnx", ".csproj" }, "dotnet build"),
            [".java"] = new(new[] { "pom.xml", "build.gradle" }, "mvn compile / gradle build"),
            [".kt"] = new(new[] { "build.gradle.kts", "build.gradle", "pom.xml" }, "gradle build / mvn compile"),
            [".go"] = new(new[] { "go.mod" }, "go build ./..."),
            [".py"] = new(new[] { "pyproject.toml", "requirements.txt", "setup.py" }, "python -m py_compile"),
            [".c"] = new(new[] { "CMakeLists.txt", "Makefile", ".vcxproj" }, "cmake --build / make / msbuild"),
            [".cpp"] = new(new[] { "CMakeLists.txt", "Makefile", ".vcxproj" }, "cmake --build / make / msbuild"),
            [".asm"] = new(new[] { "Makefile", "CMakeLists.txt" }, "nasm / make")
        };

    public async Task<AnalysisResult> AnalyzeAsync(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        var extension = Path.GetExtension(file.FileName);
        if (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return await AnalyzeZipAsync(file, cancellationToken);
        }

        if (!SourceExtensions.Contains(extension))
        {
            return Failed("Unsupported file extension.");
        }

        await using var stream = file.OpenReadStream();
        if (await IsWhitespaceOnlyAsync(stream, cancellationToken))
        {
            return Failed("The source file is empty or contains only whitespace.");
        }

        return new AnalysisResult(true, "Accepted", "Supported non-empty source file.");
    }

    private static async Task<AnalysisResult> AnalyzeZipAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var input = file.OpenReadStream();
            using var archive = new ZipArchive(input, ZipArchiveMode.Read, false);
            var sourceEntries = archive.Entries
                .Where(entry => SourceExtensions.Contains(Path.GetExtension(entry.FullName)))
                .ToList();

            if (sourceEntries.Count == 0)
            {
                return Failed("The zip archive does not contain a supported source file.");
            }

            string? selectedExtension = null;
            foreach (var entry in sourceEntries)
            {
                await using var source = entry.Open();
                if (!await IsWhitespaceOnlyAsync(source, cancellationToken))
                {
                    selectedExtension = Path.GetExtension(entry.FullName);
                    break;
                }
            }

            if (selectedExtension is null)
            {
                return Failed("The zip archive contains only empty source files.");
            }

            var rule = Rules[selectedExtension];
            var hasMarker = archive.Entries.Any(entry =>
                rule.Markers.Any(marker => MarkerMatches(entry.FullName, marker)));
            if (!hasMarker)
            {
                return Failed("The zip archive has source code but no matching project file.");
            }

            return new AnalysisResult(
                true, "Accepted", $"Archive is suitable for: {rule.Command}.");
        }
        catch (InvalidDataException)
        {
            return Failed("The zip archive is broken or has an invalid format.");
        }
        catch (ArgumentException)
        {
            return Failed("The zip archive is broken or has an invalid format.");
        }
    }

    private static bool MarkerMatches(string path, string marker)
    {
        var fileName = Path.GetFileName(path);
        return marker.StartsWith('.')
            ? fileName.EndsWith(marker, StringComparison.OrdinalIgnoreCase)
            : fileName.Equals(marker, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<bool> IsWhitespaceOnlyAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(text);
    }

    private static AnalysisResult Failed(string details)
    {
        return new AnalysisResult(false, "Rejected", details);
    }

    private sealed record LanguageRule(string[] Markers, string Command);
}
