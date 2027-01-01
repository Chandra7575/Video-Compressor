# Third-party FFmpeg dependency

CG Video Compressor does not redistribute FFmpeg executables in its source or application ZIP. The user may download a Windows build from the in-app dependency manager.

## Current managed-build baseline

- Publisher: Gyan Doshi / Gyan.dev
- Package: Windows x64 Essentials ZIP
- Version baseline checked: 9.1 (2026-11-20 release, upstream page checked 2027-01-02)
- Archive: `https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip`
- SHA-256: `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd`
- Build listing: https://www.gyan.dev/ffmpeg/builds/
- FFmpeg licensing information: https://ffmpeg.org/legal.html
- GPLv3 license text: https://www.gnu.org/licenses/gpl-3.0.txt

The Gyan.dev builds page states that its Windows builds are static and GPLv3-licensed. The Essentials library list includes libx264, libx265, libvmaf, and hardware support including NVENC. The dependency manager records the downloaded version, archive URL, SHA-256, capabilities, and install timestamp in a local build receipt. It also copies package-provided license/readme files if present and writes a third-party notice alongside the tools.

The build is downloaded directly from the publisher after explicit user acknowledgement. The checksum protects against incomplete or corrupted downloads; the application does not claim that a checksum fetched from the same upstream site provides independent publisher-signature verification.
