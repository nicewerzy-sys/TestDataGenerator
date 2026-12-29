using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using TestDataGenerator.Core;

if (args.Length > 0 && args[0] == "--mutex-probe")
{
    try { using var lease = InstanceLease.Acquire(); return 17; }
    catch (InstanceAlreadyRunningException) { return 23; }
    catch (IOException ex) { Console.Error.WriteLine(ex.Message); return 24; }
}
if (args.Length > 0 && args[0] == "--crash-child")
{
    string output = args[1], manifestDirectory = args[2], marker = args[3];
    var settings = new Settings(false, 0, false, "", manifestDirectory);
    var job = new Job(output, 99, [new(5, 4096, 4096, ContentKind.Random, TreeKind.Flat),
        new(1, 8 * 1048576, 8 * 1048576, ContentKind.Random, TreeKind.Flat)]);
    int probes = 0;
    Generator.RunWithSpaceProvider(job, null, CancellationToken.None, settings, false, () =>
    {
        if (++probes == 12) Thread.Sleep(400);
        if (probes == 13)
        {
            File.WriteAllText(marker, "ready");
            Thread.Sleep(Timeout.Infinite);
        }
        return long.MaxValue;
    });
    return 0;
}

static void Check(bool value, string message) { if (!value) throw new Exception(message); }
static Process StartSelf(params string[] childArgs)
{
    string executable = Environment.ProcessPath ?? throw new InvalidOperationException("Cannot locate current process.");
    var info = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
    if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        info.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
    foreach (string arg in childArgs) info.ArgumentList.Add(arg);
    return Process.Start(info) ?? throw new InvalidOperationException("Cannot start child process.");
}

string root = Path.Combine(Path.GetTempPath(), "TDG-smoke-" + Guid.NewGuid().ToString("N"));
string manifests = root + "-manifests";
Directory.CreateDirectory(Path.GetDirectoryName(root)!);
try
{
    Check(Generator.NeedsSpaceOverride(100, 91, 10), "Space preflight threshold");
    Check(!Generator.NeedsSpaceOverride(100, 90, 10), "Space preflight boundary");
    Check(!Generator.HasWriteRoom(100, 50, 51), "Runtime reserve check");
    Check(Generator.HasWriteRoom(100, 50, 0), "Runtime check remains active with zero reserve");
    Check(!Generator.HasWriteRoom(49, 50, 0), "Runtime check prevents a write larger than free space");

    string ini = root + ".ini";
    try
    {
        var configured = new Settings(true, 64, false, "", manifests);
        Settings.Save(ini, configured);
        Check(Settings.Load(ini) == configured, "INI roundtrip");
        File.WriteAllText(ini, "");
        bool emptyRejected = false;
        try { Settings.Load(ini); } catch (FormatException ex) { emptyRejected = ex.Message.Contains(ini); }
        Check(emptyRejected, "Empty INI rejected with filename");
        File.WriteAllText(ini, "[Generation]\nMinimumFreeSpaceMiB=abc\n");
        bool valueRejected = false;
        try { Settings.Load(ini); } catch (FormatException ex) { valueRejected = ex.Message.Contains(ini) && ex.Message.Contains("MinimumFreeSpaceMiB") && ex.Message.Contains("line 2"); }
        Check(valueRejected, "Invalid INI value reports key and line");
        File.WriteAllText(ini, "[General]\nUseExternalLanguageFile=false\nLanguageFile=\n");
        Check(Settings.Load(ini).LanguageFile == "", "Empty unused language path accepted");
        File.WriteAllText(ini, "[General]\nUseExternalLanguageFile=true\nLanguageFile=\n");
        bool languagePathRejected = false;
        try { Settings.Load(ini); } catch (FormatException) { languagePathRejected = true; }
        Check(languagePathRejected, "Empty enabled language path rejected");
    }
    finally { if (File.Exists(ini)) File.Delete(ini); }

    var languageSettings = new Settings(false, 0, true, root + ".lng", manifests);
    File.WriteAllText(languageSettings.LanguageFile, "Usage=Only one key\n");
    string? warning = null;
    var fallback = Language.Load(languageSettings, message => warning = message);
    Check(fallback["Cancelled"] == Language.BuiltIn["Cancelled"] && warning is not null && warning.Contains("missing keys"), "Malformed LNG fallback");
    File.WriteAllText(languageSettings.LanguageFile, "Usage=Good\nComplete=Good\nUnknown=Bad\n");
    warning = null;
    Language.Load(languageSettings, message => warning = message);
    Check(warning is not null && warning.Contains("line"), "LNG validation reports line or missing-key diagnostic");
    File.Delete(languageSettings.LanguageFile);

    using (var lease = InstanceLease.Acquire())
    using (var child = StartSelf("--mutex-probe"))
    {
        Check(child.WaitForExit(10000), "Mutex child timeout");
        Check(child.ExitCode == 23, "Mutex must block a separate process");
    }

    using (var child = StartSelf("--mutex-probe"))
    {
        Check(child.WaitForExit(10000) && child.ExitCode == 17, "Mutex must be acquirable after release");
    }

    var job = new Job(root, 42, [
        new(10, 0, 4096, ContentKind.Random, TreeKind.Branch, true),
        new(3, 32, 32, ContentKind.Mixed, TreeKind.Deep, false, true),
        new(1, 1048593, 1048593, ContentKind.Random, TreeKind.Flat)
    ]);
    var a = new byte[127];
    var b = new byte[127];
    Generator.Fill(a, 42, 0, 0, 0, ContentKind.Random);
    Check(Convert.ToHexString(SHA256.HashData(a)).ToLowerInvariant() ==
        "96547955f0deca332a3b0e6ac88abfd697ffc51d672c531184e08a333f2d85d4", "Independent AES golden vector");
    var first = Generator.Plan(job).First();
    Check(first.Path == "g0000/b000000/Ёжик_0000000000.bin" && first.Size == 2220, "Golden plan");
    Generator.Fill(b.AsSpan(0, 17), 42, 0, 0, 0, ContentKind.Random);
    Generator.Fill(b.AsSpan(17), 42, 0, 0, 17, ContentKind.Random);
    Check(a.SequenceEqual(b), "Chunk independence");
    Generator.Fill(b, 42, 0, 1, 0, ContentKind.Random);
    Check(!a.SequenceEqual(b), "Distinct streams");
    Check(Generator.Plan(job).Where(x => x.Group == 1).Select(x => x.Size).SequenceEqual(new long[] { 31, 32, 33 }), "Boundary");
    foreach (string badDirectory in new[] { root, Path.Combine(root, "nested") })
    {
        bool rejected = false;
        try { Generator.Run(job, null, default, new Settings(false, 0, false, "", badDirectory)); }
        catch (IOException ex) { rejected = ex.Message.Contains("outside the output directory"); }
        Check(rejected && !Directory.Exists(root), "Nested manifest directory rejected before creating output");
    }
    string manifest = Generator.Run(job, null, default, new Settings(false, 0, false, "", manifests));
    var records = ManifestReader.ReadCompleteRecords(manifest).ToList();
    Check(records.Last().RootElement.GetProperty("status").GetString() == "complete", "Complete footer");
    int count = 0;
    foreach (var record in records)
    {
        var element = record.RootElement;
        if (element.GetProperty("type").GetString() != "file") continue;
        using var stream = File.OpenRead(Path.Combine(root, "data", element.GetProperty("path").GetString()!));
        Check(stream.Length == element.GetProperty("size").GetInt64(), "File size");
        Check(Convert.ToHexString(SHA256.HashData(stream)).Equals(element.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase), "File digest");
        count++;
    }
    Check(count == 14, "File count");
    foreach (var record in records) record.Dispose();
    var replayHeader = ManifestReader.ReadCompleteRecords(manifest).First();
    var replay = JobJson.Parse(replayHeader.RootElement.GetProperty("job").GetRawText());
    Check(replay.Seed == 42 && replay.Groups[0].Content == ContentKind.Random, "Manifest job replay");
    replayHeader.Dispose();

    string torn = root + "-torn.jsonl";
    File.WriteAllText(torn, "{\"type\":\"header\"}\n{\"type\":\"file\",\"path\":");
    var tornRecords = ManifestReader.ReadCompleteRecords(torn).ToList();
    Check(tornRecords.Count == 1 && tornRecords[0].RootElement.GetProperty("type").GetString() == "header", "Torn final JSONL line ignored");
    foreach (var record in tornRecords) record.Dispose();
    File.WriteAllText(torn, "{\"broken\":}\n");
    bool corruptInteriorRejected = false;
    try { _ = ManifestReader.ReadCompleteRecords(torn).ToList(); } catch (JsonException) { corruptInteriorRejected = true; }
    Check(corruptInteriorRejected, "Complete malformed JSONL record rejected");
    File.Delete(torn);

    bool refused = false;
    try { Generator.Run(job, null, default, new Settings(false, 0, false, "", manifests)); }
    catch (IOException) { refused = true; }
    Check(refused, "Existing output refused");

    var cancelRoot = root + "-cancel";
    var cancelSettings = new Settings(false, 0, false, "", manifests);
    try
    {
        using var cancel = new CancellationTokenSource();
        bool stopped = false;
        try { Generator.Run(job with { Output = cancelRoot }, _ => cancel.Cancel(), cancel.Token, cancelSettings); }
        catch (OperationCanceledException) { stopped = true; }
        Check(stopped, "Cancellation");
        string cancelManifest = Directory.GetFiles(manifests, Path.GetFileName(cancelRoot) + "-*.jsonl").Single();
        using var footer = ManifestReader.ReadCompleteRecords(cancelManifest).Last();
        Check(footer.RootElement.GetProperty("status").GetString() == "incomplete", "Cancelled footer");
    }
    finally { if (Directory.Exists(cancelRoot)) Directory.Delete(cancelRoot, true); }

    var runtimeRoot = root + "-runtime";
    var runtimeManifests = manifests + "-runtime";
    try
    {
        int probes = 0;
        bool runtimeStopped = false;
        var runtimeJob = new Job(runtimeRoot, 77, [new(2, 4096, 4096, ContentKind.Random, TreeKind.Flat)]);
        try
        {
            Generator.RunWithSpaceProvider(runtimeJob, null, default,
                new Settings(false, 0, false, "", runtimeManifests), false,
                () => Interlocked.Increment(ref probes) <= 2 ? long.MaxValue : 0);
        }
        catch (SpaceException) { runtimeStopped = true; }
        Check(runtimeStopped, "Runtime free-space protection remains active after override");
        string runtimeManifest = Directory.GetFiles(runtimeManifests, "*.jsonl").Single();
        using var runtimeFooter = ManifestReader.ReadCompleteRecords(runtimeManifest).Last();
        Check(runtimeFooter.RootElement.GetProperty("status").GetString() == "incomplete", "Runtime space failure marks dataset incomplete");
        Check(Directory.GetFiles(Path.Combine(runtimeRoot, "data"), "*.bin", SearchOption.AllDirectories).Length == 1,
            "Runtime space failure stops before the next file");
    }
    finally
    {
        if (Directory.Exists(runtimeRoot)) Directory.Delete(runtimeRoot, true);
        if (Directory.Exists(runtimeManifests)) Directory.Delete(runtimeManifests, true);
    }

    var overrideRoot = root + "-override";
    var overrideManifests = manifests + "-override";
    try
    {
        int probes = 0;
        var overrideJob = new Job(overrideRoot, 78, [new(1, 4096, 4096, ContentKind.Random, TreeKind.Flat)]);
        string overrideManifest = Generator.RunWithSpaceProvider(overrideJob, null, default,
            new Settings(false, 0, false, "", overrideManifests), true,
            () => { Interlocked.Increment(ref probes); return 0; });
        var overrideRecords = ManifestReader.ReadCompleteRecords(overrideManifest).ToList();
        Check(probes >= 2, "Override mode continues monitoring free space");
        Check(overrideRecords.Any(r => r.RootElement.GetProperty("type").GetString() == "space-warning"),
            "Override mode records low-space warning");
        Check(overrideRecords.Last().RootElement.GetProperty("status").GetString() == "complete",
            "Override mode allows generation to proceed while free space is monitored");
        foreach (var record in overrideRecords) record.Dispose();
    }
    finally
    {
        if (Directory.Exists(overrideRoot)) Directory.Delete(overrideRoot, true);
        if (Directory.Exists(overrideManifests)) Directory.Delete(overrideManifests, true);
    }

    var crashRoot = root + "-crash";
    var crashManifestDir = manifests + "-crash";
    var marker = root + "-crash-ready";
    Directory.CreateDirectory(crashManifestDir);
    using (var child = StartSelf("--crash-child", crashRoot, crashManifestDir, marker))
    {
        var wait = Stopwatch.StartNew();
        while (!File.Exists(marker) && !child.HasExited && wait.Elapsed < TimeSpan.FromSeconds(30))
            Thread.Sleep(10);
        Check(File.Exists(marker), "Crash child reached controlled termination point");
        child.Kill(true);
        Check(child.WaitForExit(10000), "Crash child termination");
    }
    string crashManifest = Directory.GetFiles(crashManifestDir, "*.jsonl").Single();
    File.AppendAllText(crashManifest, "{\"type\":\"file\",\"path\":");
    var crashRecords = ManifestReader.ReadCompleteRecords(crashManifest).ToList();
    Check(crashRecords.Count(r => r.RootElement.GetProperty("type").GetString() == "file") == 5,
        "All five previously completed files must survive a kill during the next large file");
    Check(Directory.GetFiles(Path.Combine(crashRoot, "data", "g0000")).Length == 5, "Five completed files exist");
    Check(crashRecords.All(r => r.RootElement.TryGetProperty("type", out _)), "Crash manifest records parse");
    Check(!crashRecords.Any(r => r.RootElement.TryGetProperty("status", out var status) && status.GetString() == "complete"), "Killed job is not complete");
    foreach (var record in crashRecords) record.Dispose();

    Console.WriteLine("Smoke checks passed.");
    return 0;
}
finally
{
    if (Directory.Exists(root + "-crash")) Directory.Delete(root + "-crash", true);
    if (Directory.Exists(root)) Directory.Delete(root, true);
    if (Directory.Exists(manifests)) Directory.Delete(manifests, true);
    if (Directory.Exists(manifests + "-crash")) Directory.Delete(manifests + "-crash", true);
    if (File.Exists(root + "-crash-ready")) File.Delete(root + "-crash-ready");
}
