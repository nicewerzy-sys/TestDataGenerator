# TestDataGenerator — resume guide

This file is intended to let a future session resume the project after a long pause without repeating the investigation.

## Current state

- Project: `nicewerzy-sys/TestDataGenerator`
- Frozen tested version: `0.1.0-dev.5`
- Tested source commit: `75b4f86838b0e261621ef160610a5a023bfb2a90`
- `Generator.cs` blob SHA: `efcd778985c232fb3c6ff56dcb3c4026e5be5487`
- Documentation-only commit before this archive: `2a45819a0d299c8e8981a6341407c67e7690f427`
- Home benchmark date: 2026-12-29
- Home benchmark result: all ten manifests individually valid; 10k and 100k cross-manifest groups identical by path, size and SHA-256.
- Project status: frozen; no source changes in the benchmark archive commit.
- Next active engineering phase: RobocopyWCX, not generator optimisation.

## Read these files first

1. `README.md` — current project and freeze status.
2. `TESTING-DEV5-2026-12-29.md` — separate work-PC build, publish, mutex and crash test session.
3. `docs/benchmark/2026-12-29-home-storage/BENCHMARK-REPORT.md` — full home storage benchmark.
4. `docs/benchmark/2026-12-29-home-storage/CLAUDE-REVIEW.md` — independent review and disposition.
5. This file — resume steps.

## Preserve the baseline

Do not silently change `0.1.0-dev.5`. Before any future generator work:
- use the GitHub branch `baseline/0.1.0-dev.5`, which points directly to the exact tested source commit above (or check out the commit SHA directly);
- verify `src/TestDataGenerator.Core/Generator.cs` has blob SHA `efcd778985c232fb3c6ff56dcb3c4026e5be5487`;
- distinguish source commits from documentation-only commits;
- create a new development branch and version/increment for new code;
- retain the current benchmark and comparison artifacts as immutable historical evidence.

The home benchmark used seed 42, `Random`, `Branch`, Unicode names, 4,096–65,536-byte files, and counts 1k/10k/100k. Algorithm ID: `aes256-ctr-le-v1`.

## What has been established

- Four home-machine storage devices were tested: Samsung SSD 980, ADATA XPG GAMMIX S70 BLADE, Seagate ST1000DM010, Seagate ST4000DM004.
- Ten JSONL manifests were individually validated.
- Five 10k manifests (including Flush ON/OFF) matched exactly.
- Four 100k manifests matched exactly.
- The 1k Samsung run passed individually but had no peer for cross-comparison.
- The separate per-run physical-file verifier reported PASS with zero hash/size errors and zero unrecorded files for the recorded runs.
- ForceDiskFlush source semantics were inspected: per-file forced flush for generated file stream and manifest stream; manifest resides on C:.
- Windows write-cache caveat and limitations are documented.
- The generator benchmark does not determine Robocopy `/MT` or `/J`.

## What remains open (not a reason to reopen now)

- Full GUI and other features in `docs/DESIGN.md`.
- Richer metadata/permissions, long-path safe mode, Local Dataset, diagnostic logging, downloader.
- Cross-Windows-user-session behaviour.
- A successful fresh job after crash recovery.
- Real disk-full test on a disposable volume.
- Any further acceptance items listed in `TESTING-DEV5-2026-12-29.md`.

These are known deferred or incomplete areas. Do not rewrite history to imply that the home benchmark completed them.

## Raw manifests

The original JSONL manifests were stored under:

`%LOCALAPPDATA%\TestDataGenerator\Manifests`

Their exact filenames, run IDs, output roots and key header/footer values are in `manifest-inventory.csv`. The aggregate comparison output is `manifest-comparison.txt`.

The original ten JSONL files were not uploaded into the documentation session and are not included in this archive. If they are still present on the original test machine and a future archive requires the raw records, copy the exact files listed in the inventory into a separate evidence bundle. Do not regenerate them merely to recreate the archive.

## Next phase: RobocopyWCX

Use the P1/P2/P3 copy-test matrix in `BENCHMARK-REPORT.md`. Start each copy into an empty destination, preserve logs and exit codes, independently verify destination content, alternate test order, and use repeated runs with median/spread. Include functional cancellation and recovery tests, not just throughput.

## Reopen generator development only when

- a concrete defect is found;
- a new required workload cannot be expressed by the frozen generator;
- a new feature has a clear requirement and acceptance test.

If reopening, branch from the frozen source baseline and record the reason, new version, source diff, tests, and updated benchmark separately.
