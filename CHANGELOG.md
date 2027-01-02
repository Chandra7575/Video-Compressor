# Changelog

## Preview 16 — Optional SVT-AV1 and cross-encoder comparison

- Added optional CPU SVT-AV1 MP4 encoding through FFmpeg `libsvtav1`. HEVC x265 remains the default and existing NVENC behavior is retained.
- Added separate SVT-AV1 CRF (0–63) and VOD preset (0–11) controls, defaulting to CRF 30 / preset 8. The AV1 controls are persisted in global settings and per-file profiles.
- Added FFmpeg capability detection and a batch preflight prompt when a selected AV1 profile cannot be encoded by the installed build. The prompt offers CPU x265 fallback; a missing AV1 encoder is never silently reported as AV1.
- Added a separate cross-encoder comparison workflow for x265, NVENC and SVT-AV1. It uses identical sample windows and FFV1 reference segments, a consistent VMAF or SSIM metric, independent encoder-specific quality ranges, minimum sample score, estimated full-file size, encoding duration and real-time speed.
- Added a comparison results table and CSV report. A measured candidate can be applied to global settings or the selected video's custom profile. The existing x265 Auto-Tune is unchanged.
- Added SVT-AV1 values to batch and estimate reports. HEVC checkpoint fingerprints omit the new AV1-only settings so existing x265/NVENC completed jobs remain reusable.
- Added `docs/AV1_ENCODER.md` covering settings, benchmark behavior, compatibility and limitations.

## Full WinForms layout audit and spacing correction

- Audited the main workspace, Queue/Video/Audio/Output & Quality/Activity tabs, per-file Video/Audio editor, Auto-Tune options/results, FFmpeg dependency manager, comparison preview, shared radio-choice control, and shared button theme.
- Replaced fixed-height field wrappers with content-sized TableLayoutPanel wrappers. Radio-choice groups now reserve enough height for wrapped three-option rows.
- Replaced the per-file Video and Audio percentage-based grid rows with AutoSize rows inside scrollable tab content. This prevents long labels and radio groups from overlapping following settings.
- Replaced Auto-Tune's equal 25% field rows with AutoSize rows and a scrollable field host; intro/warning/result labels now wrap to their measured height.
- Increased main header/footer/source-card row allocations, removed excess vertical padding around Browse, and allow main card descriptions to wrap.
- Made FFmpeg manager action/progress rows and comparison/Auto-Tune result action rows size to their children instead of relying on fixed heights.
- Added docs/UI_LAYOUT_AUDIT.md with the source-level findings and a Windows visual checklist covering 100%, 125%, and 150% DPI scaling.
- No encoding behavior, app setting strings, profiles, FFmpeg arguments or batch processing rules were changed.

## Contextual settings tooltips

- Added per-option descriptions to the encoder, resolution, frame-rate, x265 content-profile, audio-mode, quality-metric, and Auto-Tune choice groups.
- Added helper text to CRF/CQ, x265/NVENC presets, GOP interval, MP4 Fast Start, audio gain/limiting/loudness/true-peak/bitrate, quality assessment, resume, and output-size policy controls.
- Added input-folder, recursive-scan, output-folder, comparison, benchmark, and Auto-Tune threshold/sample-count help.
- Centralized wording in `SettingHelp.cs` so global and per-file settings stay consistent.
- Extended tooltip display timing so longer descriptions remain readable. No encoding defaults, stored setting values, or FFmpeg arguments changed.

## Action button layout correction

- Fixed action buttons appearing vertically clipped in compact layouts such as the source-folder Browse cell and the footer action grid.
- The shared theme no longer overwrites layout-specific button margins. Reduced the minimum button height from 34 px to 30 px and tightened vertical padding so dock-filled buttons fit their parent cells.
- Retained full rectangular borders, primary/secondary colors, hover states, and click behavior.
- Kept native radio buttons for the short setting choices; longer presets remain dropdowns.

## Radio-button choices for short option lists

- Replaced dropdowns with visible native radio buttons for settings that have two or three options: encoder, output resolution, frame rate, x265 content profile, audio mode, and quality metric.
- Applied the same choice treatment to per-file settings and the Auto-Tune metric/sample-count options.
- Kept dropdowns for longer preset lists, including x265 and NVENC presets.
- Added a shared `RadioChoiceGroup` control so all selected values continue to use the existing strings and indices. Existing settings/profile JSON and FFmpeg option mapping remain unchanged.
- The global layout reserves more vertical space for wrapped radio groups; per-file and Auto-Tune dialogs retain their existing sections and behavior.

## Dropdown control redesign

- Replaced property-only ComboBox coloring with owner-drawn rendering because Windows can ignore BackColor on themed native ComboBoxes.
- Added a clearly tinted selection field, dark-blue outline, left accent rail, and stronger focus indication.
- Dropdown options now use a blue selected state with white text instead of blending into the white card surface.
- Kept the native ComboBox popup, selection model, mouse/keyboard interaction, and existing setting/event logic. No FFmpeg or encoding behavior changed.


## UI/UX overhaul — tabbed workspace

- Reorganized the main WinForms window into Queue, Video, Audio, Output & Quality, and Activity tabs.
- Kept start/cancel actions and current-file/batch progress visible in a persistent footer.
- Reduced the default queue table to the key batch-review columns while retaining the underlying probe, estimate, and quality data.
- Added a consistent light Windows desktop theme and restyled the per-file profile editor with separate Video and Audio tabs.
- Applied shared styling to the FFmpeg manager, comparison preview, and Auto-Tune dialogs; no encoding defaults or FFmpeg command behavior changed.


## v12.0.0 — First C# / WinForms milestone

- Replaced the PowerShell GUI/engine shell with a C# Windows Forms application.
- Added MP4/TS folder scan, optional recursion, and FFprobe metadata analysis.
- Added CPU x265 and NVIDIA HEVC NVENC encoding controls.
- Added Original/720p maximum sizing, FPS modes, GOP seconds, and MP4 Fast Start.
- Added current-file and overall-batch progress bars.
- Added process cancellation, partial output cleanup, output validation, no-overwrite output naming, error isolation, and per-file diagnostic logs.
- Added global settings persistence in AppData JSON.
- Deferred v11 advanced functions until the first C# app has passed Windows regression testing.


## v12.0.0-preview.2 — Any-resolution 720p scaling

- Corrected 720p maximum scaling to fit arbitrary input dimensions into an orientation-aware 720p canvas.
- Landscape output is limited to 1280×720; portrait output is limited to 720×1280; square output is limited to 720×720.
- Preserves the input aspect ratio, avoids upscaling, and uses Lanczos downscaling.
- Added a GUI tooltip explaining the any-resolution behavior.
- Expanded the FFmpeg smoke-test matrix to cover 4K, 1440p, 1080p, 4:3, ultrawide, portrait, square, SD, and smaller-than-720 sources.


## v12.0.0-preview.3 — Sample-based output size estimator

- Added an **Estimate sizes** action for the current queue and current global encoding settings.
- Estimates output size and total output bitrate by encoding short samples with the selected CPU x265 or NVIDIA NVENC settings.
- Uses the entire source for clips up to 12 seconds, up to three 4-second samples for clips up to 24 seconds, and up to five 4-second samples at separated timeline positions for longer clips.
- Reports the median sample bitrate as the central estimate and the observed minimum/maximum sample rates as a sample span (not a statistical confidence interval or guaranteed output range).
- Includes audio stream copy in sample measurements and retries with AAC when the MP4 muxer rejects source audio.
- Handles recognized NVENC runtime failures with CPU x265 fallback and records which encoder(s) were used.
- Re-probes each source before estimating, adds predicted size and total bitrate columns, and writes `Compressed/Compression_Estimates.csv`.
- Clears displayed predictions when global encoding settings change.
- Added cancellation/progress integration and separate estimation failure status.


## v12.0.0-preview.4 — MPEG-TS sample seek correction

- Fixed sample estimation for MPEG-TS sources with non-zero start timestamps and timestamp discontinuities.
- MPEG-TS samples now use accurate output-side seeking (decode-and-discard) instead of fast input-side seeking; MP4 samples retain fast input-side seeking.
- Added a post-encode FFprobe frame-count check so audio-only or zero-video-frame samples are rejected instead of producing a misleadingly small estimate.
- Verified five later sample positions on a synthetic H.264/AAC TS source; all produced 119 decodable HEVC frames and approximately four-second samples with copied 48 kHz AAC audio.

## v12.0.0-preview.5

- Added optional post-encode quality assessment with Auto (VMAF preferred, SSIM fallback), VMAF-only and SSIM-only modes.
- Added FFmpeg filter capability preflight.
- Added output/reference alignment by rebasing timestamps and scaling the original to encoded output dimensions.
- Added per-file quality status and score columns.
- Added `Compression_Quality_Report.csv` with metric scale and actual encoder used.
- Quality assessment failure no longer invalidates a completed output; cancellation during assessment preserves that output.
- FFmpeg CLI SSIM smoke tests passed for MP4, 1080p→720p/59.94→29.97, and TS-origin input. VMAF was unavailable in the local FFmpeg build.


## v12.0.0-preview.6 — Resumable batch processing

- Added `BatchCheckpointStore` with a versioned JSON manifest stored in the configured output folder.
- Checkpoint keys combine normalized source paths and a SHA-256 hash of the effective global `EncodeOptions`. Changing encoder, resolution, FPS, quality/preset, GOP, or Fast Start therefore prevents reuse of an output from another profile.
- Added source/output fingerprints using file length, last-write UTC ticks, and SHA-256 samples from the first and last 64 KiB.
- Completed records are skipped only when the source fingerprint, settings fingerprint, output fingerprint and FFprobe validation all pass.
- Failed and cancelled records are retried on the next run. Encoding/OutputReady records are eligible for crash recovery only when a final output exists and its timestamp is consistent with the saved attempt start; the candidate is still FFprobe-validated before reuse.
- Checkpoint state is written at encode start, immediately before final output commit, and after a completed output. The final commit window can be recovered if the process exits after moving the MP4 but before writing the Completed state. The manifest stores the exact temporary output path so interrupted NVENC-to-x265 fallback attempts can clean up the correct partial file.
- Checkpoint writes use a same-directory temporary file and replacement. Checkpoint failures are logged without invalidating an otherwise successful output.
- Added Resume batch checkbox (default enabled) and Reset checkpoint action. Reset deletes only the manifest.
- Resumed outputs are quality-assessed again when quality assessment is enabled.
- Added `tests/checkpoint-smoke-test.md` and Preview 6 Windows manual test steps.
- Source code/static review only in this environment; C# compilation and Windows restart tests remain pending.

- Hardened resume fingerprints to detect metadata changes during fingerprint calculation and fail closed.
- Restricted checkpoint-managed output/partial paths to direct children of the configured output folder.
- Removed an unreachable source-fingerprint fallback in the completion transition; a completed checkpoint is only written when a valid pre-encode source fingerprint exists.


## v12.0.0-preview.7 — Per-file compression profiles

- Added a **Per-file settings...** action for the currently selected queue entry and a Profile column showing Global or a compact Custom summary.
- Added per-file overrides for encoder, resolution, FPS mode, x265 CRF/preset, NVENC CQ/preset, GOP seconds, and MP4 Fast Start. The editor starts from the current global values when creating a profile.
- Added **Use global settings** in the editor to remove a file override and restore inheritance from the global controls.
- Profiles are stored as validated JSON snapshots under `%APPDATA%\CGVideoCompressor\Profiles`, one profile document per normalized input folder. Profile files are not placed beside or inside source media.
- Global setting changes invalidate predictions only for Global-profile entries; custom-profile estimates remain valid because they are independent snapshots. Editing/resetting one profile clears only that entry's estimate and marks its previous output/quality assessment stale without deleting the previous output.
- Size estimation and the estimate CSV now use each video's effective settings (Custom when present, otherwise Global).
- Encoding, NVENC preflight/fallback, output naming, quality report metadata, and resume checkpoint fingerprints now use per-file effective settings.
- A profile fingerprint is part of the resume settings fingerprint through serialized `EncodeOptions`, so changing one file's profile does not reuse an output produced with a different profile.
- Added safe profile loading: invalid/out-of-root records are ignored; corrupt or unknown-schema profile documents are moved aside; a failed save does not leave the UI claiming an unsaved profile was applied.
- Added `PerFileProfileStore` and `PerFileSettingsDialog`; updated Windows manual test steps and migration/audit notes.
- Static/source review only in this environment. C# compilation, profile persistence on Windows, mixed-profile batch encoding, and resume across per-file profile changes still require Windows validation.


## v12.0.0-preview.8 — Audio gain and loudness normalization

- Added global and per-file audio modes: Keep original, Gain (%), and EBU R128.
- Added 0–200% amplitude gain. 100% is unchanged and continues to use audio stream copy where supported; non-100% gain re-encodes every audio track to AAC.
- Added optional 192 kHz oversampled peak limiting for gain boosts above 100%, with look-ahead delay compensation and 2.5 dB pre-AAC headroom against the selected decoded true-peak target. AAC peak regrowth can still vary, so this is a safeguard rather than a strict output guarantee.
- Added two-pass per-track EBU R128 measurement and loudness normalization, configurable LUFS/true-peak targets, and configurable AAC bitrate per audio track.
- Added dynamic loudnorm fallback for silent/unmeasurable audio tracks.
- Resample processed tracks back to their source sample rates after loudness/limiter processing.
- Added pre-batch clipping warning when any file boosts above 100% with the limiter disabled.
- Added output and resume validation of expected audio-track count.
- Included audio options in global settings, per-file profiles, estimation commands, diagnostic logs, and resume settings fingerprints.
- Added `tests/audio-processing-smoke-test.md` and Preview 8 Windows manual test steps.
- FFmpeg CLI smoke tests passed for 90%, 110% with limiter, two-pass EBU R128, silent-track fallback, stream copy, multi-track audio, and sample-rate preservation. C# build/Windows runtime validation remains pending.


## v12.0.0-preview.9 — Before/after comparison preview

- Added **Compare selected...** toolbar action and a start-time / duration dialog (0.1–30 seconds).
- Uses the selected queue item's effective global or custom settings for a short preview encode. NVENC can fall back to CPU x265; MP4 audio stream-copy incompatibility can fall back to AAC.
- Extracts a lossless FFV1 original reference segment and creates a single synchronized side-by-side H.264 MP4: Original left, Compressed right. The audio comes from the processed preview encode.
- Normalizes both input timestamps to AVTB and the same frame rate before and after hstack. A synthetic test exposed an incorrect 59.94 FPS / short-duration result without the final time-base and output-FPS normalization; this is fixed and covered by tests.
- Adds per-stage progress, cancellation, FFprobe validation, temporary-file cleanup, and 14-day retention for generated comparison previews in the user temp folder.
- Each comparison pane is capped to an orientation-aware 720p display size; this is a compact review output, not a full-resolution quality reference.
- Tested FFmpeg CLI workflows for MP4, TS, portrait/no-audio, and 59.94-to-29.97 plus processed audio. C# compilation / Windows Forms runtime remains unverified without a .NET SDK and Windows environment.


## v12.0.0-preview.10 — Explicit Keep source FPS option

- Renamed the previous ambiguous frame-rate choice `Original` to the explicit `Keep source FPS` label in both global settings and per-file profiles.
- Kept `Auto (>30 → 29.97)` and `29.97 FPS` as separate selectable modes.
- Added tooltips explaining the behavior: Keep source FPS applies no `fps` filter and uses FFmpeg `-fps_mode passthrough`, preserving each decoded frame's presentation timestamp/cadence, including variable-frame-rate timing.
- Added a centralized frame-rate mode normalizer. Old AppData settings and per-file profile JSON values saved as `Original` are automatically mapped to `Keep source FPS`; the old profile schema remains compatible.
- Kept Auto as the default to avoid silently changing existing users' encoding behavior.
- Estimation, comparison preview, quality assessment, per-file profile persistence, CSV fields, and resume fingerprints all use the selected effective frame-rate mode.
- FFmpeg smoke tests verified source frame counts and cadence at 23.976, 25, 50, and 59.94 FPS, plus irregular VFR timestamps.
- In Keep source FPS mode, no CFR conversion filter is added. Auto and forced 29.97 retain their existing CFR behavior.

### Verification limitation

The FFmpeg command paths were tested in the development container. C# compilation and Windows Forms runtime validation remain pending because the .NET SDK / Windows runtime is not installed in this environment.

## Documentation update — Preview 10 frame-rate guide

- Added `docs/FRAME_RATE_MODES.md` explaining Auto, Keep source FPS, and forced 29.97 FPS in user-facing terms.
- Documented the distinction between preserving frame cadence and copying the original compressed video bitstream: Keep source FPS still re-encodes video, but does not deliberately change presentation cadence.
- Added practical selection guidance for static CG, fades, animation, and downstream fixed-CFR requirements.
- Documented global/per-file profile behavior, estimate/preview/quality/report/resume integration, and migration from the legacy `Original` setting value.
- Linked the guide from the README. This is a documentation update only; the application version remains v12.0.0-preview.10.


## v12.0.0-preview.11 full batch compression report

- Added automatic `Compression_Report.csv` generation after every batch run, including batches that are cancelled or stopped part-way through. One row is emitted for every queued source, including files that were not reached.
- Added `Compression_Summary.txt` with batch duration, completion/failure/skip/cancellation counts, resumed count, aggregate source/output size, net bytes saved or increased, aggregate percentage change, average total bitrates, and time spent encoding/assessing quality.
- The per-file CSV captures source/output paths and sizes, bytes saved, percentage reduction (negative when the output is larger), estimate-vs-actual size error and observed sample span when an estimate exists, source/output duration, average total bitrate derived from actual file bytes and duration, source/output codec, resolution and FPS, audio-track count, effective profile, requested and actual encoder (including NVENC-to-x265 fallback), CRF/CQ, presets, GOP, Fast Start, audio settings, quality metric/score/status, processing time, encoding time, quality-assessment time, and skip/failure details.
- Resumed/recovered outputs are clearly marked and included in storage totals; their encoding time for the current run is recorded as zero.
- Added **Open batch report** to open the CSV report using the Windows file association. Reports remain in the configured output folder alongside the quality and estimate reports and are replaced by the next batch run in that folder.
- Output average bitrate is calculated from final output file size divided by probed output duration, so it represents the complete MP4 (video, audio, and container overhead), not a video-stream-only bitrate. Source average bitrate uses the same file-size/duration basis for consistent comparison.
- Static source review completed. FFmpeg CLI paths were not changed by this feature. C# compilation and Windows Forms end-to-end testing remain pending because the development environment has no .NET SDK or Windows runtime.


## v12.0.0-preview.12 — Optional discard-if-not-smaller output policy

- Added the global **Discard output if not smaller than source** checkbox. It is persisted in AppData settings and defaults to off for existing and new installations.
- After a new encode succeeds and passes FFprobe video/duration/audio-track validation, the app compares the complete temporary MP4 size (including audio and container overhead) against the source file size before checkpointing or committing the output.
- Candidates smaller than the source are committed normally. Candidates equal to or larger than the source are deleted from the temporary path and reported as **Skipped — not smaller**. The source and all previously existing final outputs are never deleted or overwritten. Existing completed/resumed outputs are not retroactively evaluated or removed.
- Added a deterministic `CompressionOutputPolicy.ShouldDiscardIfNotSmaller` decision helper. A missing/unknown source size fails open (keeps the candidate) rather than discarding an output without a valid comparison. Equality is treated as not smaller and is discarded when enabled.
- Added a `DiscardedNotSmaller` checkpoint state containing the source fingerprint, candidate/source byte counts, and actual encoder. With Resume batch enabled, the same unchanged source/settings pair reuses this decision only when the previously used encoder matches the currently requested encoder. A prior NVENC-to-CPU fallback is retried rather than cached, because hardware availability may have changed. Changing encoding settings or resetting/disabling resume allows another attempt. The policy is deliberately excluded from encode fingerprints because it does not change encoded bytes.
- Extended `Compression_Report.csv` with the policy state and discarded candidate size; `Compression_Summary.txt` reports the count of not-smaller discards separately. Rejected candidates are excluded from successful output/storage totals and do not receive quality assessment.
- Added Preview 12 Windows manual tests for smaller/equal/larger outputs, source/output preservation, persisted toggle state, resume reuse, changed-settings retry, and report accounting.
- Static source and report-column consistency checks are included in the Preview 12 audit. The .NET SDK/Windows Forms runtime is not available in the development container; C# compilation and end-to-end Windows behavior remain unverified.


## v12.0.0-preview.13 — Optional x265 content profiles for CG / artwork

- Added a global and per-file **x265 content profile** selector. The choices are Standard (x265 defaults), CG / line art (edge-aware AQ), and Dark scenes / 8-bit (dark-scene AQ).
- Standard remains the default and preserves the previous `open-gop=0` x265 parameter set. No existing compression defaults were changed.
- CG / line art adds x265 `aq-mode=4` with `aq-strength=1.0`; x265 documents mode 4 as auto-variance AQ with edge information.
- Dark scenes / 8-bit adds `aq-mode=3` with `aq-strength=1.0`; x265 documents mode 3 as auto-variance AQ biased toward dark scenes and recommends it for 8-bit or low-bitrate 10-bit encodes to reduce banding/blocking.
- The profiles are optional source-dependent AQ choices, not guarantees of better quality or smaller files. The comparison preview and VMAF/SSIM assessment should be used on representative videos before applying them to a large collection.
- The setting is available in global and per-file profiles, persists in AppData, is used by size estimation, comparison preview, CPU x265 encoding and NVENC-to-CPU fallback, and is recorded in estimate, quality and batch CSV reports. NVIDIA NVENC itself ignores x265-specific AQ profiles.
- Resume fingerprint compatibility is retained when Standard is selected by omitting the default profile property from the settings fingerprint, so existing Preview 12 completed items are not invalidated solely by this additive default. Non-standard profile selections are fingerprinted.
- FFmpeg smoke tests with libx265 accepted `aq-mode=4` and `aq-mode=3` and produced valid HEVC MP4 outputs. This verifies option support and output validity, not that either AQ mode is visually superior on every CG source.
- C# compilation and Windows Forms runtime validation remain pending because the .NET SDK / Windows environment is unavailable here.


## v12.0.0-preview.14 — FFmpeg dependency manager

- Added first-run detection and a GUI dependency manager for FFmpeg/FFprobe.
- Added user-approved download of the Gyan.dev Windows x64 Essentials ZIP, version-specific SHA-256 verification, safe extraction of required executables, capability validation, and atomic per-user installation.
- Added manual upstream version check and update installation with current-install rollback protection.
- Added GPLv3 acknowledgement, build receipt, third-party notice, and upstream license/source references.
- Preserved support for manually installed FFmpeg tools and kept all third-party binaries out of the source repository/package.

## v12.0.0-preview.15 — x265 Benchmark & Auto-Tune

- Added a dedicated `docs/AUTO_TUNE_GUIDE.md` covering setup, sample selection, metric availability, recommendation rules, explicit application, and limitations.

- Added **Benchmark / Auto-Tune...** for the selected queue item. This is an opt-in workflow; it does not modify the current profile until the user explicitly applies a recommendation.
- Benchmarks CPU x265 only. It preserves the selected video's effective resolution, FPS mode, GOP, x265 preset and x265 content profile, and changes only CRF across the candidate set. If the current profile requests NVENC, the benchmark still tests x265 and makes the encoder switch explicit when a recommendation is applied.
- Added a configurable CRF start/end range (step 2, 2–8 candidates), 1–3 samples, Auto (VMAF → SSIM), VMAF-only and SSIM-only metric modes, and separate thresholds (default VMAF 95.0 / SSIM 0.9850).
- Creates synchronized FFV1 lossless reference samples from the source, then encodes video-only x265 candidates at the same sample windows and settings. Original audio is not re-encoded for every benchmark candidate; total-size projections add the expected copied-audio bitrate or configured AAC bitrate per track.
- Uses the minimum score across the sample windows as the pass gate (conservative) and displays the average alongside it. VMAF and SSIM are never mixed in one comparison run. Auto resolves the metric on its first successful sample and then holds that metric constant for every candidate.
- Recommends the **smallest estimated output** among candidates whose minimum sample score meets the selected threshold; this deliberately does not assume that every higher CRF always produces a smaller file.
- Shows candidate CRF, minimum/average quality score, video/total bitrate estimates, total-size estimate, pass/fail state and any candidate failure. A failed candidate does not stop the remaining CRF tests.
- Applying a recommendation updates either the selected file's saved custom profile or the global settings. It switches that profile to CPU x265, writes the recommended CRF, preserves the selected x265 preset/content profile and other effective settings, and clears stale estimates/quality status. Closing results without applying leaves settings unchanged.
- Saves one `AutoTune_<source>_<timestamp>.csv` under the configured `Compressed` output folder. Temporary reference/candidate samples are stored under the OS temp folder and deleted after completion, failure or cancellation.
- Added stream-level audio bitrate extraction to FFprobe metadata so the projected total size can account for source audio when it is copied; unknown source audio rates use a documented per-track estimate. When audio is processed, the estimate uses the configured AAC bitrate per track.
- FFmpeg smoke tests: synthetic CG-style 640×360 MP4 with 3 sample positions and CRF 22/24/26/28; SSIM scores were 0.997010 / 0.995959 / 0.993743 / 0.991960 and sample bytes were 11,433 / 10,938 / 10,634 / 10,687. At SSIM ≥0.993, the smallest measured candidate was CRF 26 (the CRF 28 sample was slightly larger, so the recommender correctly uses measured size rather than simply picking the highest CRF). Also tested a 1920×1080 source downscaled to a 1280×720 reference/candidate with SSIM 0.998550, and a late MPEG-TS reference sample with 96 decodable frames.
- The current container FFmpeg has libx265 and SSIM but not libvmaf; the Auto path therefore resolves to SSIM here. Explicit VMAF mode still requires an FFmpeg build containing `libvmaf`.
- C# static lexical/delimiter checks and project/manifest XML checks are included in the audit. C# compilation and Windows Forms runtime remain unverified because the .NET SDK and Windows runtime are unavailable in this environment.
- Fixed Windows C# compiler error CS0136 in `BuildAudioFilter` by renaming the Gain (%) limiter locals to avoid colliding with the EBU R128 limiter's local names; filter calculations and behavior are unchanged.
