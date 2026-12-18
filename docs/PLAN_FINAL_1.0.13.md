# Plan final — MessageFlow 1.0.13 (branche fix/1.0.13)

Ordre de Josué, 17 décembre 2026. C'est la dernière version : ensuite le développement s'arrête, donc la stabilité passe avant tout.

À la fin de CHAQUE phase : dotnet test, commit (Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>), pas de push, court rapport en français dans `docs/PROGRESS_1.0.13.md` terminé par « PHASE Fx TERMINÉE 🏆 », puis phase suivante.

## GLOBAL RULES
- Never alter sermon, Bible or song text. The source is the only authority.
- Do not break what works: before changing a feature, read how it works today.
- A test that passed is never rerun unless the code it covers changed. Same failure twice: stop and tell Josué.
- UI automation: check that the MessageFlow window is in the foreground before every keystroke, never type elsewhere.
- Memory: heavy jobs as detached processes with checkpoints; start above 700 MB free, pause under 500 MB.
- Every visible text in EN, FR and SW (no English left in FR/SW menus). Check every new screen at 150 % scaling on this small screen.
- No push, no upload, no publish. Josué uploads the installer and clicks Publish himself.

## PHASE F1 - ONE LOGO EVERYWHERE
Use exactly this logo (rounded strokes, white M on a blue rounded square):

```svg
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 120"><rect width="120" height="120" rx="26" fill="#2563EB"/><path d="M34 86 V42 L60 70 L86 42 V86" fill="none" stroke="#FFFFFF" stroke-width="12" stroke-linecap="round" stroke-linejoin="round"/></svg>
```

Save it as assets\logo\messageflow.svg. Generate the .ico (16, 20, 24, 32, 40, 48, 64, 128, 256) and PNGs from it. Replace the yellow/orange M and the current blue M everywhere: window title bar, taskbar, exe icon, header, splash, installer, shortcuts, about box. Check at 16 px that it stays clean. Prepare (do not merge) the same logo and favicon on the website branch.

## PHASE F2 - BIBLE SEARCH INSIDE A BOOK OR CHAPTER (Josué's exact design)
- When the Bible search box contains a reference, show right below it a clear button: "Search a phrase in <reference>" (FR "Chercher une phrase dans…", SW translated).
- Scope rule: "1 Thessalonians" (no chapter) = whole book, all chapters. "1 Thessalonians 4" = chapter 4 only. "1 Samuel 2:7" (with a verse) = the whole chapter 2.
- Clicking it opens a SECOND search box, with the cursor in it, showing "In 1 Samuel 2" and an × to close and return to normal search.
- Every phrase typed there searches ONLY in that scope (typo tolerant, words in order ranked first). Matching verses appear in the Library list; click to preview, Project to project. Only the matched words are highlighted.
- Book names in EN, FR, SW (1 Samuel / 1 Samuel / 1 Samweli, Yohana...). Remove the Book/Chapter chips.
- Make the normal Bible search box look like a real search box: magnifier icon, placeholder text, × to clear.

## PHASE F3 - "ALREADY PROJECTED" TRACKER THAT DOES NOT EAT THE SCREEN
- In every list (sermon results, Bible results, songs, hymnal) an item projected today shows a small grey "✓ 21:32".
- The "Already projected" panel becomes collapsible with a thin header "Already projected · 5 ▾", closed by default on small screens, open/closed state remembered.
- When open, its height can be dragged (splitter), height remembered. Stars (pin) kept.

## PHASE F4 - SMOOTH VIDEOS
- Investigate with real files, including an original iPhone HEVC video and a large 4K file, both on the real projector screen.
- On import, heavy videos (HEVC, 4K, high bitrate) are converted in the background to an easy H.264 1080p copy with a progress bar; the original is kept untouched; the copy is what gets projected.
- Bigger LibVLC caching (file-caching around 1500 ms), preload on the projector ("Ready"), start on the first frame (never a black screen), short fade.
- Only ONE decode: the operator preview shows a still frame while the projector plays.
- Measure: time from Play to the first frame, dropped frames. Report the numbers before/after.

## PHASE F5 - SONG EDITOR LIKE POWERPOINT
- "New song" window: title, language (EN/FR/SW), key, author.
- Left: slide list (add, duplicate, delete, drag to reorder), each slide labelled Verse / Chorus / Bridge. Option "repeat the chorus after each verse".
- "Paste the whole lyrics": split automatically into slides at blank lines, editable afterwards.
- Toolbar: text size, bold, italic, alignment, text colour, background (colour, theme, image), "apply to all slides". Live preview that looks exactly like the projection (same ProjectionAutoFitEngine rules).
- Project directly from the editor, even before saving.
- Saved songs go to a "Church songs" list, searchable like the other songs (same tolerant search), and editable later.
- STORAGE: in a SEPARATE user database outside the library DB (the library DB is replaced at every update), e.g. %LOCALAPPDATA%\MessageFlow\user\church_songs.db. Automatic weekly backup (keep the last 8). Add an automated test that installs an update over it and proves the songs survive.
- All operators can create and edit; DELETING a song asks for the admin PIN.
- Export a song (or all) to a .mfsong file and import it on another PC.
- Songs stay only on that church's PC; never sent anywhere.

## PHASE F6 - FINAL STABILITY
- Startup self-check: DB integrity, projector screen detected; clear message in the current language instead of a crash.
- Crash recovery: reopen where the operator was (tab, open item).
- Automatic backup of settings, favourites, history and church songs.
- F1: help page with every shortcut, in EN/FR/SW.
- Never show an update prompt while something is projected.

## PHASE F7 - REGRESSION CHECK AND TEST INSTALLER
- Run the button audit ONLY for screens touched in F1-F6, in EN, FR and SW, plus one short smoke pass of the main flow (sermon search, Bible, song, hymnal, video, Free page) per language.
- dotnet test (full), DB integrity + FTS check, rebuild the TEST installer in E:\MessageFlow Releases\1.0.13-beta\, install it once, check it opens, uninstall. Give size and SHA-256.
- Update docs\TEST_TV_1.0.13.md with checks for F1-F6 (including: create a song, update over it, song still there).
- End with "PRÊT POUR LE TEST FINAL SUR LA TÉLÉ 🏆".

## PHASE F8 (later, with Josué)
TV test, church rehearsal, release notes, he publishes, then the website branch is merged.

---

# Autonomous overnight run (Josué, 17 December 2026, verbatim)

AUTONOMOUS OVERNIGHT RUN - MessageFlow 1.0.13 FINAL. Josué is asleep and will not answer. Work alone until the end, phase by phase, following docs\PLAN_FINAL_1.0.13.md (phases F1-F7), continuing from where you are now (read docs\PROGRESS_1.0.13.md first; never redo a finished phase).

HOW TO WORK
1. Small phases. For each phase: build -> test -> fix -> commit (Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>) -> French report in docs\PROGRESS_1.0.13.md ending "PHASE Fx TERMINÉE 🏆" -> next phase.
2. TEST BUDGET (strict, to save tokens): for each phase, test the changed screens in EN, FR and SW, at most 3 runs per language. A test that passed is never rerun unless the code it covers changed afterwards. Same failure twice: try ONE different fix; if it still fails, write it in the report and move on.
3. If a feature cannot be made stable (for example part of the song editor), do NOT ship it half-done: hide it behind a disabled setting, make sure nothing visible points to it, write it in the report. A smaller stable version beats a bigger broken one.
4. Every visible button must do what its label says. No decorative or dead buttons. No English left in FR/SW.
5. Never alter sermon, Bible or song text. Keep DB integrity + FTS checks after any DB change.
6. Memory: heavy jobs as detached processes with checkpoints; start above 700 MB free, pause under 500 MB. UI automation only when the MessageFlow window is in the foreground; never type in another app.
7. Do not stop to ask me questions: take the most reasonable choice, write it in the report, continue. Only stop for something that cannot be undone.

FINAL STEP (after F7 is fully green)
a. Full dotnet test, DB integrity + FTS check, final regression smoke pass in EN, FR and SW (one pass each, 3 max): sermon search, Bible search in a book/chapter, song, hymnal, church song editor, video, Free page, Already projected, settings, PIN.
b. Set version 1.0.13 everywhere. Build the FINAL installer in E:\MessageFlow Releases\1.0.13\. Install it once, check it opens and that an update over 1.0.12 keeps settings, favourites and church songs. Record size and SHA-256.
c. Write honest release notes (EN and FR) in docs\RELEASE_NOTES_1.0.13.md: what is new, what was fixed, nothing invented.
d. Merge fix/1.0.13 into main, tag v1.0.13, push code and tag to GitHub.
e. Create the GitHub release v1.0.13 as a DRAFT (NOT published) with the release notes. Try ONCE to upload MessageFlowMediaSetup.exe to that draft as a background job; if it fails or is too slow, leave it, Josué will add it by hand. NEVER click/run publish.
f. Do NOT merge the website branch, do NOT send any email or announcement, do NOT change the update feed that existing churches read. Josué does this after his TV test.
g. Write docs\FINAL_REPORT_1.0.13.md in French: phase table, what is verified, what is NOT verified, anything hidden, installer size and SHA-256, whether the exe is on the draft, and a 10-line morning checklist for Josué (TV test then Publish).
h. Last line: "TOUT EST PRÊT — IL NE RESTE QUE TON TEST TÉLÉ ET LE CLIC SUR PUBLISH 🏆".
