using System.IO;
using System.Text.Json;
using DsBalancePet.Models;

namespace DsBalancePet.Services;

/// <summary>
/// Stores recent balance snapshots locally so today's spend can be estimated from balance changes.
/// History is best-effort: read/write failures never break polling.
/// </summary>
public sealed class HistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);
    private readonly object _sync = new();
    private readonly List<HistoryEntry> _entries;

    public HistoryStore(string baseDirectory, string fileName = "history.json")
    {
        Directory.CreateDirectory(baseDirectory);
        HistoryPath = Path.Combine(baseDirectory, fileName);
        _entries = LoadFromDisk();
    }

    public string HistoryPath { get; }

    public void Add(BalanceResponse response, DateTimeOffset now)
    {
        lock (_sync)
        {
            _entries.Add(HistoryEntry.From(response));
            PruneUnsafe(now);
            _entries.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
            TrySaveUnsafe();
        }
    }

    public IReadOnlyList<HistoryEntry> GetEntries()
    {
        lock (_sync)
        {
            return _entries.ToList();
        }
    }

    public void Prune(DateTimeOffset now)
    {
        lock (_sync)
        {
            if (PruneUnsafe(now)) TrySaveUnsafe();
        }
    }

    private bool PruneUnsafe(DateTimeOffset now)
    {
        var cutoff = now - Retention;
        return _entries.RemoveAll(e => e.Timestamp < cutoff) > 0;
    }

    private void TrySaveUnsafe()
    {
        try
        {
            var tempPath = HistoryPath + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(_entries, JsonOptions));
            File.Move(tempPath, HistoryPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // History is only used for the spend estimate; ignore persistence failures.
        }
    }

    private List<HistoryEntry> LoadFromDisk()
    {
        try
        {
            if (!File.Exists(HistoryPath)) return new List<HistoryEntry>();
            var json = File.ReadAllText(HistoryPath);
            var entries = JsonSerializer.Deserialize<List<HistoryEntry>>(json, JsonOptions) ?? new List<HistoryEntry>();
            return entries
                .Where(e => e != null)
                .OrderBy(e => e.Timestamp)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new List<HistoryEntry>();
        }
    }
}
