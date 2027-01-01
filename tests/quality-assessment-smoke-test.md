# Quality assessment FFmpeg smoke tests

Environment: FFmpeg 7.1.5. Available relevant filter: `ssim`. `libvmaf` is not included in this build.

## Command shape used by the C# quality pass

```bash
ffmpeg -hide_banner -loglevel info -progress pipe:1 -nostats -stats_period 0.5 \
  -i encoded-output.mp4 -i source.mp4 \
  -filter_complex \"[0:v:0]settb=AVTB,setpts=PTS-STARTPTS,format=yuv420p[dist];[1:v:0]scale=OUT_W:OUT_H:flags=bicubic,setsar=1,settb=AVTB,setpts=PTS-STARTPTS,format=yuv420p[ref];[dist][ref]ssim=shortest=1[quality]\" \
  -map \"[quality]\" -an -f null -
```

The encoded output is supplied first; the source is supplied second and scaled to the encoded output dimensions. Both timestamps are rebased before frame synchronization.

## Results

| Case | Source | Encoded output | Result |
|---|---|---|---|
| Still/no-audio synthetic clip | 640×480 H.264, 24 FPS | 640×480 HEVC | SSIM All = 0.974807; exit 0 |
| Resolution + FPS conversion | 1920×1080 H.264, 59.94 FPS | 1280×720 HEVC, 29.97 FPS | SSIM All = 0.986696; 240 output frames; exit 0 |
| TS-origin | 960×540 MPEG-TS source | 960×540 HEVC MP4 | SSIM All = 0.976376; exit 0 |

Progress output reached `progress=end`. These are FFmpeg CLI tests; they do not substitute for compiling and running the C# application on Windows.

## VMAF

Not run because this environment's FFmpeg build does not include `libvmaf`. On a VMAF-enabled build, the filter receives distorted first and reference second, consistent with the [FFmpeg filter documentation](https://ffmpeg.org/ffmpeg-filters.html#libvmaf).
