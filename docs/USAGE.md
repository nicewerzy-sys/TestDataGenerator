# TestDataGenerator — usage (0.1.0-dev.5)

This guide applies to the frozen dev.5 CLI. No GUI or additional command-line switches are required. Use disposable test data and a new output directory for every generation.

## 1. Installation

Build from the repository root with the .NET 8 SDK:

```powershell
dotnet build src/TestDataGenerator.Cli -c Release
dotnet run --project tests/Smoke -c Release
```

For Windows x64 without an installed .NET 8 runtime, publish a self-contained build:

```powershell
dotnet publish src/TestDataGenerator.Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=embedded -o ./publish/win-x64
```

Keep the external Languages directory with the executable. In the examples below, adjust the executable path/name to match your published or renamed binary (e.g. C:\Tools\TestDataGenerator.exe).

## 2. Direct use (no wrapper)

Save the following as job.json. JSON paths require escaped backslashes. The output directory must not exist, its parent must exist, and the path must be absolute.

```json
{
  "output": "E:\\TDG-small-01",
  "seed": 42,
  "groups": [
    {
      "count": 100,
      "min": 4096,
      "max": 65536,
      "content": "Random",
      "tree": "Branch",
      "unicode": true,
      "boundary": false
    }
  ]
}
```

From CMD (or a terminal with the executable on PATH):

```bat
C:\Tools\TestDataGenerator.exe preview job.json
C:\Tools\TestDataGenerator.exe generate job.json
```

Run generate only if preview succeeds (exit 0). Preview validates the scenario and destination and prints JSON describing the plan and effective settings; it does not generate the dataset. In PowerShell, use the call operator for a quoted executable path: `& 'C:\Tools\TestDataGenerator.exe' preview .\job.json`.

Without publishing, the same commands work through the SDK:

```powershell
dotnet run --project src/TestDataGenerator.Cli -- preview job.json
dotnet run --project src/TestDataGenerator.Cli -- generate job.json
```

### Scenario fields

| Field | Meaning |
|---|---|
| output | New absolute output root |
| seed | Seed for deterministic generation |
| groups | Array of file groups |
| count | Number of files in the group |
| min, max | File-size bounds in bytes (not MB or MiB) |
| content | Content profile; Random used in storage tests, Mixed also shown in examples/small.json |
| tree | Directory layout; Branch used in storage tests, Deep also shown in examples/small.json |
| unicode | Enable Unicode names |
| boundary | Enable boundary-size variation; false for ordinary benchmark ranges |

Use the repository's example for a multi-group scenario. This table documents the exercised profiles, not an exhaustive enumeration of supported values.

For the copy benchmark scenario use count=800, min=1048576, max=67108864, seed=42 and the same Random/Branch flags. Expected mean volume is about 25.4 GiB for uniform sizes; actual volume in the 2026-12-30 run was 25.94 GiB. For small-file stress testing use count=100000, min=4096, max=65536. Always check preview and free space; do not assume expected size is a reservation.

## 3. PowerShell wrapper (Windows PowerShell 5.1)

A standalone example is provided in [Generate-Dataset.ps1](../examples/Generate-Dataset.ps1). Save it locally, inspect it, and run:

```powershell
.\Generate-Dataset.ps1 -Exe 'C:\Tools\TestDataGenerator.exe' -Parent 'E:\' -Count 800 -MinBytes 1MB -MaxBytes 64MB
```

For a small smoke dataset:

```powershell
.\Generate-Dataset.ps1 -Exe 'C:\Tools\TestDataGenerator.exe' -Parent 'E:\' -Count 100 -MinBytes 4KB -MaxBytes 64KB
```

The wrapper creates a unique scenario file in TEMP, runs preview and generate sequentially, checks each exit code, measures generation wall-clock time, and compares the actual file count with the requested count. It reports the actual total bytes and dataset path. It does not copy, delete, overwrite, flush caches, or bypass disk-space protection. The configuration is retained for reproducibility. PowerShell size literals use binary units: 1MB = 1048576 bytes. If a trusted downloaded script is blocked by RemoteSigned, inspect it first and use Unblock-File on that file only.

## 4. Output and validation

Generated files live in OUTPUT/data. The CLI prints the manifest path at completion; by default manifests are stored under per-user LocalApplicationData, not inside the dataset. Keep the JSON scenario and JSONL manifest together with benchmark records. The wrapper's count and total-size checks are preliminary, not SHA-256 validation. For integrity checks compare relative paths, individual lengths and actual SHA-256 against manifest file records and require a complete footer. Ignore only an unterminated final JSONL record; malformed complete records are errors. See the [home benchmark archive](benchmark/2026-12-29-home-storage/README.md) for verifier and evidence.

## 5. Exit codes and safety

| Exit | Meaning |
|---|---|
| 0 | Preview or generation succeeded |
| 1 | Configuration, validation, generation or other failure |
| 2 | Invalid CLI arguments |
| 3 | Cancelled or interactive low-space override declined |
| 4 | Another generator instance is running |

Ctrl+C requests cancellation. Partial data is retained. Never reuse an existing output root; no resume or overwrite. Keep other applications away from the generated tree while generating. Do not use system or valuable data directories as output roots.

The shared TestDataGenerator.ini supports General.ManifestDirectory (must be outside the output root) and ForceDiskFlush (opt-in; keep false for normal benchmark comparisons unless explicitly testing flush). Record effective settings from preview/manifest. Forced flush can reduce speed and does not guarantee power-loss survival.

The CLI accepts generate job.json --allow-disk-full, but this is a dangerous diagnostic option for disposable volumes only; it bypasses space safeguards and can fill the target. The wrapper intentionally never passes it. Interactive direct generation can also offer a low-space override; decline unless deliberately testing a disposable volume.

## 6. Benchmark interpretation

Generator elapsed time is not copy throughput. External Stopwatch time includes process startup/shutdown; manifest generation time is a different metric. Cache, background load, output/manifest device placement and ForceDiskFlush affect results. Keep these conditions and exact scenario parameters with each result. The dev.5 source remains frozen; this documentation and example wrapper do not modify the generator. The wrapper is a new example, not yet independently executed on Windows.
