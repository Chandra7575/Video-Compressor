# Preview 8 — audio processing FFmpeg smoke tests

These tests were run with FFmpeg 7.1.5 in the development container. They validate the FFmpeg filter/argument paths used by the C# implementation; they do not compile or execute the C# WinForms application.

## Synthetic test inputs

- Multi-track MP4: H.264 video with two AAC audio tracks, one at 48 kHz and one at 44.1 kHz.
- Hot audio fixture: near-full-scale 48 kHz sine source for exercising the limiter.
- Silent audio fixture: H.264 video plus a silent 48 kHz stereo AAC stream.

## Results

| Test | Result |
|---|---|
| Keep original / `-c:a copy` | Passed; both audio tracks remained AAC at 48 kHz and 44.1 kHz. |
| Gain 90% | Passed; measured mean level changed by approximately -0.9 dB, consistent with `20*log10(0.9) ≈ -0.92 dB`. |
| Gain 110% without limiter on low-level sine | Passed; measured mean level changed by approximately +0.8 dB, consistent with `20*log10(1.1) ≈ +0.83 dB`. |
| Gain 110% with limiter on near-full-scale audio | Passed; 192 kHz oversampling, look-ahead latency compensation, 2.5 dB pre-AAC headroom and AAC encode completed. The decoded AAC true peak measured -2.41 dBTP for a configured -1.5 dBTP target. |
| Two-pass EBU R128, two tracks | Passed; output measured -15.99 and -16.05 LUFS for a -16 LUFS target. |
| Original audio sample rates after processing | Passed; output tracks remained 48 kHz and 44.1 kHz after gain and EBU processing. |
| Silent-track EBU fallback | Passed; the first-pass measurement returned `-inf` loudness values, which the C# parser treats as unusable, and dynamic loudnorm fallback completed. Output remained 48 kHz stereo. |
| Video without audio | Passed; HEVC MP4 was produced without audio streams. |
| Multiple audio tracks | Passed; both output tracks were retained for copy, gain, and EBU workflows. |

## Implementation behavior

- `Keep original`: request audio stream copy. If MP4 muxing rejects the source audio codec for a recognized compatibility reason, retry that file with AAC.
- `Gain (%)` at 100: do not run a filter; preserve the original audio stream by copy where possible.
- `Gain (%)` other than 100: apply the same volume multiplier to each audio track and encode AAC at the configured bitrate per track.
- Gain above 100 with limiter enabled: oversample to 192 kHz, apply `alimiter` with latency compensation, then return to that track's source sample rate. The pre-AAC limiter uses 2.5 dB of extra headroom relative to the user-selected decoded true-peak target to reduce AAC peak regrowth.
- `EBU R128`: measure each audio stream first, then apply measured two-pass loudnorm parameters independently to each track. A silent/unmeasurable track uses dynamic loudnorm fallback. Apply an oversampled peak-safety limiter and return to the source sample rate before AAC encoding.

## Limitations

- The limiter is a safeguard, not a mathematical guarantee of a decoded AAC true-peak ceiling for every source, encoder, bitrate, or player. AAC can create peak regrowth after the pre-encode limiter; inspect demanding material when the ceiling is critical.
- EBU R128 normalizes each audio stream independently. This is useful for separated tracks but may not be the intended behavior when the streams are alternate language mixes or commentary tracks; select the mode accordingly.
- Every processed audio track is AAC-encoded. Choose a suitable bitrate for the channel count and content; the bitrate setting is per audio track.
- C# compilation, Windows Forms operation, persisted settings/profile behavior, and the full application batch workflow still require testing on Windows with .NET 10 and the target FFmpeg build.
