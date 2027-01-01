# Windows manual test checklist

Run these after building on Windows 10/11 x64 with the .NET 10 SDK. FFmpeg/FFprobe can be installed manually or using the in-app dependency manager.

- [ ] `Build Release.bat` completes and creates `publish\CGVideoCompressor.exe`.
- [ ] Published EXE starts on a PC without the .NET 10 runtime installed (self-contained publish).
- [ ] FFmpeg/FFprobe resolve from PATH.
- [ ] FFmpeg/FFprobe resolve when placed beside the EXE.
- [ ] Choose an input folder and scan MP4 and TS files.
- [ ] Recursive scan includes nested videos but excludes the configured output folder.
- [ ] FFprobe columns populate with codec, dimensions, FPS, duration, audio count and bitrate.
- [ ] CPU x265 encodes at Original resolution.
- [ ] CPU x265 720p maximum works with arbitrary input resolutions: 4K, 1440p, 1080p, 4:3, ultrawide, portrait, square, SD.
- [ ] 720p maximum outputs fit landscape to 1280×720, portrait to 720×1280, and square to 720×720.
- [ ] 720p maximum preserves aspect ratio and does not upscale smaller inputs.
- [ ] Auto FPS reduces 59.94/60 FPS to 29.97 while leaving 24/25/30 FPS sources unchanged.
- [ ] Keep source FPS preserves input cadence, including a VFR sample.
- [ ] NVENC works on a supported NVIDIA system.
- [ ] NVENC unavailable or driver failure retries CPU x265 and logs the fallback.
- [ ] An MP4-incompatible audio codec retries with AAC; ordinary AAC audio remains stream-copied.
- [ ] Multiple audio tracks remain present.
- [ ] A corrupt file is marked failed and later queue items continue.
- [ ] Cancellation stops the current process and removes its partial output.
- [ ] Existing output files are not overwritten.
- [ ] Current-file and overall batch progress advance correctly.
- [ ] Restart app; global settings restore from AppData.

Do not use a large irreplaceable batch until this checklist is substantially complete.


## Preview 3 — estimator on Windows

- [ ] Scan a folder containing MP4 and TS files with audio.
- [ ] Change encoder/resolution/FPS/CRF/CQ/GOP and click **Estimate sizes**.
- [ ] Confirm one/two/three sample behavior for <=12 s, 12–24 s, and >24 s sources.
- [ ] Confirm estimated total bitrate and predicted size/range appear in the queue.
- [ ] Confirm `Compressed/Compression_Estimates.csv` is written and opens in Excel.
- [ ] Change one global encoding setting and confirm displayed predictions clear.
- [ ] Test an input whose audio codec cannot be stream-copied into MP4 and confirm AAC sample fallback.
- [ ] Test NVENC on a supported machine and confirm runtime fallback to CPU x265 when NVENC cannot initialize.
- [ ] Cancel while a sample is encoding and confirm the partial sample file is cleaned up.
- [ ] Compare estimate against actual full encode size for static CG and highly varied video; record the prediction error.


## Preview 4 — MPEG-TS sample estimator regression

- [ ] Estimate a TS file longer than 24 seconds and confirm samples at later timeline points all contain video.
- [ ] Test TS files with non-zero start time / timestamp discontinuities.
- [ ] Confirm an audio-only or zero-video-frame sample is rejected, marked failed, and not used for the size estimate.
- [ ] Confirm MP4 samples still use fast input-side seeking.
- [ ] Confirm the predicted output bitrate and size are not zero or suspiciously low for the TS input.


## Preview 5 — quality assessment

- [ ] Start with quality assessment disabled and confirm normal encode behavior is unchanged.
- [ ] Enable Auto mode with an FFmpeg build that includes `ssim` but not `libvmaf`; confirm SSIM is used.
- [ ] Enable Auto mode with an FFmpeg build containing both filters; confirm VMAF is preferred.
- [ ] Force VMAF-only on an FFmpeg build without `libvmaf`; confirm preflight warns and offers to continue without metric.
- [ ] Force SSIM-only and confirm the report records SSIM on a 0–1 scale.
- [ ] Verify VMAF is recorded on a 0–100 scale when a VMAF-enabled build is available.
- [ ] Compare source 1080p 59.94 FPS with a 720p 29.97 FPS output; confirm source is scaled to actual output dimensions and timestamps are aligned.
- [ ] Compare TS input with a valid MP4 output.
- [ ] Cancel during quality assessment; confirm the encoded MP4 remains and later queue items do not start.
- [ ] Cause a quality filter failure; confirm the encode remains marked Completed while Quality status is Failed.
- [ ] Confirm `Compressed/Compression_Quality_Report.csv` contains source/output, metric, score, metric scale, status and actual encoder used after NVENC fallback.
- [ ] Ensure quality scores from VMAF and SSIM are displayed with their metric labels and are not compared as if on the same scale.


## Preview 6 — resumable batch regression

- [ ] Confirm **Resume batch (skip validated completed files)** is checked by default.
- [ ] Encode a batch of at least three files and confirm `.cgvc-batch-checkpoint.json` is created inside `Compressed`.
- [ ] Start the same batch again with unchanged settings; confirm completed outputs are skipped and no new output copies are created.
- [ ] Change CRF, encoder, preset, resolution, FPS, GOP, or Fast Start; confirm the old checkpoint entries are not reused for the new settings.
- [ ] Modify a source file and confirm its checkpoint entry is invalidated and the file is encoded again.
- [ ] Modify the source during an active encode; confirm the temporary output is discarded when the pre-commit fingerprint check detects the change.
- [ ] Delete a previously completed output and confirm the item is encoded again.
- [ ] Modify a completed output and confirm its output fingerprint fails and it is not reused.
- [ ] Cause a single encode failure, restart, and confirm the failed file is retried while other completed files remain skipped.
- [ ] Cancel during an encode, restart, and confirm the cancelled item is retried.
- [ ] Force-close the app during encoding; restart and confirm the partial output is not treated as completed.
- [ ] Test the narrow crash window by leaving a valid final MP4 plus an `OutputReady` checkpoint record; confirm the app recovers it after FFprobe validation.
- [ ] Corrupt the checkpoint JSON; confirm the app renames/ignores it and starts a new history without crashing.
- [ ] Remove write permission from the output folder; confirm checkpoint write errors are logged and do not mark a valid encode as failed.
- [ ] Click **Reset checkpoint...**; confirm only the manifest is removed and existing MP4 outputs remain untouched.
- [ ] Enable quality assessment with a completed checkpoint; confirm the output is reused but quality is measured again.
- [ ] Confirm resumed items advance overall batch progress and show a clear `Skipped — resumed` or `Recovered — resumed` status.

Resume test note: the fingerprint checks file length, UTC modification time, and the first/last 64 KiB. It is not a full-file hash. To test source mutation reliably, change metadata or edit the beginning/end of a test source file.

- [ ] Modify a source during fingerprint calculation (for example, while hashing a large test file); confirm checkpoint creation fails closed for that item and encoding can proceed without falsely marking it resumable.
- [ ] Place a nested directory junction under the output folder and alter a test checkpoint to reference a path below it; confirm the path is rejected and no external file is inspected or deleted.


## Preview 7 — per-file compression profiles

- [ ] Scan a folder and confirm every queue entry initially displays `Global` in the Profile column.
- [ ] Select one item and click **Per-file settings...**; confirm the dialog starts with the current global settings.
- [ ] Save a custom profile using 720p, a different FPS mode, and a different quality/preset. Confirm only that row shows `Custom`.
- [ ] Change global settings and confirm the custom profile values do not change.
- [ ] Click **Estimate sizes** and confirm the custom-profile row is estimated using its own settings while other rows use Global settings.
- [ ] Open `Compressed/Compression_Estimates.csv` and verify each row includes profile mode and its effective encode settings.
- [ ] Run a mixed-profile batch containing at least one CPU x265 and one NVENC entry (on a supported PC); confirm the actual encoder/fallback is logged per item.
- [ ] Enable quality assessment and verify `Compression_Quality_Report.csv` records each item's requested effective encoder/resolution/FPS.
- [ ] Close and reopen the app, choose the same input folder, rescan, and confirm Custom profiles are restored.
- [ ] Choose a different input root and confirm profiles from the first root are not applied.
- [ ] Use **Use global settings** for one item; confirm its profile becomes Global and future estimate/encode uses the current global controls.
- [ ] Change a file's custom profile after a successful encode; confirm the previous output is preserved and the next run does not resume-reuse it under the new settings fingerprint.
- [ ] Restore the previous profile and confirm the old output is still not overwritten; the resume checkpoint should only reuse it if source, output and profile fingerprint all match.
- [ ] Corrupt a copied profile JSON file and confirm it is moved aside, the GUI continues with Global settings, and profile editing still works.
- [ ] Attempt to insert a profile JSON record for a file outside the selected input root; confirm it is ignored.


## Preview 8 — audio gain and EBU R128

- [ ] Confirm **Keep original** leaves source audio tracks stream-copied when the MP4 muxer accepts the codecs.
- [ ] Select Gain (%) at 100%; confirm audio is copied unchanged (unless a recognized MP4 muxing incompatibility requires AAC fallback).
- [ ] Select 90%; confirm every audio track is re-encoded and measured level is approximately 0.92 dB lower.
- [ ] Select 110% with the limiter enabled; confirm every audio track is boosted and the oversampled limiter runs.
- [ ] Test a near-full-scale source with 110% gain and limiter enabled; inspect decoded AAC true peak and listen for audible distortion. Treat the configured ceiling as a target with conservative pre-AAC headroom, not a strict guarantee.
- [ ] Select 110% with limiter disabled; confirm the application warns before starting the batch.
- [ ] Select EBU R128 at -16 LUFS / -1.5 dBTP; confirm first-pass loudness analysis occurs for each audio track before encoding.
- [ ] Try -18 LUFS and -23 LUFS; verify target values appear in logs and the estimate/profile fingerprints.
- [ ] Process a two-track file with different source sample rates (for example 48 kHz and 44.1 kHz); confirm both tracks remain and each output sample rate matches its source.
- [ ] Process a silent audio track; confirm dynamic loudnorm fallback completes instead of failing the file.
- [ ] Process a video with no audio; confirm encoding succeeds without an audio-processing error.
- [ ] Confirm the configured AAC bitrate is applied per output audio track when processing is enabled.
- [ ] Confirm output validation fails if any source audio track is missing from the output.
- [ ] Save a custom per-file audio profile, close/reopen the app, and confirm the mode, gain, limiter, loudness and bitrate values persist.
- [ ] Run mixed Global and Custom audio settings in one batch; confirm each item logs its effective audio options.
- [ ] Change audio settings after an encode and confirm resume does not reuse the output created under the previous audio profile.
- [ ] Run **Estimate sizes** using Gain and EBU modes; confirm sample estimates use the same audio processing treatment as the final encode.

Audio regression note: `tests/audio-processing-smoke-test.md` contains the FFmpeg command-path tests and measured results. Actual C# GUI and Windows persistence/restart behavior still require Windows testing.


## Preview 9 — before/after comparison preview

- [ ] Build and launch the WinForms app on Windows.
- [ ] Scan a folder and select an analyzed MP4; confirm **Compare selected...** becomes enabled.
- [ ] Open the time-range dialog; verify start time is bounded by the source and duration is capped at 30 seconds / remaining source duration.
- [ ] Generate a preview from an MP4 at a later timestamp. Confirm Original is on the left, Compressed is on the right, divider is visible, and seeking in the player keeps both sides synchronized.
- [ ] Repeat with a later MPEG-TS timestamp to verify accurate output-side extraction.
- [ ] Test Original and 720p profiles, portrait, square, ultrawide, and SD inputs. Confirm pane caps, no upscaling for smaller sources, and no aspect-ratio distortion.
- [ ] Test a 59.94 FPS input with Auto mode; confirm the comparison is 29.97 FPS. Test Original FPS separately.
- [ ] Test an item with a custom profile; confirm the right pane uses that profile rather than global settings.
- [ ] Test Keep original audio, gain 90%, gain 110% with limiter, and EBU R128. Confirm comparison audio matches the encoded sample and retains all audio tracks.
- [ ] Test a source with no audio. The comparison should complete with no audio stream.
- [ ] Test NVENC success and NVENC failure / CPU fallback on a compatible PC.
- [ ] Cancel during sample encode, source-reference extraction, and final composition. Verify the operation stops, temp reference/encoded/partial files are removed, and existing batch outputs/checkpoint remain unchanged.
- [ ] Verify completed previews are saved under `%TEMP%\CGVideoCompressor\Previews` and older-than-14-day `compare_*.mp4` files are cleaned up only when the next preview is created.
- [ ] If `libx264` or `ffv1` is unavailable in FFmpeg, confirm a clear prerequisite error appears before creating temp files.


## Preview 10 — frame-rate preservation

- [ ] Global Frame rate mode shows Auto, Keep source FPS, and 29.97 FPS.
- [ ] Per-file Frame rate mode shows the same three options.
- [ ] Keep source FPS on a 59.94 FPS source preserves decoded frame count and presentation timestamp cadence.
- [ ] Keep source FPS on 23.976, 25, and 50 FPS sources does not force 29.97.
- [ ] Keep source FPS on a VFR source retains irregular presentation timestamp intervals (no CFR conversion).
- [ ] Auto converts only sources above the existing 30.05 FPS threshold to 29.97 CFR.
- [ ] Forced 29.97 converts all supported source rates to 30000/1001 CFR.
- [ ] 720p scaling does not unintentionally add a frame-rate conversion.
- [ ] Old global settings saved as `Original` load as Keep source FPS.
- [ ] Old per-file profiles saved as `Original` load as Keep source FPS.
- [ ] Existing resume checkpoint entries remain reusable after the `Original` → `Keep source FPS` label migration when all other settings and file fingerprints match.
- [ ] Estimates, comparison preview, quality report, and resume fingerprint report/use the effective frame-rate mode.

- [ ] README links to `docs/FRAME_RATE_MODES.md` and the guide describes all three modes and legacy `Original` migration.


## Preview 11 — batch compression report

- [ ] Run a batch containing at least two successful MP4/TS files with different per-file profiles.
- [ ] Confirm `Compression_Report.csv` contains one row per queued file and reports each effective profile and actual encoder.
- [ ] Confirm output bytes and bitrate match final file size / probed duration; bitrate is total container bitrate, including audio.
- [ ] Confirm bytes saved and percentage reduction are positive when smaller and negative when larger.
- [ ] Confirm `Compression_Summary.txt` totals only successful/resumed outputs in its storage comparison.
- [ ] Resume a previously completed item; confirm it is marked Resumed/Recovered and encoding time is zero for this run.
- [ ] Include a corrupt source; confirm it is listed as skipped/failed with a reason.
- [ ] Cancel a batch midway; confirm remaining queue items are listed as Not processed.
- [ ] Enable quality assessment; confirm metric/score/status and assessment time appear in the CSV.
- [ ] Open the CSV using **Open batch report**.
- [ ] Verify report CSV escaping with filenames containing commas, quotes, and non-ASCII characters.


## Preview 12 — discard output if not smaller

- [ ] Confirm **Discard output if not smaller than source** is visible in Global encoding settings and is unchecked by default.
- [ ] Toggle the option, close/reopen the app, and confirm it persists in AppData settings.
- [ ] With the option disabled, encode a test source whose output is larger; confirm the larger MP4 is committed normally.
- [ ] With the option enabled, encode a source where the candidate is smaller; confirm it is committed normally.
- [ ] With the option enabled, encode a source where the candidate is larger; confirm only the `.partial.mp4` candidate is deleted, the original source remains byte-for-byte unchanged, and no new final MP4 is committed.
- [ ] Test an equal-size candidate through the policy helper/test harness; equality must be treated as not smaller.
- [ ] Confirm the queue displays **Skipped — output not smaller** and the log includes source and candidate sizes.
- [ ] Confirm `Compression_Report.csv` has the policy flag and `Discarded Candidate Size Bytes`; output path/size/bitrate are blank for the discarded candidate.
- [ ] Confirm `Compression_Summary.txt` counts not-smaller discards separately and excludes candidates from successful-output storage totals.
- [ ] With Resume batch enabled, rerun unchanged source/settings and confirm the prior discard decision is reused without re-encoding.
- [ ] Change encoder/CRF/CQ/resolution/FPS/audio settings and confirm the changed settings fingerprint permits a fresh encode attempt.
- [ ] Reset the checkpoint and confirm a fresh attempt is made.
- [ ] Disable Resume batch and confirm a previously discarded item is attempted again.
- [ ] Put a pre-existing final output in the output folder and confirm the option never deletes or overwrites it.
- [ ] Confirm a previously completed/resumed output is not retroactively deleted if the option is enabled later.
- [ ] Confirm quality assessment does not run for a discarded candidate.


## Preview 13 — x265 content profiles

- [ ] Confirm Standard is selected by default and reproduces the Preview 12 x265 argument set (`open-gop=0`).
- [ ] Select CG / line art globally; confirm CPU x265 receives `aq-mode=4:aq-strength=1.0`.
- [ ] Select Dark scenes / 8-bit globally; confirm CPU x265 receives `aq-mode=3:aq-strength=1.0`.
- [ ] Repeat both non-standard choices in Per-file settings and confirm other queue items retain Global settings.
- [ ] Confirm the profile dropdown is disabled under NVIDIA NVENC and the NVENC command does not contain x265 parameters.
- [ ] Force an NVENC initialization failure and confirm CPU fallback honors the selected x265 profile.
- [ ] Run Estimate sizes and Compare selected with each profile; confirm they use the selected effective profile.
- [ ] Check estimate, quality and batch CSV reports identify the content profile and actual encoder.
- [ ] Confirm Standard settings can reuse Preview 12 completed checkpoints; confirm each non-standard profile creates its own fingerprint.
- [ ] Visually inspect outlines, small details, smooth gradients and dark areas on representative CG sources; do not assume AQ mode 4 or 3 is universally better.


## Preview 14 — FFmpeg dependency manager (Windows required)

- [ ] Start with no FFmpeg on PATH or app-local folders; first-run prompt appears and can be declined safely.
- [ ] Open **Manage FFmpeg...** manually and inspect displayed source/license information.
- [ ] Confirm download remains blocked until GPLv3 acknowledgement is checked.
- [ ] Install latest Essentials build; verify progress updates and cancellation leaves existing installation intact.
- [ ] Verify the archive SHA-256 is checked before extraction and an intentionally wrong hash rejects the package.
- [ ] Verify only ffmpeg.exe, ffprobe.exe, optional ffplay.exe, and selected notices are extracted.
- [ ] Verify path traversal entries in a crafted test ZIP are not extracted.
- [ ] Verify staged install and rollback when replacing an existing managed version.
- [ ] Verify FFmpeg `-version`, FFprobe `-version`, `libx265`, `libx264`, `ffv1`, `libvmaf`, `ssim`, `loudnorm`, and `hevc_nvenc` capability reporting.
- [ ] Verify NVENC is reported as listed but is not represented as available until a GPU encode initializes successfully.
- [ ] Verify manually installed app-local tools override the managed per-user copy, and PATH remains supported.
- [ ] Check for updates; same version reports current, newer version prompts before download.
- [ ] Verify build receipt and third-party notice are written under `%LOCALAPPDATA%\CGVideoCompressor\Tools\FFmpeg\current`.
- [ ] Run a real MP4 and MPEG-TS scan, estimate, compare, and encode using the managed tools.

## Preview 15 — Benchmark & Auto-Tune

- [ ] Scan a folder and select one analyzed MP4 with at least 20 seconds of content.
- [ ] Click **Benchmark / Auto-Tune...** and confirm the dialog describes the effective per-file or Global resolution/FPS/GOP/x265 preset/content profile.
- [ ] Run Auto mode with 3 samples and CRF 22–28 step 2. Confirm VMAF is used when available; otherwise SSIM is used. Confirm one metric remains constant across all candidate rows.
- [ ] Confirm the pass gate uses the minimum (worst) sample score, not only the average.
- [ ] Confirm recommendation chooses the smallest measured-size estimate among candidates that meet the threshold, not automatically the highest CRF.
- [ ] Confirm failed candidate rows do not stop later candidates.
- [ ] Confirm `AutoTune_<source>_<timestamp>.csv` is written to the configured output folder and contains one row per CRF candidate.
- [ ] Close results without applying. Verify global and per-file settings remain unchanged.
- [ ] Apply a recommendation to a Global profile. Confirm encoder changes to CPU x265, CRF updates, other settings stay unchanged, and estimates/quality are cleared.
- [ ] Apply a recommendation to a Custom profile. Confirm only that file's saved profile changes and survives an application restart.
- [ ] Select an NVENC-configured file. Confirm the benchmark explicitly tests CPU x265 and applying a recommendation changes only the selected effective profile to CPU x265.
- [ ] Test an MP4 and an MPEG-TS with a later sample window; verify references contain decodable frames.
- [ ] Test Original and 720p output settings, plus Keep source FPS and forced 29.97 FPS modes.
- [ ] Cancel during reference extraction, candidate encoding, and quality measurement. Confirm the operation stops and temporary `.mkv` / `.mp4` sample files are removed.
- [ ] Test Auto with an FFmpeg build that has SSIM but no VMAF; confirm it resolves to SSIM. Test explicit VMAF-only with no libvmaf; confirm a clear unsupported-feature message.
- [ ] Confirm benchmark never creates or changes a batch output, never writes a resume checkpoint, and does not alter settings unless **Apply recommendation** is clicked.

## Preview 15 — documentation

- [ ] Open `docs/AUTO_TUNE_GUIDE.md` and confirm the README link resolves in the extracted source package.
