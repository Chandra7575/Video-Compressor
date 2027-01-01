# Preview 12 — discard-if-not-smaller policy tests

## Decision boundary matrix

| Enabled | Source bytes | Candidate bytes | Expected |
|---|---:|---:|---|
| false | 1000 | 1200 | Keep |
| true | 1000 | 900 | Keep |
| true | 1000 | 1000 | Discard |
| true | 1000 | 1200 | Discard |
| true | 0 | 1200 | Keep (unknown source size fails open) |

The implementation is `CompressionOutputPolicy.ShouldDiscardIfNotSmaller`.

## Windows integration tests

1. Enable the option and encode a short MP4/TS whose CRF/CQ settings yield a smaller final MP4. Verify it is committed normally.
2. Use a low-bitrate source or very conservative encode settings so the final MP4 is equal/larger. Verify the temporary candidate is removed and no new final output appears.
3. Compare source file size, modification time and SHA-256 before/after; the source must not change.
4. Create a pre-existing output file with the intended output name; verify it remains untouched and the new candidate uses the normal unique-name behavior or is discarded independently.
5. Rerun with Resume batch enabled and identical source/settings; a `DiscardedNotSmaller` decision should skip the re-encode.
6. Change any encode setting or the source fingerprint; verify a new attempt is made.
7. Simulate/request NVENC when a prior run fell back to CPU x265; confirm the previous discard decision is not reused because the actual encoder differs from the requested encoder.
8. Disable Resume batch; verify the previous discard record does not prevent another attempt.
9. Enable quality assessment; verify a discarded candidate does not receive VMAF/SSIM assessment.
10. Inspect `Compression_Report.csv` and `Compression_Summary.txt`; verify rejected candidate size and result details are present, but the candidate is excluded from completed-output savings.

## Verification status

The source-level path and report schema are statically checked. Actual C# compilation and GUI/checkpoint integration require Windows with the .NET 10 SDK and FFmpeg/FFprobe available.
