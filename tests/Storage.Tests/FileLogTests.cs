using Microsoft.Extensions.Logging;
using Storage.Core.Services;

namespace Storage.Tests;

public sealed class FileLogTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("komora-log-").FullName;

    // In a folder that is not there yet, as on the first launch.
    private string LogPath => Path.Combine(_directory, "logs", "komora.log");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void WritesTheMessageAndTheException()
    {
        using var provider = new FileLogProvider(LogPath);

        provider.CreateLogger("Storage.App").LogError(new InvalidOperationException("disk full"), "Could not save {Name}.", "Drill");

        var text = File.ReadAllText(LogPath);
        Assert.Contains("[Error] Storage.App: Could not save Drill.", text);
        Assert.Contains("InvalidOperationException: disk full", text);
    }

    [Fact]
    public void KeepsTwoFilesOfAboutTheLimitAtMost()
    {
        const int limit = 1000;
        using var provider = new FileLogProvider(LogPath, limit);
        var logger = provider.CreateLogger("Test");

        for (var i = 0; i < 200; i++)
            logger.LogInformation("Line {Number}", i);

        var files = Directory.GetFiles(Path.GetDirectoryName(LogPath)!);
        Assert.Equal(2, files.Length);
        Assert.All(files, f => Assert.InRange(new FileInfo(f).Length, 1, limit + 200));
        Assert.Contains("Line 199", File.ReadAllText(LogPath));
    }

    [Fact]
    public void AFileThatCannotBeWrittenIsNotAnError()
    {
        // A folder where the file should be.
        Directory.CreateDirectory(LogPath);
        using var provider = new FileLogProvider(LogPath);

        provider.CreateLogger("Test").LogError("Lost");
    }
}
