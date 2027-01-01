# Preview 7 — per-file profile smoke test

## Profile persistence

1. Launch the application and scan an input folder containing at least three MP4/TS files.
2. Confirm all rows show `Global` in the Profile column.
3. Select one row and open **Per-file settings...**.
4. Confirm the dialog starts from the current global settings.
5. Set a distinct profile (for example: CPU x265, 720p, 29.97 FPS, CRF 23, slow preset, 2-second GOP, Fast Start on) and save.
6. Confirm only that row shows a `Custom` summary.
7. Close and relaunch the application, rescan the same folder, and confirm the same row restores its custom profile.
8. Scan a different root and confirm the original root's profiles are not applied.
9. Reopen the original root and choose **Use global settings** for the customized row; confirm it returns to `Global`.

## Effective settings integration

1. Create two or more Custom profiles with different resolutions/encoders while leaving at least one item on Global.
2. Change the Global settings; confirm only Global rows lose their previous estimates.
3. Run **Estimate sizes**. Verify each sample uses its row's effective settings.
4. Inspect `Compressed/Compression_Estimates.csv`; verify Profile, encoder, resolution, FPS, CRF/CQ, presets, GOP, and Fast Start reflect each file's effective settings.
5. Run a mixed batch and verify per-item logs show `Global`/`Custom` and the effective encoder/resolution/FPS.
6. On a supported NVIDIA system, use a mix of CPU and NVENC profiles and confirm NVENC preflight/fallback is based on all effective profiles, not only Global settings.
7. Enable quality assessment and inspect `Compression_Quality_Report.csv`; confirm requested settings in each row reflect the relevant Custom/Global profile and actual encoder reports any fallback.

## Resume correctness

1. Encode a file with a Custom profile and confirm a checkpoint record is written.
2. Restart the application, rescan, and run the same profile with Resume enabled; confirm the validated output is reused.
3. Change one profile option (for example CRF 23 to 24) and run again; confirm the previous output is not reused under the changed profile fingerprint and is not overwritten.
4. Reset the profile to Global and confirm it uses the current global settings fingerprint; old output remains untouched.
5. Restore the original Custom profile and confirm it only resumes the corresponding output if the source, output fingerprint, and settings fingerprint all match.

## Profile file robustness

1. Back up and then corrupt the active profile JSON in `%APPDATA%\\CGVideoCompressor\\Profiles`.
2. Restart and rescan; the app should log a profile-load warning, move the invalid JSON aside with a `.corrupt-...` suffix, and continue with Global settings.
3. Insert a profile record for a source path outside the selected input root; confirm it is ignored on load.
4. Test a read-only/unwritable profile folder; the UI must report the failed save and must not mark the item as Custom when persistence failed.

## Expected constraints

- Custom profiles are complete snapshots. Global changes do not update existing Custom profiles.
- Profile records are scoped to one normalized input root and source files are never modified.
- Profile changes clear the affected item's estimate/quality result and mark its previous output as requiring re-encode; previous MP4 files are not deleted.
- This checklist requires a real Windows build and runtime. Static source inspection is not a substitute for these tests.
