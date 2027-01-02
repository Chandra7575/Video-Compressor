# CG Video Compressor v12.0 — C# Preview 16

This is a C# / Windows Forms source preview replacing the PowerShell application shell. Preview 16 adds optional CPU SVT-AV1 encoding and a cross-encoder benchmark for x265, NVENC and SVT-AV1; Preview 15 added the x265 Benchmark & Auto-Tune workflow; Preview 14 added an FFmpeg/FFprobe dependency manager with first-run download, SHA-256 verification, validation, and manual update checks. Preview 13 adds optional x265 adaptive-quantization content profiles on top of the Preview 12 discard-if-not-smaller output policy, Preview 11 full batch compression reports, and the explicit **Keep source FPS** option to global and per-file settings. It also includes the synchronized side-by-side comparison preview, global and per-file profiles, audio gain and EBU R128, sample estimates, quality assessment, and resumable batches.

For a detailed explanation of the three frame-rate choices, legacy profile migration, and recommended use, see [Frame-rate modes](docs/FRAME_RATE_MODES.md).

For the recent WinForms layout audit and per-screen visual test checklist, see [UI layout audit](docs/UI_LAYOUT_AUDIT.md).

For SVT-AV1 settings, availability, comparison methodology and limitations, see [AV1 encoder and comparison benchmark](docs/AV1_ENCODER.md).

## Why .NET 10

The project targets **.NET 10 LTS** rather than .NET 8. Microsoft lists .NET 8 as out of support from November 10, 2026, while .NET 10 is an active LTS release supported through November 2028. See [Microsoft's .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy) and [the .NET 8/9 end-of-support announcement](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/).

## Milestone 1 features

- Native C# WinForms GUI. No PowerShell scripts are required to run or build the app.
- Choose one input folder and optionally include subfolders.
- Queue and analyze `.mp4` and `.ts` files.
- FFprobe analysis: codec, resolution, frame rate, duration, audio stream count, and bitrate.
- CPU H.265 / HEVC encoding with `libx265`, configurable CRF and preset.
- NVIDIA H.265 / HEVC encoding with `hevc_nvenc`, configurable CQ and preset.
- **Optional CPU AV1 encoding** with FFmpeg `libsvtav1`, configurable SVT-AV1 CRF (0–63) and VOD preset (0–11). HEVC x265 remains the default; AV1 settings are stored in global settings, per-file profiles and resume fingerprints.
- **Cross-encoder comparison benchmark:** tests selected x265, NVENC and SVT-AV1 candidates against identical timeline samples and lossless FFV1 references. Uses VMAF or SSIM thresholds, reports sample encoding time / realtime speed and estimates full-file size. The smallest candidate that meets the worst-sample quality threshold is recommended. Each encoder uses its own quality scale; CRF/CQ numbers are not directly comparable.
- The existing **x265 Auto-Tune** remains a separate workflow.
- Original resolution or **720p maximum for any input resolution** (4K, 1440p, 1080p, 4:3, ultrawide, portrait, square, SD, etc.). The output is fitted to an orientation-aware 720p canvas, preserves aspect ratio, and never upscales smaller sources.
- FPS modes: auto-reduce sources above 30 FPS to 29.97, preserve source cadence, or force 29.97 FPS.
- Configurable GOP interval and MP4 Fast Start.
- Two progress bars: current file and overall batch.
- Per-file error isolation. A failed input does not stop later files.
- Output validation with FFprobe and temporary-file cleanup.
- **Audio controls:** Keep original, Gain (%), or EBU R128 normalization. Gain supports 0–200% (90% ≈ -0.92 dB, 100% = unchanged/copy, 110% ≈ +0.83 dB). Gain at 100% keeps the original audio stream where supported; other gain settings re-encode each audio track to AAC.
- **Peak limiter:** optional limiter when boosting above 100%, using 192 kHz oversampling, look-ahead delay compensation, and conservative pre-AAC headroom to reduce decoded AAC peak regrowth. A post-encode true-peak value is not guaranteed by the pre-encode limiter.
- **EBU R128:** two-pass per-track loudness analysis and normalization, default -16 LUFS / -1.5 dBTP target; configurable LUFS, true-peak target, and AAC bitrate. Silent/unmeasurable tracks use dynamic loudnorm fallback. Each processed audio track is returned to its original sample rate.
- If stream-copy audio is not accepted by the MP4 muxer, retry that file using AAC; output validation checks that all source audio tracks remain present.
- If NVIDIA initialization fails with a recognized NVENC/CUDA error, retry that file with CPU x265.
- Persistent global settings under `%APPDATA%\CGVideoCompressor\settings.json`.
- **Per-file compression profiles:** select a queue entry and click **Per-file settings...** to override encoder, resolution, FPS mode, CRF/CQ, encoder presets, x265 content profile, GOP, Fast Start, audio mode, gain/limiter, LUFS/true-peak targets, and AAC bitrate for that video only. Use **Use global settings** to remove the override.
- Per-file profiles are stored separately under `%APPDATA%\CGVideoCompressor\Profiles`, scoped to the normalized input folder; the source videos are never modified.
- **FFmpeg Dependency Manager:** first-run offer when FFmpeg/FFprobe are missing; user-approved download of the Windows Essentials ZIP, version-specific SHA-256 verification, executable/capability checks, per-user installation, and manual update checks. Manual PATH/app-local installs remain supported.
- Basic activity and diagnostic log in the GUI.
- **Sample-based output-size estimator:** encode one full sample for clips up to 12 seconds, up to three 4-second samples for clips up to 24 seconds, or up to five 4-second samples from separated timeline positions for longer clips. Uses each item’s effective encoder, quality, resolution, FPS, GOP, and Fast Start settings (Custom profile when present, otherwise Global).
- Estimate columns show predicted file size (plus the observed sample span) and estimated total output bitrate including copied/encoded audio and MP4 container overhead.
- Estimation progress is shown in the existing per-file and batch progress bars; cancel works during sample encoding.
- Optional post-encode quality assessment: Auto prefers FFmpeg `libvmaf` and falls back to `ssim`; users can also select VMAF-only or SSIM-only. Assessment runs after a valid MP4 has been committed, so a metric failure does not invalidate or delete the successful encode.
- **Before/after comparison preview:** select an analyzed queue entry and click **Compare selected...**. Choose a start time and 0.1–30 second duration. The app makes a short sample with that video’s effective Global or Custom settings, extracts a lossless original reference segment, then creates one side-by-side MP4 with Original on the left and Compressed on the right. Both panes share a synchronized timeline in one player file; the preview audio comes from the encoded sample so selected gain/normalization is audible.
- Comparison previews are saved under `%TEMP%\CGVideoCompressor\Previews`, opened with the Windows default video player, and old `compare_*.mp4` files older than 14 days are cleaned up when a new preview is created. Preview generation supports NVENC with CPU x265 fallback, AAC fallback for unsupported copied audio, cancellation, progress, and output validation; it never changes the batch output or resume checkpoint.
- Each comparison pane is capped at an orientation-aware 720p display size (landscape max 1280×720, portrait max 720×1280); smaller sources are not enlarged. For a high-resolution Original profile this is a compact review view, not a pixel-level inspection of the full-resolution output. The comparison MP4 is encoded as H.264 `libx264` CRF 12 with Fast Start; the temporary original reference uses FFV1 lossless.
- Quality assessment uses the actual encoded output dimensions. The original is scaled to those dimensions and timestamps are rebased before the comparison. FFmpeg progress drives the current-file progress bar and cancellation stops the metric process.
- Writes `Compressed/Compression_Quality_Report.csv` with source/output paths, selected metric, score, scale, status, source/output dimensions, actual encoder, FPS, metric mode, audio mode/gain/limiter/loudness targets/AAC bitrate, and timestamp.
- **Resumable batch processing:** stores a JSON checkpoint in the output folder, skips only completed outputs whose source, encoding settings, output fingerprint, and FFprobe validation still match, and automatically retries failed/cancelled/interrupted items.
- Checkpoints are updated at encode start, validated-output-ready, and completed states using an atomic temp-file replacement. If the process stops after the final MP4 move but before the final completion write, the next run can recover that output after FFprobe validation.
- Source/output fingerprints include file length, last-write time, and SHA-256 samples from the beginning and end of the file; this is a fast-change detector, not a full-file content hash.
- The GUI includes a **Resume batch** checkbox (enabled by default) and **Reset checkpoint...** button. Reset deletes only the manifest; it never deletes existing compressed MP4s.
- Failed and cancelled items are not considered completed and are retried automatically on the next run. Changing encode settings produces a different checkpoint key, so outputs from another profile are not reused.
- The estimator re-probes each source immediately before sampling, retries MP4-incompatible audio stream copy with AAC, and retries recognized NVENC runtime failures with CPU x265. For MPEG-TS samples, it uses accurate output-side seeking to handle non-zero start timestamps and rejects samples that contain no decodable video frames.
- Writes `Compressed/Compression_Estimates.csv` after estimating at least one item. Changing a global encoding setting clears estimates only for Global-profile entries; editing one Custom profile clears only that video’s estimate.
- **Full batch reporting:** after every batch run, writes `Compression_Report.csv` (one row per queued file, including failures and unprocessed files) and `Compression_Summary.txt`. Includes actual sizes/average total bitrate, saved bytes and percentage, estimate-versus-actual error when an estimate exists, source/output media properties, effective settings, actual encoder/fallback, quality scores, and per-file timing. Click **Open batch report** to open the CSV.

**Estimate accuracy note:** these are sample-based planning estimates, not guaranteed ranges. If scene complexity varies greatly, or sampled sections are more/less detailed than the rest of a video, actual output size can fall outside the displayed observed sample span. In one 32-second synthetic motion-pattern test, the five-sample estimate was 13.5% above the measured full encode. Use the estimator for rough storage planning and compare against actual output on representative CG files.


## Optional x265 content profiles (Preview 13)

The x265 content profile is available in global settings and per-file settings. It affects CPU x265 only; NVIDIA NVENC ignores it (the value may still be used if an NVENC encode falls back to CPU x265).

- **Standard (x265 defaults):** keeps the encoder's default adaptive-quantization behavior and is the default.
- **CG / line art (edge-aware AQ):** selects x265 AQ mode 4, which adds edge information to auto-variance adaptive quantization. This is an optional experiment for illustration and line-art material, not a guarantee of better results.
- **Dark scenes / 8-bit (dark-scene AQ):** selects x265 AQ mode 3, which biases adaptive quantization toward dark scenes. x265 documents this mode as useful for 8-bit or low-bitrate 10-bit encodes where banding/blocking is a concern.

The profile does not change CRF, resolution, frame rate, GOP or preset. Test a representative section with **Compare selected...** and optionally VMAF/SSIM before using a non-standard profile across a large batch. The modes can change output size. See [x265 content profiles](docs/X265_CONTENT_PROFILES.md) for details.

## Migration status

The previously outstanding v11 features listed in this project are now represented in the C# source preview, including discard-if-output-is-not-smaller. Duplicate-frame detection is intentionally excluded: HEVC already predicts repeated frames efficiently, while explicit frame removal adds timestamp/VFR complexity for uncertain extra savings. The v11 PowerShell package remains a historical reference until the C# version passes Windows regression tests.

## Requirements

- Windows 10 or Windows 11 x64.
- .NET 10 SDK to build from source. The published application is configured as self-contained, so the .NET runtime does not need to be installed separately on the target PC.
- FFmpeg and FFprobe can be installed manually (on `PATH`, beside the EXE, or in `tools`) or downloaded on demand using the built-in FFmpeg Dependency Manager. The managed install is stored under `%LOCALAPPDATA%\CGVideoCompressor\Tools\FFmpeg\current\bin`.
- FFmpeg compiled with `libx265` for CPU HEVC encoding.
- FFmpeg compiled with `libsvtav1` for optional CPU AV1 encoding. The application checks the installed FFmpeg capabilities before encoding or benchmarking.
- FFmpeg compiled with `libx264` and `ffv1` for the side-by-side comparison preview.
- FFmpeg compiled with `libvmaf` for VMAF; if absent, Auto mode uses the `ssim` filter when available.
- A compatible NVIDIA GPU, current driver, and FFmpeg build compiled with `hevc_nvenc` for GPU encoding.

FFmpeg binaries are **not bundled in the source or application package**. The dependency manager downloads the selected third-party build directly from Gyan.dev after explicit user acknowledgement, validates the version-specific SHA-256, validates the extracted executables and required encoders, and installs per-user. A listed NVENC encoder does not guarantee that the installed driver/GPU can initialize it; if NVENC fails with a recognized device/runtime error, the current file retries with CPU x265.

## Build the Windows application

1. Install the .NET 10 SDK.
2. Extract this source package to a writable folder.
3. Run **Build Release.bat**.
4. The self-contained Windows x64 app is written to `publish\CGVideoCompressor.exe`.
5. On first launch, if FFmpeg/FFprobe are missing, choose Yes to open the dependency manager and download the Gyan.dev Essentials build; alternatively install FFmpeg manually. The download is about 113 MB and SHA-256 is verified before extraction.
6. Run **Start Compressor.bat**.

To run directly from source during development, use **Run From Source.bat**.

## Default settings

- CPU: x265, CRF 27, preset `slow`.
- GPU: NVENC HEVC, CQ 24, preset `p6`.
- Resolution: Original.
- Frame rate: Auto (>30 FPS is converted to 29.97).
- GOP: 2 seconds.
- Audio: Keep original (copy all tracks; AAC fallback only when MP4 stream copy fails for a recognized audio/container incompatibility). Gain: 100% by default, which copies audio; non-100% gain re-encodes audio to AAC at 256 kbps per track. EBU R128 is opt-in, default -16 LUFS and -1.5 dBTP; it uses a two-pass analysis and re-encodes audio.
- MP4 Fast Start: enabled.
- Output folder: `Compressed` under the selected input folder.
- Resume batch: enabled; checkpoint stored as `.cgvc-batch-checkpoint.json` inside the output folder.

The application writes to a temporary `.partial.mp4` file, validates it with FFprobe, and only then moves it into the final output name. Original source files are never modified. Existing output files are not overwritten; a numbered filename is selected instead.

## Testing status

The FFmpeg command paths have been exercised in this development environment with synthetic test videos across multiple input resolutions and aspect ratios. The quality-assessment filter graph has been smoke-tested using FFmpeg 7.1.5 with SSIM; this build does not include libvmaf, so VMAF execution and Auto-mode SSIM fallback were not runtime-tested through the C# application. The 720p maximum mode fits landscape sources into 1280×720, portrait sources into 720×1280, and square sources into 720×720, while preserving aspect ratio and never upscaling smaller sources. Tests include 4K, 1440p, 1080p, 4:3, ultrawide, portrait, square, and SD inputs, in addition to frame-rate conversion, MP4 output, Fast Start, and audio stream copy. A synthetic H.264/AAC MPEG-TS source was also converted to HEVC MP4 while preserving 59.94 FPS and its 48 kHz AAC track. Test notes are in `tests/ffmpeg-smoke-test.md`; a real-world TS file from the target collection still needs Windows testing.

The Windows x64 GitHub Actions workflow compiles and publishes the source preview. A successful CI publish verifies compilation and packaging, not actual SVT-AV1 encode quality or speed; those still require a representative Windows test with an FFmpeg build that lists `libsvtav1`. FFmpeg audio CLI smoke tests passed with synthetic two-track MP4 audio: 90% gain, 110% gain with oversampled limiting, two-pass EBU R128, silent-track fallback, stream-copy at unchanged gain, and original sample-rate preservation. The EBU test normalized two tracks to approximately -16 LUFS and preserved 48 kHz / 44.1 kHz output rates. These tests validate FFmpeg filter/argument behavior, not the C# application runtime. The C# GUI, audio option persistence, per-file audio profiles, Windows Forms layout, NVENC hardware initialization, and end-to-end queue execution still require Windows validation.

## Layout

- `src/CGVideoCompressor/` — C# WinForms application.
- `tests/` — FFmpeg CLI regression test helper and sample test notes.
- `docs/MIGRATION.md` — v11-to-v12 migration status.
- `docs/THIRD_PARTY_FFMPEG.md` — upstream FFmpeg build, licensing, and verification details.
- `Build Release.bat` — self-contained win-x64 publish.
- `Run From Source.bat` — developer run helper.
- `Start Compressor.bat` — launches the published EXE.
- `.github/workflows/windows-build.yml` — builds a self-contained Windows x64 artifact on GitHub Actions.


## v12.0.0-preview.5 optional quality assessment

- Added an opt-in checkbox to assess quality after each successful encode. It is disabled by default because it adds another full video decode and comparison pass.
- Metric choices: Auto (prefer VMAF, otherwise SSIM), VMAF only, or SSIM only. The app checks installed FFmpeg filters once before starting the batch. If the selected metric is unavailable, the user is asked whether to continue encoding without quality assessment.
- FFmpeg's `libvmaf` expects the distorted stream first and reference stream second. The app passes the encoded output as input 0 (distorted) and the original source as input 1 (reference), scales the source to the exact encoded dimensions, rebases both timestamps, and runs `libvmaf`. This ordering follows the FFmpeg filter documentation.
- If Auto mode finds libvmaf but its runtime/model initialization fails, it logs the failure and attempts SSIM when the SSIM filter is available. An explicit VMAF-only request does not silently change metric.
- SSIM is reported on a 0–1 scale; VMAF is reported on a 0–100 scale. Scores from different metrics must not be compared directly.
- Metric failure does not invalidate a completed encode. The MP4 is validated and committed before quality assessment; quality failures are recorded separately. Cancelling during assessment leaves the valid output intact and stops later batch items.
- Added `Quality` and `Quality status` columns and `Compressed/Compression_Quality_Report.csv`. The CSV records the actual encoder used after any NVENC fallback.
- This container's FFmpeg 7.1.5 includes `ssim` but not `libvmaf`. SSIM CLI tests passed for a 640×480 H.264 source versus HEVC output (All SSIM 0.974807), and for 1080p 59.94 FPS source downscaled to 1280×720 at 29.97 FPS (All SSIM 0.986696). The TS-source comparison test returned All SSIM 0.976376. These tests validate the filter graph and score parsing pattern, not the C# application runtime.
- C# compilation and WinForms execution remain unverified because the .NET SDK is not installed in this environment.

### Quality metric interpretation caveat

VMAF is a perceptual video metric and SSIM measures structural similarity. Neither one is a universal guarantee of perceived quality. Static CG, fine text, line art, gradients, and stylized illustrations may not be represented perfectly by a general VMAF model. Use the score as an additional diagnostic and inspect representative frames visually; treat SSIM and VMAF as separate scales.


## v12.0.0-preview.6 resumable batch

- Added a persistent `.cgvc-batch-checkpoint.json` manifest inside the configured output folder.
- Checkpoint identity combines normalized source path and a SHA-256 fingerprint of the effective global encode settings.
- Source and output checks use length, UTC last-write timestamp, and SHA-256 samples from the first and last 64 KiB. This avoids hashing entire large video files on every restart, but it is not a full content hash.
- Completed outputs are reused only when source fingerprint, settings fingerprint, output fingerprint, and FFprobe validation all pass.
- Failed, cancelled, and interrupted records are retried instead of skipped. An `OutputReady` record can recover a final MP4 moved just before the previous process stopped.
- Checkpoint writes use a same-folder temporary file followed by replace/move. Checkpoint write errors are logged and must not turn an otherwise valid encode into a failure.
- Added **Resume batch** (default on) and **Reset checkpoint...** controls. Reset affects only the manifest, not output videos.
- When quality assessment is enabled, resumed outputs are re-assessed so the current run's quality report remains complete.

### Resume safety notes

The checkpoint is scoped to one input root and output folder. Different encode settings use separate checkpoint keys. If an output has been manually changed, moved, or deleted, the app will not reuse it. The fingerprint samples the first and last 64 KiB plus file metadata; a rare middle-only content edit that preserves both file size and last-write time may not be detected. A full hash can be added as an optional stronger mode if required, but it would read every byte of each large source video.

C# compilation and Windows Forms resume/restart testing are still pending because this development environment does not have the .NET SDK or Windows runtime. Use the Preview 6 checkpoint steps and Preview 7 profile steps in the Windows manual checklist before relying on resume or custom profiles for an important batch.


## v12.0.0-preview.7 per-file compression profiles

- Select one video in the queue and click **Per-file settings...**. The dialog starts from that video’s saved custom profile, or from the current global settings if no custom profile exists.
- Save custom profile snapshots for encoder (CPU x265/NVIDIA NVENC), resolution (Original/720p), FPS mode, x265 CRF/preset, NVENC CQ/preset, GOP seconds, and MP4 Fast Start.
- Select **Use global settings** to delete the override and return that entry to the current global settings.
- A custom profile is a complete settings snapshot. Later changes to global settings intentionally do not change a custom profile.
- Profiles persist per input root under `%APPDATA%\CGVideoCompressor\Profiles`. The profile store validates schema, option values, and that each profile path belongs to the selected input root. Corrupt profile files are moved aside and ignored.
- Estimation, encoding, NVENC preflight/fallback, quality report settings, output naming, and resume fingerprints use the effective per-item options.
- Global edits clear estimates only for files inheriting Global. A profile edit/reset clears the selected file’s estimate and marks its prior output/quality result stale, but never deletes that previous output.
- Manual Windows tests are listed in `tests/per-file-profile-smoke-test.md` and the Preview 7 section of `MANUAL_TEST_CHECKLIST.md`.
- This is source-reviewed only; compile and Windows Forms/profile persistence/resume integration testing remain pending.


## v12.0.0-preview.8 audio gain and loudness processing

- Added global and per-file audio modes: Keep original, Gain (%), and EBU R128.
- Gain uses linear amplitude percentages from 0–200%. 90% is approximately -0.92 dB, 100% is unchanged and can stream-copy the original audio, and 110% is approximately +0.83 dB.
- Any non-100% gain re-encodes all source audio tracks to AAC at the configured per-track bitrate. Keep original and 100% gain stream-copy audio when the MP4 muxer accepts the source codec; recognized muxer incompatibility retries with AAC.
- Added optional oversampled peak limiting when gain is above 100%. The filter uses 192 kHz oversampling, look-ahead latency compensation, and 2.5 dB of pre-AAC headroom relative to the configured decoded true-peak target. Lossy AAC may still produce some peak regrowth; the limiter is a safeguard, not a mathematical guarantee.
- Added two-pass EBU R128 normalization per audio track, with configurable integrated loudness target (-24 to -10 LUFS), true-peak target (-9 to 0 dBTP), and AAC bitrate (64–512 kbps). The default is -16 LUFS / -1.5 dBTP / 256 kbps per track.
- Silent or otherwise unmeasurable tracks use a dynamic loudnorm fallback instead of failing the entire video.
- The processing chain resamples back to each source track’s sample rate after loudness/limiter oversampling. FFmpeg tests preserved a 48 kHz track and a 44.1 kHz track in the same output.
- Added pre-encode warning when a profile boosts above 100% with the limiter disabled. Output validation now checks that the resulting file retains the source audio-track count; resumed outputs are checked the same way.
- Per-file profiles, estimator samples, output encoding, and resume fingerprints include the audio mode, gain, limiter, LUFS/true-peak targets, and AAC bitrate.
- Added audio-specific smoke test notes and Windows manual test steps.
- FFmpeg CLI tests passed with FFmpeg 7.1.5. C# compilation and Windows GUI/runtime tests remain pending because no .NET SDK or Windows runtime is available in this environment.


## v12.0.0-preview.9 before/after comparison preview

- Added **Compare selected...** to the main toolbar. The action is enabled after a queue item has valid FFprobe metadata and is not available while another operation is running.
- Added a modal time-range dialog with a start time and a duration from 0.1 to 30 seconds, bounded by the source duration.
- Generates a short encoded segment with the selected file's effective Global or Custom `EncodeOptions`, including CPU x265 or NVENC, resolution, frame-rate mode, GOP, Fast Start, and audio gain / EBU R128. NVENC runtime failure retries with CPU x265; recognized audio stream-copy mux failures retry using AAC.
- Extracts the corresponding original segment to a temporary FFV1 lossless reference file. MP4 uses accurate input-side seeking; MPEG-TS uses accurate output-side seeking to avoid the timestamp/seek issue already addressed in the sample estimator.
- Composes one H.264 MP4 with Original on the left and Compressed on the right. The split is visibly divided, both video streams are rebased to AVTB timestamps and normalized to the same frame rate before/after `hstack`, and the processed preview's audio streams are copied into the comparison file. A single player timeline therefore controls both sides.
- Each pane is capped at an orientation-aware maximum 720p display size: landscape 1280×720, portrait 720×1280, square 720×720. Smaller dimensions are not upscaled; aspect ratio is preserved with black padding as necessary. The comparison itself is a review-sized artifact and does not replace full-resolution VMAF / SSIM assessment.
- Final comparison H.264 is encoded with `libx264` CRF 12 and MP4 Fast Start. FFmpeg is preflighted for `libx264` and `ffv1`; a clear error is shown if either encoder is unavailable. The preview is saved under `%TEMP%\CGVideoCompressor\Previews` and opened using the Windows default video player.
- Temporary encoded/reference segments are deleted in `finally` cleanup; incomplete comparison outputs are deleted after failure/cancellation. Completed comparison files are kept for 14 days; older `compare_*.mp4` files in the preview folder are removed when the next preview is started.
- Added progress reporting across the preview encode, reference extraction, and composition stages. Output is checked with FFprobe for dimensions, duration, audio-track count, and decodable video frames before the `.partial.mp4` file is committed.
- FFmpeg 7.1.5 CLI smoke tests passed for MP4 and MPEG-TS 1080p sources (2560×720 comparison, 29.97 FPS, copied AAC audio), portrait 1080×1920 source (1440×1280 comparison, 24 FPS, no audio), and 59.94-to-29.97 conversion with 110% audio gain. Time-base testing found and fixed a hstack issue by setting both inputs to AVTB and normalizing output FPS after hstack.
- The C# source remains uncompiled in this environment because the .NET SDK / Windows Forms build toolchain is unavailable. Actual UI operation, NVENC hardware fallback, Windows default-player launching, and full end-to-end C# execution require Windows testing.


## Frame-rate modes

The global settings and per-file settings provide three explicit choices:

- **Auto (>30 → 29.97):** sources above approximately 30 FPS are converted to 29.97 CFR; lower-frame-rate sources are passed through. This remains the default for compatibility with existing settings.
- **Keep source FPS:** no frame-rate conversion filter is applied. FFmpeg uses `-fps_mode passthrough` so decoded frames retain their presentation timestamps/cadence, including variable-frame-rate (VFR) timing. The output's reported average FPS may be fractional or differ slightly because of MP4 time-base rounding; this mode does not force a fixed CFR.
- **29.97 FPS:** always converts to 30000/1001 CFR.

Older settings and per-file profiles that stored the previous value `Original` are automatically interpreted as **Keep source FPS**.


## Batch compression reports (Preview 11)

After every batch run, the application writes two reports to the configured output folder:

- `Compression_Report.csv`: one row per queued file, including successes, resumed outputs, failures, skips, cancellations, and files not processed because the batch stopped early. It records actual source/output sizes, bytes saved, size reduction (negative when the output is larger), predicted size and estimate error when a prior estimate exists, average total bitrate, media properties, effective encoder/profile settings, quality assessment when available, and per-file timing. Estimate error is actual output size minus predicted size; a positive value means the actual file was larger than predicted.
- `Compression_Summary.txt`: batch totals, elapsed time, successful/resumed/failed/skipped/cancelled/not-processed counts, aggregate storage change, average total bitrates, and time spent in encoding and quality assessment.

The CSV's average total bitrate is calculated from the complete file size and probed duration. It includes audio and container overhead, so it should not be interpreted as video-stream bitrate alone. `Open batch report` opens the CSV in the Windows application associated with `.csv` files. The two batch report files are replaced by the next batch run in the same output folder; copy them elsewhere first if you need to archive earlier runs.


## Discard output when it is not smaller (Preview 12)

The global **Discard output if not smaller than source** option is off by default. When enabled, the compressor waits until a new temporary MP4 has encoded successfully and passed FFprobe validation, then compares the complete MP4 file size (video, audio, and mux overhead) with the source file size.

- If the candidate is strictly smaller, it is committed normally.
- If the candidate is equal to or larger than the source, the temporary candidate is deleted and the item is reported as **Skipped — not smaller**.
- The original source is never modified. Previously existing final outputs are never retroactively deleted. A checkpoint-resumed completed output is retained as-is.
- The CSV report records the policy state and discarded candidate size; the summary counts not-smaller discards separately. Discarded candidates are excluded from successful-output storage totals.
- With Resume batch enabled, the same source/settings combination reuses a prior not-smaller decision rather than re-encoding it. Change encoding settings, reset the checkpoint, or disable Resume batch to try again.
- This is a batch output policy, not an encoder-quality setting. It does not change CRF/CQ, video/audio encoding, or the per-file profile.

The comparison is based on final container bytes, not predicted bitrate. No existing output is replaced.


## v12.0.0-preview.14 FFmpeg dependency manager

- Added **Manage FFmpeg...** to the GUI and a first-run offer to download FFmpeg/FFprobe when either tool is missing. Existing PATH and app-local installs continue to work.
- Uses the Gyan.dev Windows x64 Essentials ZIP. The current pinned baseline is FFmpeg 9.1; **Check for updates** reads the upstream release-version endpoint and the matching version-specific SHA-256 file. The archive download is rejected if the checksum does not match.
- The current Gyan.dev Essentials build page lists `libx265`, `libx264`, `ffv1`, `libvmaf`, and NVENC hardware support in the Essentials build. The installer validates `libx265`, `libx264`, and `ffv1`; NVENC availability is displayed but actual device/driver initialization remains a runtime check.
- The archive is a ZIP so .NET can extract it without requiring 7-Zip. Only `ffmpeg.exe`, `ffprobe.exe`, optional `ffplay.exe`, and selected upstream license/readme notices are extracted. ZIP entries are not extracted using untrusted paths.
- Installs per-user under `%LOCALAPPDATA%\CGVideoCompressor\Tools\FFmpeg\current\bin`, not into the source repository or Program Files. A staged install is validated before the prior managed directory is swapped out; a rollback is attempted if the swap fails.
- The application stores a build receipt with the source URL, version, archive hash, capabilities, install time, and GPLv3/source links. The manager shows an explicit GPLv3 acknowledgement before installation and allows the user to cancel both release/checksum lookup and the archive download.
- Third-party FFmpeg binaries are **not included** in source ZIPs or Git history. The app downloads them directly from Gyan.dev on the user's request. Manual FFmpeg installations remain supported and take precedence if placed in the app-local `tools\ffmpeg\bin` directory.
- Upstream package baseline checked on 2027-01-02: Gyan.dev lists FFmpeg 9.1 Essentials ZIP (113 MB), SHA-256 `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd`. The upstream page identifies these Windows builds as static GPLv3 builds. See [Gyan.dev build page](https://www.gyan.dev/ffmpeg/builds/) and [FFmpeg legal information](https://ffmpeg.org/legal.html).
- Network download, SHA verification, extraction, and Windows executable validation are implemented in the C# source but cannot be exercised in this Linux environment. Windows testing is required for UAC, Defender/SmartScreen behavior, file locking, download cancellation, and actual GUI integration.


## Benchmark & Auto-Tune (Preview 15)

See [Benchmark & Auto-Tune guide](docs/AUTO_TUNE_GUIDE.md) for setup, metrics, recommendation behavior, and limitations.

- Select one analyzed queue entry and click **Benchmark / Auto-Tune...**. The benchmark tests CPU x265 candidates only; it preserves the selected item's effective resolution, FPS mode, GOP, x265 preset and x265 content profile while varying CRF.
- Configure a CRF range (step 2, 2–8 candidates), 1–3 representative sample windows, and Auto (VMAF → SSIM), VMAF-only or SSIM-only assessment. Default thresholds are VMAF 95.0 and SSIM 0.9850.
- The source sample is transformed into a lossless FFV1 reference with the same scaling and FPS mode as the candidate. Encoded candidates are video-only, so audio is not needlessly re-encoded repeatedly during benchmarking. Estimated total size adds copied source-audio bitrate (when known) or configured AAC bitrate, plus a small MP4 overhead allowance.
- The pass/fail gate uses the **minimum score across sample windows**; the dialog also displays the average. Auto resolves its metric on the first successful comparison and uses that metric consistently for all candidates. VMAF and SSIM scores are never mixed in one run.
- The recommendation is the **smallest estimated output among candidates that meet the quality threshold**. It does not simply assume that a higher CRF always produces a smaller file; measured sample sizes can be non-monotonic.
- Candidate tests use CPU x265 even when the selected profile is set to NVENC. If the recommendation is applied, the affected global or per-file profile is explicitly switched to CPU x265; benchmark results do not silently replace the current settings.
- **Apply recommendation** is explicit. When applied, the selected item's effective settings switch to CPU x265 and adopt the recommended CRF. A custom profile updates only that file; otherwise Global settings are updated. Closing results without applying leaves settings unchanged.
- The benchmark writes `Compressed/AutoTune_<source>_<timestamp>.csv`; temporary reference/candidate samples are held in the OS temp folder and deleted on completion, failure or cancellation. The benchmark itself does not create batch outputs or alter the resume checkpoint.
- Size projections are approximate. Test several representative CG scenes and review the before/after comparison before using a chosen threshold across a large collection. VMAF requires `libvmaf`; Auto falls back to SSIM when needed.

## Preview 16 branch

The optional SVT-AV1 encoder and cross-encoder comparison are developed on `release/av1-preview-16`. This is a preview branch; the main release branch is unchanged.
