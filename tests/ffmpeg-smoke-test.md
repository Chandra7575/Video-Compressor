# FFmpeg command-path smoke tests performed in the development container

These are FFmpeg CLI tests for the same 720p maximum scaling expression used by the C# engine. They verify FFmpeg scaling behavior, not C# compilation or Windows GUI behavior.

## Any-resolution 720p maximum scaling matrix

Filter tested:

```text
scale=w='if(gte(iw,ih),min(1280,iw),min(720,iw))':h='if(gte(iw,ih),min(720,ih),min(1280,ih))':force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos
```

Observed output dimensions:

| Input | Output |
|---:|---:|
| 7680×4320 (8K) | 1280×720 |
| 3840×2160 (4K) | 1280×720 |
| 2560×1440 (1440p) | 1280×720 |
| 1920×1080 (1080p) | 1280×720 |
| 1440×1080 (4:3) | 960×720 |
| 2048×858 (ultrawide) | 1280×536 |
| 1080×1920 (portrait) | 720×1280 |
| 720×1280 (portrait at target) | 720×1280 |
| 1080×1080 (square) | 720×720 |
| 640×360 (SD / smaller than target) | 640×360 |
| 480×640 (small portrait) | 480×640 |
| 720×576 (SD 5:4) | 720×576 |

These cases confirm that the output is not restricted to 1080p sources. The filter fits arbitrary landscape, portrait, and square dimensions into the corresponding maximum 720p canvas, preserves aspect ratio, uses even dimensions for codec compatibility, and does not upscale input that is already smaller than the target.

## Encoding regression

- Synthetic MP4 input: 1920×1080, 60000/1001 FPS, 48 kHz AAC audio.
- Output: HEVC/x265 MP4, 1280×720, 30000/1001 FPS, two-second GOP, copied audio, `hvc1` sample entry, MP4 Fast Start.
- FFprobe confirmed output dimensions, frame rate, HEVC video, AAC audio, and 48 kHz sample rate.
- Synthetic MPEG-TS input with H.264 video and AAC audio transcoded to HEVC MP4 at the original 60000/1001 FPS, with the AAC track copied and 48 kHz preserved.
- MP4 top-level atom inspection found `moov` before `mdat`, confirming Fast Start placement.

A real transport-stream from the target collection and Windows GUI execution still need testing on the target PC.
