using System.Text.Json;
using TestDataGenerator.Core;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
try
{
    using var instance = InstanceLease.Acquire();
    var settings = Settings.Load(Settings.DefaultPath);
    var language = Language.Load(settings,Console.Error.WriteLine);
    if (args.Length < 2 || args.Length > 3 || (args[0] != "preview" && args[0] != "generate") ||
        (args.Length == 3 && (args[0] != "generate" || args[2] != "--allow-disk-full")))
    { Console.Error.WriteLine(language["Usage"]); return 2; }
    var job = JobJson.Parse(File.ReadAllText(args[1]));
    var plan = Generator.Inspect(job, cts.Token);
    bool allowFull = args.Length == 3;
    string root;
    try { root = Generator.ValidateOutput(job,plan,settings,allowFull); }
    catch(SpaceException ex)
    {
        Console.Error.WriteLine($"Estimated bytes: {ex.Estimate}; available bytes: {ex.Available}; reserve: {settings.MinimumFreeBytes}");
        if (args[0] != "generate" || Console.IsInputRedirected || Console.IsOutputRedirected) throw;
        Console.Error.WriteLine(language["SpaceWarning"]);
        if (!string.Equals(Console.ReadLine()?.Trim(),"y",StringComparison.OrdinalIgnoreCase)) return 3;
        cts.Token.ThrowIfCancellationRequested();
        allowFull=true;
        root=Generator.ValidateOutput(job,plan,settings,true);
    }
    Console.WriteLine(JsonSerializer.Serialize(new { root, plan, settings, allowFull }));
    if (args[0] == "preview") return 0;
    if (settings.ForceDiskFlush) Console.Error.WriteLine(language["FlushWarning"]);
    Generator.Run(job,p=>{if(p.Files%1000==0) Console.WriteLine($"Files: {p.Files}; bytes: {p.Bytes}");},cts.Token,settings,allowFull,args);
    Console.WriteLine(language["Complete"]); return 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("Cancelled. Output may be incomplete."); return 3; }
catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
