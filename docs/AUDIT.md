# v12.0 C# milestone audit

> Updated for Preview 16: optional CPU SVT-AV1, per-file/global AV1 settings and cross-encoder comparison are implemented on `feature/av1-encoder-benchmark`. Windows CI verification and real-world AV1 runtime testing are tracked separately below.

## Scope

Native C# WinForms compressor through Preview 13: folder selection, MP4/TS queue, metadata analyzer, CPU/GPU encoding, estimates, quality assessment, resumable batches, per-file compression profiles, audio gain, peak limiting, EBU R128 loudness normalization, and synchronized before/after comparison preview.

## Static review completed

- App entry point and WinForms initialization.
- C# project targets `net10.0-windows`, nullable enabled, Windows Forms enabled.
- No PowerShell source or PowerShell invocation is used by the application.
- FFmpeg/FFprobe are invoked with `ProcessStartInfo.ArgumentList`, not shell-concatenated command strings.
- Input file paths are passed as distinct process arguments.
- Queue scan supports `.mp4` and `.ts`, optionally recursive, excluding the configured output folder.
- FFprobe analyzer parses first video stream plus all audio stream counts.
- CPU encoder path uses `libx265`; NVENC path uses `hevc_nvenc` and CQ mode.
- Recognized NVENC/CUDA failures retry the same input with CPU x265.
- All source audio tracks are mapped. Keep original / 100% gain stream-copy audio by default; recognized MP4 audio/container incompatibility retries with AAC.
- Non-100% gain processes each audio track and AAC-encodes it at the configured per-track bitrate. Gain uses a linear amplitude multiplier.
- Optional boost limiter uses 192 kHz oversampling and look-ahead delay compensation, with 2.5 dB pre-AAC headroom relative to the configured decoded true-peak target. AAC peak regrowth remains source/encoder-dependent.
- EBU R128 mode measures each audio stream in a first pass, applies per-track two-pass loudnorm in the encode pass, falls back to dynamic loudnorm for silent/unmeasurable tracks, and resamples back to the original track sample rate.
- Global and per-file settings include audio mode, gain, limiter, LUFS/true-peak targets, and AAC bitrate; these fields participate in the serialized resume settings fingerprint.
- Final MP4 validation and checkpoint reuse both verify that the source audio-track count is retained.
- 720p maximum scaling accepts arbitrary source dimensions and aspect ratios; it fits landscape into 1280×720, portrait into 720×1280, and square into 720×720, preserving aspect ratio and never upscaling.
- FPS conversion modes, GOP length, and MP4 Fast Start are wired to the FFmpeg arguments.
- Output uses a uniquely named `.partial.mp4`, FFprobe validation, then a final move; existing output is not overwritten.
- Current-file progress reads FFmpeg `-progress pipe:1`; batch progress advances through completed/skipped/failed queue entries.
- Per-file failures are caught so subsequent queue entries continue.
- Cancellation kills the active FFmpeg process tree; temporary output is removed on cancellation/failure.
- Global GUI settings are persisted in AppData JSON.
- Per-file settings are persisted as validated `EncodeOptions` snapshots in one AppData JSON document per normalized input root.
- Profile loading ignores invalid values and out-of-root source paths; corrupt profile documents are moved aside and do not prevent the GUI from opening.
- Profiles are complete snapshots. Global setting changes do not mutate existing Custom profiles; **Use global settings** removes the override.
- Size estimation and its CSV resolve each item’s effective settings (Custom or Global). Global edits invalidate estimates only for Global entries; editing/resetting a custom profile invalidates only that item.
- Encoding, NVENC preflight/fallback, output naming, quality CSV metadata, and resume settings fingerprints resolve the effective settings per source item.
- Changing a profile changes the serialized `EncodeOptions` fingerprint, preventing resume reuse of an output encoded under a different per-file profile.
- Startup dependency check reports FFmpeg/FFprobe paths and whether libx265 / hevc_nvenc are listed.
- Recursive scan skips the configured output directory and Windows reparse-point directories to avoid reprocessing outputs and following junction loops.
- Output filenames reflect the encoder actually used after NVENC fallback.

## Static file checks

- C# files passed lexical scan and delimiter-balance checks.
- Project and application manifest XML parsed successfully.
- Project package contains no PowerShell source or launcher.
- Preview 7 profile integration assertions passed: queue binding, profile persistence, effective settings in estimation/batch/quality reporting, and per-item resume fingerprinting. Preview 8 audio fields are copied through the per-file settings editor, global settings, estimator, encoder, quality CSV, and resume fingerprint.
- Project and application manifest XML parsed successfully.
- ZIP package integrity is verified in the released archive.

## FFmpeg CLI smoke test

Passed in the development container:
- 4K, 1440p, and 1080p landscape inputs -> maximum 1280×720.
- 1440×1080 4:3 input -> 960×720.
- 2048×858 ultrawide input -> 1280×536.
- 1080×1920 portrait input -> 720×1280.
- 1080×1080 square input -> 720×720.
- 1080p 59.94 FPS MP4 -> 1280×720 HEVC at 29.97 FPS.
- Audio stream copy preserved AAC and 48 kHz sample rate.
- Gain 90% measured approximately -0.9 dB change; 110% measured approximately +0.8 dB change on a low-level synthetic tone.
- Gain 110% plus oversampled limiter on a near-full-scale test file produced decoded AAC true peak -2.41 dBTP with a configured -1.5 dBTP ceiling and 2.5 dB pre-AAC headroom.
- EBU R128 two-pass normalization measured -15.99 LUFS and -16.05 LUFS on the two synthetic audio tracks for a -16 LUFS target; 48 kHz and 44.1 kHz sample rates were preserved.
- Silent-track loudnorm fallback completed; a no-audio video encoded successfully.
- MP4 output and fast-start mux completed.
- 640×360, 480×640, and 720×576 sources remained at their original dimensions in 720p maximum mode; no upscaling occurred.
- Synthetic MPEG-TS input with H.264 video and AAC audio transcoded to HEVC MP4 at the source 59.94 FPS, with AAC audio copied and 48 kHz preserved.
- MP4 top-level atom inspection found `moov` before `mdat`, confirming Fast Start placement.

See `tests/ffmpeg-smoke-test.md`.

## Not verified in this environment

- C# compilation: no .NET SDK, C# compiler, or MSBuild is installed in this container.
- Windows Forms runtime behavior and visual layout.
- End-to-end UI folder scan and queue operations on Windows.
- Actual NVIDIA driver/GPU NVENC initialization.
- Real-world TS files from the user's collection.

This package is therefore a C# source preview and buildable project definition, not a compiled or production-certified EXE. Run `Build Release.bat` on Windows with the .NET 10 SDK, then perform the manual validation checklist.

## v12.0.0-preview.2 scaling correction

- Replaced the previous square 1280×1280 bounding area with an orientation-aware 720p target.
- The previous filter could produce non-standard outputs such as 1280×960 for 4:3 input; the corrected filter gives 960×720.
- All FFmpeg CLI scaling matrix cases passed in the development container.
- C# compilation and Windows Forms runtime validation remain pending because the .NET SDK / Windows runtime is not available in this environment.

## Risks / follow-up

1. Add automated C# unit tests for probe parsing, argument generation, resume fingerprints and batch result aggregation.
2. Test AAC fallback with source files containing AC-3, E-AC-3, DTS and multiple audio tracks.
3. Test cancellation during FFmpeg startup and mid-encode.
4. Verify FPS preservation for VFR sources using frame timestamp checks.
5. Add automated C# unit tests and Windows end-to-end tests for the not-smaller output policy and x265 content-profile selection; both are implemented but .NET compilation/runtime remain unavailable in this environment.


## v12.0.0-preview.3 estimator review

- Added sample-estimation support to `FfTools.EncodeAsync` and `BuildEncodeArguments` via optional input seek and output duration parameters; normal full-file batch calls remain unchanged.
- Sample files are created under the user's temporary directory using unique names and deleted in a `finally` block.
- Short clips (<=12 s) are sampled in full; clips from 12–24 s use up to three 4-second samples near 10%, 50%, and 85%; longer clips use up to five 4-second samples near 5%, 25%, 45%, 65%, and 90%. Near-overlapping samples are de-duplicated for short durations.
- Per-sample total bitrate is measured as sample MP4 bytes × 8 / FFprobe-measured sample duration. It includes the selected audio treatment and MP4 sample container overhead.
- The central size estimate uses the median measured sample bitrate multiplied by the original duration; the low/high sample span scales the lowest/highest observed sample bitrate. It is descriptive only, not a confidence interval or guaranteed output range.
- In Previews 3–6 estimation used global settings only. Preview 7 updates the GUI and CSV to resolve each item’s effective Custom/Global profile before sampling.
- MPEG-TS estimate samples use accurate output-side seeking to handle non-zero TS start timestamps; MP4 samples retain faster input-side seeking.
- Every encoded estimate sample is checked with FFprobe `-count_frames`; zero-frame/audio-only samples are rejected to prevent falsely low predictions.
- If audio stream copy fails for an MP4 muxing compatibility reason, sample encode retries with AAC, matching the full batch behavior. Recognized NVENC failures retry the sample using CPU x265. The report records encoder fallback.
- A source is re-probed before estimation so the estimate is not based solely on stale scan metadata. Missing files are skipped; other failures are isolated per item.
- Estimates are cleared from the UI when global encode settings change; the report is written to `Compressed/Compression_Estimates.csv`.
- Added estimate columns and wired estimation to the existing file/batch progress bars and cancellation token.

### FFmpeg CLI sample smoke test

Using FFmpeg 7.1.5, created a 32-second 960×540 30 FPS H.264/AAC test video and encoded five 4-second x265 samples at separated positions (5%, 25%, 45%, 65%, 90%) using the same sample command layout (`-ss` before `-i`, `-t` after `-i`, selected scale/FPS/codec/audio settings). The five samples produced total rates around 1.278, 1.434, 1.450, 1.323, and 1.373 Mbps. Their median projected a 32-second output of about 5.49 MB, while a full encode with the same settings measured 4.84 MB (about 13.5% estimate overrun). The actual full encode was below the observed sample span. This test demonstrates that the sample span is not a confidence interval and that content distribution can materially affect the estimate.

Additional command tests passed for a no-audio MP4 sample and an H.264/AAC MPEG-TS source sample; the TS sample output contained HEVC video and copied 48 kHz AAC audio. These are FFmpeg CLI tests, not an execution of the C# application.

### Not verified

- C# compilation and Windows Forms runtime (the .NET SDK is not installed in this environment).
- Full C# sample-estimator execution, CSV output from the GUI, and cancellation on Windows.
- Actual NVIDIA NVENC hardware initialization.


## v12.0.0-preview.4 MPEG-TS seek regression test

A fresh retest found that fast input-side `-ss` on the synthetic MPEG-TS source could produce a truncated video sample at 5 seconds and audio-only MP4 samples at 12, 20, and 28 seconds (FFmpeg exited successfully despite encoding zero video frames). This would otherwise cause inaccurate size estimates.

The sample command was changed to put `-ss` after `-i` for `.ts` sources (accurate output-side seek, decoding and discarding up to the requested point). MP4 retains input-side fast seek. Five TS sample offsets were retested: 1.6, 5, 12, 20, and 28 seconds. FFprobe counted 119 decodable HEVC frames in each, durations were approximately 3.99–4.01 seconds, and copied AAC audio remained present at 48 kHz.

A per-sample `ffprobe -count_frames` validation now rejects an estimate sample that has no decodable video frames, even when FFmpeg returns exit code zero.

These are FFmpeg CLI regression tests only. C# compilation, GUI execution, and the C# method's end-to-end operation remain unverified in this container because no .NET SDK / Windows Forms runtime is available.


## v12.0.0-preview.5 quality assessment audit

### Code review
- Added optional quality assessment controls (disabled by default) and persisted the selected mode.
- Added FFmpeg filter detection for `libvmaf` and `ssim`. Auto prefers VMAF, falls back to SSIM if VMAF is unavailable or fails, and does not silently swap an explicit VMAF-only selection.
- The quality pass compares the encoded output (distorted input 0) against the source (reference input 1), scales source to output dimensions, rebases timestamps, and maps the metric filter output to a null sink. VMAF input order matches the FFmpeg documentation.
- Quality assessment runs only after FFprobe has validated and the output has been moved to its final unique path. A metric failure is caught separately and does not turn a successful encode into a failed encode.
- Cancellation during the metric pass kills the FFmpeg process tree; the final output remains valid and subsequent queue items stop.
- CSV report includes the actual encoder used, including CPU fallback after NVENC failure.
- Scores are explicitly labelled with metric and scale: VMAF 0–100, SSIM 0–1.

### FFmpeg CLI tests
- Environment FFmpeg: 7.1.5. The build lists `ssim` but not `libvmaf`.
- 640×480 H.264 source vs 640×480 HEVC output, no audio: SSIM All = 0.974807; command exited 0.
- 1920×1080 59.94 FPS H.264 source vs 1280×720 29.97 FPS HEVC output: SSIM All = 0.986696; 240 output frames were compared; command exited 0.
- MPEG-TS source vs HEVC MP4 output: SSIM All = 0.976376; command exited 0.
- Progress protocol reached `progress=end` in the tested runs.

### Not verified
- VMAF execution: no `libvmaf` filter is available in this FFmpeg build.
- C# compilation and Windows Forms runtime: no .NET SDK / Windows runtime is installed here.
- Windows cancellation behavior, CSV generation from the C# app, and actual end-to-end GUI operation still require Windows validation.

### Interpretation note
SSIM and VMAF scores use different numeric scales and measure different aspects of quality. Generic VMAF models may be less representative for static CG, line art and small text; retain visual inspection as the final check.


## v12.0.0-preview.6 resumable batch audit

### Static review
- Added a versioned checkpoint document and per-source/per-settings record store.
- The checkpoint file is scoped to the selected input root and lives in the selected output folder.
- Checkpoint identity uses normalized source path plus a SHA-256 hash of serialized `EncodeOptions`.
- Source and output fingerprints include file length, last-write UTC ticks, and SHA-256 samples of the first and last 64 KiB.
- A Completed record is reusable only if source, settings, output file fingerprint, and FFprobe output validation all pass.
- Failed/Cancelled records do not qualify for reuse and are retried.
- Encoding/OutputReady records can recover a final output from the narrow post-move/pre-completion-write crash window; recovered candidates must pass FFprobe before becoming Completed.
- The app saves checkpoint state before starting the encode, before moving the validated temporary output, and after the final output is committed.
- Checkpoint persistence uses a same-directory temp file and replace/move. Save failures are logged and do not invalidate otherwise successful MP4 output.
- Corrupt or unknown-schema manifests are moved aside and ignored; the app starts a fresh checkpoint history.
- Checkpoint output and temporary paths are constrained to the configured output folder before reuse or cleanup, so malformed manifest paths cannot direct the app to inspect/delete arbitrary files outside that folder.
- Reset checkpoint deletes only the manifest and does not remove compressed output videos.
- Quality assessment runs again for a resumed output when the current batch has quality assessment enabled.

### Important correctness notes
- The settings fingerprint is based on all current `EncodeOptions` fields. Quality assessment selection is intentionally not part of the encode fingerprint because it does not change video bytes; quality is re-assessed on reuse when enabled.
- Quick file fingerprints are not full-file SHA-256. They hash the first/last 64 KiB plus size and timestamp to avoid reading multi-gigabyte sources in full on every resume. A middle-only content change that preserves file size and last-write timestamp could evade this check.
- Existing output names remain no-overwrite. If a checkpoint is missing or invalid while the old output still exists, a new numbered output is created rather than replacing it.
- Multiple app instances writing to the same output folder at the same time are not coordinated; use one active compressor instance per output folder.

### Not verified in this environment
- C# compile, because .NET SDK is not installed.
- Windows Forms rendering and actual application restart/resume behavior.
- Forced process termination and recovery on Windows.
- Windows file replacement semantics under antivirus/file-indexer contention.

Manual regression steps are listed in `tests/checkpoint-smoke-test.md` and `MANUAL_TEST_CHECKLIST.md`.

- Final hardening: fingerprint calculation snapshots initial length/write-time and rechecks them after hashing; if a source changes during fingerprinting, checkpoint creation fails closed rather than saving a mixed snapshot.
- Final hardening: checkpoint-managed output and partial paths are restricted to direct children of the configured output folder, matching the application's output layout and avoiding nested junction/symlink path traversal through a crafted manifest.


## v12.0.0-preview.7 per-file profile audit

### Static review
- Added `PerFileProfileStore` with a schema-versioned JSON file under `%APPDATA%\CGVideoCompressor\Profiles`, keyed by a SHA-256 prefix of normalized input root.
- Each profile is a serialized `EncodeOptions` snapshot. The store validates all enum-like choices, CRF/CQ/GOP ranges, and that each normalized file path is inside the selected input root.
- Corrupt/unknown-schema profile documents are moved to a timestamped backup and ignored. Individual malformed/out-of-root records are ignored without discarding valid records.
- Profile saves use a same-folder temporary file then replace/move; a failed save restores the in-memory entry where possible.
- Added `PerFileSettingsDialog` with Save custom profile, Use global settings, and Cancel actions.
- The queue Profile column shows Global or a Custom encoder/resolution/quality summary.
- Effective per-item options are used for estimate sample encoding and CSV rows; batch encode/fallback and checkpoint keys; and quality report requested settings.
- Global controls clear estimates only for Global-profile items. Changing/resetting a profile clears only the selected estimate and marks previous output/quality metadata as stale without deleting the previous output.
- NVENC preflight detects any effective profile requesting NVENC, including custom profiles, and CPU fallback is applied when the encoder is not listed and the user accepts the fallback.

### Static checks performed
- C# source lexical/delimiter scans and project/app manifest XML validation passed for Preview 7.
- No .NET SDK/compiler or Windows Forms runtime is installed in this environment; compilation/UI tests are not claimed.
- Windows profile reload, mixed-profile encode, report correctness, and resume profile-fingerprint behavior require the manual tests in `tests/per-file-profile-smoke-test.md`.


## v12.0.0-preview.8 audio processing audit

- C# project version and main window caption updated to Preview 8. The checkpoint pipeline version includes the audio-specific suffix so old outputs are not reused under changed audio behavior.
- Global AppData settings and per-file profile snapshots include audio mode, gain percent, limiter flag, LUFS target, true-peak target, and AAC bitrate. Older Preview 7 profile JSON files can omit the new non-required fields and retain their default Keep original values.
- Gain 100% maps to audio stream copy where accepted. Non-100% gain and EBU R128 map to AAC filters for every audio ordinal. The silent-track loudnorm parser marks `-inf` measurements unusable and triggers dynamic fallback.
- EBU processing runs one measurement process per audio track before the main encode. The filter chain applies the measured second pass and an oversampled peak-safety stage, then resamples to the probed source track rate.
- `Compression_Estimates.csv` already includes the audio fields; `Compression_Quality_Report.csv` now includes the effective audio mode, gain, limiter, target LUFS, true-peak target, and AAC bitrate.
- Output validation compares output audio-track count against the source; checkpoint reuse performs the same count check.
- FFmpeg 7.1.5 smoke tests passed for multi-track stream copy, 90%/110% gain, gain limiting, two-pass EBU R128, silent fallback, sample-rate retention, and no-audio input. See `tests/audio-processing-smoke-test.md`.
- All seven C# source files passed a Pygments-based lexical delimiter scan; project and manifest XML parsed. This is not a C# compile. The .NET SDK/MSBuild is unavailable in this environment, so compilation, WinForms runtime, profile persistence, and full batch behavior remain unverified.


## v12.0.0-preview.9 comparison-preview audit

### Code review
- Added a selected-row action and time-range dialog. The selected item's effective per-file or global encode settings are passed to the preview generator.
- Preview sample encoding reuses `EncodeAsync`, including EBU loudness measurement, gain filters, CPU x265, NVENC, audio-copy handling and recognized AAC fallback. NVENC runtime errors retry the preview sample with CPU x265.
- The original reference is extracted to a temporary FFV1 Matroska file; no audio is encoded in that temporary file. MP4 uses input-side accurate seek; TS uses output-side accurate seek.
- Final comparison maps the encoded preview's audio tracks, so processed gain / EBU audio is heard in the review artifact. No source audio is separately reprocessed at composition time.
- Each pane is fitted to an orientation-aware maximum 720p display canvas; no intentional upscaling is used for smaller inputs. Final review video is H.264 `libx264` CRF 12 with Fast Start.
- Both video streams use `settb=AVTB,setpts=PTS-STARTPTS`; the composition forces the preview FPS after hstack. Testing found that omitting the final time-base/FPS normalization could cause a 59.94-FPS, short-duration hstack output even when each source was 29.97. The corrected graph was retested.
- Preflight checks `libx264` and `ffv1`. FFprobe verifies final comparison dimensions, duration, audio-track count and decodable video frames before moving the `.partial.mp4` into place.
- Cancellation/failure cleanup deletes the encoded sample, FFV1 reference, and incomplete comparison. Completed previews are kept in `%TEMP%\CGVideoCompressor\Previews`; files older than 14 days are cleaned on the next preview creation.

### FFmpeg CLI tests
- FFmpeg 7.1.5 on Linux test container.
- H.264/AAC MP4 source, 1920×1080, 29.97 FPS, 7-second offset / 5-second segment: output H.264 2560×720, 29.97 FPS, AAC 48 kHz, approx. 5.01 s.
- MPEG-TS source, 1920×1080, 29.97 FPS, same later offset: output H.264 2560×720, 29.97 FPS, AAC 48 kHz, approx. 4.99 s.
- Portrait 1080×1920, 24 FPS, no audio: output H.264 1440×1280, 24 FPS, no audio, approx. 4.96 s.
- 640×360, 59.94 FPS source with Auto-to-29.97 output and 110% gain: output H.264 1280×360, 29.97 FPS, AAC 48 kHz, 5.00 s.
- The corrected split uses a 2-pixel separator and MP4 title metadata identifying Original-left / Compressed-right.

### Not verified
- C# compilation, WinForms rendering, progress event responsiveness, and default video player launch; no .NET SDK or Windows runtime is available here.
- Real NVIDIA NVENC execution and fallback on target hardware.
- The comparison panes are display-capped; inspect the actual compressed output or use VMAF/SSIM for full-output resolution assessment.


## v12.0.0-preview.10 frame-rate preservation audit

### Implementation review
- Added a canonical `FrameRateModes` helper with `Auto (>30 → 29.97)`, `Keep source FPS`, and `29.97 FPS` modes.
- The former UI label/value `Original` is normalized to `Keep source FPS`, preserving compatibility for old AppData settings and per-file profile JSON. Resume fingerprint serialization maps the canonical mode back to the legacy `Original` token, avoiding unnecessary re-encoding of already completed outputs when all other settings match.
- Keep source FPS does not add an `fps` video filter; `-fps_mode passthrough` is used for the output. Scaling filters, when selected, do not alter frame timing.
- Auto continues to force 30000/1001 CFR only when the probed source frame rate is above 30.05 FPS. Forced 29.97 always applies the `fps=30000/1001` filter and CFR output mode.
- The selected mode remains in effective per-file options and therefore flows through estimates, comparison previews, quality assessments, CSV reporting and resume fingerprints.
- Existing Auto default is retained; this change does not silently alter previous behavior.

### FFmpeg CLI tests
- Keep source FPS: 60000/1001 source → 60000/1001 output, 300/300 decoded frames, 5.005 s duration.
- Keep source FPS: 24000/1001 source → 24000/1001 output, 120/120 decoded frames, 5.005 s duration.
- Keep source FPS: 25/1 source → 25/1 output, 125/125 decoded frames, 5.000 s duration.
- Keep source FPS: 50/1 source → 50/1 output, 250/250 decoded frames, 5.000 s duration.
- Keep source FPS: synthetic VFR MP4 → VFR HEVC MP4, 210/210 decoded frames; irregular frame timestamp intervals (one/two-frame gaps) were retained by passthrough.
- These are FFmpeg CLI tests with synthetic sources. They do not prove that the WinForms interface compiles or runs on Windows.

### Not verified
- C# compilation and Windows Forms runtime (the .NET SDK and Windows runtime are unavailable in this environment).
- Real-world VFR source handling from the user's collection and actual GPU/NVENC output.

## v12.0.0-preview.10 documentation review

- Added `docs/FRAME_RATE_MODES.md` as the user-facing guide for Auto (>30 → 29.97), Keep source FPS, and forced 29.97 FPS.
- Clarified that Keep source FPS preserves decoded presentation cadence/timestamps using passthrough; it does not stream-copy the compressed video bitstream.
- Documented that container time-base representation can cause small displayed average-FPS differences, so frame count and PTS cadence should also be checked.
- Documented global/per-file profile behavior, estimate/preview/quality/report/resume integration, and compatibility mapping from the older `Original` setting.
- README, changelog, and manual checklist now link or refer to the dedicated guide.
- Documentation-only update; no C# source or encode behavior changed in this revision.


## Preview 11 batch report audit

- Added `BatchReportWriter` as an isolated report-writing component. It writes UTF-8-with-BOM CSV and a human-readable text summary. The CSV has 51 columns; a static field-order check confirmed that the header and row builder both contain 51 fields.
- Report rows are generated from the in-memory queue after all run outcomes are known; therefore failed, skipped, cancelled, and not-processed items are not silently omitted.
- Source and output average total bitrates use `file bytes × 8 / duration`, consistently including all tracks/container overhead. This is deliberately labelled average total bitrate, not elementary video bitrate.
- Aggregate space saved is calculated over successful, resumed, and recovered outputs only; failed/unprocessed inputs do not distort the aggregate. Negative aggregate savings are reported as an increase.
- Reused outputs are distinguished from new encodes; the current-run encoding duration for resumed files is zero.
- When a size estimate exists, the actual report includes predicted bytes, estimate sample low/high, sample count/method, and error bytes/percent (actual minus predicted). When no estimate exists, those CSV cells are empty.
- Added an Open batch report button using Windows shell file associations.
- Static checks performed: report header/row field count and order (51 each), CSV escaping review, changed-source delimiter checks, project XML, and archive integrity. Build/runtime testing is still pending because .NET SDK and Windows Forms are unavailable here.


## v12.0.0-preview.12 discard-if-not-smaller audit

### Behavior / safety review
- Added a global persisted checkbox, **Discard output if not smaller than source**, default off. Older AppData settings that do not contain the new property deserialize to the default `false`.
- The policy is evaluated only after FFmpeg reports success, the temporary MP4 exists and is larger than the minimum validation size, FFprobe confirms video dimensions/duration, audio-track count matches, and the source fingerprint still matches the pre-encode source.
- The comparison uses final temporary MP4 container bytes against the source file bytes. This includes video, audio and MP4 container overhead. Strictly smaller candidates commit; equal or larger candidates are discarded. A source size of zero/unknown fails open.
- Only the current uncommitted `.partial.mp4` is deleted. Source media and already-committed outputs are never deleted or overwritten. Completed/resumed outputs are left untouched if the option is enabled later.
- Discarded candidates do not call `MarkOutputReady`, are not marked Completed, and do not proceed to quality assessment. They are recorded as `Skipped — not smaller`, with candidate/source byte counts and actual encoder.
- Added checkpoint status `DiscardedNotSmaller`, including source/settings fingerprints, candidate/source byte counts, details and actual encoder. With resume enabled, an unchanged source/settings pair reuses this decision only when the previously used actual encoder matches the currently requested encoder. A previous NVENC-to-CPU fallback is retried rather than cached because GPU initialization may be transient. A different source fingerprint or changed encode settings does not reuse the decision; disabling resume also causes a new attempt. The output policy is excluded from `EncodeOptions` fingerprints because it does not change encoded bytes.
- Extended the batch CSV with the policy state and discarded candidate bytes. The summary reports the separate discard count; rejected candidates are excluded from successful output/storage totals and output bitrate.
- Added `CompressionOutputPolicy.ShouldDiscardIfNotSmaller` to make the disabled / smaller / equal / larger boundary explicit and testable.

### Static verification performed
- AppSettings property, GUI checkbox, persistence load/save, busy-state control, batch encode gate, checkpoint state, CSV row, and summary count were cross-checked.
- CSV header and data row field counts were validated programmatically.
- Policy boundary matrix reviewed: disabled (keep), smaller (keep), equal (discard), larger (discard), unknown source size (keep).
- Checkpoint JSON fields are additive; old records deserialize with zero values and are unaffected.
- Project and manifest XML validation and C# lexical delimiter checks were run; archive integrity and SHA-256 were checked.

### Not verified
- No .NET SDK/MSBuild/C# compiler is installed in this environment, so this project has not been compiled.
- WinForms rendering, settings persistence, checkpoint resume, and real file-size outcomes need a Windows 10/11 manual run.
- No actual encode was run specifically to force deterministic output-equal or output-larger cases; the decision helper boundaries are source-reviewed and included in manual testing.


## v12.0.0-preview.13 x265 content profile audit

### Implementation review
- Added `X265ContentProfile` to global `AppSettings` and `EncodeOptions`; missing values from older settings/profile JSON default to Standard.
- Added global and per-file UI selectors with explanatory tooltips. The selectors are disabled when NVIDIA NVENC is selected because these are x265-only options.
- Standard emits the previous `open-gop=0` x265 parameter set. CG / line art emits `aq-mode=4:aq-strength=1.0`; Dark scenes / 8-bit emits `aq-mode=3:aq-strength=1.0`.
- The profile is copied through the sample estimator, comparison preview and NVENC-to-CPU fallback paths, and appears in estimate, quality and batch report CSVs with the actual encoder identified.
- Per-file profile validation accepts only the known profile labels. Unknown or malformed values do not silently select an unrecognized parameter string.
- The standard profile property is omitted from resume fingerprints so old Preview 12 Standard checkpoints remain reusable; non-standard choices participate in the fingerprint. This property is retained in the fingerprint for an NVENC request if it is non-standard, because an NVENC initialization failure may use it during CPU fallback.

### FFmpeg CLI smoke tests
- FFmpeg 7.1.5 / libx265 accepted the Standard `open-gop=0` parameter set and produced a valid HEVC MP4 at 1280×720, 30000/1001 FPS, 120 frames.
- `aq-mode=4:aq-strength=1.0` was reported by the x265 log and produced valid decodable HEVC output.
- `aq-mode=3:aq-strength=1.0` was reported by the x265 log and produced valid decodable HEVC output.
- Short 640×360 checks produced 60-frame HEVC MP4s for both non-standard profiles.
- These synthetic tests confirm parameter support and stream validity only; no claim is made that either profile improves quality for every CG source.

### Static checks
- C# file lexical/delimiter scan, settings/property wiring, per-file persistence validation, option cloning, encoder argument builder, resume fingerprint behavior, and report field alignment were reviewed.
- Project and manifest XML validation and ZIP integrity are checked in the release script/results.

### Not verified
- C# compilation and WinForms runtime (the .NET SDK / Windows runtime are unavailable in this environment).
- Actual NVENC device initialization and fallback on Windows.
- Visual comparison on the user's source footage; select a per-file profile only after reviewing a representative preview.


### Final Preview 13 verification pass

- Repeated a matched 1280×720, 1-second, 29.97 FPS smoke encode with Standard, AQ mode 4, and AQ mode 3 using the same source and CRF/preset. All three outputs were valid HEVC MP4 files with 30 frames and decoded fully without FFmpeg errors. x265 logs explicitly reported AQ mode 4 / strength 1.0 and AQ mode 3 / strength 1.0 for the optional profiles.
- Rechecked global and per-file profile selectors, settings persistence, profile validation, option cloning, x265 argument construction, NVENC-to-CPU fallback option propagation, estimator/preview/quality/report propagation, and resume fingerprint behavior.
- Updated per-file settings documentation and corrected the GUI tooltip wording. Removed synthetic test media from the release package; the text test report remains.
- Re-ran C# lexical/delimiter scanning on all nine C# source files (no unmatched delimiters or non-directive lexer errors) and parsed the project/manifest XML successfully.
- The environment has FFmpeg 7.1.5 with libx265 but no .NET SDK/MSBuild and no Windows Forms runtime. The application is therefore still an uncompiled source preview; Windows build, GUI layout, NVENC hardware, profile persistence, fallback, resume, and representative real-CG visual comparisons remain outstanding.


## Preview 14 — FFmpeg dependency manager audit

Implemented in `FfmpegDependencyManager.cs` and `FfmpegManagerDialog.cs`. The manager uses a version-specific Gyan.dev Essentials ZIP URL and SHA-256 endpoint, validates the host is `www.gyan.dev` over HTTPS, limits archive download size to 600 MB, verifies the full archive digest with constant-time comparison, extracts only required executable basenames from a `bin` path, validates executables/capabilities before installation, and stages/rolls back the per-user directory swap. Third-party executables are not in this source package.

Upstream baseline checked 2027-01-02: FFmpeg 9.1 Essentials ZIP; SHA-256 `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd`. Gyan.dev describes Essentials as containing `libx264`, `libx265`, `libvmaf`, and hardware support including NVENC; the page identifies all listed Windows builds as static GPLv3.

Static source review performed: project XML parsed; all C# files were checked for balanced lexical delimiters. This environment lacks the .NET SDK and Windows runtime, so C# compilation, WinForms launch, real network download, ZIP extraction under Windows, Defender behavior, cancellation, and file-locking/rollback remain unverified. The manual Preview 14 checklist must be run on Windows before relying on the managed update path.


### Final Preview 14 manager review

- Added cancellation tokens for release-version and checksum lookup, not only the archive transfer. The dialog's **Cancel operation** button now cancels either network metadata lookup or archive download.
- Update checks request the GPLv3 acknowledgement before disabling the controls; the acknowledgement checkbox remains interactive when required.
- Reviewed update comparison for older version, current version/same hash, current version/changed hash, and installed version newer than upstream.
- Confirmed Gyan.dev's release page currently reports FFmpeg 9.1 (2026-11-20) and lists a 113 MB Essentials ZIP; its version endpoint returns 9.1, and the version-specific SHA-256 endpoint returns the pinned digest recorded in source.
- The checksum is supplied by the same upstream domain as the archive. It detects corruption/mismatch but is not an independent publisher signature.
- C# files were lexed with Pygments; no lexical errors were reported for new manager files. Existing `#` preprocessor lines in `FfTools.cs` are reported as unsupported lexer tokens, not C# syntax failures. Project and app manifest XML parse successfully.
- Compilation, Windows Forms execution, download/extraction, cancellation, Defender/SmartScreen, and directory-swap rollback still require a Windows 10/11 test because this environment lacks the .NET SDK and Windows runtime.


## Preview 15 — Benchmark & Auto-Tune audit

### Implementation review
- Added `AutoTuneOptionsDialog`, `AutoTuneResultsDialog`, `AutoTuneBenchmarkService`, and the selected-item **Benchmark / Auto-Tune...** action.
- The benchmark tests CPU x265 only and uses the effective selected-file settings for resolution, frame rate, GOP, x265 preset and content profile. Candidate CRFs are user-configurable, 2–8 values at a fixed step of 2.
- Creates synchronized FFV1 reference samples and video-only HEVC candidate samples. It applies the same scale/FPS filter logic to the lossless reference and candidate, including output-side accurate seeking for late MPEG-TS samples.
- Runs VMAF or SSIM against each candidate sample. Auto resolves to one metric on the first successful comparison and holds that metric constant for the remainder of the run; pass/fail uses the minimum window score, with the average also displayed.
- Recommends the lowest estimated total size among candidates meeting the quality threshold. The estimate uses median video-stream bitrate when FFprobe reports it (avoiding extrapolation of short MP4 index overhead), otherwise video-only sample bytes/duration; expected audio bitrate and a small container allowance are added.
- Applies recommendations only after explicit user action. Global or per-file profiles are updated as appropriate, encoder changes to CPU x265, and old estimates/quality state are invalidated. A benchmark run by itself does not touch batch outputs or resume checkpoints.
- Writes a timestamped AutoTune CSV to the configured output folder and removes temporary references/candidates in `finally` paths.

### FFmpeg CLI smoke tests
- Synthetic static CG-like 640×360, 24 FPS MP4: CRF 22/24/26/28 sample runs at three timeline windows; SSIM scores 0.997010 / 0.995959 / 0.993743 / 0.991960. Sample file bytes 11,433 / 10,938 / 10,634 / 10,687. Under an SSIM ≥0.993 threshold, CRF 26 was the smallest measured passing sample; CRF 28 was slightly larger, which is why selection is based on measured estimate rather than CRF order alone.
- 1920×1080 source downscaled using the application's orientation-aware 720p expression: FFprobe confirmed 1280×720, 24 FPS, and SSIM 0.998550 against the matched FFV1 reference.
- Late TS reference sample: output-side accurate seek produced a four-second 640×360 reference with 96 decodable frames.
- The development FFmpeg contains libx265 and SSIM but not libvmaf. Auto therefore resolves to SSIM in this environment; explicit VMAF-only requires a build containing `libvmaf`.

### Static verification
- Updated app title, assembly version, changelog, README, and Windows manual checklist.
- Source-level lexical delimiter scans and project/manifest XML validation are included in package verification.

### Not verified
- No .NET 10 SDK / Windows Forms environment is installed here. C# compilation, actual WinForms controls, settings/profile persistence, Windows cancellation behavior, and end-to-end report creation still require a Windows test.
- Actual VMAF execution and NVIDIA GPU encoding were not tested in this container.
- Size projections remain sample-based approximations and require real CG collection benchmarking.

### Final Preview 15 documentation and recommendation review

- Added `docs/AUTO_TUNE_GUIDE.md` and linked it from the README.
- Corrected the benchmark button tooltip so it describes the real selection rule: smallest estimated output among candidates meeting the minimum sample-quality threshold.
- Re-ran the synthetic 640×360 CRF 22/24/26/28 comparison: SSIM remained 0.997010 / 0.995959 / 0.993743 / 0.991960, and sample sizes remained 11,433 / 10,938 / 10,634 / 10,687 bytes. At SSIM ≥0.993, CRF 26 is the smallest passing sample; CRF 28 is slightly larger and below threshold.
- Rechecked Preview 15 source lexing and project/manifest XML parsing. The container still has no .NET SDK or Windows Forms toolchain, so no C# compilation or Windows GUI claims are made.
- Windows CI follow-up (2027-01-02): The first Actions build restored the .NET 10 project and reached compilation, then reported CS0136 because the Gain (%) limiter declared `preEncodeCeilingDb` and `ceiling` in a nested scope that conflicts with the EBU R128 declarations. Renamed only the Gain (%) locals to `gainPreEncodeCeilingDb` and `gainCeiling`; calculations and filter behavior are unchanged. A new CI run is required to validate the correction.

## Windows 10 CET compatibility diagnostic

- Added `<CetCompat>false</CetCompat>` to the compressor and standalone WinForms smoke-test project files on the `release/win10-multifile-diagnostic` branch.
- This asks the .NET Windows app-host to be published without the CET Shadow Stack compatibility marker, following Microsoft's documented .NET 9+ compatibility workaround. It is scoped to these built executables; it does not change Windows-wide exploit-protection settings.
- This is a diagnostic compatibility build, not a permanent security-policy decision. It reduces CET Shadow Stack protection for these processes and should be retained in a production build only if required and accepted.
- Rebuild and test both artifacts on the user's Windows 10 machine. If the smoke test displays its form, then test the compressor folder-deployment artifact. If the smoke test still fails, capture the console output and `%TEMP%\\CGVideoCompressor-WinFormsSmokeTest.log`.
- Windows Forms execution on the target PC remains the deciding validation; a successful CI publish alone does not prove runtime compatibility.

## UI/UX overhaul — tabbed WinForms workspace

### Design references
- HandBrake separates output controls into Summary, Dimensions, Filters, Video, Audio, Subtitles, and Chapters; this application adopts the relevant Video and Audio separation without adding unrelated workflows. Reference: https://handbrake.fr/docs/en/latest/.
- Shutter Encoder documents a central file list, render queue, and saved presets alongside a broad FFmpeg options surface. The redesign keeps the queue central and moves less frequently used settings out of the queue workspace. Reference: https://www.shutterencoder.com/documentation/.
- Microsoft Windows navigation guidance emphasizes simplicity, consistency, clear destination labels, and avoiding too many prominent navigation choices. Reference: https://learn.microsoft.com/en-us/windows/apps/design/basics/navigation-basics.

### Layout changes
- Main navigation: Queue, Video, Audio, Output & Quality, Activity.
- Persistent top-level brand/tool header; FFmpeg management is available without occupying queue space.
- Persistent footer contains current-file and batch progress, Start compression, Cancel, Open output, and Batch report actions.
- Queue workspace focuses on the source folder, scan/estimate actions, selected-file tools, and a reduced set of high-value columns.
- Encoder, audio processing, output policy, quality assessment, and resume settings are grouped by task.
- Per-file profiles now use separate Video and Audio tabs.
- Shared color, typography, button, form-control, and grid styling is applied across the main form and supporting dialogs.

### Behavior preservation checks
- Reused the existing control instances so event wiring, persisted settings, validation, estimates, per-file profiles, and batch processing continue to use the same values.
- No FFmpeg arguments, quality formulas, file naming, checkpoint rules, or encoding defaults were intentionally changed.
- The project CET compatibility override remains set on this diagnostic branch.
- Build and Windows GUI validation are required after the layout rewrite, including window resizing, high-DPI scaling, enabled/disabled controls, dialog layout, and a short encode.

### UI layout follow-up
- Corrected the shared WinForms theme switch ordering so the more specific TableLayoutPanel and FlowLayoutPanel cases are checked before the base Panel type.
- Increased the queue source-folder card's row height to preserve usable space for the path field, Browse button, and recursive-scan option at the default window size.
- Applied the shared theme to both the Auto-Tune configuration dialog and its results dialog.

### Dropdown control redesign — owner-drawn pass
- Follow-up user feedback confirmed the previous property-only change still rendered white on the target PC. The likely cause is native Windows ComboBox theming overriding the control's BackColor; setting FlatStyle.Standard alone was not a reliable visual treatment.
- Switched the shared theme to `DrawMode.OwnerDrawFixed` and a shared `DrawItem` painter. The collapsed selection receives a stronger blue-tinted fill, dark-blue border, left accent rail, and a stronger border while focused. Popup items use a blue selected state with white text.
- Kept the actual Windows Forms ComboBox in place. The OS continues to own popup opening, item selection, keyboard navigation, and focus behavior; only item appearance is owner-drawn. Reference: https://learn.microsoft.com/en-us/dotnet/desktop/winforms/controls/controls-with-built-in-owner-drawing-support and https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.combobox.drawitem.
- This is intended to apply centrally to ComboBoxes in the main workspace and themed dialogs, including per-file settings and Auto-Tune.
- No encoder arguments, settings values, event handlers, profiles, or batch behavior were intentionally changed.
- Windows CI build and visual validation are separate checks. After building, manually inspect the collapsed fields and open lists on the user's Windows 10 display, including focus, keyboard selection, enabled/disabled controls, and per-file dialogs.


## Radio-button setting choices

- Feedback suggested that several dropdowns were unnecessary because their option lists are short. Converted the two- and three-option groups to visible native RadioButton controls through the shared `RadioChoiceGroup`: encoder, output resolution, frame rate, x265 content profile, audio mode, quality metric, Auto-Tune metric, and Auto-Tune sample count.
- Kept x265 preset (9 choices) and NVENC preset (7 choices) as dropdowns, where a compact list remains more appropriate.
- Applied the same radio choices in the global settings page, per-file profile dialog, and Auto-Tune dialog to avoid inconsistent interaction patterns.
- The new control exposes the same selected string/index semantics to existing UI logic. Persisted setting names/values, profile JSON, encoder option mapping, and event-driven state updates remain unchanged.
- Manual Windows validation should check wrapped labels, radio selection with mouse and arrow keys, disabled state while a batch is active, settings persistence after restart, and per-file profile save/reload.


## Action button clipping correction

- Clarified feedback: the issue concerned normal action buttons such as Browse and Open output, not the radio-option controls.
- The shared button theme previously replaced each button's configured margin with `Padding(4)` and required a 34 px minimum height. This over-constrained dock-filled buttons inside compact TableLayoutPanel cells; the Browse button's source-card row and the footer's two-row action grid were particularly tight.
- Removed the forced shared margin so each parent layout keeps its intentional spacing. Reduced the minimum button height to 30 px and vertical padding to 2 px, while retaining the full flat rectangular border and existing primary/secondary color states.
- Restored the short-option controls to native RadioButtons; the temporary segmented rectangular choice-button implementation has been removed.
- Windows CI and visual verification should confirm all four sides of Browse, Open output, Batch report, queue toolbar, and dialog buttons at default size and after resizing.

## Contextual tooltips and per-option descriptions

- Added a shared `SettingHelp` catalog and extended `RadioChoiceGroup` with per-option tooltip assignment. The main window and per-file profile editor now share exactly the same descriptions for encoder, resolution, frame-rate, x265 content profile, and audio mode.
- Quality-assessment options have individual descriptions (Auto fallback, VMAF-only dependency, and SSIM scale). Auto-Tune metric and sample-count options also explain their own tradeoffs.
- Added tooltips to the x265/NVENC preset selectors, including a guide to each preset level, plus CRF/CQ, GOP, Fast Start, audio gain, peak limiter, LUFS, true peak, AAC bitrate, quality assessment, resume, discard-if-not-smaller, recursive scan, and output destination.
- Tooltips use a 450 ms initial delay and 12-second display duration so longer explanations can be read. Help text is attached to the actual radio button items, not only the containing control.
- No option strings or persisted settings were changed. Tooltips do not alter enable/disable logic, FFmpeg arguments, estimates, or output behavior.
- Windows validation should hover each radio choice and preset field in the main and per-file dialogs, confirm tooltips remain visible and readable, and verify disabled controls still show their help.


## Full WinForms layout audit

- Audited MainForm, PerFileSettingsDialog, AutoTuneOptionsDialog, AutoTuneResultsDialog, FfmpegManagerDialog, ComparisonPreviewDialog, RadioChoiceGroup, and UiTheme.
- Confirmed the per-file Video grid's original five 18%-height rows could be shorter than radio-choice wrappers (approximately 100px including margins). Replaced percentage sizing with content-sized rows and a scroll host. The Audio grid now uses the same content-sized strategy.
- Confirmed Auto-Tune's original four 25%-height rows gave the two-radio-group first row too little vertical room compared with the later numeric-input rows. Replaced with AutoSize rows and a scrollable host.
- Increased main header, source-folder and footer allocations; removed vertical source-field padding and Browse margins that consumed the remaining cell height.
- Replaced main field wrappers with content-sized table layouts and allow card descriptions to wrap. RadioChoiceGroup is now 76px high to accommodate two wrapped option rows.
- Changed Auto-Tune result, FFmpeg manager action/progress, and comparison-preview action rows to size to their contents.
- Full findings and a per-screen manual test checklist are in docs/UI_LAYOUT_AUDIT.md.
- Windows CI passed for the layout code. It confirms compile/publish, not actual pixel-level rendering on the user's Windows PC. Manual checks remain required at display scaling levels 100%, 125%, and 150%, and after resizing.

## Preview 16 — SVT-AV1 and cross-encoder comparison

### Implemented source changes
- Added `CPU SVT-AV1` as an optional encoder using FFmpeg `libsvtav1`; CPU x265 remains the default and NVIDIA NVENC remains available.
- Added dedicated SVT-AV1 CRF (0–63) and VOD preset (0–11) values to global settings, per-file settings and serialized `EncodeOptions`.
- Added capability detection at startup and before batch encoding. If the requested AV1 encoder is missing, the user must choose whether to fall back to CPU x265.
- Added an independent encoder-comparison workflow. It prepares shared FFV1 reference samples and measures selected encoder/quality candidates with the same VMAF or SSIM metric. Each encoder keeps its own parameter scale.
- Results include minimum and average sample score, estimated file size, sample encoding time and realtime speed. Only candidates meeting the minimum-sample threshold qualify for the size-first recommendation.
- Added a CSV comparison report and optional Apply action for global or selected per-file settings.
- Added AV1 encoder details to estimate and batch CSV reports.

### Compatibility and safeguards
- HEVC output continues to use the `hvc1` MP4 codec tag. AV1 output does not force the HEVC tag; the MP4 muxer selects the AV1 `av01` tag.
- x265 Auto-Tune remains a separate workflow.
- SVT-AV1 batch encoding is CPU-only. NVENC fallback behavior remains limited to the pre-existing NVENC path; SVT-AV1 runtime encode errors are reported instead of silently switching encoders.
- New SVT-only settings are excluded from x265/NVENC resume fingerprints so prior HEVC checkpoints remain reusable.
- AV1 is opt-in. No existing quality defaults or HEVC settings were changed.

### Validation still required
- Windows Actions compile/publish status must be checked for this exact branch commit.
- Runtime testing requires an installed FFmpeg build that reports `libsvtav1` in `-encoders`.
- Compare representative CG, line-art, dark-scene and motion-heavy samples. A short benchmark is only a planning estimate; final full-file quality and size can differ.
- Confirm playback of AV1-in-MP4 in the user's target players before switching any routine workflow to AV1.
