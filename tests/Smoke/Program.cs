using System.Security.Cryptography;
using System.Text.Json;
using TestDataGenerator.Core;

static void Check(bool value, string msg) { if (!value) throw new Exception(msg); }
var root = Path.Combine(Path.GetTempPath(), "TDG-smoke-" + Guid.NewGuid().ToString("N"));
try {
Check(Generator.NeedsSpaceOverride(100,91,10),"Space guard");
Check(!Generator.NeedsSpaceOverride(100,90,10),"Space boundary");
var ini=root+".ini";
try {
    Settings.Save(ini,new Settings(true,64));
    Check(Settings.Load(ini)==new Settings(true,64),"INI roundtrip");
    File.AppendAllText(ini,"Unknown=true\n");
    bool invalid=false;
    try { Settings.Load(ini); } catch(FormatException) { invalid=true; }
    Check(invalid,"Invalid INI");
} finally { if(File.Exists(ini)) File.Delete(ini); }
using (var lease=InstanceLease.Acquire())
{
    bool refusedOther=Task.Run(()=>{try{using var other=InstanceLease.Acquire();return false;}catch(IOException){return true;}}).GetAwaiter().GetResult();
    Check(refusedOther,"Instance guard");
}
var job = new Job(root, 42, [new(10, 0, 4096, ContentKind.Random, TreeKind.Branch, true), new(3, 32, 32, ContentKind.Mixed, TreeKind.Deep, false, true), new(1,1048593,1048593,ContentKind.Random,TreeKind.Flat)]);
var a = new byte[127]; var b = new byte[127];
Generator.Fill(a, 42, 0, 0, 0, ContentKind.Random);
Check(Convert.ToHexString(SHA256.HashData(a)).ToLowerInvariant()=="96547955f0deca332a3b0e6ac88abfd697ffc51d672c531184e08a333f2d85d4", "Independent AES golden vector");
var first = Generator.Plan(job).First();
Check(first.Path=="g0000/b000000/Ёжик_0000000000.bin" && first.Size==2220,"Golden plan");
Generator.Fill(b.AsSpan(0, 17), 42, 0, 0, 0, ContentKind.Random);
Generator.Fill(b.AsSpan(17), 42, 0, 0, 17, ContentKind.Random);
Check(a.SequenceEqual(b), "Chunk dependence");
Generator.Fill(b, 42, 0, 1, 0, ContentKind.Random);
Check(!a.SequenceEqual(b), "Duplicate stream");
Check(Generator.Plan(job).Where(x=>x.Group==1).Select(x=>x.Size).SequenceEqual(new long[]{31,32,33}), "Boundary");
Generator.Run(job, null, default);
var lines = File.ReadLines(Path.Combine(root,"manifest.jsonl")).Select(x=>JsonDocument.Parse(x)).ToList();
Check(lines.Last().RootElement.GetProperty("status").GetString()=="complete", "Footer");
int count=0;
foreach(var line in lines)
{
    var e=line.RootElement;
    if(e.GetProperty("type").GetString()!="file") continue;
    using var f=File.OpenRead(Path.Combine(root,"data",e.GetProperty("path").GetString()!));
    Check(f.Length==e.GetProperty("size").GetInt64(),"Size");
    Check(Convert.ToHexString(SHA256.HashData(f)).Equals(e.GetProperty("sha256").GetString(),StringComparison.OrdinalIgnoreCase),"SHA");
    count++;
}
Check(count==14,"Count");
bool refused=false;
try { Generator.Run(job,null,default); } catch(IOException) { refused=true; }
Check(refused,"Existing target");
foreach(var line in lines) line.Dispose();
var header = JsonDocument.Parse(File.ReadLines(Path.Combine(root,"manifest.jsonl")).First());
var replay = JobJson.Parse(header.RootElement.GetProperty("job").GetRawText());
Check(replay.Seed==42 && replay.Groups[0].Content==ContentKind.Random,"Manifest roundtrip");
header.Dispose();
foreach (var invalid in new[]{"{}", "{\"output\":\"x\",\"groups\":[]}", "{\"output\":\"x\",\"seed\":0,\"groups\":[{\"count\":1,\"max\":1,\"content\":\"Random\",\"tree\":\"Flat\"}]}"})
{
    bool rejected=false;
    try { JobJson.Parse(invalid); } catch(JsonException) { rejected=true; }
    Check(rejected,"Missing required field");
}
var cancelRoot=root+"-cancel";
try
{
    using var cancel = new CancellationTokenSource();
    bool stopped=false;
    try { Generator.Run(job with { Output=cancelRoot }, _=>cancel.Cancel(), cancel.Token); }
    catch(OperationCanceledException) { stopped=true; }
    Check(stopped,"Cancellation");
    using var footer=JsonDocument.Parse(File.ReadLines(Path.Combine(cancelRoot,"manifest.jsonl")).Last());
    Check(footer.RootElement.GetProperty("status").GetString()=="incomplete","Cancelled footer");
}
finally { if(Directory.Exists(cancelRoot)) Directory.Delete(cancelRoot,true); }
}
finally { if(Directory.Exists(root)) Directory.Delete(root,true); }
Console.WriteLine("Smoke checks passed.");
