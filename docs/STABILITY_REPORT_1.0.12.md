# MessageFlow 1.0.12: stability report

Branch `feature/1.0.12`. Nothing released, published, pushed to `main` or put on the website.
All builds, logs and test files are on `E:\Cache\mf\` (C: had 367 MB free). Heavy jobs ran one
at a time outside the IDE, after a check of available memory.

Reference library `database\messageflow.db`: SHA-256 `7F3307C8…30544676`; checked unchanged at
each step (see the "Library" section). UI tests ran on a copy in `E:\Cache\mf\uiapp\database\`.

<!-- RESULTS -->

## Bug 1: "while I navigate, the language changes by itself"

- **Reproduced.** `OperatorKeyboardTests.Reproduction_with_the_1_0_11_rule_the_arrow_keys_change_the_language`
  presses the down arrow twice on the language drop-down with the 1.0.11 rule: English →
  Français → Kiswahili, and no paragraph moves. This is exactly the report.
- **Cause.** After a choice in the top bar, the language drop-down (and the "Medium" size drop-down)
  kept the keyboard. `MainWindow.ShouldIgnoreParagraphNavigationKeys()` then left every arrow to
  "the control", and a closed WPF drop-down uses arrows (and typed letters: "s" = Kiswahili) to
  select the next item. Changing the language also reloaded the library, which closed the open
  sermon and emptied the lists: that is also "it disappears while I work".
  The same trap existed for the source pills, the chips, the tabs, the "Light theme" box, the
  Bible translation, Year and free-page size drop-downs.
- **Fix.**
  - `OperatorKeyboard` (one rule for the whole main window): Right/Down/Page Down/Space = next,
    Left/Up/Page Up = previous, from anywhere, except while typing in a box, inside an open
    drop-down, or Up/Down inside a list. A control that would react to the key (drop-down, pill,
    tab, check box, button) never receives it. Letters, Home and End on a closed drop-down are
    dropped.
  - `ComboBoxFocus` (set on every drop-down by the app style): when a drop-down closes, the keyboard
    goes back to the content; the mouse wheel over a closed drop-down no longer changes it.
  - Menu language and content language are now two separate choices ("Menus" / "Contenu"),
    saved in `settings\ui-language.txt` and `settings\content-language.txt`. Changing the menu
    language only rewrites the labels: the open sermon, the lists and the projection stay.
    An existing install starts with its content in the language its menus already used.
  - Every language change is written to `logs\app-startup.log` ("... changed ... by the operator").
- **Tests.** `OperatorKeyboardTests` (10 tests, real WPF controls): 100 navigation keys on the
  language and size drop-downs move the text 100 times and change nothing; S/F/E/Home/End never
  pick another item; pills, tabs, check box unchanged; search box and open drop-down keep their keys.

## Bug 2: "I don't know how to make the projection background white"

- **Cause.** The setting existed only in Admin → "Backgrounds and themes…", with a check box
  "Also use this theme for sermons, Bible and songs". Nothing in the Live panel.
- **Fix.** Live panel, under the navigation buttons: **Fond: Noir · Blanc · Thème…**, one click,
  with the current choice written below ("Fond de projection : Blanc (gardé la prochaine fois)").
  It uses the same saved setting (`settings\projection-theme.json`), so it is kept between sessions.
  Only background and text colour change; text size and fit stay the same.

## Bug 3: "finding a sermon (Brother Branham or Brother Frank) is hard"

- **Cause.** The sermon box searched paragraph text (full-text index) and exact metadata. A title
  typed with a slip, without accents or apostrophes, a date written another way ("28 novembre
  1965"), or a place found nothing or was buried under thousands of paragraph hits.
- **Fix.** `SermonFinder` + `SermonCatalog`: the metadata of the ~3,100 documents (title, code, date,
  place, language, author) is read once (read only) and searched in memory:
  - title words in any order, accents and ’ ' « » ignored, one or two wrong letters tolerated,
    plural/singular, start of a word; place names (Frère Frank);
  - dates: `1965-11-28`, `28/11/1965`, `28.11.1965`, `28 novembre 1965`, `November 28, 1965`,
    `28 Novemba 1965`, Branham's `65-1128`; codes `65-1128M`, `FRN65-1128M`, `651128`;
  - a year narrows (`jezebel 1961`), "branham"/"frank" in the query narrows the author.
  Documents found this way are listed first, then the paragraphs containing the words.
  Chips: **Toutes les sources · Frère Branham · Frère Frank · Cette prédication**; Ctrl+F in the
  Sermons tab = search in this sermon (highlighted paragraphs, Enter / Shift+Enter), like the Bible.
  **Toutes les langues** box: off by default, so a French search returns French content only.
- **Tests.** `SermonFinderTests`: 18 title cases (typos, accents, apostrophes, « », Swahili), 6
  codes, 7 date forms, French/Swahili month names, place + year, language isolation, author scope,
  nonsense; and 13 real queries on the real library (each expected sermon in the top 3).

## Bug 4: "it disappears while I work" / "video refused"

- **Cause.** (a) The language trap above reloaded the library and closed the open sermon.
  (b) Any unexpected error opened a blocking English dialog in front of the window. (c) A video
  Windows cannot decode left the projector on an empty screen.
- **Fix.** (a) see bug 1. (b) Every error is still caught and logged in `logs\app-startup.log`
  (UI thread, background tasks, app domain); once the window is up it is told in the status line,
  in the operator's language, and nothing blocks or closes. (c) A video that fails on the
  projector sends the projector back to the previous content and says so; in the editor the
  message explains to use an MP4 (H.264) file.

## Language harmony EN / FR / SW
<!-- LANG -->
