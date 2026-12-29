# TestDataGenerator
Early development: 0.1.0-dev.2. Requirements: [DESIGN](docs/DESIGN.md).
Not a release; do not use on important data. This increment implements a sequential synthetic core and JSON scenario CLI, not the complete design.

Build with .NET 8 SDK on Windows:
```powershell
dotnet build src/TestDataGenerator.Cli -c Release
dotnet run --project tests/Smoke -c Release
dotnet run --project src/TestDataGenerator.Cli -- preview examples/small.json
dotnet run --project src/TestDataGenerator.Cli -- generate examples/small.json
```
Edit output to an absolute, new directory with an existing parent on a disposable local volume. Do not modify the output tree or allow other processes to modify it while running. The output contains data/ and manifest.jsonl; copy only data/. Preview estimates logical bytes and conservative allocation allowance, not exact disk usage. Ctrl+C cancels; incomplete files are retained, never silently removed. A missing complete footer or an error is not success. No resume or overwrite.
Group fields use bytes, count, Random/Mixed/Repeat/Zero, Flat/Branch/Deep, unicode, boundary (three files, fixed size). JSON is an interim scenario interface; full inline CLI and GUI remain pending. The manifest contains the resolved job, not the full original command yet. AES-256 counter stream v1 replaces the incompatible dev.1 stream; throughput must be measured. Manifest intent and completion records are flushed to the OS per file, not to persistent media; no power-loss durability guarantee. Long paths are refused until explicit safe mode exists. Windows estimates allocation from volume cluster size plus metadata allowance; non-Windows uses an explicit 4 KiB estimate. See CHANGELOG.md. No independent full verifier, no special NTFS metadata, long-path safety mode, cleanup, Local Dataset, diagnostic SSD logging or downloader yet. Windows smoke CI is configured; results must be checked before declaring any build tested. No guarantee against concurrent external modification of output directories; disposable exclusive test directory only.
