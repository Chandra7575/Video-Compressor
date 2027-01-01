# FFmpeg Dependency Manager smoke-test checklist

This feature requires Windows 10/11 x64 and the .NET 10 SDK to compile/run the application. FFmpeg itself is downloaded only after the user approves the GPLv3 build.

## Expected upstream baseline (checked 2027-01-02)

- Publisher: Gyan Doshi / Gyan.dev
- Package: FFmpeg 9.1 Essentials ZIP, approximately 113 MB
- SHA-256: `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd`
- Build page: https://www.gyan.dev/ffmpeg/builds/

## Windows test steps

1. Start on a test machine without FFmpeg/FFprobe on PATH or app-local folders. Confirm the first-run offer appears and can be declined safely.
2. Click **Manage FFmpeg...** and confirm the current-tools status and upstream links render.
3. Confirm install is blocked until the GPLv3 acknowledgement is selected.
4. Start an upstream version check, click **Cancel operation**, and confirm the version/hash requests stop without starting a download.
5. Install the latest Essentials build. Confirm download progress, hash verification, extraction, and capability report.
6. Confirm the per-user install contains `bin/ffmpeg.exe`, `bin/ffprobe.exe`, optional `bin/ffplay.exe`, `build-info.json`, `THIRD-PARTY-NOTICE.txt`, and any upstream license/readme notices.
7. Confirm executable versions match the selected release version. Confirm `libx265`, `libx264`, and `ffv1` are required; `hevc_nvenc`, `libvmaf`, `ssim`, and `loudnorm` are reported when present.
8. Confirm the application resolves the complete app-local pair first, then the managed pair, then legacy app-local/PATH locations. Do not mix a partial app-local copy with the managed pair.
9. Change the pinned/test checksum in a development build and confirm a mismatch prevents extraction/installation and leaves the previous managed install intact.
10. Cancel during download; confirm the partial ZIP and staging directory are removed and the existing managed install remains.
11. Interrupt or force a stage validation failure; confirm the old `current` directory is restored.
12. Open **Check for updates**. Confirm current version + same hash reports current; higher upstream version or same version with a different hash asks for confirmation.
13. Confirm the application does not automatically replace the build without user confirmation.
14. Use the managed FFmpeg to scan, estimate, create a comparison preview, run quality assessment, and encode both MP4 and MPEG-TS files.
15. Verify no FFmpeg executables are included in the project ZIP or Git source tree.

## Current verification limits

The source code was statically reviewed. This build environment has no .NET SDK or Windows runtime, so the WinForms dialog, HTTPS download, SHA verification in C#, ZIP extraction under Windows, rollback, cancellation, Defender/SmartScreen interactions, and actual encoding with the installed package still require Windows testing. The published checksum was independently read from the Gyan.dev `.sha256` text endpoint while preparing this preview.
