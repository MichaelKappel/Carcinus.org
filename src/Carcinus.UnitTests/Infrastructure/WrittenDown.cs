using Microsoft.Extensions.Logging;

namespace Carcinus.UnitTests.Infrastructure;

/// <summary>A log that a test can read.</summary>
internal class WrittenDown : ILogger, ILoggerProvider
{
    private readonly List<(LogLevel Level, string Text)> lines = [];
    public (LogLevel Level, string Text)[] Lines { get { lock (lines) return [.. lines]; } }
    public string Text => string.Join("\n", Lines.Select(l => l.Text));

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel level) => true;
    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { lock (lines) lines.Add((level, formatter(state, exception) + exception?.Message)); }
    public ILogger CreateLogger(string category) => this;
    public void Dispose() { }
}

internal sealed class WrittenDown<T> : WrittenDown, ILogger<T>;
