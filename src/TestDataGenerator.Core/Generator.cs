using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TestDataGenerator.Core;

public enum ContentKind { Random, Mixed, Repeat, Zero }
public enum TreeKind { Flat, Branch, Deep }
public sealed record Group(long Count, long Min, long Max, ContentKind Content, TreeKind Tree, bool Unicode = false, bool Boundary = false);
public sealed record Job(string Output, ulong Seed, IReadOnlyList<Group> Groups);
public sealed record Preview(long Files, long Bytes, long ConservativeBytes);
public sealed record Progress(long Files, long Bytes);
public static class Generator
{
    public const string Algorithm = "sha256-counter-le-v1";
    public const string Version = "0.1.0-dev.1";
    const int BufferSize = 1024 * 1024;
    static readonly string[] Names = ["Ёжик", "Їжак_Єнот_Ґанок_Історія", "Größe", "测试", "テスト", "테스트", "ملف", "בדיקה", "📁", "e\u0301"];

    static ulong Mix(ulong seed, int group, long index)
    {
        Span<byte> input = stackalloc byte[20];
        BinaryPrimitives.WriteUInt64LittleEndian(input, seed);
        BinaryPrimitives.WriteInt32LittleEndian(input[8..], group);
        BinaryPrimitives.WriteInt64LittleEndian(input[12..], index);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(input, hash);
        return BinaryPrimitives.ReadUInt64LittleEndian(hash);
    }

    public static IEnumerable<(string Path, long Size, int Group, long Index)> Plan(Job job)
    {
        for (int g = 0; g < job.Groups.Count; g++)
        {
            var x = job.Groups[g];
            for (long i = 0; i < x.Count; i++)
            {
                long n = x.Boundary ? checked(x.Min + i % 3 - 1) :
                    checked(x.Min + (long)(Mix(job.Seed, g, i) % ((ulong)(x.Max - x.Min) + 1UL)));
                string name = (x.Unicode ? Names[(int)(i % Names.Length)] + "_" : "") +
                    i.ToString("D10", CultureInfo.InvariantCulture) + ".bin";
                string dir = "g" + g.ToString("D4", CultureInfo.InvariantCulture);
                if (x.Tree == TreeKind.Branch) dir += "/b" + (i / 1000).ToString("D6", CultureInfo.InvariantCulture);
                if (x.Tree == TreeKind.Deep) dir += "/a/b/c/d/e/b" + (i / 1000).ToString("D6", CultureInfo.InvariantCulture);
                yield return (dir + "/" + name, n, g, i);
            }
        }
    }

    public static Preview Inspect(Job job, CancellationToken token = default)
    {
        if (job.Groups.Count == 0) throw new ArgumentException("At least one group required.");
        long files = 0, bytes = 0, reserve = 0;
        foreach (var g in job.Groups)
        {
            if (g.Count <= 0 || g.Min < 0 || g.Max < g.Min || !Enum.IsDefined(g.Content) || !Enum.IsDefined(g.Tree))
                throw new ArgumentException("Invalid group.");
            if (g.Boundary && (g.Count != 3 || g.Min != g.Max || g.Min < 1 || g.Min == long.MaxValue))
                throw new ArgumentException("Boundary requires exactly three files and one positive size.");
            files = checked(files + g.Count);
        }
        foreach (var item in Plan(job))
        {
            token.ThrowIfCancellationRequested();
            bytes = checked(bytes + item.Size);
            // Conservative allowance, not a guarantee of filesystem allocation.
            reserve = checked(reserve + item.Size + 65536 + 8192);
        }
        return new(files, bytes, reserve);
    }

    static void CheckAncestors(string path)
    {
        for (DirectoryInfo? d = new(path); d != null; d = d.Parent)
            if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Reparse point not supported in output path: " + d.FullName);
    }

    public static string ValidateOutput(Job job, Preview preview)
    {
        if (!Path.IsPathFullyQualified(job.Output)) throw new ArgumentException("Use an absolute output path.");
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(job.Output));
        var parent = Path.GetDirectoryName(root) ?? throw new IOException("Cannot use volume root.");
        if (!Directory.Exists(parent)) throw new IOException("Output parent must already exist.");
        CheckAncestors(parent);
        if (File.Exists(root) || Directory.Exists(root)) throw new IOException("Output must be a NEW directory.");
        var drive = new DriveInfo(Path.GetPathRoot(root)!);
        if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
            throw new IOException("Only local fixed/removable volumes supported in this build.");
        if (drive.AvailableFreeSpace < preview.ConservativeBytes) throw new IOException("Insufficient estimated free space.");
        if (drive.DriveFormat.Equals("FAT32", StringComparison.OrdinalIgnoreCase) &&
            job.Groups.Any(g => g.Max > uint.MaxValue || (g.Boundary && g.Max >= uint.MaxValue)))
            throw new IOException("FAT32 file size limit exceeded.");
        return root;
    }

    // Hash counter stream, explicit little-endian fields. Buffer boundaries do not change bytes.
    public static void Fill(Span<byte> output, ulong seed, int group, long index, long offset, ContentKind kind)
    {
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (kind == ContentKind.Zero) { output.Clear(); return; }
        if (kind == ContentKind.Repeat) { output.Fill(0x41); return; }
        Span<byte> input = stackalloc byte[28];
        BinaryPrimitives.WriteUInt64LittleEndian(input, seed);
        BinaryPrimitives.WriteInt32LittleEndian(input[8..], group);
        BinaryPrimitives.WriteInt64LittleEndian(input[12..], index);
        Span<byte> hash = stackalloc byte[32];
        int written = 0;
        while (written < output.Length)
        {
            long pos = checked(offset + written);
            BinaryPrimitives.WriteInt64LittleEndian(input[20..], pos / 32);
            SHA256.HashData(input, hash);
            int start = (int)(pos % 32);
            int count = Math.Min(32 - start, output.Length - written);
            hash.Slice(start, count).CopyTo(output[written..]);
            if (kind == ContentKind.Mixed)
                for (int k = 0; k < count; k++) if ((pos + k) % 4096 < 3072) output[written + k] = 0x41;
            written += count;
        }
    }

    static string Stamp() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    static void Record(StreamWriter w, object value)
    {
        w.WriteLine(JsonSerializer.Serialize(value));
    }

    public static void Run(Job original, Action<Progress>? progress, CancellationToken token)
    {
        var job = original with { Groups = original.Groups.ToArray() };
        var preview = Inspect(job, token);
        var root = ValidateOutput(job, preview);
        token.ThrowIfCancellationRequested();
        // Never overwrite. The root must be exclusively controlled by the operator during a run.
        Directory.CreateDirectory(root);
        using var manifest = new StreamWriter(new FileStream(Path.Combine(root, "manifest.jsonl"), FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
        var watch = Stopwatch.StartNew();
        Record(manifest, new { type = "header", status = "incomplete", version = Version, algorithm = Algorithm, started = Stamp(), job, preview });
        manifest.Flush();
        long files = 0, bytes = 0;
        try
        {
            var buffer = new byte[BufferSize];
            var data = Path.Combine(root, "data");
            Directory.CreateDirectory(data);
            foreach (var item in Plan(job))
            {
                token.ThrowIfCancellationRequested();
                var path = Path.Combine(data, item.Path.Replace('/', Path.DirectorySeparatorChar));
                var dir = Path.GetDirectoryName(path)!;
                CheckAncestors(dir);
                Directory.CreateDirectory(dir);
                var started = Stamp();
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                // Record intent before writing, so a failed run identifies a potential partial file.
                Record(manifest, new { type = "intent", path = item.Path, size = item.Size, started });
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.SequentialScan))
                {
                    long pos = 0;
                    while (pos < item.Size)
                    {
                        token.ThrowIfCancellationRequested();
                        int n = (int)Math.Min(buffer.Length, item.Size - pos);
                        Fill(buffer.AsSpan(0, n), job.Seed, item.Group, item.Index, pos, job.Groups[item.Group].Content);
                        stream.Write(buffer, 0, n);
                        hash.AppendData(buffer, 0, n);
                        pos += n;
                    }
                    stream.Flush();
                }
                files++; bytes = checked(bytes + item.Size);
                Record(manifest, new { type = "file", path = item.Path, size = item.Size, sha256 = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(), started, ended = Stamp() });
                if (files % 256 == 0) manifest.Flush();
                progress?.Invoke(new(files, bytes));
            }
            token.ThrowIfCancellationRequested();
            Record(manifest, new { type = "footer", status = "complete", files, bytes, ended = Stamp(), elapsedMs = watch.ElapsedMilliseconds });
            manifest.Flush();
        }
        catch (Exception ex)
        {
            try { Record(manifest, new { type = "footer", status = "incomplete", files, bytes, ended = Stamp(), elapsedMs = watch.ElapsedMilliseconds, error = ex.ToString() }); manifest.Flush(); } catch { }
            throw;
        }
    }
}
