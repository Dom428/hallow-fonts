# Hallow Fonts roadmap

## 1.3 (this release)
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
- **Character map:** (1.2 searches by character, code and name.) Jump to a script or Unicode block, and see the glyph names and OpenType features (`GSUB` / `GPOS` feature list) a face has.
- ~~**Fonts that aren't installed:** a "Preview a folder" view of font files, with install for the ones you tick. Also a drop-to-preview mode that installs nothing.~~ (done in 1.3)
- **Activation sets:** turn a collection on or off by loading its fonts only for this session (`AddFontResourceEx` with `FR_PRIVATE` isn't visible to other apps, so this needs a design). Useful for designers with large libraries.
- **More duplicate checks:** fonts with the same PostScript name but different family names, and checksum-identical files under different names.
- **More metadata:** WOFF2 (needs a Brotli decoder - only if one can be written small and safe, since no libraries are added); the `STAT` table for better style names; `meta` / `OS/2` code page ranges; a licence summary for open licences (OFL, Apache).
- **Restore:** keep a small history of what Hallow Fonts installed or removed, so an uninstall can be undone from the Recycle Bin in one click.
- **Hallow integration:** ~~Hub tile counts~~ (done, Hub has a Fonts card); still open: the Files right-click "Install font" / "Preview in Hallow Fonts"; Setup's optional app list. See the README.
- ~~**Printing:** a specimen sheet for a family, as a PDF.~~ (done in 1.3; still open: selectable text with embedded fonts, a choice of what goes on the sheet)
