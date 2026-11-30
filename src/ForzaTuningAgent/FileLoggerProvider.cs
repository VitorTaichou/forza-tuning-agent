using System.Globalization;

namespace ForzaTuningAgent;

/// <summary>
/// A small log file next to the executable, started over on every run and capped in size.
/// On Windows the agent has no console window, so this is where a startup problem can be read.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    public const string FileName = "agent.log";

    private const long MaxBytes = 1024 * 1024;

    private readonly Lock _lock = new();
    private StreamWriter? _writer;
    private long _written;

    public FileLoggerProvider(string path)
    {
        try
        {
            _writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Logging is best effort; the agent works without it.
        }
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this);

    private void Write(LogLevel level, string message)
    {
        lock (_lock)
        {
            if (_writer is null || _written > MaxBytes)
            {
                return;
            }
            var line = string.Create(
                CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level,-11} {Sanitize(message)}");
            _written += line.Length + 1;
            _writer.WriteLine(line);
        }
    }

    /// <summary>One line per entry, whatever the text contains.</summary>
    public static string Sanitize(string text)
    {
        const int maxLength = 500;
        var clean = string.Create(Math.Min(text.Length, maxLength), text, static (span, source) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = char.IsControl(source[i]) ? ' ' : source[i];
            }
        });
        return text.Length > maxLength ? clean + "…" : clean;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            provider.Write(logLevel, exception is null ? message : $"{message} {exception.GetType().Name}: {exception.Message}");
        }
    }
}
