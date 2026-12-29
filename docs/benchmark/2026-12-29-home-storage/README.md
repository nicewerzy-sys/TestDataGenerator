# Home storage benchmark — 2026-12-29

This archive records the final home-machine storage benchmark and the freeze decision for TestDataGenerator `0.1.0-dev.5`.

## Read order

1. [Full benchmark report](BENCHMARK-REPORT.md)
2. [Independent Claude review and disposition](CLAUDE-REVIEW.md)
3. [Resume guide](RESUME-GUIDE.md)

## Evidence files

- `generation-results.csv` — generator footer and external timings.
- `verification-results.csv` — physical-file verifier outcomes and measured times where captured.
- `manifest-inventory.csv` — exact manifest names, run IDs, roots and settings.
- `manifest-comparison.txt` — complete one-shot manifest comparison output.
- `Compare-TestDataGenerator-Manifests.ps1` — cleaned PowerShell 5.1-compatible reference implementation of the manifest checks (the exact executed copy is in the local ZIP archive).
- `runs.json` — machine-readable summary.

## Final result

- 10/10 manifests individually valid.
- Five 10k manifests match by `path + size + sha256`.
- Four 100k manifests match by `path + size + sha256`.
- One 1k manifest passed individually; no peer existed for comparison.
- No differences in the comparable groups.
- Project source frozen at `0.1.0-dev.5`; no source changes in the benchmark archive commit.

## Evidence limitation

The ten original JSONL manifests were not attached to the documentation session and are not included here. Their exact filenames and key metadata are preserved in `manifest-inventory.csv`; the aggregate output of the manifest comparison is included. The original files can be added later as a separate evidence bundle if retained on the test machine.

Separate work-PC session: see the repository-root [`TESTING-DEV5-2026-12-29.md`](../../../../TESTING-DEV5-2026-12-29.md). The home-machine benchmark is a separate test series.

Privacy note: the Windows profile-specific manifest directory in the archived comparison output is normalized to `%LOCALAPPDATA%`. Thousands-separator whitespace is normalized to ordinary spaces; numeric values, run IDs, manifest filenames, device mappings, output roots, settings and results are unchanged.
