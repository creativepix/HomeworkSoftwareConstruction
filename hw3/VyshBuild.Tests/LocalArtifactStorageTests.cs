using FileStorageService.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace VyshBuild.Tests;

public class LocalArtifactStorageTests
{
    [Fact]
    public async Task SavesAndReadsArtifactAndContent()
    {
        var root = CreateDirectory();
        try
        {
            var storage = CreateStorage(root);
            var content = System.Text.Encoding.UTF8.GetBytes("hello");
            var file = new FormFile(new MemoryStream(content), 0, content.Length, "file", "../bad name.cs");

            var saved = await storage.SaveAsync(file);
            var info = await storage.GetAsync(saved.ArtifactId);
            await using var stream = await storage.OpenContentAsync(saved.ArtifactId);
            using var reader = new StreamReader(stream!);

            Assert.NotNull(info);
            Assert.DoesNotContain("..", saved.SafeFileName);
            Assert.Equal(content.Length, saved.Size);
            Assert.Equal("hello", await reader.ReadToEndAsync());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task NewObjectLoadsMetadataFromJson()
    {
        var root = CreateDirectory();
        try
        {
            var first = CreateStorage(root);
            var file = new FormFile(new MemoryStream(), 0, 0, "file", "empty.py");
            var saved = await first.SaveAsync(file);

            var second = CreateStorage(root);
            var loaded = await second.GetAsync(saved.ArtifactId);

            Assert.NotNull(loaded);
            Assert.Equal(0, loaded.Size);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static LocalArtifactStorage CreateStorage(string root)
    {
        return new LocalArtifactStorage(Options.Create(new StorageOptions { RootPath = root }));
    }

    private static string CreateDirectory()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestFiles", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
