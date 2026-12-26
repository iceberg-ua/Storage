using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Storage.Core.Services;

/// <summary>
/// Writes log lines to a file on the device, so a failure in a Release build leaves a
/// trace. Two files at most: when the current one is full it becomes <c>.old</c>,
/// replacing the one before it.
/// </summary>
[ProviderAlias("File")]
public sealed class FileLogProvider : ILoggerProvider
{
    public const long DefaultMaxBytes = 256 * 1024;

    private readonly string _path;
    private readonly long _maxBytes;
    private readonly Lock _lock = new();

    public FileLogProvider(string path, long maxBytes = DefaultMaxBytes)
    {
        _path = path;
        _maxBytes = maxBytes;
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
    }

    // Opened and closed per line: the line worth having is often the last one before the
    // process dies, and a buffer would lose it.
    private void Write(string line)
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);

                if (File.Exists(_path) && new FileInfo(_path).Length >= _maxBytes)
                    File.Move(_path, _path + ".old", overwrite: true);

                File.AppendAllText(_path, line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A full disk is one of the failures being logged. Logging it must not
                // become a second one.
            }
        }
    }

    private sealed class FileLogger(FileLogProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        // The levels are set where the provider is registered.
        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var time = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture);
            var line = $"{time} [{logLevel}] {category}: {formatter(state, exception)}{Environment.NewLine}";
            provider.Write(exception is null ? line : $"{line}{exception}{Environment.NewLine}");
        }
    }
}
