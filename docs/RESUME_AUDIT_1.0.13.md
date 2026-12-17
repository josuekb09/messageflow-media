> **Audit finished on 17 December 2026, evening.** This page is history; the result is in `PROGRESS_1.0.13.md` and `BUTTON_AUDIT_1.0.13.md`.

# Final audit 1.0.13: where it stopped (17 December 2026, 16:07)

Stopped on request, the E: drive was about to be unplugged. Nothing is running.
Reference database untouched: `database\messageflow.db`, SHA-256
`75afe0b289e13eec673d483e1614cc951bd85f938d0c71f989984669f196a76a`.

**State of the WIP commit:** the app and the tool build. `dotnet test` was NOT run on these changes,
nor `/verify`. The TEST installer in `E:\MessageFlow Releases\1.0.13-beta` is still the OLD one
(built 17 December, 13:12, commit `e658f16`): none of the fixes below are in it.

## Tell Josué in the next report

- While the tool was clicking, a WhatsApp notification covered the window (about 14:55 and 15:00).
  At least one click landed in its reply box. Every screenshot shows the box empty and "Send" grey,
  so there is no sign that anything was typed or sent. `InputGuard.cs` now refuses to click or type
  anywhere but in MessageFlow. The tool also replaces the clipboard content.
- Removed as useless: the "Advanced cleanup" card in Administration (its second button deletes
  Brother Frank's letters) and F11 on the projector (always full screen already).
  Hidden: "Use for the free page" when the theme window was not opened from the free page (always grey).

## Done

### Asked for (point 2)
- Bible scope chip: no longer disappears. Seen working in the real window, EN today and FR earlier.
- Slow sermon: SWA62-0318 (798 paragraphs), also 63-0728 and 62-0318. Cause: every paragraph card was
  built at once, an app-wide ScrollViewer style cancelled the virtualisation. SWA62-0318 now shows in
  278 ms, measured once without UI Automation (before: 2.8 to 4.7 s). Not yet re-measured on the others.

### Real defects found by the audit
| Defect | Fix | Checked in the real window |
|---|---|---|
| 150 % screen, sermon open: Next, Previous, Favourite, Background cut off, unreachable | `RightPanelLayout.cs`, heights shared, buttons first | yes, EN (the list/preview share was changed again after that) |
| Favorites / History / Already projected: "Project" did nothing while another sermon was open | `ShowSavedParagraph` in `MainViewModel.cs` | History yes, EN; Favorites paragraph not conclusive yet |
| Click on a chapter heading in the Bible results: no "Back to results" | `KeepBibleSearchResults` | yes, EN |
| "Theme…" chip stayed lit after closing the window without a choice | `RefreshLiveBackgroundChips` | yes, EN |
| Recent Bible searches cut off on a small screen | hint hidden, card scrolls | yes, EN |
| Page Up / Page Down (clickers) ignored by the projector window | `ProjectWindow.xaml.cs` | yes, EN |
| Saved free page already selected: a click did not show it again | `ReopenSelectedFreePage` | yes, EN |
| Admin windows in English in FR and SW; one English line in "find in sermon" | string tables | no, builds only |

### Buttons checked (ENGLISH only, on the test copy `E:\Cache\mf\uiapp`, not the installed build)
OK: left bar and tabs, Sermons, right panel, Bible, Songs, Already projected, History, free page
except the lines below, video controls, theme window, Settings, PIN, most shortcuts, projector window keys.
Results: `E:\Cache\mf\ui\btn-en\run.log` (all runs); `buttons.tsv` holds only the last run.

## Not settled (last English run, 8 failures; cause not known: app or tool)

1. Free page: **Bold** (difference 0.11), **Theme in the gallery**, **Themes… > Use for the free page**:
   the preview did not seem to change. Before/after pictures, not looked at yet:
   `E:\Cache\mf\ui\160259-*.png`, `160319-*.png`, `160331-*.png`.
   An earlier screenshot showed the Cream theme applied although the tool said "no change".
2. Video: **Optimise** was not offered for `vertical-phone.mp4`. With `hevc.mp4` it starts and finishes,
   but too fast to try Cancel (Cancel passed once). Put `hevc.mp4` back or use a longer HEVC file.
3. Administration: **Choose the logo** opened no file window, so **Remove the logo** was grey (both work
   in Settings); **Manage the sources** did not open. Everything after it in Administration is unchecked.
4. Next page / Previous page: the check now opens a very long paragraph (64-0401, FRN54-0515, SWA64-0401);
   not run yet. Favorites > Project (paragraph): the check now projects something else first; not run yet.
5. Shortcuts changed in the tool and not rerun: ↓ ↑ in a list, Enter Enter in the Bible, Ctrl+Shift+A.

## Still to do

- The whole button audit in FRENCH and KISWAHILI.
- `docs\BUTTON_AUDIT_1.0.13.md` (not written).
- Full two-screen scenario in FR, EN and SW on the installed TEST build (not started; only the
  search/open steps were played in the three languages earlier, without failure).
- `dotnet test`, new TEST installer, final report.
- Still English in FR and SW: the lines of the "Verify production data" report, defaults of `ImportBibleWindow`.

## Exact next steps

1. Plug in E:, check it is writable (`fsutil`/write test), `git status`, database SHA-256 as above.
   Close WhatsApp or turn on Do Not Disturb (ask Josué); VS Code is minimised by the deploy script.
2. Look at the six pictures of point 1 above, settle points 1 to 3.
3. Build: `bash /e/Cache/mf/runjob.sh A-app 590`.
   Audit: `bash /e/Cache/mf/mkbtn.sh LANGS OUTDIR [groups] [nodeploy]` then
   `bash /e/Cache/mf/runjob.sh A-buttons 590`. One full language takes about 14 to 20 minutes, longer than
   one call: wait for the `END` line in `E:\Cache\mf\logs\A-buttons.log` before anything else.
   Groups: nav, sermons, live, bible, songs, today, favorites, free, video, themes, settings, admin, keys, projector.
   `mkbtn.sh` deletes the `buttons.tsv` of OUTDIR: use a new OUTDIR per run.
4. Add tests to `FinalAuditTests.cs`: `RightPanelLayout.Compute`, saved paragraph with an open sermon,
   F11 gone, Page Up/Down. Run `P8-tests` (392 tests before this audit).
5. Full audit en, fr, sw; fix; write `docs\BUTTON_AUDIT_1.0.13.md`.
6. `P9-installer` (about 7 min), replace installer and `SHA256.txt` in `E:\MessageFlow Releases\1.0.13-beta`,
   `P9-install` into a fresh folder, then the button audit and `P9-acc` (update its app path) there, fr, en, sw.
7. Update `docs\TEST_TV_1.0.13.md` (build time) and `docs\PROGRESS_1.0.13.md` (Kiswahili), memory file,
   `/verify`, commit, no push. Short French report ending with "AUDIT TERMINÉ" and the OK / not OK list.
