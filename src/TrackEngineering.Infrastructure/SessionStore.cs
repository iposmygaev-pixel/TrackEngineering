using System.Text.Json;
namespace TrackEngineering;

public sealed class SessionStore
{
    readonly string folder;
    readonly string recentFile;
    readonly string journal;
    Model? written;
    public SessionStore(string? directory = null)
    {
        folder = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrackEngineering");
        journal = Path.Combine(folder, $"recovery-{Guid.NewGuid():N}.trackproj");
        recentFile = Path.Combine(folder, "recent.json");
    }

    public string[] Recent()
    {
        if (!File.Exists(recentFile))
            return [];
        try
        {
            return (JsonSerializer.Deserialize<string[]>(File.ReadAllText(recentFile)) ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p)).Take(10).ToArray();
        }
        catch (JsonException) { return []; }
    }

    public void Remember(string path)
    {
        Directory.CreateDirectory(folder);
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var list = Recent().Prepend(Path.GetFullPath(path)).Distinct(comparer).Take(10);
        var temp = recentFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(list));
            File.Move(temp, recentFile, true);
        }
        finally { File.Delete(temp); }
    }

    public void Checkpoint(Model model)
    {
        if (ReferenceEquals(model, written))
            return;
        Directory.CreateDirectory(folder);
        Projects.Save(journal, model, backup: false);
        written = model;
    }
    public void Clear()
    {
        if (written != null)
            File.Delete(journal);
        written = null;
    }
    public string[] Recoveries() => !Directory.Exists(folder) ? [] :
        Directory.EnumerateFiles(folder, "recovery-*.trackproj").Where(p => p != journal)
        .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
    public void RemoveRecovery(string path)
    {
        if (!Recoveries().Contains(path))
            throw new InvalidOperationException();
        File.Delete(path);
    }
}
