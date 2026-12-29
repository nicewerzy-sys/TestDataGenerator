using System.Text;
using System.Text.Json;

namespace TestDataGenerator.Core;

public static class ManifestReader
{
    // JSONL is append-only. A final line without LF is considered torn and ignored.
    // A malformed line terminated by LF is corruption and must not be silently skipped.
    public static IEnumerable<JsonDocument> ReadCompleteRecords(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        foreach (var record in ReadCompleteRecords(stream)) yield return record;
    }

    public static IEnumerable<JsonDocument> ReadCompleteRecords(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var line = new MemoryStream();
        var buffer = new byte[8192];
        var utf8 = new UTF8Encoding(false, true);
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < read; i++)
            {
                byte value = buffer[i];
                if (value != (byte)'\n')
                {
                    line.WriteByte(value);
                    continue;
                }
                byte[] bytes = line.ToArray();
                line.SetLength(0);
                int length = bytes.Length;
                if (length > 0 && bytes[length - 1] == (byte)'\r') length--;
                if (length == 0) throw new JsonException("Empty JSONL record.");
                yield return JsonDocument.Parse(utf8.GetString(bytes, 0, length));
            }
        }
        // Any bytes remaining in 'line' form an incomplete trailing record and are discarded.
    }
}
