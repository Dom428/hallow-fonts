# Hallow Fonts roadmap

## 1.7 (this release)

- A new look (Graphite, the whole Hallow family): neutral black or clean white, rounder corners, the pages as icons in a slim bar on the
  left with History and Settings at its bottom. No feature changed.
- Fixed: "Copy the code" under a character had its words at different heights.

## 1.6
- OpenType features on the family page in plain words, with switches and a live preview for the ones WPF can draw; the others are listed.
- Glyph names (`post`, `CFF`) under the selected character and in the character map's search.
- The licence in short (OFL, Apache, else "ask the maker"), and the scripts and code pages the font's OS/2 table says it was made for.

## 1.5
- Character map: jump to a Unicode block - only the blocks the style covers, with counts; the search works inside it.
- Duplicates: identical files under different names (same size, then SHA-256; in the background, with Stop), and fonts with the same PostScript name in different families (information only). Every group says why it's listed.
- Switches, tabs and option buttons work for screen readers and other accessibility tools.

## 1.4
- Activation sets: a set of font files switched on for this Windows session (`AddFontResourceEx`, not `FR_PRIVATE`, so every app sees them) and off again, without installing; sets that were on in an earlier session show as off. Made with New set or Preview > Save as set.
- History with Undo: every install and removal; removed fonts come back from a copy Hallow Fonts keeps (the file still goes to the Recycle Bin). Ctrl+Z undoes the newest change.
- A size waterfall (8-96 pt) on the family page.
- Compare: sections lined up across fonts, a style per font, a Lines view, adding fonts from the Compare page.
- Categories from the font's own data first (PANOSE, OS/2 family class, fixed pitch), with the reason on the family page and counts on the chips; an Other chip.
- Ctrl+1 ... Ctrl+8 for the tabs.

## 1.3
- Fonts that aren't installed: a Preview tab - "Preview a folder" (and added files) shows each font file in its own font with what it is, and installs only the ones you tick through the usual install dialog. Drop-to-preview mode installs nothing. Previews are drawn from private copies, so nothing is installed or registered and the files stay free.
- Printing: a specimen sheet for a family, as a PDF (laid out with WPF, an image per page in a small PDF written by Hallow Fonts itself; print it from any PDF viewer).

## 1.2
- Variable fonts: axis sliders (from `fvar`) on the family page with a live preview drawn from the outlines (`glyf` + `gvar` + `avar`), and the named instances as pills.
- Character map search: by character, `U+` / hex / decimal code, the start of a code, or the character's name (Windows' own list).
- WOFF 1.0 read and installed as the `.ttf` / `.otf` inside it. WOFF2 refused with the reason (Brotli isn't in .NET Framework 4.8).

## 1.1
- A cleaner, calmer look matching Hallow Hub: text tabs, a Collections menu, borderless cards, quiet pills and buttons, a slim status bar.

## 1.0
- Lists every installed font, system-wide and per user, as families with their styles.
- A virtualized grid of live previews with your own sample text and a size slider.
- Search, plus filters for class, variable fonts, per-user or system, and recently installed.
- A page per family with metadata and a character map you can copy from.
- Compare 2–4 families side by side.
- Install fonts per user, with no admin.
- Uninstall your own fonts. System fonts need the admin step you click, and Windows' own fonts are protected.
- Duplicates, with keep-newest.
- Favourites and collections.
- Export a family to a folder.
- Hallow family conventions: pipe, status, theme, snap, crash reports and the updater.

## Next
- **Variable fonts:** (1.2 has the sliders and named styles on the family page.) Draw CFF2 outlines between named styles; kerning (`GPOS` + `HVAR`) in the slider preview; the sliders for the character map's big glyph too.
- ~~**Character map:** search, jump to a Unicode block, glyph names and OpenType features.~~ (done in 1.2, 1.5 and 1.6; still open: glyphs that have no character of their own, such as small caps, in the map)
- ~~**Fonts that aren't installed:** a "Preview a folder" view of font files, with install for the ones you tick. Also a drop-to-preview mode that installs nothing.~~ (done in 1.3)
- ~~**Activation sets:** turn a set of fonts on or off for this session.~~ (done in 1.4 as sets of font files, loaded for the session without `FR_PRIVATE`; still open: switching a set back on by itself after a restart, and sets that follow a folder as it changes)
- ~~**More duplicate checks:** fonts with the same PostScript name but different family names, and checksum-identical files under different names.~~ (done in 1.5)
- **More metadata:** WOFF2 (needs a Brotli decoder - only if one can be written small and safe, since no libraries are added); the `STAT` table for better style names; the `meta` table; ~~`OS/2` code pages; a licence summary for open licences (OFL, Apache)~~ (done in 1.6).
- ~~**Restore:** a history of what Hallow Fonts installed or removed, with Undo.~~ (done in 1.4; Undo uses a copy Hallow Fonts keeps rather than reaching into the Recycle Bin, so it still works once the bin is emptied)
- **Hallow integration:** ~~Hub tile counts~~ (done, Hub has a Fonts card); still open: the Files right-click "Install font" / "Preview in Hallow Fonts"; Setup's optional app list. See the README.
- ~~**Printing:** a specimen sheet for a family, as a PDF.~~ (done in 1.3; still open: selectable text with embedded fonts, a choice of what goes on the sheet)
