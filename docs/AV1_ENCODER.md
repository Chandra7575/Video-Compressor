# SVT-AV1 encoder and comparison benchmark

## What is added

Preview 16 adds **CPU SVT-AV1** as an optional output encoder. CPU x265 remains the default and NVIDIA NVENC HEVC remains available. SVT-AV1 is a software encoder; it uses the CPU and does not use NVIDIA NVENC.

The encoder requires an FFmpeg build compiled with \`libsvtav1\`. The application checks for that encoder at startup and before a batch. If an AV1 profile is selected but \`libsvtav1\` is missing, the batch preflight offers CPU x265 as an explicit fallback. If the user declines, the batch does not start. If SVT-AV1 fails at runtime, the item is reported as failed; the application does not silently change its codec.

## SVT-AV1 settings

| Setting | Range | Default | Meaning |
|---|---:|---:|---|
| CRF | 0–63 | 30 | Lower values target higher quality and usually larger files; higher values target lower quality and usually smaller files. |
| Preset | 0–11 (VOD) | 8 | Lower presets spend more time on analysis and may improve compression efficiency; higher presets encode faster. |

The CRF value is **not directly comparable** to x265 CRF or NVENC CQ. The app stores AV1 values separately in global settings and per-file profiles. The selected settings are part of AV1 resume fingerprints. AV1-specific values are removed from HEVC fingerprints, preserving prior x265/NVENC resume identities.

The current FFmpeg \`libsvtav1\` wrapper uses \`-c:v libsvtav1 -crf N -preset N\`. MP4 muxing uses the AV1 \`av01\` codec tag; the app does not apply the HEVC-only \`hvc1\` tag to AV1 outputs.

## Compare encoders workflow

Select a video from the Queue and choose **Compare encoders...**. Select at least two encoders. Each enabled encoder has its own candidate range:

- CPU x265: CRF 15–40, candidates stepped by 2.
- NVIDIA NVENC: CQ 15–35, candidates stepped by 2.
- CPU SVT-AV1: CRF 0–63, candidates stepped by 4.

The dialog defaults to three candidates per encoder, with starting points centered around the selected profile's current quality setting. It also lets the user choose one, two or three sample windows and Auto (VMAF first, SSIM fallback), VMAF-only or SSIM-only quality measurement.

### Method

1. The benchmark checks which requested encoders and quality filters exist in the installed FFmpeg build. Unavailable encoders are skipped and logged. At least two requested encoders must be present.
2. It selects identical timeline windows from the source and extracts one FFV1 lossless reference for each window.
3. It encodes each reference window as video-only with each configured candidate. The active resolution, frame-rate behavior, GOP and encoder presets come from the selected video's effective profile.
4. Each sample is measured against its same-window reference using the same selected VMAF or SSIM metric.
5. The benchmark reports the minimum and average sample score, median sampled video bitrate, estimated total file size, total candidate sample encode time and encoded-media realtime speed.
6. The smallest estimated candidate whose **minimum** sample score meets the chosen threshold is recommended. The user can select and apply any valid measured candidate, even one that falls below the quality threshold, after reviewing the result.

The report is saved as \`EncoderComparison_<video>_<timestamp>.csv\` in the configured output folder. It includes every candidate, metric, threshold, quality setting, preset, sample scores, size estimate, time, speed and failure reason.

### What the results do and do not mean

- Candidate scales are independent. Comparing “CRF 30” between x265 and SVT-AV1 is not a fair quality comparison; the benchmark uses measured VMAF/SSIM instead.
- The benchmark uses a small selection of timeline samples, not a full encode. It estimates output size from the median measured video bitrate plus the existing audio bitrate estimate and a small MP4 overhead allowance. Full-file size may differ when scene complexity varies.
- Encoding time covers the benchmark's sample encode steps; reference extraction and quality-scoring time are not included in that per-candidate encode-time figure.
- The source frame cadence, resolution and GOP policy are kept consistent with the effective profile. For a meaningful codec comparison, use representative content and the same quality metric and threshold.
- VMAF and SSIM are not directly comparable to one another. Keep one metric for a comparison run.
- VMAF measures similarity to the source, not subjective perfection. Inspect representative output before using an encoder/profile across a large collection.
- The NVENC benchmark may show failures if the GPU/driver cannot initialize the encoder even when FFmpeg lists \`hevc_nvenc\`. It does not silently replace failed NVENC benchmark candidates with x265.
- The comparison applies settings only after the user chooses **Apply selected candidate**. The existing x265 Auto-Tune remains unchanged.

## Recommended initial test

Use one representative CG clip with fine line art, gradients, shadows and motion. Start with two or three sample windows and the Auto metric. Compare candidate sizes and scores, then encode the complete clip with the best candidate and inspect it at normal viewing size and, where useful, at 100% scale. Retest across multiple clip types before choosing a global AV1 setting.

Official references:
- [FFmpeg codec documentation — libsvtav1](https://ffmpeg.org/ffmpeg-codecs.html#libsvtav1)
- [SVT-AV1 FFmpeg usage guide](https://gitlab.com/AOMediaCodec/SVT-AV1/-/blob/master/Docs/Ffmpeg.md)
