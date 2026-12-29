using System.Text;

namespace TestDataGenerator.Core;

public sealed class Language
{
    static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        ["Usage"] = "Usage: TestDataGenerator preview|generate job.json [--allow-disk-full]",
        ["Complete"] = "Generation completed. Independently verify the manifest before using the dataset.",
        ["Cancelled"] = "Generation cancelled. Output may be incomplete.",
        ["SpaceWarning"] = "The estimate exceeds the free-space safeguard. Continuing may fill the destination drive. Generate anyway? [y/N]",
        ["FlushWarning"] = "Forced disk flushing may significantly reduce generation speed, especially when creating many small files on HDDs.",
        ["OverrideWarning"] = "The initial free-space safeguard is bypassed for this job only. Free space is monitored, but generation continues until the filesystem rejects a write.",
        ["AlreadyRunning"] = "TestDataGenerator is already running.",
        ["GenerationFailed"] = "Generation failed",
        ["ManifestLocation"] = "Manifest",
        ["ExternalLanguageRejected"] = "External language file rejected; using built-in English."
    };

    readonly IReadOnlyDictionary<string, string> strings;
    Language(IReadOnlyDictionary<string, string> strings) { this.strings = strings; }
    public string this[string key] => strings[key];
    public static Language BuiltIn { get; } = new(English);

    public static Language Load(Settings settings, Action<string> warning)
    {
        if (!settings.UseExternalLanguageFile) return BuiltIn;
        string path = settings.LanguageFile;
        if (!Path.IsPathFullyQualified(path)) path = Path.GetFullPath(path, AppContext.BaseDirectory);
        try
        {
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            int lineNumber = 0;
            foreach (var raw in File.ReadLines(path, new UTF8Encoding(false, true)))
            {
                lineNumber++;
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
                int split = line.IndexOf('=');
                if (split <= 0)
                    throw new FormatException($"line {lineNumber}: expected key=value.");
                string key = line[..split].Trim();
                string value = line[(split + 1)..].Trim();
                if (!English.ContainsKey(key))
                    throw new FormatException($"line {lineNumber}: unknown key '{key}'.");
                if (string.IsNullOrWhiteSpace(value))
                    throw new FormatException($"line {lineNumber}: empty value for '{key}'.");
                if (!entries.TryAdd(key, value))
                    throw new FormatException($"line {lineNumber}: duplicate key '{key}'.");
            }
            var missing = English.Keys.Except(entries.Keys, StringComparer.Ordinal).ToArray();
            if (missing.Length != 0)
                throw new FormatException("missing keys: " + string.Join(", ", missing));
            return new Language(entries);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        {
            warning($"{BuiltIn["ExternalLanguageRejected"]} '{path}': {ex.Message}");
            return BuiltIn;
        }
    }
}
