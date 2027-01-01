# Comparison preview FFmpeg smoke tests

Environment: FFmpeg 7.1.5, Linux container. These are FFmpeg CLI pipeline tests matching the C# argument/filter design; they do not compile or execute the WinForms application.

## Test matrix

| Source | Effective preview | Output comparison | Audio | Result |
|---|---|---|---|---|
| 1920×1080 MP4, 29.97 FPS | 1280×720 HEVC, 29.97 FPS | 2560×720 H.264, 29.97 FPS | AAC 48 kHz copied from preview | Passed |
| 1920×1080 TS, 29.97 FPS, non-zero TS start time | 1280×720 HEVC, 29.97 FPS; accurate output-side seeks | 2560×720 H.264, 29.97 FPS | AAC 48 kHz copied from preview | Passed |
| 1080×1920 MP4, 24 FPS, no audio | 720×1280 HEVC, 24 FPS | 1440×1280 H.264, 24 FPS | None | Passed |
| 640×360 MP4, 59.94 FPS | Original small resolution, Auto -> 29.97 FPS | 1280×360 H.264, 29.97 FPS | AAC 48 kHz after test 110% gain path | Passed |

## Important correction discovered

An early hstack attempt reported a 59.94 FPS stream and shortened the expected 5-second clip even though the two inputs had the intended 29.97 FPS cadence. Setting both inputs to `settb=AVTB,setpts=PTS-STARTPTS` and adding `fps=<target>` after `hstack` fixed the output. The MP4 and TS tests were rerun after this correction and both reported 29.97 FPS with approximately five seconds of duration.

## Output composition details

- Original reference is extracted to temporary FFV1/Matroska for lossless intermediate quality.
- Encoded preview uses selected video/audio settings.
- Final split-screen review file uses H.264 `libx264` CRF 12, MP4 Fast Start, and copies preview audio tracks.
- Original is left; compressed preview is right; a thin divider is drawn between panes.
- Each comparison pane is capped to an orientation-aware maximum 720p canvas; the preview is not a substitute for full-resolution inspection or VMAF/SSIM.
