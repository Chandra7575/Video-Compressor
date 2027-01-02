# WinForms UI Layout Audit

**Base branch:** `release/ui-ux-overhaul`  
**Scope:** Main workspace, settings tabs, per-file editor, Auto-Tune dialogs, FFmpeg manager, comparison preview, shared button theme, and radio-choice control.

## Audit result

The layout problems were not caused by one control. Several parent containers reserved less space than their children required. Fixed percentage rows were especially problematic for radio groups because a three-option group wraps onto multiple lines, while other controls in the same row were much shorter.

The correction uses content-sized rows for variable-height content, scrollable hosts where a dialog can exceed its visible area, and larger fixed rows only where the control height is predictable. Existing setting values, event handlers, and FFmpeg options were retained.

## Findings and changes

| Area | Source-level issue | Correction |
|---|---|---|
| Main window header | The 66px header row also had a 10px bottom margin and 16px vertical panel padding. The inner header-actions panel added another 8px top padding, leaving little room for the FFmpeg button and status text. | Increased the header row to 76px so the button and status label fit without being squeezed. |
| Queue source card | The source card had a 144px row. After its margins, border, padding, title and description rows, only about 33px remained for the source controls. Browse had a 30px minimum plus vertical margins, and the source-fields panel added top padding. | Increased the source row to 160px, removed unnecessary top padding, and removed vertical Browse margins. |
| Queue toolbar | A fixed 54px row had to contain its vertical padding, button height and default margins. | Increased it to 58px. The toolbar retains horizontal scrolling if the window is narrowed. |
| Main footer | The original 118px row lost 10px to the footer's top margin and 26px to its border/padding. The remaining area was split into two rows of action buttons, leaving little room after button margins. | Increased the footer row to 138px. The 2×2 action grid now has more vertical room while preserving the button margins defined by its parent. |
| Main settings field wrappers | The old FlowLayoutPanel wrappers had fixed heights and did not size themselves to longer labels or wrapped radio groups. | Replaced them with content-sized TableLayoutPanel wrappers. Labels can wrap; radio groups reserve 76px for up to two lines of options. |
| Main settings cards | Card descriptions used a fixed 38px row with ellipsis, which could truncate text at narrower widths or higher scaling. | Description rows now size to wrapped text. The settings body retains scrolling where needed. |
| Per-file Video tab | Five fixed 18% rows and one 10% row were used regardless of child height. Radio-choice wrappers were around 100px tall including margins, so they could exceed their grid rows and collide with the next setting. | Replaced percentage rows with AutoSize rows inside a vertical scroll host. The grid now grows to the actual content height. |
| Per-file Audio tab | Fixed 27%/19% rows mixed a radio group, checkboxes, numeric fields and helper text with different preferred heights. | Replaced percentage rows with AutoSize rows and a scroll host for consistent spacing. |
| Per-file dialog actions | Header, button and footer rows relied on fixed heights despite wrapping text and auto-sized buttons. | Converted the variable rows to AutoSize and made the button strip size to its contents. The dialog is slightly wider/taller and the tab pages can scroll. |
| Auto-Tune options | The field grid split its available height into four equal 25% rows. The first row contained two radio groups (each needing multiple lines plus its label), while the remaining rows contained short numeric inputs. The first row could overlap later rows. | Increased the dialog size, changed the field rows to AutoSize, and placed the field grid in a scrollable host. Intro and warning text also size to their wrapped content. |
| Auto-Tune results | Heading, note and button rows were fixed-height despite variable file names and text. | Heading/note/button rows now size to content; the result table takes the remaining space. |
| FFmpeg manager | The action row was fixed at 44px even though five buttons can wrap. The progress row was fixed at 30px for both a text label and a progress bar. | Action and progress rows now AutoSize. The progress bar has an explicit minimum visible height; the log fills the remaining area. |
| Comparison preview | The action row was fixed at 44px despite button padding and margins. | The button row now sizes to the buttons. The dialog was widened/tallened slightly; the time-entry rows remain sized for their numeric controls. |
| Shared radio choice | The control height was 54px although a three-option group can wrap to two rows. | Increased its height to 76px and reduced excess item margins. Main, per-file and Auto-Tune wrappers use the same height. |
| Shared action-button theme | A global margin used to override the margins deliberately set by parent layouts. This caused some dock-filled action buttons to lose usable area. | The theme no longer replaces button margins. Button minimum height and vertical padding remain compact, with the full rectangular border preserved. |

## Behavior preservation

- Radio-choice groups still expose the same selected string and index semantics.
- Existing app settings and per-file profile JSON values were not renamed or migrated.
- Encoder state changes, disabled-state logic, and save/load events were retained.
- The preset dropdowns remain dropdowns; only short option lists use radio buttons.
- No FFmpeg arguments, encoding defaults, quality calculations, output naming, resume rules, or batch processing logic were intentionally changed.

## Windows visual validation checklist

The CI workflow verifies compilation and self-contained publishing. It does **not** prove that every WinForms control is visually aligned on every Windows DPI/display configuration. Please use this checklist on the target Windows 10 PC:

### Main workspace
- [ ] At the default window size, Browse is fully visible with all four border edges.
- [ ] The source path field, Browse button and Include subfolders checkbox share a consistent vertical center.
- [ ] Scan / Analyze, Estimate sizes, Per-file settings, Benchmark and Compare are fully visible in the queue toolbar.
- [ ] Start compression, Cancel, Open output and Batch report have complete rectangular borders and do not touch or overlap adjacent cells.
- [ ] The header title, subtitle, FFmpeg tools button and status label do not overlap.
- [ ] Resize down to the minimum window size and confirm the queue grid remains usable and the toolbar scrolls horizontally rather than clipping buttons.

### Video and Audio tabs
- [ ] Encoder, resolution and frame-rate radio options have readable labels and consistent spacing.
- [ ] x265 content profile options wrap cleanly without touching the next setting.
- [ ] x265 and NVENC preset dropdowns align with their labels and numeric controls.
- [ ] Switch between CPU x265 and NVIDIA NVENC; inactive controls disable without moving or overlapping other fields.
- [ ] Audio mode choices, gain, limiter, LUFS, true peak and AAC bitrate remain aligned as enabled/disabled states change.
- [ ] At narrower widths, settings panels scroll rather than draw on top of one another.

### Per-file settings
- [ ] Video tab rows have clear separation between encoder/resolution, frame rate/GOP, quality, presets, and content profile.
- [ ] Any vertical scrollbar appears inside the Video or Audio tab page, not over the dialog buttons.
- [ ] Audio tab labels, mode choices, checkboxes and numeric controls do not collide.
- [ ] Save custom profile, Use global settings and Cancel are fully visible at the bottom.

### Auto-Tune
- [ ] Metric and sample-count radio groups wrap cleanly and do not overlap the CRF fields.
- [ ] CRF range and VMAF/SSIM thresholds align in their own rows.
- [ ] The current-profile text and warning text wrap without being cut off.
- [ ] Close/Cancel and Start benchmark buttons fit at the bottom.
- [ ] Results heading, table, note and Apply recommendation/Close buttons do not overlap.

### FFmpeg manager and comparison preview
- [ ] FFmpeg manager buttons fit in one or more complete rows when the dialog is resized.
- [ ] Progress label and progress bar are both fully visible during a download.
- [ ] Installation log keeps the remaining space and can scroll.
- [ ] Comparison preview start-time/duration labels and numeric fields align.
- [ ] Create preview and Cancel buttons are fully visible.

### DPI and interaction
- [ ] Repeat the main workspace and per-file checks at Windows scaling of 100%, 125%, and 150%, where available.
- [ ] Check keyboard focus and arrow-key selection in radio groups.
- [ ] Check disabled controls remain readable and tooltips remain available.
- [ ] Check long source folder paths and long video filenames.

## Verification status

- **Source review:** completed for the listed forms and shared controls.
- **Windows CI:** passed for the layout correction code. The compressor and WinForms smoke-test artifacts were published.
- **Live visual verification on the user's PC:** pending. A screenshot or user test is still needed to confirm physical pixel alignment at the local Windows scaling and theme settings.


## Preview 16 additions

- Queue toolbar now includes **Compare encoders...** alongside the existing x265 Auto-Tune and side-by-side preview actions. The toolbar already scrolls horizontally when its controls exceed the available width.
- Video settings now include separate SVT-AV1 CRF and preset fields. Only controls for the currently selected encoder should be enabled.
- Per-file Video settings include the same AV1 fields inside the existing scrollable tab content.
- Manual checks: verify the third encoder radio option is visible; AV1 CRF/preset fields enable only for CPU SVT-AV1; the comparison button does not overlap neighboring toolbar buttons; comparison range and results dialogs fit at 100%, 125% and 150% DPI.
