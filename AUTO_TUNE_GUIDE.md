# Benchmark & Auto-Tune guide

Preview 15 adds an optional per-video CPU x265 benchmark. It tests a small CRF range against lossless source references, measures VMAF or SSIM, estimates full-file size, and can apply the best passing CRF to the selected effective profile.

## Before you run it

1. Scan/analyze the input folder.
2. Select a representative video in the queue. Prefer a clip that contains the type of artwork, gradients, fine linework and dark scenes that occur in the rest of the collection.
3. Set the resolution, FPS mode, GOP, x265 preset and x265 content profile you intend to use. Auto-Tune keeps those settings fixed while it varies CRF.
4. If the selected file has a Custom profile, the benchmark uses that profile. Otherwise it uses Global settings.

## Start a benchmark

1. Select one analyzed video.
2. Click **Benchmark / Auto-Tune...**.
3. Choose a CRF range. The dialog supports 2–8 candidates, with a step of 2. A range such as 22–28 tests CRF 22, 24, 26 and 28.
4. Choose 1, 2 or 3 sample windows. Three windows (beginning, middle and end) are recommended for longer clips. Short videos may use fewer distinct windows.
5. Choose **Auto (VMAF → SSIM)**, **VMAF only**, or **SSIM only** and set the corresponding minimum score threshold.
6. Start the benchmark. You can cancel it; temporary reference/candidate files are cleaned up.

## What is tested

- The benchmark uses CPU x265, even if the selected profile currently requests NVIDIA NVENC. It is a CRF tuner for x265, not an NVENC CQ tuner.
- The selected resolution, FPS mode, GOP, x265 preset and x265 adaptive-quantization profile are retained. Only CRF changes between candidate runs.
- Each source sample is transformed to a lossless FFV1 reference with the same scaling/FPS behavior as its HEVC candidate.
- Candidates are video-only during repeated tests. The estimated total size adds an audio-rate estimate and a small container-overhead allowance rather than repeatedly re-encoding audio for every CRF.
- For MPEG-TS, sample seeking uses an accurate output-side seek. MP4 uses the normal input-side seek path.

## Reading the results

The results table shows each candidate's CRF, metric, minimum and average sample score, estimated video/total bitrate, estimated total size and pass/fail state.

The **minimum** score across the sample windows is used as the pass gate. The average is displayed for context. Auto chooses one metric on the first successful comparison and keeps that metric for every candidate; VMAF and SSIM scores are never mixed in one run.

The recommendation is the **smallest estimated full-file output among candidates that meet the threshold**. It does not simply choose the highest CRF, because measured size can be non-monotonic. If no candidate meets the threshold, no recommendation can be applied.

Size is still an estimate. Four-second sample windows cannot perfectly predict a long source with changing scene complexity, and copied-audio bitrate/container overhead may vary. Use the before/after comparison preview on representative clips before applying a profile to a large collection.

## Apply or keep current settings

- **Apply recommendation** is explicit. The selected profile is switched to CPU x265 and receives the recommended CRF.
- If the selected item has a Custom profile, only that file's profile changes.
- If the selected item uses Global settings, Global encoder/CRF settings change; other effective settings are preserved.
- Closing the results dialog without applying leaves settings unchanged.
- The benchmark itself does not create batch outputs or change the resume checkpoint.

A timestamped `AutoTune_<source>_<timestamp>.csv` is written under the configured `Compressed` folder.

## Metric availability

- VMAF requires an FFmpeg build with the `libvmaf` filter.
- SSIM requires the `ssim` filter.
- Auto prefers VMAF when available and falls back to SSIM when VMAF is unavailable or fails and SSIM is present.
- VMAF (0–100) and SSIM (0–1) use different scales and thresholds; they must not be compared numerically.

## Suggested starting points for CG video

A reasonable first experiment is 3 samples, Auto metric, and CRF 22–28 step 2. Start with the Standard x265 profile; then repeat the benchmark with CG / line art if fine outlines are especially important. Compare the actual clips visually and do not assume an AQ profile or threshold is universally best.
