using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TestDataGenerator.Core;

public enum ContentKind { Random, Mixed, Repeat, Zero }
public enum TreeKind { Flat, Branch, Deep }
public sealed record Group([property: JsonRequired] long Count, [property: JsonRequired] long Min,
    [property: JsonRequired] long Max, [property: JsonRequired] ContentKind Content,
    [property: JsonRequired] TreeKind Tree, bool Unicode = false, bool Boundary = false);
public sealed record Job([property: JsonRequired] string Output, [property: JsonRequired] ulong Seed,
    [property: JsonRequired] IReadOnlyList<Group> Groups);
public sealed record Preview(long Files, long Bytes, long ConservativeBytes);
public sealed record Progress(long Files, long Bytes);

public static class JobJson
{
    public static JsonSerializerOptions Options { get; } = Create();
    static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
    public static Job Parse(string json) =>
        JsonSerializer.Deserialize<Job>(json, Options) ?? throw new JsonException("Empty job.");
}

public static class Generator
{
    public const string Algorithm = "aes256-ctr-le-v1";
    public const string Version = "0.1.0-dev.5";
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
            var group = job.Groups[g];
            for (long i = 0; i < group.Count; i++)
            {
                long size = group.Boundary ? checked(group.Min + i % 3 - 1) :
                    checked(group.Min + (long)(Mix(job.Seed, g, i) % ((ulong)(group.Max - group.Min) + 1UL)));
                string name = (group.Unicode ? Names[(int)(i % Names.Length)] + "_" : "") +
                    i.ToString("D10", CultureInfo.InvariantCulture) + ".bin";
                string dir = "g" + g.ToString("D4", CultureInfo.InvariantCulture);
                if (group.Tree == TreeKind.Branch) dir += "/b" + (i / 1000).ToString("D6", CultureInfo.InvariantCulture);
                if (group.Tree == TreeKind.Deep) dir += "/a/b/c/d/e/b" + (i / 1000).ToString("D6", CultureInfo.InvariantCulture);
                yield return (dir + "/" + name, size, g, i);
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
        foreach (var group in job.Groups)
        {
            if (group is null || group.Count <= 0 || group.Min < 0 || group.Max < group.Min ||
                !Enum.IsDefined(group.Content) || !Enum.IsDefined(group.Tree))
                throw new ArgumentException("Invalid group.");
            if (group.Boundary && (group.Count != 3 || group.Min != group.Max || group.Min < 1 || group.Min == long.MaxValue))
                throw new ArgumentException("Boundary requires exactly three files and one positive size.");
            files = checked(files + group.Count);
        }
        foreach (var item in Plan(job))
        {
            token.ThrowIfCancellationRequested();
            bytes = checked(bytes + item.Size);
            long allocated = checked((item.Size / cluster + (item.Size % cluster == 0 ? 0 : 1)) * cluster);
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
        if (!OperatingSystem.IsWindows()) return 4096;
        string root = Path.GetPathRoot(Path.GetFullPath(output))!;
        if (!GetDiskFreeSpaceW(root, out uint sectors, out uint bytes, out _, out _) || sectors == 0 || bytes == 0)
            throw new IOException("Cannot query allocation unit.",
                new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
        return checked((long)sectors * bytes);
    }

    static void CheckAncestors(string path)
    {
        for (DirectoryInfo? directory = new(path); directory != null; directory = directory.Parent)
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Reparse point not supported in output path: " + directory.FullName);
    }

    public static string ValidateOutput(Job job, Preview preview, Settings? settings = null, bool allowFull = false)
    {
        settings ??= Settings.Default;
        if (!Path.IsPathFullyQualified(job.Output)) throw new ArgumentException("Use an absolute output path.");
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(job.Output));
        string parent = Path.GetDirectoryName(root) ?? throw new IOException("Cannot use volume root.");
        if (!Directory.Exists(parent)) throw new IOException("Output parent must already exist.");
        CheckAncestors(parent);
        if (File.Exists(root) || Directory.Exists(root)) throw new IOException("Output must be a NEW directory.");
        ValidateManifestDirectory(root, settings);
        var drive = new DriveInfo(Path.GetPathRoot(root)!);
        if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
            throw new IOException("Only local fixed/removable volumes supported in this build.");
        if (!allowFull && NeedsSpaceOverride(drive.AvailableFreeSpace, preview.ConservativeBytes, settings.MinimumFreeBytes))
            throw new SpaceException(drive.AvailableFreeSpace, checked(preview.ConservativeBytes + settings.MinimumFreeBytes));
        if (drive.DriveFormat.Equals("FAT32", StringComparison.OrdinalIgnoreCase) &&
            job.Groups.Any(group => group.Max > uint.MaxValue || (group.Boundary && group.Max >= uint.MaxValue)))
            throw new IOException("FAT32 file size limit exceeded.");
        return root;
    }

    static bool ContainsPath(string parent, string path)
    {
        string relative = Path.GetRelativePath(parent, path);
        return relative == "." || (!Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal));
    }

    static string ValidateManifestDirectory(string root, Settings settings)
    {
        if (!Path.IsPathFullyQualified(settings.ManifestDirectory))
            throw new IOException("ManifestDirectory must be an absolute path.");
        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(settings.ManifestDirectory));
        if (ContainsPath(root, directory))
            throw new IOException("ManifestDirectory must be outside the output directory.");
        CheckAncestors(directory);
        return directory;
    }

    // Best effort: unknown identity is treated conservatively as a warning.
    public static bool ManifestMayShareVolume(string root, Settings settings)
    {
        string directory = ValidateManifestDirectory(root, settings);
        if (OperatingSystem.IsWindows())
            return string.Equals(Path.GetPathRoot(root), Path.GetPathRoot(directory), StringComparison.OrdinalIgnoreCase);
        string? Mount(string path) => DriveInfo.GetDrives()
            .Select(d => Path.TrimEndingDirectorySeparator(d.Name))
            .Where(m => ContainsPath(m, path))
            .OrderByDescending(m => m.Length).FirstOrDefault();
        string? a = Mount(root), b = Mount(directory);
        return a is null || b is null || a == b;
    }

    public static bool NeedsSpaceOverride(long available, long estimate, long minimum) =>
        available < minimum || estimate > available - minimum;

    public static bool HasWriteRoom(long available, long nextWrite, long reserve) =>
        available >= nextWrite && available - nextWrite >= reserve;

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
            long position = checked(offset + written);
            int skip = (int)(position % 16);
            int take = Math.Min(batch - skip, output.Length - written);
            int blocks = (skip + take + 15) / 16;
            var input = counters[..(blocks * 16)];
            input.Clear();
            for (int i = 0; i < blocks; i++)
                BinaryPrimitives.WriteInt64LittleEndian(input[(i * 16)..], position / 16 + i);
            aes.EncryptEcb(input, encrypted[..input.Length], PaddingMode.None);
            encrypted.Slice(skip, take).CopyTo(output[written..]);
            if (kind == ContentKind.Mixed)
            {
                int k = 0;
                while (k < take)
                {
                    int phase = (int)((position + k) % 4096);
                    int n = Math.Min(take - k, phase < 3072 ? 3072 - phase : 4096 - phase);
                    if (phase < 3072) output.Slice(written + k, n).Fill(0x41);
                    k += n;
                }
            }
            written += take;
        }
    }

    static string Stamp() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    static void Record(StreamWriter writer, object value) =>
        writer.WriteLine(JsonSerializer.Serialize(value, JobJson.Options));

    public static string Run(Job original, Action<Progress>? progress, CancellationToken token,
        Settings? settings = null, bool allowFull = false, string[]? command = null) =>
        RunCore(original, progress, token, settings, allowFull, command, null);

    internal static string RunWithSpaceProvider(Job original, Action<Progress>? progress, CancellationToken token,
        Settings settings, bool allowFull, Func<long> availableSpaceProvider) =>
        RunCore(original, progress, token, settings, allowFull, null, availableSpaceProvider);

    static string RunCore(Job original, Action<Progress>? progress, CancellationToken token,
        Settings? settings, bool allowFull, string[]? command, Func<long>? availableSpaceProvider)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (original.Groups is null) throw new ArgumentException("Groups required.");
        var job = original with { Groups = original.Groups.ToArray() };
        var preview = Inspect(job, token);
        settings ??= Settings.Default;
        string root = ValidateOutput(job, preview, settings, allowFull);
        string manifestDirectory = ValidateManifestDirectory(root, settings);
        bool manifestVolumeWarning = allowFull && ManifestMayShareVolume(root, settings);
        Directory.CreateDirectory(manifestDirectory);
        string manifestPath = Path.Combine(manifestDirectory,
            $"{Path.GetFileName(root)}-{Guid.NewGuid():N}.jsonl");
        using var manifestStream = new FileStream(manifestPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var manifest = new StreamWriter(manifestStream, new UTF8Encoding(false), 4096, true);
        var watch = Stopwatch.StartNew();
        Record(manifest, new { type = "header", status = "incomplete", version = Version,
            algorithm = Algorithm, started = Stamp(), job, preview, settings, allowFull, command, manifestPath, manifestVolumeWarning });
        manifest.Flush();
        if (settings.ForceDiskFlush) manifestStream.Flush(true);

        long files = 0, bytes = 0;
        try
        {
            Directory.CreateDirectory(root);
            string data = Path.Combine(root, "data");
            Directory.CreateDirectory(data);
            var buffer = new byte[BufferSize];
            var drive = new DriveInfo(Path.GetPathRoot(root)!);
            Func<long> getAvailableSpace = availableSpaceProvider ?? (() => drive.AvailableFreeSpace);
            bool spaceWarningWritten = false;
            void CheckSpace(long nextWrite)
            {
                long available = getAvailableSpace();
                if (allowFull)
                {
                    if (!spaceWarningWritten && (available < settings.MinimumFreeBytes || available < nextWrite))
                    {
                        Record(manifest, new { type = "space-warning", availableBytes = available,
                            minimumFreeBytes = settings.MinimumFreeBytes, nextWriteBytes = nextWrite,
                            time = Stamp(), overrideEnabled = true });
                        manifest.Flush();
                        if (settings.ForceDiskFlush) manifestStream.Flush(true);
                        spaceWarningWritten = true;
                    }
                    return;
                }
                if (!HasWriteRoom(available, nextWrite, settings.MinimumFreeBytes))
                    throw new SpaceException(available, checked(nextWrite + settings.MinimumFreeBytes));
            }
            var manifestWatch = Stopwatch.StartNew();
            long flushedFiles = 0;
            void FlushCompletedRecords(bool force = false)
            {
                if (files == flushedFiles) return;
                if (!force && files - flushedFiles < 256 && manifestWatch.ElapsedMilliseconds < 250) return;
                manifest.Flush();
                if (settings.ForceDiskFlush) manifestStream.Flush(true);
                flushedFiles = files;
                manifestWatch.Restart();
            }

            foreach (var item in Plan(job))
            {
                token.ThrowIfCancellationRequested();
                FlushCompletedRecords();
                CheckSpace(4096);
                string path = Path.Combine(data, item.Path.Replace('/', Path.DirectorySeparatorChar));
                string directory = Path.GetDirectoryName(path)!;
                CheckAncestors(directory);
                Directory.CreateDirectory(directory);
                string started = Stamp();
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, BufferSize, FileOptions.SequentialScan))
                {
                    long position = 0;
                    while (position < item.Size)
                    {
                        token.ThrowIfCancellationRequested();
                        int count = (int)Math.Min(buffer.Length, item.Size - position);
                        CheckSpace(count);
                        FlushCompletedRecords();
                        Fill(buffer.AsSpan(0, count), job.Seed, item.Group, item.Index, position,
                            job.Groups[item.Group].Content);
                        stream.Write(buffer, 0, count);
                        hash.AppendData(buffer, 0, count);
                        position += count;
                    }
                    stream.Flush(settings.ForceDiskFlush);
                }

                files++;
                bytes = checked(bytes + item.Size);
                Record(manifest, new { type = "file", path = item.Path, size = item.Size,
                    sha256 = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(),
                    started, ended = Stamp() });

                FlushCompletedRecords(settings.ForceDiskFlush);
                progress?.Invoke(new(files, bytes));
            }

            token.ThrowIfCancellationRequested();
            Record(manifest, new { type = "footer", status = "complete", files, bytes,
                ended = Stamp(), elapsedMs = watch.ElapsedMilliseconds });
            manifest.Flush();
            if (settings.ForceDiskFlush) manifestStream.Flush(true);
            return manifestPath;
        }
        catch (Exception ex)
        {
            try
            {
                Record(manifest, new { type = "footer", status = "incomplete", files, bytes,
                    ended = Stamp(), elapsedMs = watch.ElapsedMilliseconds, error = ex.ToString() });
                manifest.Flush();
                if (settings.ForceDiskFlush) manifestStream.Flush(true);
            }
            catch { }
            throw;
        }
    }
}
