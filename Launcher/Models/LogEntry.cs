namespace Launcher.Models;

public enum LogLevel
{
    Info,
    Success,
    Warning,
    Error
}

public record LogEntry(DateTime Timestamp, string Message, LogLevel Level = LogLevel.Info)
{
    public string TimestampString => Timestamp.ToString("HH:mm:ss");
    public string DisplayText => $"[{TimestampString}] {Message}";
}
