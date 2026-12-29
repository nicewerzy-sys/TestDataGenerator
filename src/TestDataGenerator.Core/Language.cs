using System.Text;
namespace TestDataGenerator.Core;
public sealed class Language
{
    static readonly Dictionary<string,string> English = new(StringComparer.Ordinal)
    {
        ["Usage"]="Usage: TestDataGenerator preview|generate job.json [--allow-disk-full]",
        ["Complete"]="Complete. Independently verify manifest before using dataset.",
        ["Cancelled"]="Cancelled. Output may be incomplete.",
        ["SpaceWarning"]="Continuing may completely fill the destination drive. Generate anyway? [y/N]",
        ["FlushWarning"]="Forced disk flushing may significantly reduce generation speed, especially on HDDs."
    };
    readonly IReadOnlyDictionary<string,string> strings;
    Language(IReadOnlyDictionary<string,string> strings) { this.strings=strings; }
    public string this[string key] => strings[key];
    public static Language Load(Settings settings, Action<string> warning)
    {
        if (!settings.UseExternalLanguageFile) return new(English);
        try
        {
            var entries = new Dictionary<string,string>(StringComparer.Ordinal);
            var path = Path.GetFullPath(settings.LanguageFile,AppContext.BaseDirectory);
            foreach (var raw in File.ReadLines(path,new UTF8Encoding(false,true)))
            {
                var line=raw.Trim();
                if (line.Length==0 || line.StartsWith('#') || line.StartsWith(';')) continue;
                int i=line.IndexOf('=');
                if (i<=0 || !English.ContainsKey(line[..i].Trim()) || string.IsNullOrWhiteSpace(line[(i+1)..]) ||
                    !entries.TryAdd(line[..i].Trim(),line[(i+1)..].Trim()))
                    throw new FormatException("Invalid language entry.");
            }
            if (entries.Count!=English.Count) throw new FormatException("Incomplete language file.");
            return new(entries);
        }
        catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        { warning("External language file rejected; using built-in English. " + ex.Message); return new(English); }
    }
}
