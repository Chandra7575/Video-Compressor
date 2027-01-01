# Preview 6 — resumable batch checkpoint smoke test

This test plan is for Windows 10/11 with the .NET 10 SDK and FFmpeg/FFprobe installed. The development environment used to prepare this source package does not include the .NET SDK, so the C# application was not executed here.

## Expected checkpoint behavior

- Manifest: `Compressed/.cgvc-batch-checkpoint.json`.
- Resume defaults to enabled and is persisted in `%APPDATA%\CGVideoCompressor\settings.json`.
- A completed item is reused only when source path/fingerprint, encode-options fingerprint, output fingerprint, and FFprobe validation all match.
- Failed and cancelled items are retried.
- An interrupted `Encoding` record is retried unless a valid final output exists from the narrow commit window.
- An `OutputReady` record with a valid final output can be recovered after FFprobe validation.
- Quality assessment runs again for a resumed output when enabled.

## Manual test matrix

1. Scan and encode three short videos with Resume enabled. Confirm the manifest is created and each item is marked Completed.
2. Start the same queue again without changing settings. Confirm the three valid outputs are reused and no `_2.mp4` files are created.
3. Change only CRF; confirm no previous output is reused for the changed settings.
4. Restore CRF, modify the source size or last-write time; confirm it is encoded again.
5. Restore the source, delete one output; confirm only that item is encoded again.
6. Modify one output; confirm the output fingerprint rejects it and the app makes a new numbered output rather than overwriting the modified file.
7. Cause one bad input to fail; restart the queue and confirm the failed item is retried while completed files are skipped.
8. Cancel during an encode; restart and confirm the cancelled item is retried.
9. Terminate the process during an encode. Confirm the partial file is not accepted as complete and the item is retried.
10. Simulate the commit window: allow an output to be moved to its final name while the checkpoint still says OutputReady. Restart and confirm FFprobe validates and recovers it.
11. Corrupt the JSON manifest. Confirm it is renamed with a `.corrupt-<timestamp>` suffix and the app starts a new history rather than crashing.
12. Deny output-folder write permission. Confirm checkpoint warnings are logged and a valid encoded MP4 remains marked Completed.
13. Use Reset checkpoint. Confirm the manifest is removed while existing MP4 files remain unchanged.
14. Enable quality assessment on a second run. Confirm completed video output is reused, but the quality pass runs again.
15. Uncheck Resume batch and run again. Confirm the queue is encoded again; existing files remain protected by unique output naming.

## Fingerprint limitation

To avoid reading multi-gigabyte video files in full each time a batch resumes, file fingerprints combine byte length, UTC modification time, and SHA-256 samples of the first and last 64 KiB. This reliably detects common edits/replacements but is not a full-file content hash. A middle-only edit that preserves length, timestamp, and both sampled regions could evade detection. Full-file hashing is a possible optional strict mode, but it adds an extra full read of every source.

## Concurrency limitation

Run only one compressor instance against a given output folder at a time. The checkpoint manifest is atomically replaced but does not currently use a cross-process lock.

## Additional path and fingerprint hardening

- Fingerprinting snapshots size and last-write timestamp before reading and verifies them again afterward. If either changes while the first/last-block samples are being read, fingerprinting fails closed.
- Checkpoint output and partial paths must be direct files in the configured output folder; nested paths are rejected. This matches the current output naming strategy and limits the effect of a malformed checkpoint manifest.
