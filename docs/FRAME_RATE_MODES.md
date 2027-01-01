# Frame-rate modes — user guide

This guide explains the three frame-rate choices in CG Video Compressor v12.0 Preview 10. The choices are available in both the global encoding settings and the per-file settings dialog.

## At a glance

| Mode | What it does | Best used when |
|---|---|---|
| **Auto (>30 → 29.97)** | Converts sources above the app's 30.05 FPS detection threshold to 29.97 CFR. Sources at or below the threshold are passed through. | You want a conventional 29.97 FPS output for high-frame-rate material, but want lower-rate sources left alone. |
| **Keep source FPS** | Does not apply an FPS conversion filter. Uses FFmpeg `-fps_mode passthrough` so decoded frames keep their presentation-time cadence, including irregular VFR timing. | You want to retain the source's frame cadence and avoid dropping or duplicating frames just to reach a fixed rate. |
| **29.97 FPS** | Converts the output to constant 30000/1001 FPS (approximately 29.97). | You specifically need a fixed 29.97 FPS output. |

## What “Keep source FPS” means

Keep source FPS means the compressor does not deliberately convert the video to another frame rate. In the FFmpeg output path, it omits the `fps` filter and requests passthrough frame timing with `-fps_mode passthrough`.

This preserves the decoded frames' presentation timestamps/cadence as the video is re-encoded. It applies to both constant-frame-rate (CFR) and variable-frame-rate (VFR) inputs. For VFR video, irregular frame intervals are retained rather than being forced into a fixed cadence.

It does **not** copy the original compressed video bitstream. The video is still re-encoded using the selected encoder (x265 or NVENC), so image quality can change according to the selected quality setting. Only frame cadence is being preserved.

The output's displayed average FPS may differ slightly from the source because containers and stream time bases represent duration and timestamps as rational values. Do not judge cadence preservation from the average-FPS number alone. Compare decoded frame counts, presentation timestamps, and whether irregular intervals remain irregular.

## Choosing a mode for CG videos

- For a still image held on screen, source FPS may not materially affect visual appearance, but it affects timing and file structure. Keep source FPS is the conservative option when you do not want timing changed.
- For fades, pans, animated effects, or camera movement, keep the source cadence unless you have a reason to convert it.
- Use Auto when you intentionally want high-rate sources reduced to 29.97 FPS.
- Use forced 29.97 only when a downstream editor, player, or delivery requirement expects fixed 29.97 CFR.

Reducing 59.94 to 29.97 removes approximately half the frames. That may be acceptable for static CG, but can make transitions and movement less smooth. The conversion does not shorten the overall clip duration by itself; it changes the number and timing of video frames used to represent that duration.

## Global and per-file settings

The global Frame rate control sets the default for the batch. A custom per-file profile can override it for one queue item. The item's effective mode is used by:

- The main encode command.
- Sample-based size estimation.
- The before/after comparison preview.
- VMAF/SSIM assessment metadata and alignment.
- Resume settings fingerprints and checkpoint reuse decisions.
- Compression and quality report metadata.

Changing a per-file profile changes the effective encode settings. Resume should not reuse an output produced with a different effective profile.

## Compatibility with older profiles

Earlier previews stored the source-preserving mode under the ambiguous value `Original`. Preview 10 normalizes that old value to **Keep source FPS** when loading global AppData settings or per-file profile JSON. Existing profile documents remain readable; they do not need to be manually edited.

The default remains **Auto (>30 → 29.97)** to avoid silently changing the behavior of existing installations. Select Keep source FPS explicitly when that is the desired behavior.

## Verification performed

The FFmpeg command path was smoke-tested with synthetic CFR sources at 23.976, 25, 50, and 59.94 FPS, plus an irregular VFR sample. The CFR tests retained the decoded frame count and nominal cadence. The VFR test retained all 210 decoded frames and the nonuniform presentation timestamp intervals. These tests validate the FFmpeg command path; they do not replace a C# build or a Windows GUI test with real-world source files.

See [frame-rate preservation smoke tests](../tests/frame-rate-preservation-smoke-test.md) and the [Windows manual test checklist](../MANUAL_TEST_CHECKLIST.md).

## Practical recommendation

For your CG collection, use **Keep source FPS** when you want to avoid changing frame cadence, especially for clips with fades or animated transitions. Use 29.97 or Auto only when you deliberately want a frame-rate conversion. Use the comparison preview to inspect transitions before processing a large batch.
