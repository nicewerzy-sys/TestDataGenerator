using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Runtime.InteropServices;

namespace TestDataGenerator.Core;

public enum ContentKind { Random, Mixed, Repeat, Zero }
public enum TreeKind { Flat, Branch, Deep }
public sealed record Group([property: JsonRequired] long Count, [property: JsonRequired] long Min, [property: JsonRequired] long Max, [property: JsonRequired] ContentKind Content, [property: JsonRequired] TreeKind Tree, bool Unicode = false, bool Boundary = false);
public sealed record Job([property: JsonRequired] string Output, [property: JsonRequired] ulong Seed, [property: JsonRequired] IReadOnlyList<Group> Groups);
public sealed record Preview(long Files, long Bytes, long ConservativeBytes);
public sealed record Progress(long Files, long Bytes);
public static class JobJson
{
    public static JsonSerializerOptions Options { get; } = Create();
    static JsonSerializerOptions Create()
    {
        var o = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        o.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        o.MakeReadOnly(populateMissingResolver: true);
        return o;
    }
    public static Job Parse(string json) => JsonSerializer.Deserialize<Job>(json, Options) ?? throw new JsonException("Empty job.");
}
public static class Generator
{
    public const string Algorithm = "aes256-ctr-le-v1";
    public const string Version = "0.1.0-dev.3";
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
        ArgumentNullException.ThrowIfNull(job);
        if (string.IsNullOrWhiteSpace(job.Output)) throw new ArgumentException("Output required.");
        if (job.Groups is null || job.Groups.Count == 0) throw new ArgumentException("At least one group required.");
        long files = 0, bytes = 0, reserve = 0;
        long cluster = AllocationUnit(job.Output);
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(job.Output));
        foreach (var g in job.Groups)
        {
            if (g is null || g.Count <= 0 || g.Min < 0 || g.Max < g.Min || !Enum.IsDefined(g.Content) || !Enum.IsDefined(g.Tree))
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
            long allocated = checked((item.Size / cluster + (item.Size % cluster == 0 ? 0 : 1)) * cluster);
            // Data allocation plus estimated directory, file and manifest overhead.
            reserve = checked(reserve + allocated + 4096);
            string full = Path.Combine(root, "data", item.Path.Replace('/', Path.DirectorySeparatorChar));
            if (full.Length >= 260 || Path.GetDirectoryName(full)!.Length >= 248)
                throw new IOException("Long path mode is not implemented; refused: " + full);
        }
        return new(files, bytes, checked(reserve + reserve / 20 + 1048576));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetDiskFreeSpaceW(string root, out uint sectors, out uint bytes, out uint free, out uint total);

    static long AllocationUnit(string output)
    {
        if (!Path.IsPathFullyQualified(output)) throw new ArgumentException("Use an absolute output path.");
        if (!OperatingSystem.IsWindows()) return 4096; // Explicit estimate for portable development tests.
        string root = Path.GetPathRoot(Path.GetFullPath(output))!;
        if (!GetDiskFreeSpaceW(root, out uint sectors, out uint bytes, out _, out _) || sectors == 0 || bytes == 0)
            throw new IOException("Cannot query allocation unit.", new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
        return checked((long)sectors * bytes);
    }

    static void CheckAncestors(string path)
    {
        for (DirectoryInfo? d = new(path); d != null; d = d.Parent)
            if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Reparse point not supported in output path: " + d.FullName);
    }

    public static string ValidateOutput(Job job, Preview preview, Settings? settings = null, bool allowFull = false)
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
        if (!allowFull && NeedsSpaceOverride(drive.AvailableFreeSpace, preview.ConservativeBytes, (settings ?? Settings.Default).MinimumFreeBytes)) throw new SpaceException(drive.AvailableFreeSpace, preview.ConservativeBytes);
        if (drive.DriveFormat.Equals("FAT32", StringComparison.OrdinalIgnoreCase) &&
            job.Groups.Any(g => g.Max > uint.MaxValue || (g.Boundary && g.Max >= uint.MaxValue)))
            throw new IOException("FAT32 file size limit exceeded.");
        return root;
    }

    public static bool NeedsSpaceOverride(long available, long estimate, long minimum) =>
        available < minimum || estimate > available - minimum;

    // AES-256 ECB over explicit 128-bit counter blocks implements CTR.
    // Key = SHA256(seed LE64 || group LE32 || index LE64).
    // Counter = block index LE64 || zero LE64. No cryptographic security claim.
    public static void Fill(Span<byte> output, ulong seed, int group, long index, long offset, ContentKind kind)
    {
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (output.IsEmpty) return;
        _ = checked(offset + output.Length - 1);
        if (kind == ContentKind.Zero) { output.Clear(); return; }
        if (kind == ContentKind.Repeat) { output.Fill(0x41); return; }
        if (kind != ContentKind.Random && kind != ContentKind.Mixed) throw new ArgumentOutOfRangeException(nameof(kind));
        Span<byte> material = stackalloc byte[20];
        BinaryPrimitives.WriteUInt64LittleEndian(material, seed);
        BinaryPrimitives.WriteInt32LittleEndian(material[8..], group);
        BinaryPrimitives.WriteInt64LittleEndian(material[12..], index);
        using var aes = Aes.Create();
        aes.Key = SHA256.HashData(material);
        const int batch = 16384;
        Span<byte> counters = stackalloc byte[batch];
        Span<byte> encrypted = stackalloc byte[batch];
        int written = 0;
        while (written < output.Length)
        {
            long pos = checked(offset + written);
            int skip = (int)(pos % 16);
            int take = Math.Min(batch - skip, output.Length - written);
            int blocks = (skip + take + 15) / 16;
            var input = counters[..(blocks * 16)];
            input.Clear();
            for (int i = 0; i < blocks; i++)
                BinaryPrimitives.WriteInt64LittleEndian(input[(i * 16)..], pos / 16 + i);
            aes.EncryptEcb(input, encrypted[..input.Length], PaddingMode.None);
            encrypted.Slice(skip, take).CopyTo(output[written..]);
            if (kind == ContentKind.Mixed)
            {
                int k = 0;
                while (k < take)
                {
                    int phase = (int)((pos + k) % 4096);
                    int n = Math.Min(take - k, phase < 3072 ? 3072 - phase : 4096 - phase);
                    if (phase < 3072) output.Slice(written + k, n).Fill(0x41);
                    k += n;
                }
            }
            written += take;
        }
    }

    static string Stamp() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    static void Record(StreamWriter w, object value)
    {
        w.WriteLine(JsonSerializer.Serialize(value, JobJson.Options));
    }

    public static void Run(Job original, Action<Progress>? progress, CancellationToken token, Settings? settings = null, bool allowFull = false, string[]? command = null)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (original.Groups is null) throw new ArgumentException("Groups required.");
        var job = original with { Groups = original.Groups.ToArray() };
        var preview = Inspect(job, token);
        settings ??= Settings.Default;
        var root = ValidateOutput(job, preview, settings, allowFull);
        var drive = new DriveInfo(Path.GetPathRoot(root)!);
        token.ThrowIfCancellationRequested();
        // Never overwrite. The root must be exclusively controlled by the operator during a run.
        Directory.CreateDirectory(root);
        using var manifest = new StreamWriter(new FileStream(Path.Combine(root, "manifest.jsonl"), FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
        var watch = Stopwatch.StartNew();
        Record(manifest, new { type = "header", status = "incomplete", version = Version, algorithm = Algorithm, started = Stamp(), job, preview, settings, allowFull, command });
        manifest.Flush();
        if (settings.ForceDiskFlush) ((FileStream)manifest.BaseStream).Flush(true);
        long files = 0, bytes = 0;
        try
        {
            var buffer = new byte[BufferSize];
            var spaceWatch = Stopwatch.StartNew();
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
                // The flushed header contains the deterministic expected plan.
                if (!allowFull && (files == 0 || spaceWatch.ElapsedMilliseconds >= 250))
                {
                    if (NeedsSpaceOverride(drive.AvailableFreeSpace, item.Size, settings.MinimumFreeBytes))
                        throw new IOException("Free-space safeguard reached.");
                    spaceWatch.Restart();
                }
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.SequentialScan))
                {
                    long pos = 0;
                    while (pos < item.Size)
                    {
                        token.ThrowIfCancellationRequested();
                        int n = (int)Math.Min(buffer.Length, item.Size - pos);
                        Fill(buffer.AsSpan(0, n), job.Seed, item.Group, item.Index, pos, job.Groups[item.Group].Content);
                        if (!allowFull && spaceWatch.ElapsedMilliseconds >= 250)
                        {
                            if (NeedsSpaceOverride(drive.AvailableFreeSpace, n, settings.MinimumFreeBytes))
                                throw new IOException("Free-space safeguard reached.");
                            spaceWatch.Restart();
                        }
                        stream.Write(buffer, 0, n);
                        hash.AppendData(buffer, 0, n);
                        pos += n;
                    }
                    stream.Flush(settings.ForceDiskFlush);
                }
                files++; bytes = checked(bytes + item.Size);
                Record(manifest, new { type = "file", path = item.Path, size = item.Size, sha256 = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(), started, ended = Stamp() });
                if (settings.ForceDiskFlush || files % 256 == 0 || spaceWatch.ElapsedMilliseconds >= 250) manifest.Flush();
                if (settings.ForceDiskFlush) ((FileStream)manifest.BaseStream).Flush(true);
                progress?.Invoke(new(files, bytes));
            }
            token.ThrowIfCancellationRequested();
            Record(manifest, new { type = "footer", status = "complete", files, bytes, ended = Stamp(), elapsedMs = watch.ElapsedMilliseconds });
            manifest.Flush();
            if (settings.ForceDiskFlush) ((FileStream)manifest.BaseStream).Flush(true);
        }
        catch (Exception ex)
        {
            try { Record(manifest, new { type = "footer", status = "incomplete", files, bytes, ended = Stamp(), elapsedMs = watch.ElapsedMilliseconds, error = ex.ToString() }); manifest.Flush(); } catch { }
            throw;
        }
    }
}
