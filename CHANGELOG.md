# Changelog

## 0.1.0-dev.5 — 2026-12-29
- Check pending manifest batches before opening a file and inside the chunk loop, not only at file completion; retain default buffered writes and forced-mode semantics.
- Regression test kills a child during a large file after five completed files and requires exactly five file records, not merely a header.
- Open existing Windows mutex with Synchronize | Modify when Create requests excessive rights; distinguish actual contention from access failure using a dedicated exception. Test exact refusal reason and acquisition after release.
- Reject a manifest directory equal to or nested inside the dataset root before creating directories; reject reparse-point ancestors.
- Warn in CLI and record a header flag when explicit disk-full mode may share a volume with the manifest. Volume comparison is best effort, not physical-disk identification.
- No algorithm or disk-full policy changes. Windows and Ubuntu CI passed (run 52519716057). Manual Windows UAC contention passed in both directions; cross-user sessions and physical HDD benchmarks remain pending. See TESTING-DEV5-2026-12-29.md for the work-machine session. No generator source changes in the documentation follow-up.


## 0.1.0-dev.4 — 2026-12-29
- Remove obsolete unused space-check helper after consolidating safe-mode and explicit disk-full behavior.
- Fix manifest batching: independent manifest timer; free-space monitoring no longer controls flush cadence. Default flush every 256 records or 250 ms; forced mode flushes each completed file.
- Add JSONL recovery reader: complete newline-terminated records are parsed; a torn final unterminated record is ignored; malformed complete records fail loudly.
- Move manifests out of the generated dataset to a configurable per-user manifest directory under LocalApplicationData by default.
- Add a controlled child-process termination smoke test and manifest-tail recovery tests.
- --allow-disk-full bypasses the preflight estimate and abort threshold for this job only; free space is still sampled before each file and each 1 MiB write chunk, with a manifest warning, but generation continues until the filesystem rejects a write. This preserves deliberate disk-full testing without silently disabling monitoring.
- Add a machine-wide Windows mutex ACL for authenticated cross-session/elevation access; translate access-denied cases to actionable errors. Cross-session/elevation behavior still requires Windows manual verification.
- Move INI to per-user application configuration storage; create missing file, reject empty/truncated files, include filename/key/line in parse errors, and permit an unused empty LanguageFile when external localization is disabled.
- Add configurable ManifestDirectory to INI and persist manifests outside the tested target volume by default.
- Add english.lng resource and line-numbered validation; use Cancelled key and report user-facing errors without stack traces.
- Add cross-process mutex, INI/LNG corruption, runtime space guard (mid-job abort in safe mode and monitored continuation in explicit disk-full mode), manifest truncation and process-kill tests.
- Initial CI runs caught and fixed a MutexAcl namespace error, a smoke-harness return-path error and an incomplete LNG test fixture. Latest Windows and Ubuntu CI passed on commit 55665d6 with 0 build warnings/errors; smoke passed on both platforms, including child-process termination, cross-process mutex, torn JSONL recovery, malformed INI/LNG, safe-mode mid-job abort and explicit disk-full monitored continuation. Elevated/cross-session Windows behavior and HDD forced-flush performance still require manual verification; no large-scale testing yet.

## 0.1.0-dev.3 — 2026-12-29
- Shared INI with atomic replacement, safe defaults and strict validation; snapshot settings and CLI arguments in manifest.
- Machine-wide Windows mutex for CLI; GUI will use the same lease. Cross-user/elevated behavior requires testing; non-Windows development mutex is not a machine-wide guarantee.
- Optional forced disk flushing; default batched completion records and deterministic plan header, no per-file intent. No power-loss guarantee. Manifest still resides beside data pending SSD manifest routing.
- Free-space reserve and periodic checks, job-only interactive/explicit override. No physical reservation. Threshold is advisory between checks, not a hard quota.
- Initial external language loader for CLI messages; full extraction of messages and GUI controls pending.
- Added INI, space guard and mutex smoke checks; CI pending. dev.2 Windows CI passed.

## 0.1.0-dev.2 — 2026-12-29
- Replace SHA256-per-32-byte generation with batched AES-256 counter stream. SHA-256 remains the file digest. Intentional incompatibility with dev.1 synthetic bytes.
- Shared strict JSON options, required group and job fields, explicit null validation, string enums in manifest.
- Flush intent before opening each file and result after closing it. Process termination and power loss are distinct: managed buffers are flushed, OS/device caches are not guaranteed persistent. No per-file forced media flush in default mode; measure separately.
- Windows allocation unit query, per-file rounded data allocation plus 4 KiB estimated metadata and 5% + 1 MiB reserve; not a guarantee. Portable development fallback 4 KiB. Mount points remain refused.
- Refuse potentially incompatible full paths before creating data. Explicit long-path mode and safe cleanup remain pending.
- Retain ancestor checks rather than cache stale safety decisions. No claim of protection against concurrent external directory replacement.
- GUI, full CLI, permissions, cleanup, Local Dataset and SSD diagnostics remain pending.
- Add independent AES golden digest, golden first path/size, >1 MiB file, manifest replay, missing fields, cancellation and finally cleanup tests. Windows CI passed.

## 0.1.0-dev.1 — 2026-12-29
Initial sequential synthetic core, JSON scenario CLI, manifests and smoke CI. Reviewer reported successful Linux and Windows smoke; Random ~34 s/GiB, Mixed ~35 s/GiB, Zero ~1.2 s/GiB on review machine. Findings: slow generator, buffered intent, enum mismatch, missing required fields, excessive disk estimate, missing golden vectors and cancellation coverage.
