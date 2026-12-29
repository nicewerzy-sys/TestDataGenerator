# TestDataGenerator
Early development: 0.1.0-dev.3. Requirements: [DESIGN](docs/DESIGN.md).
Not a release; do not use on important data. This increment implements a sequential synthetic core and JSON scenario CLI, not the complete design.

Build with .NET 8 SDK on Windows:
```powershell
dotnet build src/TestDataGenerator.Cli -c Release
dotnet run --project tests/Smoke -c Release
dotnet run --project src/TestDataGenerator.Cli -- preview examples/small.json
dotnet run --project src/TestDataGenerator.Cli -- generate examples/small.json
```
Edit output to an absolute, new directory with an existing parent on a disposable local volume. Do not modify the output tree or allow other processes to modify it while running. The output contains data/ and manifest.jsonl; copy only data/. Preview estimates logical bytes and conservative allocation allowance, not exact disk usage. Ctrl+C cancels; incomplete files are retained, never silently removed. A missing complete footer or an error is not success. No resume or overwrite.
Group fields use bytes, count, Random/Mixed/Repeat/Zero, Flat/Branch/Deep, unicode, boundary (three files, fixed size). JSON is an interim scenario interface; full inline CLI and GUI remain pending. The manifest contains the resolved job, settings and CLI arguments. AES-256 counter stream v1 replaces the incompatible dev.1 stream; throughput must be measured. Default manifest completion records are batched; the deterministic plan header is flushed before data generation. Optional ForceDiskFlush requests file and manifest media flush, not a power-loss guarantee. Long paths are refused until explicit safe mode exists. Windows estimates allocation from volume cluster size plus metadata allowance; non-Windows uses an explicit 4 KiB estimate. See CHANGELOG.md. No independent full verifier, no special NTFS metadata, long-path safety mode, cleanup, Local Dataset, diagnostic SSD logging or downloader yet. Windows smoke CI is configured; results must be checked before declaring any build tested. No guarantee against concurrent external modification of output directories; disposable exclusive test directory only.

## Configuration
The CLI creates TestDataGenerator.ini beside the executable (must be writable). Defaults: ForceDiskFlush=false, MinimumFreeSpaceMiB=1024, UseExternalLanguageFile=false. The shared parser and instance lease are intended for the GUI too. External language support currently covers a subset of CLI messages only. The optional generate flag --allow-disk-full bypasses the space safeguard for this job only; never use on a valuable or system volume. Interactive generation prompts if the estimate violates the reserve; redirected execution refuses unless explicitly overridden. No physical preallocation. Periodic checks cannot guarantee an exact remaining-space threshold. The manifest still lives beside data until SSD routing is implemented. No manual large-scale testing until CI and independent review.
