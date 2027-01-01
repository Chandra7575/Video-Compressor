# Sample size estimator FFmpeg smoke tests

Environment: FFmpeg 7.1.5 / FFprobe 7.1.5. These tests validate the FFmpeg command pattern only; they do not compile or execute the C# application.

## Test 1 — Long MP4 with audio

Input: synthetic 32-second 960×540, 30 FPS H.264/AAC MP4. A full HEVC encode using x265 ultrafast / CRF 27 / 2-second GOP / copied AAC audio measured 4,840,687 bytes (32 seconds).

The current longer-clip strategy used five 4-second sample windows at 5%, 25%, 45%, 65%, and 90% of the timeline. The final sample window is clamped to end at the source duration. FFprobe confirmed approximately 4-second outputs with HEVC video and copied AAC audio at 48 kHz.

| Sample | Approx. total bitrate |
|---|---:|
| 1 | 1.278 Mbps |
| 2 | 1.434 Mbps |
| 3 | 1.450 Mbps |
| 4 | 1.323 Mbps |
| 5 | 1.373 Mbps |

The median-based estimate was approximately 5.49 MB, compared with the full encode's 4.84 MB: an overestimate of about 13.5%. The actual file size was below the observed sample-derived span. This demonstrates that the sample span is descriptive only, not a confidence interval, and that varying scene complexity can cause substantial prediction error.

## Test 2 — MP4 without audio

A 16-second 640×480, 24 FPS video was sampled at a mid-clip timestamp. The HEVC MP4 sample validated successfully and contained no audio stream.

## Test 3 — MPEG-TS with audio

An H.264/AAC MPEG-TS source was sampled at 12–16 seconds. With accurate output-side seeking, the sample output validated as HEVC video plus copied AAC audio at 48 kHz.

## Interpretation limits

- Samples measure total output bitrate (video + audio + MP4 sample-container overhead), not video elementary-stream bitrate only.
- The median of separated samples is used as a central estimate. The minimum/maximum sample-derived span is descriptive only.
- If content complexity changes sharply outside sample windows, actual size can fall outside the observed sample span. Static CG may be especially difficult when sample windows capture still scenes but miss fades or transitions.
- Short clips up to 12 seconds are sampled in full, reducing estimation error at the cost of encoding the entire short clip once before the actual batch encode.
- Use the estimate for rough storage planning, then compare against actual output on representative files.


## Test 4 — MPEG-TS later-seek regression (Preview 4)

The first recheck used input-side `-ss` before `-i` on a TS file with a format start time around 1.4 seconds. Some later sample positions produced truncated video, while 12, 20, and 28 second samples contained audio only even though FFmpeg returned success.

The corrected command uses output-side `-ss` after `-i` for TS sources. Five 4-second samples at 1.6, 5, 12, 20, and 28 seconds were encoded and checked with `ffprobe -count_frames`: each contained 119 decodable HEVC frames, had approximately four seconds of duration, and retained AAC audio.

The C# estimator now performs the same seek-mode selection and explicitly rejects samples with no decodable video frames. MP4 sources continue to use faster input-side seeking.
