# Preview 15 — Benchmark & Auto-Tune smoke test

## Environment

- FFmpeg in the development container: `libx265` available; `ssim` available; `libvmaf` unavailable.
- No .NET SDK / Windows Forms build environment is installed, so the C# GUI and service could not be compiled or run here.

## Synthetic CG-like MP4 test

Generated a 10-second, 640×360, 24 FPS video containing a static dark background, large filled artwork shapes, and fine horizontal details. Three sample windows were extracted from the beginning, middle and end. For each window, a lossless FFV1 reference was created and candidates were encoded as video-only HEVC using the same x265 preset and AQ profile.

| CRF | SSIM (each of 3 identical synthetic windows) | Sample MP4 bytes |
|---:|---:|---:|
| 22 | 0.997010 | 11,433 |
| 24 | 0.995959 | 10,938 |
| 26 | 0.993743 | 10,634 |
| 28 | 0.991960 | 10,687 |

With an SSIM threshold of 0.993, CRF 22, 24 and 26 meet the minimum-score threshold. CRF 26 is the smallest measured sample; CRF 28 is slightly larger despite its higher CRF. The recommendation selector therefore ranks passing candidates by estimated output size first and CRF only as a tie-breaker.

The synthetic frames are static and deliberately simple; the repeated scores across windows are expected. This is a command-path smoke test, not a representative visual-quality benchmark for the user's collection.

## Any-resolution scale test

Generated a 1920×1080 source, applied the application's 720p fit filter to both reference and HEVC candidate, and compared the 1280×720 output using SSIM. FFprobe confirmed the candidate was 1280×720 at 24 FPS; SSIM was 0.998550.

## MPEG-TS sample seek test

Remuxed the MP4 test source to MPEG-TS, extracted a late reference segment using output-side accurate seeking, and used FFprobe `-count_frames`. The resulting reference contained 96 decodable 640×360 frames over approximately four seconds. This confirms the late TS reference-sample path on this synthetic file.

## Static review

- The benchmark is CPU x265-only and varies CRF while retaining the effective resolution, FPS, GOP, x265 preset and content profile.
- A video-only candidate is encoded for each sample. Audio is not redundantly transcoded for each candidate; the total-size estimate adds configured AAC bitrate or measured source audio bitrates plus a small container-overhead allowance.
- Quality evaluation uses the sample-matched FFV1 source reference and encoded candidate. The minimum sample score is used for the pass/fail decision; average score is shown for context.
- Auto resolves VMAF or SSIM on the first successful comparison and fixes that metric for the rest of the benchmark so scores remain comparable.
- Candidate sample files and FFV1 references are deleted on success, failure or cancellation.
- The recommendation chooses the smallest estimated output among candidates that meet the quality threshold. It does not assume size falls monotonically as CRF increases.
- Applying changes only when explicitly confirmed: global settings or the selected file's custom profile are updated and persist; no batch output or resume checkpoint is touched by the benchmark itself.

## Not verified

- C# compilation, WinForms rendering, settings persistence, profile apply/reload, and cancellation on Windows.
- VMAF execution in the current container (libvmaf is unavailable).
- Actual NVENC hardware is not part of the benchmark; Auto-Tune explicitly benchmarks CPU x265 and switches the applied profile to CPU x265 only when the user chooses Apply.
- Actual output-size prediction accuracy on long, varied CG sources. Sample-based estimates remain approximate.
