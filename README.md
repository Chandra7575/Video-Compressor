# CG Video Compressor

Windows GUI batch video compressor for MP4 and MPEG-TS files using FFmpeg.

## Planned v10.0 features

The prepared v10.0 package includes CPU x265 and NVIDIA HEVC NVENC encoding, Original/720p output, frame-rate selection, Fast Start, audio gain and EBU R128 loudness normalization, batch estimates, before/after comparison preview, error reports, source metadata analysis, optional VMAF/SSIM assessment, and resumable batch processing.

## Requirements

- Windows 10 or Windows 11.
- Windows PowerShell 5.1 or later.
- FFmpeg and FFprobe. These binaries are not bundled.
- FFmpeg compiled with `libx265` for CPU encoding.
- A compatible NVIDIA GPU, driver, and NVENC-enabled FFmpeg build for GPU encoding.
- An FFmpeg build with `libvmaf` for VMAF; otherwise the application may use SSIM when available.

## Important notes

- x265 CRF and NVENC CQ are different quality scales and are not directly equivalent.
- CRF does not guarantee a particular output file size; estimates are approximate.
- Re-encoding existing HEVC or AV1 footage is lossy.
- Reducing 59.94 FPS to 29.97 discards half the frames. Preserve source FPS for clips with movement or smooth transitions.
- Fast Start improves MP4 startup/progressive playback; it does not directly fix long-distance seeking.
- The source analyzer uses stream metadata. It does not visually determine whether a video contains static CG or animation.
- VMAF and SSIM are different metrics and should not be compared numerically.

## Release status

The v10.0 application package has not yet been committed to this repository. The `release/v10.0` branch currently contains only this project overview and repository housekeeping. Do not treat the application as published until the source package and Windows validation results are added.

## License

No license has been selected. All rights remain with the copyright holder unless a license is added.
