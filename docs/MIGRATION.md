# v11 PowerShell → v12 C# migration

## Completed in milestone 1

| v11 function | v12 status |
|---|---|
| Windows Forms GUI | Replaced with native C# WinForms |
| Folder selection | Implemented |
| MP4 / TS queue | Implemented |
| Recursive scan toggle | Implemented; selected output folder is excluded |
| FFprobe analyzer | Implemented: codec, dimensions, FPS, duration, audio tracks, bitrate |
| CPU x265 | Implemented |
| NVIDIA HEVC NVENC | Implemented with runtime error fallback to CPU for recognized CUDA/NVENC failures |
| Original / 720p max | Implemented; aspect ratio preserved, no upscaling |
| FPS modes | Implemented: auto, preserve, fixed 29.97 |
| GOP | Implemented using requested seconds and effective FPS |
| Fast Start | Implemented |
| Per-file progress | Implemented from FFmpeg progress output |
| Batch progress | Implemented across complete, skipped and failed items |
| Output validation | Implemented using FFprobe before final rename |
| Partial output cleanup | Implemented for failed/cancelled encodes |
| Audio stream copy | Implemented with AAC fallback for recognized MP4 audio/container incompatibility |
| Settings persistence | Global settings JSON under AppData; per-file profile JSON scoped by input root |
| Sample output-size estimate | Implemented in preview 3 and updated in preview 7 to use each item’s effective profile; writes estimate CSV |
| Audio gain percentage and peak limiter | Implemented in preview 8 as global and per-file options |
| EBU R128 LUFS normalization | Implemented in preview 8 as two-pass per-track normalization with silent-track fallback |
| Before/after comparison | Implemented in preview 9 using a synchronized split-screen MP4 |
| Explicit Keep source FPS | Implemented in preview 10 for global/per-file settings |
| Full batch compression reports | Implemented in preview 11 (CSV and summary TXT) |
| Discard if not smaller | Implemented in preview 12 as optional output policy |
| x265 CG content profiles | Implemented in preview 13 (Standard, CG/line art, dark scenes) |
| FFmpeg/FFprobe dependency manager | Implemented in preview 14 with download, SHA-256 verification, validation, and per-user install |

## Deferred / intentionally excluded

Duplicate-frame detection remains intentionally excluded. HEVC already predicts repeated frames efficiently, while explicit frame removal adds timestamp/VFR complexity for uncertain additional savings. FFmpeg binaries are downloaded by the user through the dependency manager; they are not committed to Git history or bundled in source ZIPs.

## Safety and compatibility notes

- Never write encoded data over the source.
- Encode to a uniquely named `.partial.mp4`, probe it, then move to the final output path.
- Do not overwrite an existing output; append a numeric suffix.
- Preserve all audio streams by default. Re-encode audio when a user selects non-100% gain or EBU R128, or when the MP4 muxer cannot accept source stream copy.
- If NVENC initialization fails, retry the same source using CPU x265. Other unrelated encoding errors should remain errors and should not be hidden by fallback.
- Resume checkpointing is implemented in Preview 6; the implementation is source-reviewed but still requires Windows compile/restart testing.


## Preview 3 migration update — sample size estimator

At Preview 3, the C# version added sample-based output-size and total-bitrate prediction using the global profile. Preview 7 extends the estimator to resolve the effective profile for each queue item. The estimate remains heuristic and can vary materially when sample complexity differs from the rest of the source. Comparison preview and full batch/actual-compression reports remain deferred; VMAF/SSIM and resume checkpointing were migrated in Previews 5 and 6, while audio gain/LUFS processing was migrated in Preview 8.


## Preview 4 estimator correctness fix

MPEG-TS samples now use accurate output-side seeking to avoid non-zero start timestamp / seek discontinuity issues. Each sample is checked for decodable video frames before its bitrate is included. Later-position TS sample CLI regression tests passed; C# / Windows end-to-end validation remains pending.


## v12.0.0-preview.5

- Ported optional post-encode quality assessment using FFmpeg `libvmaf` with SSIM fallback. The metric checkbox is off by default.
- Added filter capability preflight, progress, cancellation, independent quality failure status and a quality CSV report.
- C# compilation/runtime tests remain pending on Windows. See `tests/quality-assessment-smoke-test.md`.


## v12.0.0-preview.6

- Ported resumable batch checkpoints to C# with validated completed-output reuse and automatic retry of failed/cancelled/interrupted items.
- Added an atomic JSON checkpoint file scoped to the input root/output folder.
- Added file-change and encode-settings checks before reusing an output.
- Added recovery for a valid output committed immediately before a process interruption.
- Added GUI controls to enable resume and reset the manifest without deleting outputs.
- The checkpoint feature is source-reviewed but not compiled or runtime-tested on Windows in this environment; complete the Preview 6 manual checklist.


## v12.0.0-preview.7 — per-file compression profiles

- Added complete `EncodeOptions` snapshots per source video, stored in a folder-scoped JSON profile document under AppData.
- Added a WinForms dialog to copy current Global values, edit a Custom profile, or remove an override with **Use global settings**.
- Effective settings are resolved per queue item before estimate, encode, fallback, quality CSV, and checkpoint fingerprint operations.
- Global control edits invalidate estimates only for entries without custom profiles. Profile edits invalidate only the selected item’s estimate and mark the previous output/quality status as stale without deleting files.
- The profile store rejects invalid option values and any normalized source path outside the currently selected input root; corrupt/unknown-schema JSON is backed up and ignored.
- Source-level review only. Compile and Windows UI/persistence/mixed-profile/resume tests remain pending.


## v12.0.0-preview.8 — audio processing migration

- Global GUI settings and per-file profiles now include audio mode, gain percentage, peak limiter, integrated LUFS target, true-peak target, and AAC bitrate.
- Keep original and 100% gain preserve source audio by stream copy when the MP4 container supports it. Actual gain and EBU R128 require AAC re-encoding.
- EBU R128 uses a first-pass measurement for each audio stream and a measured second pass; silent tracks use a dynamic fallback.
- Output validation checks that all source audio tracks remain in the committed MP4.
- Audio sample rates are returned to their source values after oversampling. See `tests/audio-processing-smoke-test.md`.
- FFmpeg CLI tests passed, but the C# project still requires compilation and Windows GUI testing.


## v12.0.0-preview.14 — FFmpeg dependency manager

- Adds first-run detection and a **Manage FFmpeg...** dialog for missing FFmpeg/FFprobe.
- Downloads Gyan.dev Windows x64 Essentials ZIP after explicit GPLv3 acknowledgement. The release version and matching version-specific SHA-256 are retrieved over HTTPS; downloads are rejected on checksum mismatch.
- Extracts only `ffmpeg.exe`, `ffprobe.exe`, optional `ffplay.exe`, and selected license/readme files. Extraction is basename-targeted, not an unsafe path-based archive extraction.
- Validates both executable versions and required encoders (`libx265`, `libx264`, `ffv1`) before atomically replacing the current per-user managed install. NVENC/libvmaf availability is reported but hardware initialization still occurs at runtime.
- Installs under `%LOCALAPPDATA%\CGVideoCompressor\Tools\FFmpeg\current\bin`, stores a build receipt and third-party notice, and retains PATH/app-local manual installation support.
- Adds manual update checking. It compares both upstream version and SHA-256, asks before updating, and retains the old installation until the new package passes validation.
- Third-party executables are not part of the source package or Git repository.
