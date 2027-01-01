# x265 Content Profile Smoke Test — Preview 13

## Environment

- FFmpeg 7.1.5 (Debian build)
- libx265 encoder available
- Synthetic still-CG test image: 1920×1080 RGB gradient background, flat vector shapes, high-contrast outlines and thin detail lines
- Output test path included a 720p scale and HEVC MP4 muxing

## Verified commands

| Profile | x265 parameters | Result |
|---|---|---|
| Standard | `open-gop=0` | Valid HEVC MP4, 1280×720, 30000/1001, 120 frames. |
| CG / line art | `open-gop=0:aq-mode=4:aq-strength=1.0` | x265 log reported AQ mode 4, strength 1.0; valid HEVC MP4 output. |
| Dark scenes / 8-bit | `open-gop=0:aq-mode=3:aq-strength=1.0` | x265 log reported AQ mode 3, strength 1.0; valid HEVC MP4 output. |

A shorter repeat test also confirmed both non-standard profiles produced valid 640×360 HEVC MP4 files at 30 FPS with 60 frames.

## Interpretation

These tests verify that the installed FFmpeg/libx265 build accepts the parameters and produces decodable HEVC output. They do **not** establish that the non-standard profiles improve perceived quality or compression efficiency on a user's CG collection. Representative visual comparisons remain necessary.

## Not tested

- C# application compilation or WinForms execution (no .NET SDK / Windows runtime in this environment).
- NVIDIA NVENC hardware encoding or its runtime fallback path.
- Real-world CG material from the user's library.


## Final matched-parameter retest

Using the same 1280×720 synthetic CG source, 1-second duration, 29.97 FPS output, CRF 27 and ultrafast smoke-test preset, all three profile parameter sets produced decodable HEVC MP4 outputs:

| Profile | AQ mode reported by x265 | Output | Frames | Duration |
|---|---:|---|---:|---:|
| Standard | x265 default | 1280×720 HEVC | 30 | 1.001 s |
| CG / line art | 4, strength 1.0 | 1280×720 HEVC | 30 | 1.001 s |
| Dark scenes / 8-bit | 3, strength 1.0 | 1280×720 HEVC | 30 | 1.001 s |

Each result was decoded fully through FFmpeg to the null muxer without errors. This matched-settings retest confirms profile option acceptance and basic output validity; it is not a quality-ranking test.
