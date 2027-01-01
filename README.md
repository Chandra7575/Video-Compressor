# CG Video Compressor

A Windows desktop GUI for batch-compressing MP4 and MPEG-TS videos with FFmpeg. Version 10.0 adds source analysis, optional quality assessment, and resumable batch processing.

## Features

- Batch processing of MP4 and TS files from a selected folder, with optional recursive scanning.
- CPU encoding with x265 or NVIDIA GPU encoding with HEVC NVENC.
- Original resolution or 720p maximum, with aspect ratio preserved and no upscaling.
- Original frame rate or automatic reduction of sources above 30 FPS to 29.97.
- Separate x265 CRF and NVENC CQ controls.
- Fast Start for MP4 output.
- Audio gain control, AAC processing when gain is changed, EBU R128 loudness normalization, and optional peak limiting.
- Sample-based output bitrate and file-size estimates.
- Before/after split-screen preview.
- Per-file and overall batch progress, output validation, error logs, and CSV reports.
- Source metadata analyzer (codec, resolution, FPS, duration, bitrate, audio stream count).
- Optional VMAF or SSIM quality assessment after encoding.
- Resume checkpoints that skip previously completed outputs after validation.

## Download

The v10.0 source package, launchers, user guide, and technical audit are included here:

[Download CG Video Compressor v10.0 (ZIP)](releases/CG-Video-Compressor-v10.0.zip)

## Quick start

1. Download and extract the ZIP to a normal folder.
2. Install FFmpeg and FFprobe from the same build, or place `ffmpeg.exe` and `ffprobe.exe` beside the PowerShell scripts.
3. Double-click **Start Compressor.bat**.
4. Select a source folder, review the queue, and choose the encoder and output settings.
5. Run **Analyze queue** to inspect source metadata before encoding.
6. Optionally enable quality assessment and resume processing.

## Requirements

- Windows 10 or Windows 11.
- Windows PowerShell 5.1 or later.
- FFmpeg and FFprobe.
- FFmpeg compiled with `libx265` for CPU encoding.
- A compatible NVIDIA GPU, driver, and NVENC-enabled FFmpeg build for GPU encoding.
- A FFmpeg build with `libvmaf` for VMAF; otherwise the app attempts SSIM when available.

FFmpeg binaries are **not bundled**.

## Important notes

- x265 CRF and NVENC CQ are different quality scales and are not directly equivalent.
- CRF does not guarantee a particular output file size; size predictions are estimates.
- Re-encoding existing HEVC or AV1 footage is lossy. Avoid repeated re-encoding when possible.
- Reducing 59.94 FPS to 29.97 discards half the frames. Preserve source FPS for clips with movement or smooth transitions.
- Fast Start improves MP4 startup/progressive playback; it does not directly fix long-distance seeking.
- The analyzer uses stream metadata. It does not visually determine whether a video contains static CG or animation.
- VMAF and SSIM are different metrics and should not be compared numerically.
- Test on a few videos before running a large batch. The PowerShell GUI, NVIDIA NVENC, and VMAF behavior require validation on the target Windows PC and installed FFmpeg build.

## Package contents

The ZIP contains the GUI, compression engine, comparison-preview helper, Windows launchers, user guide, version information, and technical audit.

## License

No license has been selected for this project yet. All rights remain with the copyright holder unless a license is added.
