using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hinkelstein.Core.Foundation.Storage;

internal sealed partial class SealedDatabase
{
    private readonly Lock gate = new();
    private readonly string folder;
    private readonly Dictionary<string, DeviceLog> logs = [];

    public SealedDatabase(string folder, string id)
    {
        this.folder = Path.Combine(folder, RequireSafeName(id));
        this.Id = id;
        this.Load();
    }

    public string Id { get; }

    public IReadOnlyDictionary<string, int> Lengths
    {
        get
        {
            lock (this.gate)
            {
                return this.logs.ToDictionary(pair => pair.Key, pair => pair.Value.Length);
            }
        }
    }

    // Changes whose body never arrived. Another device may still have it.
    public IReadOnlyDictionary<string, IReadOnlyList<int>> Gaps
    {
        get
        {
            lock (this.gate)
            {
                return this.logs.Where(pair => pair.Value.Gaps.Count > 0).ToDictionary(pair => pair.Key, pair => pair.Value.Gaps);
            }
        }
    }

    public IReadOnlyList<string> Files => Directory.Exists(this.FilesFolder)
        ? [.. Directory.EnumerateFiles(this.FilesFolder).Where(path => Path.GetExtension(path).Length == 0).Select(path => Path.GetFileName(path))]
        : [];

    // Includes deleted ones, so other devices do not send them again.
    public IReadOnlyList<string> KnownFiles => Directory.Exists(this.FilesFolder)
        ? [.. Directory.EnumerateFiles(this.FilesFolder).Select(path => Path.GetFileNameWithoutExtension(path)).Distinct()]
        : [];

    private string FilesFolder => Path.Combine(this.folder, "files");

    public static string RequireSafeName(string name) =>
        SafeName().IsMatch(name) ? name : throw new InvalidDataException("This id cannot be a file name.");

    public static bool IsSafeFileName(string name) => SafeFileName().IsMatch(name);

    // Under the same lock as writing, so a copy never holds half a change.
    public IReadOnlyList<(string Name, byte[] Content)> ReadAll()
    {
        lock (this.gate)
        {
            return [.. Directory.EnumerateFiles(this.folder, "*", SearchOption.AllDirectories)
                .Where(path => Path.GetExtension(path) != ".new")
                .Select(path => (Path.GetRelativePath(this.folder, path).Replace(Path.DirectorySeparatorChar, '/'), File.ReadAllBytes(path)))];
        }
    }

    public DeviceLog Log(string device)
    {
        lock (this.gate)
        {
            return this.logs.GetValueOrDefault(device) ?? new DeviceLog();
        }
    }

    public (LogHead Head, IReadOnlyList<SealedChange> Changes)? ChangesAfter(string device, int length)
    {
        lock (this.gate)
        {
            return this.logs.GetValueOrDefault(device) is { Head: { } head } log && log.Length > length
                ? (head, [.. log.Changes.Skip(length)])
                : null;
        }
    }

    public IReadOnlyDictionary<string, int> LengthsBy(string person)
    {
        lock (this.gate)
        {
            return this.logs.Where(pair => pair.Value.Head?.Certificate.Person == person).ToDictionary(pair => pair.Key, pair => pair.Value.Length);
        }
    }

    public IReadOnlyDictionary<int, ReadOnlyMemory<byte>> BodiesAt(string device, IEnumerable<int> places)
    {
        lock (this.gate)
        {
            var changes = this.logs.GetValueOrDefault(device)?.Changes ?? [];
            return places.Distinct()
                .Where(index => index >= 0 && index < changes.Count && changes[index].Body is not null)
                .ToDictionary(index => index, index => changes[index].Body!.Value);
        }
    }

    public bool TryFill(string device, IReadOnlyDictionary<int, ReadOnlyMemory<byte>> bodies)
    {
        lock (this.gate)
        {
            if (!this.logs.TryGetValue(device, out var log))
            {
                return false;
            }

            var filled = bodies.Where(pair => log.TryFill(pair.Key, pair.Value)).ToList();
            if (filled.Count > 0)
            {
                this.Rewrite(device, log);
            }

            return filled.Count > 0;
        }
    }

    public bool TryAppend(LogHead head, IReadOnlyList<SealedChange> received)
    {
        // Only this device knows what it erased itself.
        List<SealedChange> added = [.. received.Select(change => change with { IsErased = false })];
        lock (this.gate)
        {
            var device = head.Certificate.Device;
            var log = this.logs.GetValueOrDefault(device) ?? new DeviceLog();
            if (added.Count == 0 || !log.Fits(head, added) || !head.IsValidFor(this.Id))
            {
                return false;
            }

            this.WriteChanges(device, log.Length, added);
            SafeFile.Replace(this.HeadPath(device), JsonSerializer.SerializeToUtf8Bytes(head, CoreJson.Default.LogHead));
            log.Append(head, added);
            this.logs[device] = log;
            return true;
        }
    }

    public void EraseBodies(IEnumerable<(string Device, int Index)> places)
    {
        lock (this.gate)
        {
            foreach (var group in places.GroupBy(place => place.Device))
            {
                var log = this.logs[group.Key];
                foreach (var (_, index) in group)
                {
                    log.Erase(index);
                }

                this.Rewrite(group.Key, log);
            }
        }
    }

    public bool HasFile(string name) => File.Exists(this.FilePath(name));

    public byte[] ReadFile(string name) => File.ReadAllBytes(this.FilePath(name));

    public void WriteFile(string name, ReadOnlySpan<byte> content) => SafeFile.Replace(this.FilePath(name), content);

    public bool Wants(string file) => !this.HasFile(file) && !File.Exists(this.GonePath(file));

    // The marker keeps other devices that still have the file from sending it back.
    public void DeleteFile(string name)
    {
        if (!SafeName().IsMatch(name))
        {
            return;
        }

        SafeFile.Replace(this.GonePath(name), []);
        File.Delete(this.FilePath(name));
    }

    public void Delete()
    {
        lock (this.gate)
        {
            this.logs.Clear();
            if (Directory.Exists(this.folder))
            {
                Directory.Delete(this.folder, recursive: true);
            }
        }
    }

    [GeneratedRegex("^[A-Za-z0-9-]{1,80}$")]
    private static partial Regex SafeName();

    [GeneratedRegex(@"^[A-Za-z0-9-]{1,80}(\.(log|head|gone))?$")]
    private static partial Regex SafeFileName();

    private static string ToLine(SealedChange change) => JsonSerializer.Serialize(change, CoreJson.Default.SealedChange) + "\n";

    private void Load()
    {
        if (!Directory.Exists(this.folder))
        {
            return;
        }

        foreach (var path in Directory.EnumerateFiles(this.folder, "*.head"))
        {
            var head = JsonSerializer.Deserialize(File.ReadAllBytes(path), CoreJson.Default.LogHead);
            var device = Path.GetFileNameWithoutExtension(path);

            // A crash between writing changes and head leaves lines that no signature covers yet.
            var changes = File.ReadLines(this.LogPath(device)).Take(head?.Length ?? 0)
                .Select(line => JsonSerializer.Deserialize(line, CoreJson.Default.SealedChange)!).ToList();
            var log = new DeviceLog();
            if (head is null || head.Certificate.Device != device || !log.Fits(head, changes) || !head.IsValidFor(this.Id))
            {
                throw new InvalidDataException($"The log of device {device} was damaged or changed from outside.");
            }

            log.Append(head, changes);
            this.logs[device] = log;
        }
    }

    private void Rewrite(string device, DeviceLog log) =>
        SafeFile.Replace(this.LogPath(device), Encoding.UTF8.GetBytes(string.Concat(log.Changes.Select(ToLine))));

    private void WriteChanges(string device, int expectedLines, IReadOnlyList<SealedChange> added)
    {
        Directory.CreateDirectory(this.folder);
        var path = this.LogPath(device);
        if (File.Exists(path) && File.ReadLines(path).Skip(expectedLines).Any())
        {
            SafeFile.Replace(path, Encoding.UTF8.GetBytes(string.Concat(File.ReadLines(path).Take(expectedLines).Select(line => line + "\n"))));
        }

        using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
        stream.Write(Encoding.UTF8.GetBytes(string.Concat(added.Select(ToLine))));
        stream.Flush(flushToDisk: true);
    }

    private string LogPath(string device) => Path.Combine(this.folder, RequireSafeName(device) + ".log");

    private string HeadPath(string device) => Path.Combine(this.folder, RequireSafeName(device) + ".head");

    private string GonePath(string name) => this.FilePath(name) + ".gone";

    private string FilePath(string name) => Path.Combine(this.FilesFolder, RequireSafeName(name));
}
