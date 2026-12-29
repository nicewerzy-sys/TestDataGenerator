using System.Text.Json;
using System.Text.Json.Serialization;
using TestDataGenerator.Core;

if (args.Length != 2 || (args[0] != "preview" && args[0] != "generate"))
{
    Console.Error.WriteLine("Usage: TestDataGenerator preview|generate job.json");
    return 2;
}
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
try
{
    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    var job = JsonSerializer.Deserialize<Job>(File.ReadAllText(args[1]), options) ?? throw new ArgumentException("Empty job.");
    var plan = Generator.Inspect(job, cts.Token);
    var root = Generator.ValidateOutput(job, plan);
    Console.WriteLine(JsonSerializer.Serialize(new { root, plan }));
    if (args[0] == "preview") return 0;
    Generator.Run(job, p => { if (p.Files % 1000 == 0) Console.WriteLine($"Files: {p.Files}; bytes: {p.Bytes}"); }, cts.Token);
    Console.WriteLine("Complete. Independently verify manifest before using dataset.");
    return 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("Cancelled. Output may be incomplete."); return 3; }
catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
