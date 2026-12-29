using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace TestDataGenerator.Core;

public sealed record Settings(bool ForceDiskFlush = false, long MinimumFreeSpaceMiB = 1024,
    bool UseExternalLanguageFile = false, string LanguageFile = "Languages/english.lng",
    string ManifestDirectory = "")
{
    static string UserRoot
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local))
                local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            return Path.Combine(local, "TestDataGenerator");
        }
    }

    public static Settings Default => new(false, 1024, false, "Languages/english.lng",
        Path.Combine(UserRoot, "Manifests"));
    public static string DefaultPath => Path.Combine(UserRoot, "TestDataGenerator.ini");
    [System.Text.Json.Serialization.JsonIgnore]
    public long MinimumFreeBytes => checked(MinimumFreeSpaceMiB * 1048576);

    public static Settings Load(string path)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path))
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                Save(path, Default);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Cannot create settings file '{path}': {ex.Message}", ex);
            }
        }
        var info = new FileInfo(path);
        if (info.Length == 0) throw new FormatException($"Settings file '{path}' is empty.");

        var values = new Dictionary<string, (string Value, int Line)>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        int lineNumber = 0;
        try
        {
            foreach (var raw in File.ReadLines(path, new UTF8Encoding(false, true)))
            {
                lineNumber++;
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
                if (line.StartsWith('['))
                {
                    if (!line.EndsWith(']') || line.Length < 3)
                        throw new FormatException($"Settings file '{path}', line {lineNumber}: invalid section header.");
                    section = line[1..^1].Trim();
                    if (section.Length == 0)
                        throw new FormatException($"Settings file '{path}', line {lineNumber}: empty section name.");
                    continue;
                }
                int split = line.IndexOf('=');
                if (split <= 0)
                    throw new FormatException($"Settings file '{path}', line {lineNumber}: expected key=value.");
                string key = section + "." + line[..split].Trim();
                if (key.EndsWith('.'))
                    throw new FormatException($"Settings file '{path}', line {lineNumber}: empty key.");
                if (!values.TryAdd(key, (line[(split + 1)..].Trim(), lineNumber)))
                    throw new FormatException($"Settings file '{path}', line {lineNumber}: duplicate key '{key}'.");
            }
        }
        catch (DecoderFallbackException ex)
        {
            throw new FormatException($"Settings file '{path}' is not valid UTF-8.", ex);
        }

        bool B(string key, bool fallback)
        {
            if (!values.Remove(key, out var item)) return fallback;
            if (!bool.TryParse(item.Value, out bool value))
                throw new FormatException($"Settings file '{path}', line {item.Line}: invalid boolean for '{key}'.");
            return value;
        }
        long N(string key, long fallback)
        {
            if (!values.Remove(key, out var item)) return fallback;
            if (!long.TryParse(item.Value, NumberStyles.None, CultureInfo.InvariantCulture, out long value))
                throw new FormatException($"Settings file '{path}', line {item.Line}: invalid integer for '{key}'.");
            return value;
        }
        string S(string key, string fallback) => values.Remove(key, out var item) ? item.Value : fallback;

        var defaults = Default;
        var result = new Settings(
            B("Generation.ForceDiskFlush", defaults.ForceDiskFlush),
            N("Generation.MinimumFreeSpaceMiB", defaults.MinimumFreeSpaceMiB),
            B("General.UseExternalLanguageFile", defaults.UseExternalLanguageFile),
            S("General.LanguageFile", defaults.LanguageFile),
            S("General.ManifestDirectory", defaults.ManifestDirectory));
        if (values.Count != 0)
        {
            var unknown = values.First();
            throw new FormatException($"Settings file '{path}', line {unknown.Value.Line}: unknown key '{unknown.Key}'.");
        }
        Validate(result);
        string manifestDirectory = Path.IsPathFullyQualified(result.ManifestDirectory)
            ? Path.GetFullPath(result.ManifestDirectory)
            : Path.GetFullPath(result.ManifestDirectory, Path.GetDirectoryName(path)!);
        return result with { ManifestDirectory = manifestDirectory };
    }

    static void Validate(Settings settings)
    {
        if (settings.MinimumFreeSpaceMiB < 0 || settings.MinimumFreeSpaceMiB > long.MaxValue / 1048576)
            throw new FormatException("Invalid setting 'Generation.MinimumFreeSpaceMiB'.");
        if (string.IsNullOrWhiteSpace(settings.ManifestDirectory))
            throw new FormatException("Setting 'General.ManifestDirectory' cannot be empty.");
        if (settings.UseExternalLanguageFile && string.IsNullOrWhiteSpace(settings.LanguageFile))
            throw new FormatException("Setting 'General.LanguageFile' is required when external language is enabled.");
    }

    public static void Save(string path, Settings settings)
    {
        Validate(settings);
        path = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true);
                writer.WriteLine("[General]");
                writer.WriteLine("UseExternalLanguageFile=" + settings.UseExternalLanguageFile.ToString().ToLowerInvariant());
                writer.WriteLine("LanguageFile=" + settings.LanguageFile);
                writer.WriteLine("ManifestDirectory=" + settings.ManifestDirectory);
                writer.WriteLine("[Generation]");
                writer.WriteLine("ForceDiskFlush=" + settings.ForceDiskFlush.ToString().ToLowerInvariant());
                writer.WriteLine("MinimumFreeSpaceMiB=" + settings.MinimumFreeSpaceMiB.ToString(CultureInfo.InvariantCulture));
                writer.Flush();
                stream.Flush(true);
            }
            File.Move(temp, path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Cannot write settings file '{path}': {ex.Message}", ex);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

public sealed class SpaceException(long available, long required) :
    IOException($"Free-space safeguard reached. Available: {available} bytes; required: {required} bytes.")
{
    public long Available { get; } = available;
    public long Required { get; } = required;
}

public sealed class InstanceAlreadyRunningException() : IOException("TestDataGenerator is already running.");
public sealed class InstanceLease : IDisposable
{
    readonly Mutex mutex;
    bool owns;
    InstanceLease(Mutex mutex) { this.mutex = mutex; }

    public static InstanceLease Acquire()
    {
        string name = OperatingSystem.IsWindows()
            ? @"Global\TestDataGenerator.SingleInstance.v1"
            : "TestDataGenerator.SingleInstance.v1";
        Mutex created;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var security = new MutexSecurity();
                var everyone = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
                security.AddAccessRule(new MutexAccessRule(everyone,
                    MutexRights.Synchronize | MutexRights.Modify, AccessControlType.Allow));
                // Create requests full access if the object already exists.
                int attempts = 0;
                while (true)
                {
                    try { created = MutexAcl.Create(false, name, out _, security); break; }
                    catch (UnauthorizedAccessException)
                    {
                        try
                        {
                            created = MutexAcl.OpenExisting(name, MutexRights.Synchronize | MutexRights.Modify);
                            break;
                        }
                        catch (WaitHandleCannotBeOpenedException) when (++attempts < 3)
                        { /* Object may disappear between Create and Open. */ }
                    }
                }
            }
            else created = new Mutex(false, name);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new IOException("Cannot access the application-wide mutex. Another instance may be running or the current account lacks permission.", ex);
        }

        var lease = new InstanceLease(created);
        try
        {
            try { lease.owns = lease.mutex.WaitOne(0); }
            catch (AbandonedMutexException) { lease.owns = true; }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException("Cannot acquire the application-wide mutex. Another instance may be running or access is denied.", ex);
            }
            if (!lease.owns) throw new InstanceAlreadyRunningException();
            return lease;
        }
        catch { lease.Dispose(); throw; }
    }

    public void Dispose()
    {
        if (owns) { mutex.ReleaseMutex(); owns = false; }
        mutex.Dispose();
    }
}
