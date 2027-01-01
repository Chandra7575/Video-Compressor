# Frame-rate preservation smoke tests

Tests use synthetic inputs and the FFmpeg command path used by the application when selecting **Keep source FPS**: optional scaling only, `-fps_mode passthrough`, no `fps` filter, HEVC encode.

| Source | Input avg FPS | Output avg FPS | Input frames | Output frames | Input duration | Output duration | Result |
|---|---:|---:|---:|---:|---:|---:|---|
| CFR 59.94 | 60000/1001 | 60000/1001 | 300 | 300 | 5.005 s | 5.005 s | Passed |
| CFR 23.976 | 24000/1001 | 24000/1001 | 120 | 120 | 5.005 s | 5.005 s | Passed |
| CFR 25 | 25/1 | 25/1 | 125 | 125 | 5.000 s | 5.000 s | Passed |
| CFR 50 | 50/1 | 50/1 | 250 | 250 | 5.000 s | 5.000 s | Passed |
| Irregular VFR | 6000/143 | 900000/21593 | 210 | 210 | ~4.97 s | ~5.00 s | Passed; irregular PTS gaps retained (max source/output PTS delta 0) |

The VFR output's average-FPS rational can differ slightly from the source due to muxed stream duration/time-base representation. The important checks are equal decoded frame count and retained nonuniform frame timestamp intervals; Keep source FPS does not force the stream to a fixed CFR.

## Windows GUI checklist

See `MANUAL_TEST_CHECKLIST.md` for global and per-file UI selection and legacy-setting migration tests.
