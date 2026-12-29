using System.Security.Cryptography;
using System.Text.Json;
using TestDataGenerator.Core;

static void Check(bool value, string msg) { if (!value) throw new Exception(msg); }
var root = Path.Combine(Path.GetTempPath(), "TDG-smoke-" + Guid.NewGuid().ToString("N"));
var job = new Job(root, 42, [new(10, 0, 4096, ContentKind.Random, TreeKind.Branch, true), new(3, 32, 32, ContentKind.Mixed, TreeKind.Deep, false, true)]);
var a = new byte[127]; var b = new byte[127];
Generator.Fill(a, 42, 0, 0, 0, ContentKind.Random);
Generator.Fill(b.AsSpan(0, 17), 42, 0, 0, 0, ContentKind.Random);
Generator.Fill(b.AsSpan(17), 42, 0, 0, 17, ContentKind.Random);
Check(a.SequenceEqual(b), "Chunk dependence");
Generator.Fill(b, 42, 0, 1, 0, ContentKind.Random);
Check(!a.SequenceEqual(b), "Duplicate stream");
Check(Generator.Plan(job).TakeLast(3).Select(x=>x.Size).SequenceEqual(new long[]{31,32,33}), "Boundary");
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
Check(count==13,"Count");
bool refused=false;
try { Generator.Run(job,null,default); } catch(IOException) { refused=true; }
Check(refused,"Existing target");
foreach(var line in lines) line.Dispose();
Directory.Delete(root,true);
Console.WriteLine("Smoke checks passed.");
