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
