using System.Text.Json;
using TestDataGenerator.Core;

Language language = Language.BuiltIn;
try
{
    using var instance = InstanceLease.Acquire();
    Settings settings;
    try { settings = Settings.Load(Settings.DefaultPath); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
    {
        Console.Error.WriteLine($"Configuration error: {ex.Message}");
        return 1;
    }
    language = Language.Load(settings, Console.Error.WriteLine);

    if (args.Length < 2 || args.Length > 3 ||
        (args[0] != "preview" && args[0] != "generate") ||
        (args.Length == 3 && (args[0] != "generate" || args[2] != "--allow-disk-full")))
    {
        Console.Error.WriteLine(language["Usage"]);
        return 2;
    }

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
    var job = JobJson.Parse(File.ReadAllText(args[1]));
    var plan = Generator.Inspect(job, cts.Token);
    bool allowFull = args.Length == 3;
    if (allowFull) Console.Error.WriteLine(language["OverrideWarning"]);

    string root;
    try { root = Generator.ValidateOutput(job, plan, settings, allowFull); }
    catch (SpaceException ex)
    {
        Console.Error.WriteLine($"Estimated bytes plus reserve: {ex.Required}; available bytes: {ex.Available}.");
        if (args[0] != "generate" || Console.IsInputRedirected || Console.IsOutputRedirected) throw;
        Console.Error.WriteLine(language["SpaceWarning"]);
        if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase)) return 3;
        cts.Token.ThrowIfCancellationRequested();
        allowFull = true;
        Console.Error.WriteLine(language["OverrideWarning"]);
        root = Generator.ValidateOutput(job, plan, settings, true);
    }

    Console.WriteLine(JsonSerializer.Serialize(new { root, plan, settings, allowFull }));
    if (args[0] == "preview") return 0;
    if (allowFull && Generator.ManifestMayShareVolume(root, settings))
        Console.Error.WriteLine("WARNING: Manifest and output may share a volume. Disk-full errors may prevent writing the final manifest record. Use a separate volume.");
    if (settings.ForceDiskFlush) Console.Error.WriteLine(language["FlushWarning"]);
    string manifest = Generator.Run(job,
        p => { if (p.Files % 1000 == 0) Console.WriteLine($"Files: {p.Files}; bytes: {p.Bytes}"); },
        cts.Token, settings, allowFull, args);
    Console.WriteLine(language["Complete"]);
    Console.WriteLine($"{language["ManifestLocation"]}: {manifest}");
    return 0;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine(language["Cancelled"]);
    return 3;
}
catch (InstanceAlreadyRunningException)
{
    Console.Error.WriteLine(language["AlreadyRunning"]);
    return 4;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"{language["GenerationFailed"]}: {ex.Message}");
    return 1;
}
