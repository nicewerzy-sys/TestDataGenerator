# TestDataGenerator

**Current baseline:** `0.1.0-dev.5`  
**Project state:** frozen after manual acceptance and home storage benchmark on 2026-12-29.  
**Release status:** development snapshot, not a production release.

TestDataGenerator is a deterministic synthetic file-dataset generator with a JSON scenario CLI and JSONL manifests. The tested implementation is a sequential synthetic core. It is sufficient for the current purpose of preparing reproducible datasets for Robocopy/RobocopyWCX testing.

## Project status

The `0.1.0-dev.5` source baseline is intentionally frozen. No generator source changes, multithreading, or feature work are planned until a concrete defect or requirement justifies reopening development.

- Tested source commit: `75b4f86838b0e261621ef160610a5a023bfb2a90`
- Pinned GitHub baseline branch: [`baseline/0.1.0-dev.5`](https://github.com/nicewerzy-sys/TestDataGenerator/tree/baseline/0.1.0-dev.5)
- `Generator.cs` blob SHA: `efcd778985c232fb3c6ff56dcb3c4026e5be5487`
- Windows and Ubuntu CI passed on dev.5: [workflow run 52519716057](https://github.com/nicewerzy-sys/TestDataGenerator/actions/runs/52519716057)
- Work-PC manual tests: [`TESTING-DEV5-2026-12-29.md`](TESTING-DEV5-2026-12-29.md)
- Home storage benchmark and freeze record: [`docs/benchmark/2026-12-29-home-storage/`](docs/benchmark/2026-12-29-home-storage/README.md)

The home benchmark tested four physical storage devices. Ten manifests passed individual checks; equivalent five-run 10k and four-run 100k manifest groups matched exactly by relative path, size and recorded SHA-256. See the full report for evidence boundaries and caveats.

## Usage guide

See [`docs/USAGE.md`](docs/USAGE.md) for standalone CLI usage, JSON scenarios, deployment, exit codes and a [PowerShell 5.1 wrapper](examples/Generate-Dataset.ps1).

## Build and run

Requires the .NET 8 SDK.

```powershell
dotnet build src/TestDataGenerator.Cli -c Release
dotnet run --project tests/Smoke -c Release
dotnet run --project src/TestDataGenerator.Cli -- preview examples/small.json
dotnet run --project src/TestDataGenerator.Cli -- generate examples/small.json
```

## Safety and operational notes

- The output directory must be new, absolute, and have an existing parent on a disposable local volume.
- Do not modify the output tree or allow other processes to modify it while running.
- The generated tree is under `data/`.
- The JSONL manifest is written to a per-user manifest directory (LocalApplicationData by default), normally on the system volume rather than the tested destination volume. Configure `General.ManifestDirectory` in `TestDataGenerator.ini` if needed. Prefer an SSD separate from the tested HDD.
- The manifest header is flushed before generation; completed file records are batched every 256 files or 250 ms in normal mode. A reader must ignore an unterminated final JSONL record but reject malformed newline-terminated records. A missing complete footer means the dataset is incomplete.
- Ctrl+C cancels; incomplete files are retained, never silently removed. No resume or overwrite.
- `--allow-disk-full` bypasses the initial free-space estimate and abort threshold for this job only. Free space is still sampled before each file and each 1 MiB write chunk; a low-space warning is written to the manifest, but generation continues until the filesystem rejects a write. This deliberately risky mode can fill the destination volume. It is not a physical reservation or a guarantee against other processes consuming free space.
- `ForceDiskFlush` is opt-in in the shared INI and may severely reduce throughput. The home benchmark confirmed that forced mode flushes each generated file stream and the manifest stream; it does not establish survival of every power-loss scenario.
- ManifestDirectory must be outside the output root. Explicit disk-full mode warns if manifest and output may share a volume. Use a separate volume to retain diagnostics when the target fills.
- Reparse-point ancestors in the output path are refused in this baseline.
- Manifest batch deadlines are checked at file/chunk boundaries, not while a filesystem call blocks.

## Deferred / incomplete design

This is not the complete product described in [`docs/DESIGN.md`](docs/DESIGN.md). The full GUI, richer metadata and permissions, long-path safe mode, Local Dataset, diagnostic logging, and downloader remain pending. Additional acceptance items such as different Windows user sessions, a successful fresh job after crash recovery, and a real disk-full test on a disposable volume remain open.

The project is frozen deliberately, not abandoned. See the resume guide in the benchmark archive before reopening development.
