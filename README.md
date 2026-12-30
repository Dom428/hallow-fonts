# Hallow Fonts

A better font manager for Windows 11, and part of the Hallow family. It lists every installed font as families with their styles, in a fast grid of live previews. You can compare fonts, install them just for you with no admin, and clean out duplicates.

## What's new in 1.7

- **A new look: neutral black or clean white, with rounder corners.** The pages are icons in a slim bar on the left (hover for the
  name and the count): All fonts, Favourites, Recent, Duplicates, Compare, Preview, Sets and Collections, with **History** and
  **Settings** at the bottom. Compare and the sets that are on show their number on the icon. The lilac stays for the main action,
  the sliders and what you picked.
- Fixed: the words of "Copy the code" under a character sat at different heights.
- Same everything else: every page, shortcut (Ctrl+1 ... Ctrl+8, Ctrl+F, Ctrl+Z), setting and pipe command is unchanged.

## What's new in 1.6

- **OpenType features on a family's page.** A new card lists what the chosen style has (the feature lists of its `GSUB` and `GPOS`
  tables) in plain words: Small caps, Old-style numbers, Fractions, Decorative ligatures, and stylistic sets with their own names when
  the font gives them. Each one Windows' text drawing (WPF's `Typography`) supports is a **switch** that changes the live preview next
  to it; ones that can't be combined take turns, and **Reset** goes back to the font's defaults. The rest are listed and it says so:
  those that can't be shown here (character variants, for example), and those used automatically where the text needs them.
- **Glyph names in the character map.** The selected character shows its glyph's name in the font and its number (`Aacute`, no. 3), and
  the search finds glyph names too (`Aacute`, `uni20B4`, or how they start). Names come from the `post` table (formats 1 and 2) or a
  PostScript font's `CFF` charset. Many fonts, most of Windows' own among them, leave the names out - then only the number is shown.
- **The licence in short.** The family page says when a font names the SIL Open Font License or the Apache License and what that
  generally means; for anything else it says to ask the maker. It's a pointer, not legal advice: a font that says "not under the OFL",
  names two licences or adds conditions is never called open.
- **Made for / Code pages:** the scripts and code pages the font's OS/2 table says it was made for, next to the scripts it really has
  characters for.
- All of this is read when a family's page is opened, never for the grid. Font files aren't trusted: every offset and count is checked
  and there's a limit on everything. A damaged character map that repeats its ranges can no longer hang the page.

## What's new in 1.5

- **Character map: jump to a Unicode block.** A picker next to the search lists only the blocks the chosen style has characters in,
  with how many are in each ("Greek and Coptic (73)"). Choosing one shows just that block; **All blocks** goes back. The search works
  inside the chosen block, and when the only matches are in other blocks it says so and offers **Search all blocks**. Another style of
  the family keeps the block if it has it. The block list is Unicode 17.0's.
- **Duplicates: identical files.** Files of the same size are read and compared by SHA-256, so exact copies are found whatever they're
  called - including fonts with no name of their own and `.fon` files, which the family and style can't match. It runs in the background
  when the Duplicates page is opened and can be stopped; what was found by then stays. Two copies of a `.ttc` are one group.
- **Duplicates: the same PostScript name in different families** (a renamed font, for example). Apps and PDFs that look a font up by
  that name can pick the wrong one. For information only: nothing is suggested for removal.
- **Every duplicate group says why it's listed:** identical files, the same family and style in different files (and which of those are
  identical), or the same PostScript name. **Remove extra copies** (was "Remove older copies") works as before: Windows' own fonts are
  refused, it asks first, and History can undo it. Bitmap `.fon` copies are shown but never offered, as Undo couldn't put one back.
- A font registered with an unusual spelling of its path (`C:/Windows/...`) is no longer listed as its own duplicate.
- Switches, tabs and option buttons work for screen readers and other accessibility tools.

## What's new in 1.4

- **Activation sets.** A new **Sets** tab: a set is a named list of font files that aren't installed (a client's brand kit, the
  fonts for one project). Make one with **New set...** and **Add files...** / **Add folder...**, or from Preview with
  **Save as set...** (the ticked files, or every readable one). Switch a set **on** and its fonts are loaded for this Windows session
  with `AddFontResourceEx` - not `FR_PRIVATE`, so every app can use them - and **off** again to unload them. Nothing is copied, no
  registry value is written and the files stay where they are; Windows forgets them when you sign out or restart, and Hallow Fonts
  notices (it remembers the session) and shows those sets as off again, with a note. Each file says what it is: **Ready**, **On**,
  **Installed** (left as it is - a second copy would clash), **WOFF** (Windows can't load one for a session - install it instead),
  **Missing** or **Can't read**. A file two sets share is loaded once and stays loaded while either is on. Settings can switch every
  set off when Hallow Fonts closes (off by default). Collections of installed fonts don't need switching on - they're installed.
- **History and Undo.** The clock at the top (or **Ctrl+Z** for the newest change) lists every install and removal Hallow Fonts made:
  what, when, which files. **Undo** an install and it's removed again through the usual confirm box (files to the Recycle Bin). Undo
  a removal and the usual install dialog puts it back - from a **copy Hallow Fonts keeps** in `%LOCALAPPDATA%\HallowFonts\history\`
  before it removes anything (the file itself still goes to the Recycle Bin), so it works even after the Recycle Bin is emptied. A
  removed system font comes back for you only (no admin), and says so. An undo is itself in the history. The newest 50 changes are
  kept; **Clear history...** empties the list and the kept copies, never the Recycle Bin.
- **Size waterfall** on every family's page: your sample text in the chosen style at 8, 9, 10, 11, 12, 14, 16, 18, 21, 24, 28, 32,
  36, 42, 48, 60, 72 and 96 pt.
- **Compare, better.** Side by side, every section (sample, bold, italic, alphabet, figures, details) is now on the same row for every
  font, so they line up even when one has no bold. Pick the **style** each font shows. A **Lines** view puts the fonts one under the
  other, a line each, at the same size. Add fonts from the Compare page itself (type part of a name; favourites are offered).
- **Categories from the font's own data.** Serif, sans serif, monospaced, script, display and symbols now come first from the font:
  PANOSE, the OS/2 family class and the fixed-pitch flag; a well-known family name is only used when the font carries none (an
  explicit "Sans" / "Serif" in the name still wins). The family page says where it came from ("Sans serif - from PANOSE: sans serif
  style"), the filter chips show how many families each would show (following the search), and there's an **Other** chip when any
  font has no category.
- **Shortcuts:** Ctrl+1 ... Ctrl+8 open All fonts, Favourites, Recent, Duplicates, Compare, Preview, Sets and History; Ctrl+Z undoes
  the newest change (asking first); Ctrl+F, F5 and Esc as before.
- `--cmd open sets` / `open history`, both in the Hub menu; `status.json` adds `sets`, `setsOn` and `historyEntries` (counts only).

## What's new in 1.3

- **Preview fonts that aren't installed.** A new **Preview** tab: **Preview a folder...** lists every `.ttf`, `.otf`, `.ttc`,
  `.otc` and `.woff` file in a folder and its sub-folders (hidden folders and links are skipped, up to 2,000 files), each in its own
  font with your sample text and size, and says what it is: **Not installed**, **Newer than yours**, **Installed**, **Repeated**, or
  **Can't read** with the reason (a damaged file, a `.woff2`). **Add files...** adds more. Tick the ones you want and
  **Install N ticked...** opens the usual install dialog for just those - the same per-user steps, shown first, nothing until
  **Install for me**. The list updates after an install.
- **Drop to preview.** Fonts or folders dropped on the Preview page are previewed, never installed. Switch on **Drop to preview**
  (a pill on the Preview page, or Settings > Installing and removing) and drops anywhere in Hallow Fonts go to Preview instead of the
  install dialog.
- **Previewing never installs or registers a font.** No copy into a Fonts folder, no registry value, no `AddFontResource`, no
  `WM_FONTCHANGE`. The files are only read: their tables by Hallow Fonts' own reader (opened, read, closed), and their glyphs by WPF
  from a **private copy** in `%LOCALAPPDATA%\HallowFonts\preview-cache` (WPF keeps a font file it has drawn open until the app quits,
  so drawing from a copy leaves the original free to move, rename or delete while it's previewed). The cache is emptied the next time
  Hallow Fonts starts. The install dialog's previews of files you open or drop use the same copies now.
- **Specimen sheet as a PDF.** **Specimen PDF...** on a family's page saves a specimen: the name and details, the sample text big,
  letters and figures, a size waterfall (8-72 pt), running text at 9, 11 and 14 pt, every style, a variable font's named styles
  (drawn from its outlines), and its characters (the first 1,200). A4, or US Letter where Windows' region isn't metric.
  **How:** .NET Framework 4.8 has no PDF writer and Hallow Fonts adds no libraries, so the pages are laid out with WPF, rendered at
  150 dpi, and Hallow Fonts writes a small PDF 1.4 itself with one Flate-compressed image per page (`Specimen.cs`). No font is
  embedded, so the text isn't selectable, but the file opens and prints in any PDF viewer. This was picked over printing through
  `PrintDialog` because it needs no printer driver, works the same on every PC and can be checked by the tests; to get paper, print
  the PDF. Hallow Fonts itself has no printing code.
- `--cmd open preview` opens the Preview tab; `status.json` adds `previewing` (how many files, never their names).

## What's new in 1.2.1

- **Fixed: a crash on quit.** Closing the window called Quit while WPF was still closing it, and Quit closed the window again ("Cannot ... Close ... while a Window is closing"). Quit now runs right after the close; a test closes the window the way the X does.

## What's new in 1.2

- **Variable fonts: axis sliders.** A variable family's page has a **Variable axes** card: a slider for every axis in the font's
  `fvar` table (weight, width, slant, italic, optical size, grade or the font's own, with their names from the font), a live
  preview of your sample text at those values, **Reset**, and the font's **named styles** as pills - click one to jump to it; the
  line under the preview says which named style you're on, or "Between named styles". WPF can only draw a variable font's named
  styles, so the preview is drawn by Hallow Fonts itself from the font's outlines (`VarFont.cs`: `glyf` / `loca`, `gvar` deltas with
  shared and private points, intermediate regions and IUP, `avar`, and the advance widths from `gvar`'s phantom points). It's a
  letter preview (no kerning). CFF2 (PostScript-outline) variable fonts list their axes and named styles, but in-between values
  aren't drawn.
- **Search the character map.** Type the character itself, its code (`U+20AC`, `20ac`, `0x20AC`, or the decimal Alt code
  `8364`), the start of a code for a block (`U+20A`), or words of its name (`euro`, `e acute`). Names come from Windows' own
  Unicode name list (`getuname.dll`, the one Character Map uses) and are shown under the selected character too.
- **WOFF web fonts.** `.woff` files can be installed (drop them, Install fonts..., or open one): each table is unpacked with
  .NET's own `DeflateStream` and the `.ttf` / `.otf` inside is what's installed (the steps say "Unpack ... as ...ttf"); not yet
  installed `.woff` files preview from an unpacked copy in a local cache. **WOFF2 isn't supported:** it's compressed with Brotli,
  which .NET Framework 4.8 doesn't include, and Hallow Fonts adds no libraries - a `.woff2` is listed as skipped with that reason.
- The update notice and install question show a patch release's full number (v1.2.1).

## What's new in 1.1

- A cleaner, calmer look matching Hallow Hub: text tabs along the top instead of the sidebar (collections in a Collections menu with
  New / Rename / Delete, Settings behind the gear), borderless cards, quiet filter pills, ghost buttons with one accent action per
  page, and a slim status bar. Same features, settings, pipe commands and status.json.

## Features

- **Every installed font.** System-wide fonts (`C:\Windows\Fonts` and `HKLM\...\Fonts`) and per-user fonts (`%LOCALAPPDATA%\Microsoft\Windows\Fonts` and `HKCU\...\Fonts`). Files in those folders that aren't registered are listed too. Legacy bitmap `.fon` fonts are hidden unless you switch them on in Settings.
- **Families and styles.** Faces are grouped by their typographic family (name IDs 16/17, falling back to 1/2). For example, "Segoe UI Semibold" sits under Segoe UI. Styles are ordered by width, then weight, then upright before italic.
- **Fast grid of live previews.** Each card is drawn in its own font, with your own sample text and a 12–96 px size slider. The grid is virtualized (a recycling `VirtualizingStackPanel` of rows), so hundreds of families scroll smoothly.
- **Search and filters.**
  - Search by name, style, designer or maker.
  - Filter by serif, sans serif, monospaced, script, display, symbols or other, with a count on each. The category comes from the font's own data first (PANOSE, the OS/2 family class, `post.isFixedPitch`), then its name; the family page says which (1.4).
  - Also filter by variable fonts, per-user or system, and recently installed (the last 30 days; Windows' own fonts don't count).
- **A page per family:**
  - Every style with a preview.
  - A character map of every character the face has (from its `cmap`). Click a character to see it large and copy it or its `U+` code; search it - glyph names too (1.6) - or jump to a Unicode block (1.5).
  - Its OpenType features, with switches and a live preview (1.6).
  - Metadata: full name, designer, maker, version, licence (in short, too) and licence link, embedding rights (OS/2 `fsType`), format, glyph count, variable axes and named styles, supported scripts, per-user or system, date added, file and size.
- **Compare** 2–4 families in your own text: side by side with the sections lined up (a style picked per font), or one line per font (1.4).
- **Install** `.ttf`, `.otf`, `.ttc` and `.otc` files just for you, with no admin. You can drop files on the window or the dialog, use **Install fonts...**, or open a font file with `HallowFonts.exe <file>` or `--cmd open <file>`. The dialog shows each file in its own font and says whether it's new, an update of your older copy, already installed (same or newer version), a duplicate in the list, or not a font. The exact steps are shown before anything happens. Installing:
  1. copies the file to `%LOCALAPPDATA%\Microsoft\Windows\Fonts`, as `name_2.ttf` if that name is taken;
  2. adds `HKCU\Software\Microsoft\Windows NT\CurrentVersion\Fonts` with `"<Full name> (TrueType|OpenType)" = <full path>`;
  3. calls `AddFontResource`;
  4. sends one `WM_FONTCHANGE` at the end.
- **Uninstall.** A per-user font is unloaded (`RemoveFontResource`), its HKCU value is deleted, its file goes to the Recycle Bin, and `WM_FONTCHANGE` is sent.
  - A **system** font is removed only after you click **Remove with admin...**. Hallow Fonts then starts again with Windows' admin prompt (`--admin-helper <plan> <sha256>`). That helper runs only the explicit list it was given and re-checks every step: system scope only, remove steps only, the file must be in `C:\Windows\Fonts`, and it must not be one of Windows' own fonts.
  - **Windows' core fonts are never removed.** This covers Segoe (all), Sitka, Microsoft-named fonts, Arial, Times New Roman, Calibri, Cambria, Consolas, Georgia, Verdana, Tahoma, the CJK and Indic UI fonts, `.fon` and others. The list is in `Catalog.cs`, under `Protected`.
- **Duplicates.** Finds the same family and style in more than one file and keeps the newest version. When versions are equal, the system copy is kept and the per-user copy is the extra. **Remove extra copies** removes your own extra copies without admin. Extra system copies need the admin step, and Windows' own fonts are always kept. Also finds identical files by SHA-256, and lists fonts that share a PostScript name for information (1.5).
- **Favourites and collections.** Star a family, or put it in named collections. Collections are opened, renamed or deleted from the Collections menu in the bar on the left. They're saved in `%APPDATA%\HallowFonts\collections.json`.
- **Export a family:** copies its font files to `<folder>\<Family>`.
- **Preview fonts that aren't installed** (1.3): a folder or dropped files, each in its own font, with what it is; install only the ones you tick (the same install dialog). Previewing installs and registers nothing, and draws from private copies so the files stay free.
- **Specimen PDF** (1.3): a printable specimen sheet of a family, written by Hallow Fonts' own small PDF writer (an image per page; nothing is sent to a printer).
- **Activation sets** (1.4): switch a set of font files on for this Windows session and off again, without installing them.
- **History with Undo** (1.4): every install and removal, undoable; removed fonts come back from a copy Hallow Fonts keeps.
- **Size waterfall** (1.4) on every family page, 8-96 pt.

Fonts are read by Hallow Fonts' own small OpenType reader (`OpenType.cs`, read only). It reads the name, OS/2, head, post, fvar and maxp tables, and `cmap`, `GSUB`, `GPOS`, `CFF` and the glyph names in `post` on demand. Previews and characters are drawn by WPF (DirectWrite underneath) straight from each font **file**. That's why per-user fonts, fonts that aren't installed yet, and every face of a `.ttc` all preview the same way. A variable font that WPF only knows by its named-instance family (for example "Segoe UI Variable Text") is found through `GlyphTypeface`.

## Hallow family conventions

| | |
|---|---|
| Window | A normal window, no tray icon. A second start brings the first window up, and font files given on its command line open the install dialog in the running copy. |
| Pipe | `HallowFamily.Fonts.<user>`, open only to this Windows user and never over the network. Replies are one line of JSON. |
| `--cmd <line>` | `ping` · `status` (counts only) · `open [fonts\|favourites\|recent\|duplicates\|compare\|preview\|sets\|history\|settings]` · `open <file.ttf\|.otf\|.ttc>` (the install dialog; nothing is installed until you click) · `menu` / `invoke <id>` (Hub's menu: fonts, favourites, duplicates, sets, history, rescan, settings) · `quit` (refused with `error busy` while an install or removal runs). Exit code 0 = ok, 1 = error, 2 = not running. |
| `status.json` | `%APPDATA%\HallowFonts\status.json` holds **counts only**: families, styles, files, systemFiles, userFiles, bitmapFiles, variableFamilies, recentlyInstalled, duplicateGroups, favourites, collections, comparing, installedThisSession, uninstalledThisSession, previewing, sets, setsOn, historyEntries, loading, busy, look and lastCrash. It never contains a font name, file name or path. |
| Look | `%APPDATA%\Hallow\theme.json` gives light, dark or system mode plus the accent. The app's own setting (Follow Hallow / Dark / Light) wins. Fonts' own accent is periwinkle `#B8A6FF`. The title bar follows the look. |
| Crash reports | `%APPDATA%\HallowFonts\crashes\` keeps the newest 20. Paths are scrubbed from messages, and nothing is sent anywhere. |
| Updates | From GitHub releases of `Dom428/hallow-fonts`. The app asks first and checks the zip's SHA-256 against GitHub's digest. |
| DPI | `src\app.manifest` makes the app per-monitor DPI aware v2. It runs as the user (`asInvoker`); only the admin helper asks for admin, and only when you click. |
| Icons | Font Awesome Free 7.3.1 path data, copied from sibling Hallow apps by `tools\gen-icons.ps1` (nothing is downloaded). The app icon comes from `tools\make-icon.ps1`. |
| `--snap <folder>` | PNGs of every page in dark and light, at 1240 and 940 px wide, plus the install dialog (new, steps, done), both confirm boxes, the Preview page (a made-up folder of font copies, dropped files, empty), Sets (one set on through the fake store), History (made-up changes), compare side by side / lines / adding, the character map at a block, the Duplicates page (whole, and stopped), a family page with its waterfall, OpenType features, a glyph-name search and an open licence, and the specimen pages of Georgia and Bahnschrift (PNGs and the PDFs). It uses a fake registry that lists some of `C:\Windows\Fonts` (read only) and per-user copies in a temp folder that is removed afterwards. No settings are saved, no pipe is opened and nothing is shown. |
| `--probe` | Read-only counts of this PC's fonts, for developers. Its store refuses every write. |
| Test mode | When `HALLOW_FONTS_TESTDIR` is set, everything goes into that folder, and the app uses a **fake** font store there (`<dir>\store`). No real font is installed or removed, no real Fonts key is written, no `WM_FONTCHANGE` is sent, and the pipe gets a name of its own. |

### What other Hallow apps need to do

- **Hallow Hub:** add Fonts to the family list. Read `HallowFamily.Fonts.<user>` and `status.json` (show families, duplicateGroups and userFiles), and use `menu` / `invoke` for its tile menu. Use the periwinkle accent `#B8A6FF` for the tile.
- **Hallow Setup:** offer Hallow Fonts as an optional app. Install with `package\Install.ps1` (per user, no admin), check for `%LOCALAPPDATA%\Programs\Hallow Fonts\HallowFonts.exe`, and get updates from `Dom428/hallow-fonts` releases (a zip holding `Install.ps1`).
- **Hallow Files:** add **"Install font"** to the right-click menu for `.ttf`, `.otf`, `.ttc` and `.otc` files. It should run `HallowFonts.exe --cmd open "<file>"`. If that exits with code 2 (Fonts isn't running), start `HallowFonts.exe "<file>"` instead. Either way the install dialog opens and shows what will happen; nothing is installed until the user clicks **Install for me**. Optionally, add "Preview in Hallow Fonts" as the same call.

## Building

You need only the C# compiler that ships with Windows (.NET Framework 4.8, C# 5).

```powershell
.\build.ps1          # HallowFonts.exe
.\build.ps1 -Tests   # also tests\FontsTests.exe
.\tests\FontsTests.exe
.\HallowFonts.exe --snap .\snaps
```

The tests read a handful of fonts from `C:\Windows\Fonts`, **copied** read-only into `%TEMP%\HallowFontsTest<pid>`, and do every font operation on a fake store there. They cover:

- the OpenType reader (names, OS/2, head, post, fvar, cmap, collections, broken files) and version parsing;
- family and style grouping, classification on real files and synthetic PANOSE / OS/2 / name cases, scripts and metadata;
- the catalogue through the fake store: registered, unregistered, missing, bitmap, per-user and system fonts;
- install plans: verdicts, paths, HKCU values, `_2` names, one `WM_FONTCHANGE`, updates of an older copy;
- uninstall plans: per-user steps, core fonts refused, fonts outside the Fonts folders only unregistered;
- the admin step: nothing without the click, a cancelled prompt, the helper's own checks, SHA-256 and plan-folder checks;
- duplicates and keep-newest;
- collections persistence and export;
- the window's pages and filters, built headless;
- the pipe and `status.json` (no names, no paths).
- 1.3: Preview - scanning a folder and drops, the verdicts, previews drawn from private copies while the originals open exclusively and can be renamed, nothing installed or registered (the fake store's log, registry file and per-user folder compared before and after), ticks, drop-to-preview, Install ticked through the usual plan, the cache clean-up; the specimen - pagination, paper size, the PDF writer read back (xref offsets, page count, each image unpacked to its pixels), a Georgia specimen saved as a PDF in the test folder. Nothing is printed.
- 1.5: the Unicode block list and what a face covers, the block picker with the search; identical files (one byte different, locked, missing, stopped in the middle of a file), why each group is listed, what may be removed, removing on the fake store with History.
- 1.6: features read from made-up and real fonts, switched, and compared as drawn; glyph names from `post` 1 / 2 / 3 and `CFF`; the licence summary's wording and what it refuses to call open; code pages; thousands of cut-off, changed and hostile tables with a time limit.

The test folder is removed file by file at the end.

`package\` holds `INSTALL.bat`, `Install.ps1`, `Uninstall.ps1`, `README.txt` and the Font Awesome licence; `HallowFonts.exe` is copied in at release.

Icons: Font Awesome Free by Fonticons, Inc., licensed CC BY 4.0 (`FontAwesome-LICENSE.txt`). Unicode block names: Unicode, Inc., under the [Unicode License v3](https://www.unicode.org/license.txt).
