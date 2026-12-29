# dev.5 manual acceptance — 2026-12-29

Tested source: 75b4f86838b0e261621ef160610a5a023bfb2a90. Windows 11 work PC, Apacer AS350 SATA SSDs: C: 512 GB (system), E: 128 GB. Both are SSDs, not HDDs. User-reported console evidence; no independent file-content audit yet.

## Build
.NET 10 SDK/runtime present, .NET 8 runtime absent. Initial framework-dependent smoke launch failed; self-contained smoke publication fixed the deployment prerequisite. Release build, bundled .NET 8 smoke checks, self-contained win-x64 single-file publication and CLI startup succeeded. User confirmed clean output. Accepted publication options: PublishSingleFile=true, IncludeNativeLibrariesForSelfExtract=true, PublishTrimmed=false, DebugType=embedded. Keep Languages external. Four CA1416 warnings remain on Windows mutex ACL calls; address platform annotations in a later code revision, do not suppress globally. No source changes for this session. CI previously passed Windows and Ubuntu: https://github.com/nicewerzy-sys/TestDataGenerator/actions/runs/52519716057

## Performance
Seed 42, Random, Branch, Unicode, no boundary variation, 4096–65536 bytes. Manifest on system SSD. User toggled ForceDiskFlush in INI and restored false afterwards; header values not independently inspected. All five footers complete.

| Dataset | Files | Bytes | Flush | elapsedMs |
|---|---:|---:|---|---:|
| Desktop/TDG-Test-01 | 1000 | 34952862 | off | 779 |
| Desktop/TDG-Test-02 | 100000 | 3482504106 | off | 63424 |
| E:/TDG-Test-03 | 100000 | 3482504106 | off | 32233 |
| Desktop/TDG-Test-04-Flush | 1000 | 34952862 | on | 1675 |
| E:/TDG-Test-05-Flush | 1000 | 34952862 | on | 1399 |

Single runs; not physical media throughput, cache and background load uncontrolled. Equal byte counts do not prove equal content. E: 1000-file flush-off comparison missing.

## Mutex and crash
06-Mutex: standard process first, elevated preview second: exact message "TestDataGenerator is already running.", exit 4.
07-Mutex-Reverse: elevated first, standard preview second: same message, exit 4. Completion footers of first processes not supplied.
08-Crash: 200000-file job forcibly terminated; subsequent preview returned 1 rather than 4 (existing-output rejection expected, exact error not supplied). Manifest TDG-Test-08-Crash-5ff4145c70894848a894252d9496e04d.jsonl: no footer in reported tail, torn final JSON record. 47678 physical files vs 47666 apparently complete file records counted by regex, difference 12, 99.975% count ratio. Preliminary pass only: no strict LF/JSON validation, path matching or hash verification. Process kill is not power loss.

## Handoff
Keep E:/TDG-Test-05-Flush and E:/TDG-Test-08-Crash plus manifests on work PC if possible; other test datasets may be removed after processes exit. Actual cleanup not confirmed. Home session uses new distinct output roots; work datasets are not assumed accessible there. Keep dev.5 source frozen pending remaining acceptance: different Windows user sessions, successful fresh job after crash, real disk-full only on disposable volume, HDD/NVMe tests, independent verifier. Prioritize independent verifier (read-only, deterministic expected plan, strict JSONL complete records, actual SHA256 and sizes, missing/partial/unrecorded/unexpected classification), then diagnostic logging. No premature parallelism/optimization; RobocopyWCX remains deferred. No full acceptance claim yet.
