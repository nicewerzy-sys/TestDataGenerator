# TestDataGenerator 0.1.0-dev.5 — Home Storage Benchmark and Freeze Record

**Test date:** 2026-12-29  
**Report status:** Final archival report for the home-machine storage benchmark  
**Project status:** Frozen at the tested `0.1.0-dev.5` source baseline; not a release and not a claim of complete product acceptance  
**Repository:** https://github.com/nicewerzy-sys/TestDataGenerator  
**Tested source commit:** `75b4f86838b0e261621ef160610a5a023bfb2a90`  
**Documentation-only follow-up commit before this archive:** `2a45819a0d299c8e8981a6341407c67e7690f427`  
**Core source blob (`Generator.cs`):** `efcd778985c232fb3c6ff56dcb3c4026e5be5487`

---

## 1. Executive conclusion

On 29 December 2026, TestDataGenerator `0.1.0-dev.5` was used to generate deterministic file datasets on four physical storage devices in a Windows 11 desktop. The workloads covered 1,000, 10,000 and 100,000 files, with a separate `ForceDiskFlush=true` run on each of two devices.

The completed datasets were independently checked against their per-run JSONL manifests. A subsequent one-shot manifest audit validated all ten manifests and compared equivalent datasets across devices.

**Key result: the 10,000-file datasets (five manifests, including Flush ON and OFF) matched exactly by relative path, size and SHA-256; the 100,000-file datasets (four manifests) also matched exactly.** All ten manifests passed individual structural/count/byte-total checks. The single 1,000-file run passed its individual check but had no peer dataset for cross-comparison.

The combination of per-run physical-file verification and cross-manifest SHA-256 comparison provides strong evidence that the fixed-seed workload generated the same file content and tree on the tested devices. The manifest comparison itself does not reread physical files; it compares SHA-256 values recorded during generation. The earlier independent physical-file verifier results remain a separate layer of evidence.

The benchmark provides a useful, reproducible source-data baseline for the next Robocopy/RobocopyWCX testing phase. It does **not** establish an intrinsic speed ranking of the drives, an optimal `/MT` value, an optimal `/J` policy, or a general storage-performance result.

The project is now deliberately frozen. No multithreading, GUI, optimisation, or other feature work is being added at this stage. The tested source is preserved so development can resume later without confusing new code with the benchmarked baseline.

## 2. Scope and intended use

The experiment was created to prepare known, reproducible datasets for later copy testing, especially workloads containing many small files.

This benchmark measures **file generation**. It does not measure file copying. A Robocopy run additionally involves source reads, destination writes, copy scheduling, metadata handling, buffering, concurrency, and the interaction of two volumes.

The results are intended to:
- establish the exact workload used for later copy tests;
- verify that the generator can reproduce the same workload on different local storage devices;
- provide a baseline for observing generator behaviour under buffered and forced-flush modes;
- preserve enough evidence and context to resume the project months later.

The results must not be used as:
- a general ranking of SSDs and HDDs;
- a sequential read/write throughput benchmark;
- proof of power-loss durability;
- evidence that the generator has completed every item in its original design;
- a basis for selecting Robocopy `/MT` or `/J` settings without direct copy tests.

## 3. Tested source and provenance

### 3.1 Exact baseline

| Item | Value |
|---|---|
| Product version in manifests | `0.1.0-dev.5` |
| Generator algorithm identifier | `aes256-ctr-le-v1` |
| Tested source commit | `75b4f86838b0e261621ef160610a5a023bfb2a90` |
| `Generator.cs` blob SHA | `efcd778985c232fb3c6ff56dcb3c4026e5be5487` |
| Documentation-only follow-up before this archive | `2a45819a0d299c8e8981a6341407c67e7690f427` |
| Relationship | `2a45819` is a documentation-only commit whose parent is the tested source commit `75b4f86` |
| CI evidence | Windows and Ubuntu workflow run 52519716057 passed on the dev.5 baseline |

The source file hash for `src/TestDataGenerator.Core/Generator.cs` is identical at `75b4f86` and the later `2a45819` documentation commit. The home benchmark therefore corresponds to the tested source baseline, not to a later source modification.

The manifests themselves record `version`, `algorithm`, `job`, `preview`, `settings`, `allowFull`, `command`, and `manifestPath`. The ten manifests in this benchmark all report version `0.1.0-dev.5` and algorithm `aes256-ctr-le-v1`.

The exact commit is not embedded in each manifest. The commit provenance above is established from the repository history and source blob identity.

### 3.2 Freeze decision

The tested source baseline is frozen at `0.1.0-dev.5`.

This means:
- no further feature development or performance optimisation is planned now;
- no multithreaded generator implementation is being started;
- no source changes are included in this benchmark documentation update;
- the repository remains a development project, not a production release;
- future work must begin from the preserved baseline and be recorded as a new development increment.

The freeze is intentional, not abandonment. The generator already provides the functionality needed for the current test-data preparation purpose. More advanced functionality can be reconsidered later, with the existing design and benchmark evidence retained.

## 4. Host and storage devices

### 4.1 Host platform

| Component | Recorded information |
|---|---|
| Operating system | Windows 11 |
| CPU | Intel Core i5-13600K |
| Memory | DDR5-6000 |
| Tested filesystems | NTFS |
| Project target framework | .NET 8 (`net8.0`) |
| Exact installed runtime patch/build | Not recorded for the home session |
| Minimum free-space reserve | 1,024 MiB |

The exact Windows build, .NET runtime patch version, BIOS, storage-driver versions, power plan, Defender configuration, and background process activity were not recorded for every run.

### 4.2 Tested devices

| Logical disk | Device | Capacity | Role / notes |
|---|---|---:|---|
| Disk 0 | Seagate ST1000DM010 | 1 TB | SATA HDD; temporary target volume letter `X:` |
| Disk 3 | Samsung SSD 980 | 1 TB | NVMe SSD; temporarily assigned `X:` |
| Disk 2 | ADATA XPG GAMMIX S70 BLADE | 512 GB | NVMe system drive `C:` |
| Disk 1 | Seagate ST4000DM004 | 4 TB | SATA HDD; target directories under `D:\` |

Drive letters were not stable device identifiers. `X:` was reused for different physical volumes during the test series. Use the run ID and device model to identify each run, not the drive letter alone.

The Samsung volume was initially mounted at `C:\Extended`. The generator rejected that output path with the explicit error `Reparse point not supported in output path: C:\Extended`. The volume was then assigned a temporary drive letter through Windows Disk Management, and testing proceeded against `X:`.

The 4 TB Seagate volume used `D:`. `D:\Downloads` was a mount point for a different volume, so the test directories were created directly under `D:\` (for example, `D:\TDG-Home-D1-01`) rather than inside `D:\Downloads`.

### 4.3 Model characteristics relevant to interpretation

The Seagate models are not equivalent HDDs:
- Seagate ST1000DM010: 1 TB, 7,200 RPM, CMR recording.
- Seagate ST4000DM004: 4 TB, 5,400 RPM, SMR recording.

These model characteristics are included as context, not as proof of the cause of any measured difference. Official Seagate data sheets:
- [ST1000DM010 — BarraCuda 1 TB data sheet](https://www.seagate.com/www-content/datasheets/pdfs/3-5-barracudaDS1900-14-2007US-en_US.pdf#page=3)
- [ST4000DM004 — BarraCuda 4 TB data sheet](https://www.seagate.com/content/dam/seagate/en/content-fragments/products/datasheets/barracuda-3-5/3-5-barracudaDS2131-3-US2501-en_US.pdf#page=2)

The two drives also differ in capacity, RPM, recording technology, and likely physical layout. The test does not isolate any one of these variables.

### 4.4 Free-space observations

Only selected free-space readings were captured:

| Device | Total size | Free space before test | Approx. free |
|---|---:|---:|---:|
| ADATA XPG S70 BLADE (`C:`) | 510,964,789,248 bytes | 133,980,024,832 bytes | 26.2% |
| Seagate ST4000DM004 (`D:`) | 4,000,785,100,800 bytes | 407,373,717,504 bytes | 10.2% |

Both captured volume queries reported `HealthStatus: Healthy`. Equivalent health-status and free-space evidence was not captured for every device.

The 4 TB Seagate was relatively full. The ADATA was the Windows system volume. Both are important confounding variables.

## 5. Workload definition

All ten home benchmark manifests use the same deterministic workload definition, except for file count and the explicit `ForceDiskFlush` setting:

| Parameter | Value |
|---|---|
| Seed | `42` |
| Content mode | `Random` |
| Directory tree | `Branch` |
| Unicode names | `true` |
| Boundary variation | `false` |
| Minimum file size | 4,096 bytes |
| Maximum file size | 65,536 bytes |
| File counts | 1,000 / 10,000 / 100,000 |
| Minimum free-space reserve | 1,024 MiB |
| External language file | Disabled |
| Language | Built-in English |
| Manifest directory | `%LOCALAPPDATA%\TestDataGenerator\Manifests` |
| `allowFull` | `false` |

The generator algorithm identifier is `aes256-ctr-le-v1`. The algorithm identifier and seed are recorded in the manifest header through the algorithm and job fields. The generator source documents its deterministic content construction; it makes no cryptographic-security claim.

Expected dataset totals:

| Files | Bytes | Decimal size |
|---:|---:|---:|
| 1,000 | 34,952,862 | 34.95 MB |
| 10,000 | 349,977,025 | 349.98 MB |
| 100,000 | 3,482,504,106 | 3.483 GB |

The Preview output showed `allowFull=false` and the planned file count, byte total, conservative space estimate, and effective settings.

## 6. Manifest format and verification layers

### 6.1 Manifest records

The generator writes JSON Lines manifests. The header contains fields including:
- `type`, `status`, `version`, `algorithm`, `started`;
- `job`, `preview`, `settings`, `allowFull`;
- `command`, `manifestPath`, and `manifestVolumeWarning`.

Each file record includes:
- relative `path`;
- expected `size`;
- `sha256`;
- per-file `started` and `ended` timestamps.

The footer includes:
- `type: footer`;
- `status: complete` for successful completion;
- total `files` and `bytes`;
- `ended`;
- `elapsedMs`.

### 6.2 Independent physical-file verification

The per-run independent verification performed during the test series checked the generated dataset against its manifest. The recorded checks included:
1. manifest completeness and JSONL record parsing;
2. expected file existence;
3. actual file size versus manifest size;
4. SHA-256 of actual file contents versus manifest SHA-256;
5. actual file enumeration and detection of unrecorded files;
6. expected, recorded, and actual file counts;
7. recorded and actual byte totals where displayed by that verifier version.

The verifier was a separate PowerShell implementation, not a call back into the generator's own manifest reader. This reduces the risk of simply repeating the generator's own implementation error, but does not make the verifier infallible.

The recorded per-run outcomes were PASS: zero hash/size errors and zero unrecorded files. The exact physical-file verifier script and every raw console transcript were not preserved as individual repository artifacts in this archive; the recorded outcomes are summarized in `verification-results.csv`. The measured verifier timings are preserved only where a stopwatch value was captured.

### 6.3 Cross-manifest comparison

After the per-run verification, a single PowerShell 5.1-compatible script was run against all ten manifests. It:
- discovered all ten expected manifests by run ID;
- checked JSONL termination, JSON parsing, header/footer, footer status;
- validated safe relative paths, duplicate paths, SHA-256 syntax;
- checked record counts and byte totals against footer values;
- checked the expected number of file records for each run;
- checked version consistency;
- compared `path + size + sha256` between equivalent 10k and 100k datasets;
- wrote a complete text report.

**The comparison script did not open, read, or re-hash generated data files on the physical drives.** It compared the per-file hashes already recorded in the manifests. The captured output is the result from the completed test session. The checked-in PowerShell 5.1-compatible script is a cleaned reference implementation of the same validation and comparison checks; it was not re-run after this documentation-only refactor. The exact script used in the session is retained in the accompanying local ZIP archive.

Results:
- 10/10 manifests individually valid;
- 10k group: 5 manifests, 4 comparisons, 0 differences;
- 100k group: 4 manifests, 3 comparisons, 0 differences;
- 1k group: one manifest only; no cross-comparison possible;
- all manifests report `0.1.0-dev.5`;
- overall result: PASS;
- script elapsed time: 98.36 seconds.

The 10k group includes both Flush OFF and Flush ON runs. Their relative paths, sizes, and recorded SHA-256 values match exactly. This confirms that changing the flush setting did not alter the generated dataset for this workload.

### 6.4 What the combined evidence proves — and does not prove

The cross-manifest comparison proves that all equivalent manifests describe identical relative paths, sizes, and SHA-256 values.

Combined with the earlier independent physical-file verification results for each generated dataset, this is strong evidence that the fixed-seed workload produced byte-identical datasets across the tested devices.

The cross-manifest comparison alone does not independently prove that the files currently on each physical volume still match those manifest hashes. That is the job of the separate physical-file verification step. No claim is made about NTFS timestamps, ACLs, alternate data streams, empty directories, or full-volume physical-media durability.

## 7. Raw generation results

All times below are generator footer `elapsedMs`, except the explicitly separate external process column. These are single-run observations.

| Run ID | Device | Files | Bytes | Flush | Generation ms | External ms |
|---|---|---:|---:|---|---:|---:|
| `TDG-Home-D0-02` | Seagate ST1000DM010 | 10,000 | 349,977,025 | OFF | 4,477 | — |
| `TDG-Home-D0-03` | Seagate ST1000DM010 | 100,000 | 3,482,504,106 | OFF | 85,169 | — |
| `TDG-Home-D0-04` | Seagate ST1000DM010 | 10,000 | 349,977,025 | ON | 243,539 | 243,707 |
| `TDG-Home-D3-01` | Samsung SSD 980 | 1,000 | 34,952,862 | OFF | 517 | 630 |
| `TDG-Home-D3-02` | Samsung SSD 980 | 10,000 | 349,977,025 | OFF | 4,420 | 4,551 |
| `TDG-Home-D3-03` | Samsung SSD 980 | 100,000 | 3,482,504,106 | OFF | 56,644 | 56,894 |
| `TDG-Home-D3-04` | Samsung SSD 980 | 10,000 | 349,977,025 | ON | 11,131 | 11,260 |
| `TDG-Home-D2-01` | ADATA XPG GAMMIX S70 BLADE | 100,000 | 3,482,504,106 | OFF | 62,321 | 62,563 |
| `TDG-Home-D1-01` | Seagate ST4000DM004 | 10,000 | 349,977,025 | OFF | 13,719 | 13,862 |
| `TDG-Home-D1-02` | Seagate ST4000DM004 | 100,000 | 3,482,504,106 | OFF | 102,351 | 102,602 |

External time is missing for the two normal ST1000DM010 runs. Missing values are not zero and are not inferred.

### 7.1 Per-file generation time

| Device | 10k run | 100k run |
|---|---:|---:|
| Samsung SSD 980 | 0.442 ms/file | 0.566 ms/file |
| Seagate ST1000DM010 | 0.448 ms/file | 0.852 ms/file |
| Seagate ST4000DM004 | 1.372 ms/file | 1.024 ms/file |
| ADATA XPG S70 BLADE | — | 0.623 ms/file |

The ST4000DM004's per-file time improves from 1.372 ms at 10k to 1.024 ms at 100k, unlike the other devices. This points to a run-specific or workload-size effect, but the available telemetry cannot identify its cause.

## 8. ForceDiskFlush: source inspection and interpretation

### 8.1 What the source actually does

The tested `Generator.cs` implementation was inspected at the exact tested source baseline.

For each completed file:
- the file stream calls `stream.Flush(settings.ForceDiskFlush)`;
- after the file record is written to the manifest, forced mode calls the manifest batch flush path with `force=true`;
- that path calls `manifest.Flush()` and, when forced mode is enabled, `manifestStream.Flush(true)`.

Therefore, in forced mode, each file causes:
1. a forced flush of the generated file stream;
2. a forced flush of the manifest stream after the file record.

There are also forced flushes for the manifest header and final footer. Additional warning records can also trigger a forced manifest flush.

The manifest is stored under `%LOCALAPPDATA%` on the system volume `C:` (ADATA XPG S70 BLADE), not on the tested target volume. Consequently, the HDD Flush ON run includes repeated forced manifest flushes on the ADATA system SSD as well as forced file flushes on the HDD. The Samsung Flush ON run also includes manifest flushes on ADATA plus file flushes on Samsung. The ADATA target run has both target and manifest on the same physical device.

This is an important confounder: the Flush ON results are not a pure comparison of only the target drives.

### 8.2 Measured results

| Device | Flush OFF | Flush ON | ON/OFF ratio | Added time per file (observed) |
|---|---:|---:|---:|---:|
| Seagate ST1000DM010 | 4.477 s | 243.539 s | 54.40× | 23.906 ms |
| Samsung SSD 980 | 4.420 s | 11.131 s | 2.52× | 0.671 ms |

These are one run per condition. They establish a large observed difference for these specific runs, not a general HDD/SSD rule.

### 8.3 Durability limitation

With `ForceDiskFlush=false`, normal buffered I/O may be acknowledged while some data remains in the Windows system cache or other volatile caches. Therefore, generator `elapsedMs` does not prove that all data had reached non-volatile physical media at the time the run ended.

With `ForceDiskFlush=true`, the implementation requests forced flushes through the file and manifest streams. This is not a tested guarantee against every power-loss scenario: no power interruption test was performed, directory metadata is not separately subjected to a documented durability protocol, and device/controller volatile-cache behaviour was not independently tested.

`elapsedMs` starts after preflight planning/validation and manifest stream creation. It includes the initial header write/flush and generation work, but the footer's `elapsedMs` value is captured before the final footer flush completes. It does not include the preflight `Inspect` plan traversal or the final footer flush.

## 9. Independent verification timings

| Device | Files | Verification time | Time per file |
|---|---:|---:|---:|
| ADATA XPG S70 BLADE | 100,000 | 588.550 s | 5.886 ms |
| Seagate ST4000DM004 | 10,000 | 30.349 s | 3.035 ms |
| Seagate ST4000DM004 | 100,000 | 769.876 s | 7.699 ms |

The 100k Seagate verification took approximately **25.37 times** as long as its 10k verification, despite a tenfold file-count increase. Per-file time increased from 3.035 ms to 7.699 ms.

These timings must not be compared as pure drive read throughput. They include PowerShell and filesystem overhead, JSONL parsing, path handling, `Test-Path`, `Get-Item`, file enumeration, opening and closing streams, SHA-256 calculation, Windows caching, and possible antivirus/background activity. The exact verifier implementation used for every timed run was not retained as a standalone source file in this archive.

The 100k ADATA verification took 588.550 seconds despite the device being an NVMe SSD. This strongly suggests that the verifier's per-file overhead and/or other non-throughput factors may be significant, but it does not prove which component dominates. Profiling would be required.

No full cross-device verification performance ranking is justified because only three verifier stopwatch values were captured and the method was not a controlled storage benchmark.

## 10. Derived observations and anomalies

### 10.1 100,000-file generation

Using Samsung SSD 980 (56.644 s) as an arithmetic reference:
- ADATA S70 BLADE: approximately 10.0% longer;
- Seagate ST1000DM010: approximately 50.4% longer;
- Seagate ST4000DM004: approximately 80.7% longer;
- ST4000DM004 was approximately 20.2% slower than ST1000DM010.

These are comparisons of single-run elapsed times, not statistical estimates or intrinsic device ratings.

### 10.2 10,000-file generation

- Samsung SSD 980: 4.420 s;
- Seagate ST1000DM010: 4.477 s;
- Seagate ST4000DM004: 13.719 s.

The Samsung/ST1000DM010 difference is only 0.057 seconds and is not meaningful without repeated trials. The ST4000DM004 took about 3.06 times as long as the ST1000DM010 in this 10k run.

### 10.3 ST4000DM004 anomaly

The 4 TB Seagate result is nonlinear: 13.719 s for 10k files and 102.351 s for 100k, while per-file time improves at the larger workload.

Possible hypotheses, all unproven:
1. transient state in the 10k run (spin-up/parking, initial metadata activity, background writes or antivirus);
2. volume occupancy and fragmentation (only about 10.2% free space was recorded);
3. the lower 5,400 RPM spindle speed compared with the 7,200 RPM ST1000DM010;
4. SMR-related internal management effects.

The SMR explanation is weak for a roughly 350 MB workload unless the drive had relevant prior internal activity or cache/cleanup state. No drive telemetry, SMR state, queue depth, latency trace, or controlled repeated run was captured. Do not attribute the anomaly to SMR as a proven cause.

## 11. Independent Claude review and adopted corrections

An independent review of the benchmark report identified the following important points. The final archive incorporates them:

1. Arithmetic and ratios were recalculated and found consistent.
2. Per-file generation times were added.
3. The ST4000DM004's improving per-file time at 100k was highlighted as a run anomaly, not explained away.
4. The 25.37× verification-time growth for a 10× file-count increase was added.
5. The report now distinguishes manifest comparison from physical-file re-verification.
6. The report now documents that `ForceDiskFlush=true` causes a forced file-stream flush and a forced manifest-stream flush per completed file.
7. The manifest is on the ADATA system volume; forced manifest writes therefore affect the same system SSD during tests targeting other drives.
8. The Windows write-cache caveat is explicit: `elapsedMs` with Flush OFF does not prove physical persistence at completion.
9. The claim that all generation runs had captured `ExitCode=0` was removed. Normal completion output and complete manifests were observed across runs, but explicit external exit codes were not separately recorded for every early run.
10. Version and settings were confirmed in manifest headers; the exact source commit was recovered from repository history and blob identity.
11. The earlier separate Claude 1 GiB test section was removed from the final conclusions. It used a different platform/older implementation and the previous Zero-mode explanation was unsupported.
12. `run_id` was added to the verification CSV to disambiguate repeated workloads on the same device.
13. The public report now clearly distinguishes supported observations from hypotheses and limitations.

The full review disposition is in `CLAUDE-REVIEW.md`.

## 12. Methodological limitations

The following limits remain and must accompany any public interpretation:

- One run per configuration; no medians, standard deviation, confidence intervals, or outlier analysis.
- No controlled cold-cache/warm-cache protocol.
- No CPU, disk queue, latency, throughput, memory pressure, antivirus, or background-process telemetry per run.
- Different free-space/occupancy states; ST4000DM004 was about 90% occupied.
- ADATA was the Windows system volume and also hosted the manifest directory.
- Flush ON includes repeated manifest flushes on ADATA, not only target-device file flushes.
- Windows and device write caches may affect completion timing.
- No power-loss durability experiment.
- Verification script timings include substantial PowerShell/filesystem work and were not collected for all devices.
- The exact physical verifier source and raw output for every run are not all retained in this archive.
- The original ten JSONL manifest files were present on the test machine but were not uploaded into this documentation session. Their exact filenames, output roots, and header values are preserved in `manifest-inventory.csv`; the aggregate comparison output is archived. The raw manifests should be copied into a separate evidence bundle if they are to be preserved in GitHub. Do not infer their contents from the summary report.
- Empty directories, NTFS timestamps, ACLs, alternate data streams, and all aspects of filesystem metadata were not audited.
- A complete product acceptance test was not performed.

## 13. Relevance to RobocopyWCX and proposed next test phase

The generator baseline is sufficient to prepare the current source datasets for Robocopy testing. No generator feature work is required before starting that phase.

The benchmark does not answer Robocopy-specific questions. A minimal copy matrix proposed by the independent review is:

### Dataset shapes

- **S — small-file workload:** 100,000 files, each in the 4–64 KiB range.
- **L — large-file workload:** 8 files of 2 GiB each.

### Priority matrix

**P1: Samsung SSD 980 ↔ Seagate ST1000DM010**, both copy directions.

For S:
- default (no `/MT`);
- `/MT:8`;
- `/MT:32`;
- one additional control `/MT:8 /J`.

For L:
- default and `/MT:8`;
- each tested with and without `/J`.

This gives eight configurations per direction, three repeats each: 24 runs per direction.

**P2: Samsung SSD 980 ↔ ADATA S70 BLADE**, both directions, with explicit note that ADATA is the system volume.

**P3: HDD ↔ HDD**, then a separate ST4000DM004-focused test using the best configurations found in P1.

### Controls and measurements

- Each run starts with an empty destination directory.
- Alternate configuration order to reduce order bias.
- Record source/destination device, filesystem, free space, occupancy, and direction.
- Use consistent cache conditions; a reboot can help standardise Windows cache state but does not guarantee identical internal drive cache/SMR state.
- Log Robocopy output to files; avoid console output distortion (for example `/NFL /NDL` where appropriate).
- Preserve the Robocopy exit code.
- Verify destination content independently after timing.
- Report median and spread from repeated runs.
- Include cancellation, restart, partial-file, and error-recovery behaviour for the plugin, not only throughput.

The generator benchmark must not be used to preselect a winning `/MT` or `/J` configuration.

## 14. TestDataGenerator project status and deferred work

### Frozen baseline

`0.1.0-dev.5` is retained as the tested development baseline for the current workload. It is not a release and is not declared fully complete against the original design.

### Functionality demonstrated in the home benchmark

- CLI `preview` and `generate` workflow;
- JSON job configuration;
- deterministic fixed-seed plan;
- Random content generation;
- Branch directory layout;
- Unicode file names;
- configurable file count and size range;
- minimum free-space reserve;
- optional `ForceDiskFlush`;
- JSONL manifest with version, algorithm, job, settings, per-file SHA-256, and completion footer;
- clear refusal of unsupported reparse-point output paths;
- reproducible outputs across four physical devices for the tested seeds and job definitions.

### Known deferred/incomplete areas

The repository's original design remains the source of truth for unimplemented features. Items explicitly deferred in the existing project documentation include the full GUI, richer metadata/permissions, long-path safe mode, Local Dataset, diagnostic logging, and downloader. Further acceptance work recorded in the work-machine testing handoff includes different Windows user sessions, a fresh successful job after crash recovery, and a real disk-full test on a disposable volume. These were not closed by the home storage benchmark.

Multithreaded generation was discussed as a possible future performance improvement but was deliberately not started. Do not add it as part of the frozen baseline.

## 15. Resume checklist for a future session

When returning to this project after months:

1. Read this report, `CLAUDE-REVIEW.md`, and `RESUME-GUIDE.md`.
2. Read `TESTING-DEV5-2026-12-29.md` for the separate work-PC session.
3. Use the GitHub branch `baseline/0.1.0-dev.5`, which points to the frozen source commit `75b4f86838b0e261621ef160610a5a023bfb2a90`, or check out that commit SHA directly.
4. Do not treat the later documentation commits as source changes; verify `src/TestDataGenerator.Core/Generator.cs` blob SHA `efcd778985c232fb3c6ff56dcb3c4026e5be5487`.
5. Preserve the existing generated datasets and manifests if they are still needed; do not regenerate just to recover benchmark context.
6. If raw manifests are to be archived, copy the ten files listed in `manifest-inventory.csv` from `%LOCALAPPDATA%\TestDataGenerator\Manifests` into a separately documented evidence bundle.
7. Do not infer physical persistence from Flush OFF timings.
8. Do not change the generator's algorithm or concurrency model without a new version and a new test record.
9. Start the next active engineering phase with RobocopyWCX copy tests, using the matrix in section 13.
10. Reopen generator development only when a concrete requirement or defect justifies it; record a new branch/version rather than silently changing the frozen baseline.

## 16. Evidence inventory

| Artifact | Purpose |
|---|---|
| `generation-results.csv` | Raw generator footer times and external process times |
| `verification-results.csv` | Per-run physical verifier outcomes and stopwatch values where recorded |
| `manifest-inventory.csv` | Exact manifest filenames, run IDs, output roots, seed, version, settings, footer times |
| `manifest-comparison.txt` | Complete output of the one-shot manifest comparison script |
| `Compare-TestDataGenerator-Manifests.ps1` | PowerShell 5.1-compatible all-runs manifest validation/comparison |
| `runs.json` | Machine-readable benchmark summary |
| `CLAUDE-REVIEW.md` | Independent review findings and how they were resolved |
| `RESUME-GUIDE.md` | Future handoff instructions |

---

**Final status:** `0.1.0-dev.5` source frozen. Home storage benchmark and cross-manifest identity check completed. No generator source code changed as part of this archival update.
