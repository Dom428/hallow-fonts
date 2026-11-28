# Hallow Fonts roadmap

## 1.1 (this release)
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
- **Variable fonts:** show their named instances as styles, and add axis sliders (weight, width, optical size) to the preview and the character map.
- **Character map:** search by character name or code, jump to a script or Unicode block, and see the glyph names and OpenType features (`GSUB` / `GPOS` feature list) a face has.
- **Fonts that aren't installed:** a "Preview a folder" view of font files, with install for the ones you tick. Also a drop-to-preview mode that installs nothing.
- **Activation sets:** turn a collection on or off by loading its fonts only for this session (`AddFontResourceEx` with `FR_PRIVATE` isn't visible to other apps, so this needs a design). Useful for designers with large libraries.
- **More duplicate checks:** fonts with the same PostScript name but different family names, and checksum-identical files under different names.
- **More metadata:** WOFF / WOFF2 reading for export and preview; the `STAT` table for better style names; `meta` / `OS/2` code page ranges; a licence summary for open licences (OFL, Apache).
- **Restore:** keep a small history of what Hallow Fonts installed or removed, so an uninstall can be undone from the Recycle Bin in one click.
- **Hallow integration:** Hub tile counts; the Files right-click "Install font" / "Preview in Hallow Fonts"; Setup's optional app list. See the README.
- **Printing:** a specimen sheet for a family, as a PDF.
