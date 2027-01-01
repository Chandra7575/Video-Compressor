# x265 Content Profiles

This application exposes three optional content profiles for CPU x265. The default is **Standard**, which leaves x265's default adaptive-quantization behavior unchanged. The alternatives set only x265 adaptive-quantization parameters; they do not change CRF, preset, GOP, resolution, frame-rate handling, audio or NVENC configuration.

## Available profiles

| UI choice | x265 parameters | What it changes |
|---|---|---|
| Standard (x265 defaults) | `open-gop=0` | Retains x265's preset/default AQ settings. |
| CG / line art (edge-aware AQ) | `open-gop=0:aq-mode=4:aq-strength=1.0` | AQ mode 4 combines auto-variance AQ with edge information. It is an optional test profile for artwork with strong outlines and fine edges. |
| Dark scenes / 8-bit (dark-scene AQ) | `open-gop=0:aq-mode=3:aq-strength=1.0` | AQ mode 3 combines auto-variance AQ with a bias toward dark scenes. x265 documentation recommends it for 8-bit or low-bitrate 10-bit encodes where banding/blocking is a concern. |

## What this does not promise

An AQ mode reallocates bits within a frame; it does not guarantee that the output will be smaller or visually better for every source. It can change bitrate and file size at the same CRF. Static CG, illustrations, gradients, game captures and motion-heavy animation can respond differently. The app therefore keeps Standard as the default and makes the alternatives explicit opt-ins.

## Suggested workflow

1. Choose a short but representative source section.
2. Create a comparison preview with Standard.
3. Repeat with CG / line art or Dark scenes / 8-bit as appropriate.
4. Inspect thin outlines, tiny details, smooth gradients, dark shadows and transitions at normal viewing size and at 100% zoom.
5. Compare VMAF/SSIM only as supporting measurements; the metrics are not substitutes for visual inspection and are not directly comparable to one another.
6. Keep the profile that looks best for that source. Use a per-file profile where the collection contains different types of footage.

## Encoder scope

These settings are passed through FFmpeg's `-x265-params` option only for `libx265`. NVIDIA HEVC NVENC does not use x265 AQ settings. If NVENC initialization fails and the application falls back to CPU x265, the selected x265 content profile is applied to that fallback encode.

## References

- x265 preset/tuning documentation: https://x265.readthedocs.io/en/master/presets.html
- x265 AQ mode and AQ strength options: https://x265.readthedocs.io/en/stable/cli.html
