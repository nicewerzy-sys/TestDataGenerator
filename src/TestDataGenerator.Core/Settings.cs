using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace TestDataGenerator.Core;

public sealed record Settings(bool ForceDiskFlush = false, long MinimumFreeSpaceMiB = 1024,
    bool UseExternalLanguageFile = false, string LanguageFile = "Languages/english.lng")
{
    public static Settings Default { get; } = new();
    [JsonIgnore] public long MinimumFreeBytes => checked(MinimumFreeSpaceMiB * 1048576);
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "TestDataGenerator.ini");
    public static Settings Load(string path)
    {
        if (!File.Exists(path)) Save(path, Default);
        var values = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        foreach (var raw in File.ReadLines(path, new UTF8Encoding(false, true)))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']')) { section = line[1..^1]; continue; }
            int split = line.IndexOf('=');
            if (split <= 0 || !values.TryAdd(section + "." + line[..split].Trim(), line[(split+1)..].Trim()))
                throw new FormatException("Invalid or duplicate INI entry: " + line);
        }
        bool B(string key, bool fallback) => values.Remove(key,out var v) ? bool.Parse(v) : fallback;
        long N(string key, long fallback) => values.Remove(key,out var v) ? long.Parse(v,NumberStyles.None,CultureInfo.InvariantCulture) : fallback;
        string S(string key,string fallback) => values.Remove(key,out var v) ? v : fallback;
        var result = new Settings(B("Generation.ForceDiskFlush",false),N("Generation.MinimumFreeSpaceMiB",1024),
            B("General.UseExternalLanguageFile",false),S("General.LanguageFile","Languages/english.lng"));
        if (values.Count != 0) throw new FormatException("Unknown INI key: " + values.Keys.First());
        Validate(result);
        return result;
    }
    static void Validate(Settings s)
    {
        if (s.MinimumFreeSpaceMiB < 0 || s.MinimumFreeSpaceMiB > long.MaxValue / 1048576)
            throw new ArgumentOutOfRangeException(nameof(s.MinimumFreeSpaceMiB));
        if (string.IsNullOrWhiteSpace(s.LanguageFile) || s.LanguageFile.Contains('\n') || s.LanguageFile.Contains('\r'))
            throw new FormatException("Invalid language file path.");
    }
    public static void Save(string path, Settings s)
    {
        Validate(s);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                using var writer = new StreamWriter(stream,new UTF8Encoding(false),1024,true);
                writer.WriteLine("[General]");
                writer.WriteLine("UseExternalLanguageFile=" + s.UseExternalLanguageFile.ToString().ToLowerInvariant());
                writer.WriteLine("LanguageFile=" + s.LanguageFile);
                writer.WriteLine("[Generation]");
                writer.WriteLine("ForceDiskFlush=" + s.ForceDiskFlush.ToString().ToLowerInvariant());
                writer.WriteLine("MinimumFreeSpaceMiB=" + s.MinimumFreeSpaceMiB.ToString(CultureInfo.InvariantCulture));
                writer.Flush(); stream.Flush(true);
            }
            File.Move(temp,path,true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

public sealed class SpaceException(long available,long estimate) : IOException("Insufficient estimated disk space or minimum free-space reserve.")
{
    public long Available { get; } = available;
    public long Estimate { get; } = estimate;
}

public sealed class InstanceLease : IDisposable
{
    readonly Mutex mutex;
    bool owns;
    InstanceLease(Mutex mutex) { this.mutex=mutex; }
    public static InstanceLease Acquire()
    {
        var name = OperatingSystem.IsWindows() ? @"Global\TestDataGenerator.SingleInstance.v1" : "TestDataGenerator.SingleInstance.v1";
        var lease = new InstanceLease(new Mutex(false,name));
        try
        {
            try { lease.owns=lease.mutex.WaitOne(0); }
            catch(AbandonedMutexException) { lease.owns=true; }
            if (!lease.owns) throw new IOException("TestDataGenerator is already running.");
            return lease;
        }
        catch { lease.Dispose(); throw; }
    }
    public void Dispose()
    {
        if (owns) { mutex.ReleaseMutex(); owns=false; }
        mutex.Dispose();
    }
}
