# MessageFlow Media 1.0.14 (December 2026)

Free for church use. Windows 10 and 11. Works offline.

This version fixes what went wrong during the service of Sunday 20 December.

## Fixed

- **Large text for everything.** Bible verses, Brother Branham, Brother Frank, songs, hymns, church songs and free pages now follow one rule: the largest size at which the whole text fits the projector, with 3 % margins. Before, only songs did.
- **A Bible verse or a song section is always whole, on one screen.** Only a long sermon paragraph (or a long free page) is cut into pages, at the end of a sentence, and then a line is never lower than 1/14 of the screen height. A very long verse or section becomes smaller instead.
- **No cut line.** The last line of some texts could be cut at the bottom of the screen; the text is now drawn exactly as it is measured.
- **No size change in front of the congregation.** The size is final before the slide appears. **A-** and **A+** now act on the next slide only; **Auto** goes back to the rule. A+ never cuts a text that fits on one screen.
- **Bolder text**: solid white on dark, solid black on light.
- **Titles twice as large.** "John 3:16" can be read from the back. A long title takes two even lines and is never cut.
- **One layout everywhere**: title at the top centre, text centred below it, for the Bible, sermons, books, songs and free pages.
- **Settings is always visible.** It is in the top bar, next to A- / Auto / A+, whether the window is maximized or not, also on small screens at 125 % and 150 %.
- The projection window is placed correctly when the computer and the projector use different Windows scaling.
- A free page that held a picture and is switched to Video no longer tries to play the picture.
- **Finding words in a sermon is exact.** "king" no longer finds "kind" or "sing". The exact phrase hides the paragraphs where its words are only scattered, and quotation marks ask for the exact phrase only. A long word with a typing mistake is still found.
- **The words found are easy to see**: bright blue on the list and in the preview, every place of them. The card shows the part of the paragraph that holds them. Previous Match and Next Match start from the paragraph you are on.
- **The text stays readable in the right panel** on a small screen, also during a search in a sermon with the page buttons shown. No button was removed.
- Words quoted German-style (»word«) no longer stick together on one line and shrink the text.

## New in the library

- **45 Brother Frank documents in English**: 12 books and brochures ("Traditional Christianity" and "God and His Plan with Humanity" among them), 2 circular letters (October 2007, end of 2018) and 31 meetings.
- Every source file was compared with the library: `docs/LIBRARY_INVENTORY_1.0.14.md`.
- No existing Bible or song text was changed.

## Closer to the printed books

- **Paragraph numbers as printed.** In 53 sermons, our numbering differed from the printed PDF. MessageFlow now shows, searches and projects the number printed in the book. When one of our paragraphs holds two printed ones, it shows both ("264-265"). When the PDF prints the same number twice, MessageFlow offers both places, with the page and the first words.
- **Import errors corrected, checked against the PDF pages**: page headers caught inside a paragraph, words stuck together, hyphens lost at line ends, the end of a title repeated in the first paragraph. 11,021 paragraphs out of 547,988. No word was rewritten; every uncertain case was left as it was.
- **Paragraph numbers caught inside the text removed**: in 19 paragraphs, 20 printed margin numbers had been read as words. They were checked one by one on the PDF page and removed; the printed numbers are still shown for these paragraphs.
- Favourites and history stay on the same paragraphs.

## Changed

- Settings has two links to the original publisher of Brother Frank's documents (Freie Volksmission, Krefeld, and its broadcasts): https://www.freie-volksmission.de/ and https://hub.freie-volksmission.de/transmissions/. They open in the web browser. MessageFlow Media is not affiliated with or endorsed by Freie Volksmission.
- On a small screen, Settings scrolls and its bottom buttons stay visible.
- The default text size (S/M/L/XL) is gone from Settings: the text always takes the largest size that fits.

## Known limitations

- "Traditional Christianity" comes from a scan. Two readings were compared and the differences checked on the page images; a small reading error may remain.
- The circular letter of April 2009 stays hidden (damaged font in the PDF), and no complete PDF of the April 1998 letter was found.
- No Brother Frank text in Kiswahili was found in the source folders.
- Free page themes keep their own margins, wider than 3 %.
- A PDF that you import yourself keeps its words, but curly quotes and long dashes become plain ones, and a hyphen at the end of a line can be lost. The library delivered with the app is not concerned.
- Three sermons are stored twice (63-0126, FRN60-0522M, FRN65-1125); a favourite may open the identical copy.

---

# MessageFlow Media 1.0.13 (December 2026)

Free for church use. Windows 10 and 11. Works offline.

## New

- **Search inside one Bible book or chapter.** Type a reference such as `1 Samuel 2`, click "Search a phrase in 1 Samuel 2", and type the words you heard. A second box searches only there.
- **The Christian Hymnal.** 203 hymns, word for word from the printed book. Search by number, title or lyrics. The key is shown to the operator, never on the projector.
- **Church songs.** Write your own songs with verse, chorus and bridge slides and a live preview. They are kept in their own file, so updates never touch them, and you can move them to another PC.
- **Already projected.** Everything shown today gets a ✓ and the time. The list starts empty for each service (another day, 4 hours without projecting, or the "New service" button). History is never emptied.
- **Smoother videos.** Heavy phone or 4K videos get an easy copy in the background; the original file is never changed.
- **Settings and a PIN.** One language setting for menus and content. The administration opens only with a PIN you choose.
- **Safer updates and backups.** Favourites, history and church songs survive an update. A weekly backup is made. After a crash, MessageFlow reopens where you were.
- **One logo everywhere.**

## Fixed

- Songs fill the screen, and nothing is cut at the bottom, in full screen or in a window.
- No black screen on the first projection after testing the projector.
- Long sermons open in under half a second.
- *Project* works again in Favourites and History.
- Hymns 57, 67, 167, 171 and 180 now follow the printed book. A few sermon paragraphs were re-split to follow the PDF, without changing a word.
- Buttons cut at 150 % scaling, and English words left in the French and Kiswahili menus.

## Known limitations

- The keys of hymns 66 and 90 are not shown (not readable in the book).
- A heavy video projected before its easy copy is ready can stutter.

The full list, with how it was tested: [docs/RELEASE_NOTES_1.0.13.md](docs/RELEASE_NOTES_1.0.13.md).

# MessageFlow Media 1.0.12

Church operator and projection software for Windows 10 and 11. Search and project sermons, Scripture, and hymns from the operator desk, in English, French, and Kiswahili. Free for church use, not for sale. It works fully offline after installation.

## What's new

This version answers the feedback of a French-speaking church that used 1.0.11 in services.

- **The language no longer changes by itself.** The arrow keys always move to the next or previous paragraph, verse, or song section, even after you used a drop-down list. The menu language and the content language are now two separate choices; changing the menu language does not reload the library.
- **Finding a sermon is easier.** Type the title (spelling mistakes and missing accents are tolerated), the date in any form, the code, or the place. Matching titles come before text hits. The **This sermon** chip and `Ctrl+F` search inside the open sermon.
- **Smarter Bible search.** A phrase with spelling mistakes still finds the verse. Scope chips (whole Bible, Old Testament, New Testament, this book, this chapter), results grouped by chapter with the words highlighted, "Did you mean", recent searches, and `Ctrl+F` in the open chapter.
- **Free page.** Project your own text, a picture (paste it with `Ctrl+V`, drag it, or choose a file), or a video (MP4 H.264 and HEVC, MOV, WMV, vertical phone videos, large files) with play, pause, seek, volume, and repeat. Nothing reaches the projector before you press **Project**. A damaged video gives a clear message and never reaches the projector: the screen keeps what it showed before.
- **Backgrounds and themes.** Black, White, or a theme from the Live panel, remembered for the next service. 23 built-in themes: colours, soft gradients, biblical line drawings that never sit behind the words, and your own pictures. The text colour always stays readable (contrast checked).
- **Black and logo screens.** Press `B` for a black screen and `L` for the church logo, anywhere except while you type.
- **Faster.** Search results appear in under a second on the operator screen; long sermons (up to 911 paragraphs) open quickly.
- **No blocking error windows during a service.** A problem is written in the status line and in the log.
- **French interface:** the "Sermons" tab is now "Prédications". About 190 texts that were still in English are translated into French and Kiswahili.
- **Search results speak the menu language:** document type, Brother Branham or Brother Frank, number of matches.

The library is the same as in 1.0.11; not a word of the sermons, Bible, or songs was changed.

## What is in the library

| | English | French | Kiswahili |
|---|---|---|---|
| Brother Branham sermons | 1,206 | 416 | 622 |
| Brother Frank documents | 148 | 700 | none |
| Bible | KJV | LSG | SWHULB |
| Songs | 357 | 499 | 281 |

537,459 sermon paragraphs in all.

## Verified before release

- 249 automated tests pass.
- Projection checks with a black background and with a white background: for each, 17,640 layout configurations and 23,722 real-window page checks on the longest sermon paragraphs of each language, the longest verses of each Bible, and all English song sections: 0 overflows, 0 cut words, 0 unreadable text, 0 text changes.
- The real application driven by an automated operator on the final code, 10 randomized runs per language: English 10/10, French 10/10, Kiswahili 9/10, with 0 crashes, 0 language changes that were not asked for, and 0 lost projections. The Kiswahili run that failed lost the keyboard to another program open on the test PC (a test-bench problem, not an app problem). On the previous build: 10/10 in each language and 15 minutes of continuous navigation in French with 0 failures.
- A full acceptance pass in each language (English 34/35, French 34/35, Kiswahili 33/33): Brother Branham and Brother Frank (search with a spelling mistake, by date and by code, open, `Ctrl+F` in the sermon, project, 30 arrow presses without a language change), Bible (scope chips, phrases with mistakes, `Ctrl+F`, next and previous verse), songs, Black/White/theme backgrounds, free page (text, pasted picture, seven test videos and one damaged video), `B` and `L`, favorites, history, close and reopen. In English the `L` key went to another program that had taken the keyboard (test bench); in French the length of one vertical phone video did not appear in the preview once, while the same video passed in the four other passes (not explained, see known limitations).
- The reference library was not modified (SHA-256 `7F3307C81FF84814EECAE78E19DE08D7F0A57AE8DB6140AACB0AD21D30544676`). The database in the installer passes the SQLite integrity check and the full-text index check, and so does the installed database.
- Clean install tested on Windows 11: version 1.0.12 in a new folder, no favorites or history, database integrity and full-text index checks ok, no error in the log; the app opened in 1.8 seconds, and one search, opening a sermon and projecting it with 30 arrow presses worked in English, French, and Kiswahili.

## Known limitations

- Searching by sermon code or by Brother Frank text can take 1.5 to 2.5 seconds on a modest PC; the first search after starting can take up to about 2 seconds.
- Rarely, a pasted video may not show its length in the preview and then cannot be projected (seen once in an acceptance pass; the same video passed in five other passes, including a check of that exact step, and the app logged no error).
- **Videos Windows cannot play.** MP4 (H.264) always works and is recommended. HEVC videos (often from an iPhone or a recent phone) need "HEVC Video Extensions" from the Microsoft Store; MKV and WebM may not play. When a video cannot be played, the app says so in your language and the projector keeps what it showed. Convert the video to MP4 (H.264), or install HEVC Video Extensions, then paste it again. Try every video on the free page before the service.
- Import and advanced library windows remain in English.
- Two pairs of French Brother Branham sermons have identical text because the same sermon exists twice in the library (for example "L'adoption").
- Some Brother Frank circular letters with side boxes or tables can still have jumbled paragraphs.
- Tested with one screen (the projection in a window) and the automated operator; a second display was not connected during these tests.

## Download and install

Open the [v1.0.12 release](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.12), download `MessageFlowMediaSetup.exe` (709,158,334 bytes, about 676 MB) and run it. No administrator permission is needed. If Windows says it protected your PC, choose **More info**, then **Run anyway**. Keep at least 3 GB free: the installed app and library take about 2 GB.

SHA-256: `A933A88D18BFA9712A9F5205070242244825A593D60D60FE725EE0891B999844`

---

# MessageFlow Media 1.0.11

Church operator and projection software for Windows 10 and 11. Search and project sermons, Scripture, and hymns from the operator desk, in English, French, and Kiswahili. Free for church use, not for sale. It works fully offline after installation.

## What's new
- **New Brother Frank broadcast transcriptions: 798 documents.** 66 in English and 732 in French (560 broadcasts and 172 monthly meetings). Search, open and project them like any other sermon.
- **A real French library for Brother Frank.** French sermons now number 1,116 (384 before) and English 1,354 (1,288 before). French documents only appear when French is selected and never mix into English search.
- **Brother Branham sermons that are broadcast again** (3 in English, 32 in French) are kept with the Brother Branham library, apart from Brother Frank's own words.
- **The text is exactly the source text.** Not a word or a character was changed, and the paragraph numbers printed in the documents are kept.
- **French typography is respected on screen.** A line never breaks between a word and the `: ; ! ? »` that follows it, or after `«`, on the operator screen and on the projector. The stored text is not touched.
- **Import fix.** The line ending of the source files (a trailing carriage return) is not stored in the paragraphs.

## What is in the library

| | English | French | Kiswahili |
|---|---|---|---|
| Brother Branham sermons | 1,206 | 416 | 622 |
| Brother Frank documents | 148 | 700 | none |
| Bible | KJV | LSG | SWHULB |
| Songs | 357 | 499 | 281 |

## Verified before release

- 67 automated tests pass, including checks on counts per language and source, no duplicate document, no empty paragraph, no replacement character, continuous paragraph numbers, no untitled document, no trailing whitespace, and the French typography rules.
- All 80,608 paragraphs of the new documents, at 1280x720 and 1920x1080: 161,216 layout configurations and 212,310 real-window page checks, 0 overflows, 0 cut words, 0 text changes, 0 French spacing problems.
- 20 paragraphs picked at random (10 English, 10 French) were identical to the source PDF text before the line-ending fix; after it, every paragraph was compared with its earlier text and differs only by trailing whitespace.
- The database in the installer passes the SQLite integrity check and the full-text index check, and so does the installed database.
- Clean install tested on Windows 11 in English, French, and Kiswahili: sermons of Brother Branham and Brother Frank (open, project, next and previous paragraph), Bible (reference, chapter, keyword, next and previous verse), songs (title and lyrics search, next and previous section).

## Known limitations

- Two pairs of French Brother Branham sermons have identical text because the same sermon exists twice in the library (for example "L'adoption").
- Paragraph 1 of "Why Are People So Tossed About" (56-0101) begins with a glued heading: "S O TOSSED A BOUT?...".
- The screen can pause for a moment when you search by sermon code (about 2 seconds) or open the longest sermon, which has 852 paragraphs (about 3.5 seconds).
- Some Brother Frank circular letters with side boxes or tables can still have jumbled paragraphs.

## Download and install

Open the [v1.0.11 release](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.11), download `MessageFlowMediaSetup.exe` (731,196,615 bytes, about 697 MB) and run it. No administrator permission is needed. If Windows says it protected your PC, choose **More info**, then **Run anyway**. Keep at least 3 GB free: the installed app and library take about 2 GB.

SHA-256: `623A5A7D4D61C61BC69731818E1C88D2A88620DC2CFC4635FCF6F1B3186FB254`

---

# MessageFlow Media 1.0.10

Church operator and projection software for Windows. Search and project sermons, Scripture, and hymns from the operator desk. Free for church use.

## What's new
- **Bible search is smoother while you type.** Results appear once you pause, and replace the list in a single step.
- **The Bible list goes to the verse you asked for.** If you asked for a chapter or a book, it opens at the top of it.
- **Auto fit centres sermon and Bible text horizontally** on the projector. The words, pages and text size stay the same.
- **Checked before release:** 40 automated tests pass, and projection checks on songs, the longest sermon paragraphs, the longest Bible verses and all Brother Frank paragraphs found 0 overflows, 0 cut words and 0 text changes.

## Verified before release

- 40 automated tests pass.
- Songs: 129,168 layout configurations, 32,293 real-window page checks, 0 failures (612 s).
- Sermons, Bible and Brother Frank, at 1280x720 and 1920x1080: 73,296 layout configurations, 103,229 real-window page checks, 0 failures (2,354 s).
- Clean install tested on Windows 11: version 1.0.10, no favorites or history, database integrity ok.

## Download

Installer: [GitHub release v1.0.10](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.10), `MessageFlowMediaSetup.exe` (547,653,029 bytes, about 522 MB).

SHA-256: `B2F9A2E1FA50F1B0234A5E8532567AEFA5FE8F34CDFF04F71B412C2C87F2BB51`

---

# MessageFlow Media 1.0.9

Church operator and projection software for Windows. Search and project sermons, Scripture, and hymns from the operator desk. Free for church use.

## Highlights

- **Paragraph numbers match the books.** Sermon paragraphs now follow the numbers printed in the books in English, French, and Kiswahili, so "paragraph 36" in the app is paragraph 36 in the book.
- **Cleaner sermon text.** Page headings that had slipped into paragraphs ("THE SPOKEN WORD", "LILE NENO LILILONENWA", "LA PAROLE PARLÉE", the sermon title with a page number) are gone, and words that had run together ("I'mI'm", "Sothen", "fi rst") read as in the book.
- **Songs word for word.** English and Kiswahili songs match their PowerPoint slides, spaces included, and the French hymns match the hymn book.
- **Projector plugged in or out during the service.** If the projector or TV is connected or disconnected while you project, MessageFlow moves the projection to the right screen by itself and keeps your controls on the computer screen.
- **Bible.** Galatians 6:18 and Ephesians 6:24 (KJV) have their final "Amen." back.

## Also fixed

- Importing a PDF no longer loses a dash at the end of a line.
- The projection display selector and the backup buttons in Admin tools have tooltips, and the display names are in Kiswahili too.

## Verified before release

- Every sermon and publication (2,294 PDFs), song (1,137), and Bible verse (93,373) was compared with its original source file. Details: [docs/SOURCE_ACCURACY_AUDIT.md](docs/SOURCE_ACCURACY_AUDIT.md).
- Projection checked at 1280x720, 1920x1080, and 4K: the 100 longest sermon paragraphs of each language, the 100 longest verses of each Bible, every song section, and the longest Brother Frank paragraphs. 95,641 checks, 0 overflows, 0 cut words, 0 text changes.

## Download

Installer: [GitHub release v1.0.9](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.9), `MessageFlowMediaSetup.exe` (547,649,563 bytes, about 522 MB).

SHA-256: `AFD70ED86A177D795C964E71AC743B73AEC0C2745D5F0D80D2A6C999FBDBBC91`

---

# MessageFlow Media 1.0.8

Church operator and projection software for Windows. Search and project sermons, Scripture, and hymns from the operator desk. Free for church use.

1.0.6 and 1.0.7 were never published; 1.0.8 is the first public release after 1.0.5 and includes their changes.

## Highlights

- **Fast, reliable startup.** Two names for the same Brother Frank library made every launch rebuild the whole search index, which locked the database for 40 seconds to several minutes and made clicks fail silently. A normal launch now does no rebuild: the main window opens in about 1–2.5 seconds and search is ready in 2–4 seconds. The window stays behind the splash until startup has truly finished, and a language switch either completes or returns fully to the previous language, never a mix.
- **Every projected screen fits on its own.** Each new song section, verse, paragraph, and continuation page starts at its own best fit, so an A- on one section no longer shrinks the next one. A+ stops at the largest size that fits, A- stops at the smallest readable size, each press is 5%, and Auto returns to the best fit. A word is never cut in two or half-hidden, and text that cannot fit at a readable size is split into "1 of 2", "2 of 2" screens with the exact original words.
- **Song lines no longer run together.** Songs whose PowerPoint slides break lines with Shift+Enter were imported as one long line, which is how a Kiswahili hymn reached the projector with all its phrases stuck together. 648 song sections (496 Kiswahili, 152 English) have their original line breaks back. Only whitespace changed, and all 4,572 PowerPoint song sections were checked against their source slides.
- **Light theme.** Contrast is at least 4.5:1 for every text and background pair, and 7:1 or more on the projector. The dark theme is unchanged.
- **Only real library text is ever projected.** A saved favorite or history item that is no longer in the library is never replaced by another paragraph, and empty text is never sent to the projector; the status bar explains what happened instead. A fresh install opens in English with no favorites or history from anyone else's computer.

## Also fixed

- Bible verses and song slides no longer raise an error in the projection window.
- On small high-DPI projectors (for example 1280x720 at 150%) the projection window always matches the screen and keeps its bottom lines.
- Songs show only their own slide text on the projector, with no extra generated title.
- Faster switching between very long paragraphs, and an instant return to recently projected items.
- The installer suggests `MessageFlowMedia` on the local data drive with the most free space instead of Documents, and warns when a OneDrive folder is chosen. Settings and logs stay inside the install folder.
- An unexpected error shows one short message on the operator screen and is logged; the app and the projection keep running.
- Every control has a tooltip in English, French, and Kiswahili, with its keyboard shortcut.

## Verified before release

- Projection checked at 1280x720, 1920x1080, and 4K: the 100 longest sermon paragraphs, Brother Frank paragraphs, and Bible verses, plus every English, Kiswahili, and French song section. 85,300 checks, 0 overflows, 0 cut words, 0 text changes.
- Clean install tested on Windows 11.

## Download

Installer: [GitHub release v1.0.8](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.8), `MessageFlowMediaSetup.exe` (615,471,332 bytes, about 587 MB).

SHA-256: `163B4141CBDC7AB1166D601562575CEA1165C06B1AA288B4A191154A1861B395`

---

# MessageFlow Media 1.0.7

Church operator and projection software for Windows. Search and project sermons, Scripture, and hymns from the operator desk. Free for church use.

## Highlights in 1.0.7

- **Zero-Overflow Projection Auto-Fit:** Every projected item (sermon paragraphs, Bible verses, song sections, and Brother Frank publications) automatically fits the projection stage with safe margins and zero cut-off text across 720p, 1366x768, 1080p, and 4K displays at 100%, 125%, 150%, and 200% DPI. Operator A+ scaling is strictly clamped to the screen fit limit to prevent accidental overflow.
- **Intelligent Sentence-Boundary Pagination:** Long paragraphs split into continuation screens ("1 of 2", "2 of 2") preserving 100% of the original text. Continuation screens navigate smoothly with Left/Right arrow keys before moving to the adjacent paragraph.
- **Professional Light Theme Redesign:** Brand new, clean light theme (#F5F7FA background, #FFFFFF cards, #111827 primary text, #2563EB accent, #1E3A8A reference emphasis) with contrast exceeding 7:1 on projection and 4.5:1 across the application. Dark mode remains completely identical.
- **Strict Content Authenticity:** All projection pathways audited to ensure only real, bundled library text is displayed. In case of load errors, error notices appear only on the operator desk while projection remains clean.
- **Strict Bible Translation Isolation:** Selecting an interface language (English, French, Kiswahili) strictly binds the Bible chapter and verse view to its native translation (KJV, Louis Segond 1910, SWHULB).

## Download

Installer: [GitHub release v1.0.7](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.7)

---

# MessageFlow Media 1.0.6

Church operator and projection software for Windows. Search and project sermons, Scripture, and hymns from the operator desk. Free for church use.

## Highlights in 1.0.6

- **Fast & Responsive Startup:** The main window now opens in under 2 seconds (previously up to 10-15 seconds on cold launch). Heavy database verification runs non-blockingly in the background with zero "Not Responding" freezing. Search is instantly responsive once warm cache is loaded.
- **Universal Projection Auto-Fit:** All projected content (Sermons, Bible, and Songs) now automatically fits the projection stage with safe margins and zero text clipping across 720p, 1080p, and 4K screens. Long sermon paragraphs paginate cleanly at natural sentence boundaries.
- **Precision Text Size Controls (A- / Auto / A+):** Font size adjustments now scale smoothly in 5% increments, and clicking "Auto" instantly resets projection to the mathematically optimal auto-fit size.
- **Window Placement Memory:** The operator window remembers its exact position, size, and maximized state across restarts.
- **Native PerMonitorV2 High DPI Awareness:** Crisp fonts on multi-monitor systems with differing display scaling.

## Download

Installer: [GitHub release v1.0.6](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.6)

---

# MessageFlow Media 1.0.5

Church operator and projection software for Windows. Search and project sermons, Scripture, and hymns from the operator desk. Free for church use.

## Library in this build

- **Sermons:** 1,288 English (1,203 Brother Branham and 85 Brother Frank Publications), 384 French, 622 Swahili
- **Bibles:** KJV, Louis Segond (LSG), SWHULB
- **Songs:** 357 English, 499 French hymns (verse then chorus after each couplet), and 281 Swahili hymns

Every interface language has its matching sermons, Bible, and songbook.

## Fixes

- The Brother Frank library is repaired. It was split across duplicate and test content sources, two circular letters were missing, and selecting Brother Frank sometimes returned no search results. It is now one complete library of 85 documents, which raises the English sermon count from 1,208 to 1,288
- Previous and Next Paragraph navigation now works for Brother Frank documents; the Bible and Brother Branham sermons already had it
- Bible projection text no longer runs off the screen on some verses
- Switching between sermon library filters with no search text no longer takes several seconds
- Removed a duplicate Source and Year filter control that appeared in two places in the interface and could show two different states at once

## Desktop app

- Optional light theme (white and blue); dark remains the default
- Language switch for English, French, and Kiswahili
- Favorites, history, Bible lookup, and dual-screen projection
- Shortcuts: Ctrl+F search, Ctrl+P project, arrow keys to move

## Download

Installer: [GitHub release v1.0.5](https://github.com/josuekb09/messageflow-media/releases/tag/v1.0.5)

The installer is too large for the git tree. Attach only `MessageFlowMediaSetup.exe` to the GitHub Release; the website Download button uses that release asset.
