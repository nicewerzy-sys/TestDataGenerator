# Changelog

## 0.1.0-dev.3 — 2026-12-29
- Shared INI with atomic replacement, safe defaults and strict validation; snapshot settings and CLI arguments in manifest.
- Machine-wide Windows mutex for CLI; GUI will use the same lease. Cross-user/elevated behavior requires testing; non-Windows development mutex is not a machine-wide guarantee.
- Optional forced disk flushing; default batched completion records and deterministic plan header, no per-file intent. No power-loss guarantee. Manifest still resides beside data pending SSD manifest routing.
- Free-space reserve and periodic checks, job-only interactive/explicit override. No physical reservation. Threshold is advisory between checks, not a hard quota.
- Initial external language loader for CLI messages; full extraction of messages and GUI controls pending.
- Added INI, space guard and mutex smoke checks; CI pending. dev.2 Windows CI passed.


## 0.1.0-dev.2 — 2026-12-29
Unreleased engineering revision, based on independent review. 
- Replace SHA256-per-32-byte generation with batched AES-256 counter stream. SHA-256 remains the file digest. Intentional incompatibility with dev.1 synthetic bytes.
- Shared strict JSON options, required group and job fields, explicit null validation, string enums in manifest.
- Flush intent before opening each file and result after closing it. Process termination and power loss are distinct: managed buffers are flushed, OS/device caches are not guaranteed persistent. No per-file forced media flush in default mode; measure separately.
- Windows allocation unit query, per-file rounded data allocation plus 4 KiB estimated metadata and 5% + 1 MiB reserve; not a guarantee. Portable development fallback 4 KiB. Mount points remain refused.
- Refuse potentially incompatible full paths before creating data. Explicit long-path mode and safe cleanup remain pending.
- Retain ancestor checks rather than cache stale safety decisions. No claim of protection against concurrent external directory replacement.
- GUI, full CLI, permissions, cleanup, Local Dataset and SSD diagnostics remain pending.
- Add independent AES golden digest (Python cryptography), golden first path/size, >1 MiB file, manifest replay, missing fields, cancellation and finally cleanup tests. CI and performance of this revision require verification.

## 0.1.0-dev.1 — 2026-12-29
Initial sequential synthetic core, JSON scenario CLI, manifests and smoke CI. Reviewer reported successful Linux and Windows smoke; Random ~34 s/GiB, Mixed ~35 s/GiB, Zero ~1.2 s/GiB on review machine. Findings: slow generator, buffered intent, enum mismatch, missing required fields, excessive disk estimate, missing golden vectors and cancellation coverage.
