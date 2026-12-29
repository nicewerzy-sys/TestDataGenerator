# TestDataGenerator
Early development: 0.1.0-dev.5. Requirements: [DESIGN](docs/DESIGN.md).
Not a release; do not use on important data. This increment implements a sequential synthetic core and JSON scenario CLI, not the complete design.

Build with .NET 8 SDK:
~~~powershell
dotnet build src/TestDataGenerator.Cli -c Release
dotnet run --project tests/Smoke -c Release
dotnet run --project src/TestDataGenerator.Cli -- preview examples/small.json
dotnet run --project src/TestDataGenerator.Cli -- generate examples/small.json
~~~

The output directory must be new, absolute, and have an existing parent on a disposable local volume. Do not modify the output tree or allow other processes to modify it while running. The generated tree is under data/. The JSONL manifest is written to a per-user manifest directory (LocalApplicationData by default), normally on the system volume rather than the tested destination volume. Configure General.ManifestDirectory in TestDataGenerator.ini if needed. Prefer an SSD separate from the tested HDD. The manifest header is flushed before generation; completed file records are batched every 256 files or 250 ms. A reader must ignore an unterminated final JSONL record but reject malformed newline-terminated records. A missing complete footer means the dataset is incomplete.

Ctrl+C cancels; incomplete files are retained, never silently removed. No resume or overwrite. The --allow-disk-full option bypasses the initial free-space estimate and abort threshold for this job only. Free space is still sampled before each file and each 1 MiB write chunk; a low-space warning is written to the manifest, but generation continues until the filesystem rejects a write. This deliberately risky mode can fill the destination volume. It is not a physical reservation or a guarantee against other processes consuming free space. Forced disk flush is opt-in in the shared INI and may severely reduce throughput.

The CLI and future GUI use one INI at the per-user application config location. The application-wide mutex prevents concurrent instances. External English language file support is optional; built-in English remains the fallback. Full GUI, metadata and permissions, long-path safe mode, Local Dataset, diagnostic logging and downloader remain pending. Windows and Ubuntu CI passed on commit 55665d6. Elevated/cross-session mutex behavior and HDD forced-flush performance still require manual verification; use disposable data only.

ManifestDirectory must be outside the output root. Explicit disk-full mode warns if manifest and output may share a volume. Use a separate volume to retain diagnostics when the target fills. Manifest batch deadlines are checked at file/chunk boundaries, not while a filesystem call blocks. dev.5 CI pending; prior CI results refer to dev.4.
