using System.Collections.ObjectModel;
using Avalonia.Threading;
using Launcher.Models;

namespace Launcher.Services;

public interface ILogService
{
    ObservableCollection<LogEntry> Entries { get; }
    string LatestStatus { get; }
    event EventHandler<string>? LatestStatusChanged;
    void Log(string message, LogLevel level = LogLevel.Info);
    void Clear();
}

public class LogService : ILogService
{
    private const int MaxLogLines = 500;

    public ObservableCollection<LogEntry> Entries { get; } = [];
    public string LatestStatus { get; private set; } = "Ready";

    public event EventHandler<string>? LatestStatusChanged;

    public void Log(string message, LogLevel level = LogLevel.Info)
    {
        var entry = new LogEntry(DateTime.Now, message, level);

        if (Dispatcher.UIThread.CheckAccess())
        {
            AddEntry(entry);
        }
        else
        {
            Dispatcher.UIThread.Post(() => AddEntry(entry));
        }
    }

    public void Clear()
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            Entries.Clear();
        }
        else
        {
            Dispatcher.UIThread.Post(() => Entries.Clear());
        }
    }

    private void AddEntry(LogEntry entry)
    {
        if (Entries.Count >= MaxLogLines)
        {
            Entries.RemoveAt(0);
        }

        Entries.Add(entry);
        LatestStatus = entry.Message;
        LatestStatusChanged?.Invoke(this, entry.Message);
    }
}
