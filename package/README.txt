Hallow Fonts 1.7 - a better font manager for Windows 11
=====================================================

WHAT'S NEW IN 1.7
- A new look: neutral black or clean white, rounder corners, and the pages as icons in a slim bar on the left (hover for the name
  and the count). History (the clock) and Settings are at the bottom of the bar. Everything else is where it was.
- Fixed: the words of "Copy the code" under a character sat at different heights.

What's new in 1.6:
- A family's page lists the font's OpenType features in plain words (small caps, old-style numbers, fractions, stylistic sets ...) with
  switches that show them in a live preview. The ones that can't be shown are listed, and it says so.
- Character map: see a glyph's name in the font, and search by it (Aacute, uni20B4). Many fonts leave the names out; then you see
  the glyph's number.
- The licence in short: says when a font names the SIL Open Font License or the Apache License, otherwise to ask the maker. A pointer,
  not legal advice.
- The scripts and code pages the font says it was made for.

What's new in 1.5:
- Character map: jump to a Unicode block (Greek, Cyrillic, Currency Symbols ...). The list has only the blocks the font covers, with
  how many characters it has in each, and the search works inside the one you pick.
- Duplicates now also finds identical files, whatever they're called (compared byte for byte in the background - you can stop it), and
  shows fonts from different families that share a PostScript name (for information only - nothing is suggested for removal).
- Every duplicate group says why it's listed. Removing works as before: it asks first, Windows' own fonts are kept, and Undo works.
- Switches, tabs and option buttons work for screen readers and other accessibility tools.

What's new in 1.4:
- Activation sets (the Sets tab): keep a list of font files that aren't installed - a brand kit, a project's fonts - and switch
  it on for this Windows session so every app can use them, then off again. Nothing is installed, copied or registered; Windows
  forgets them when you sign out or restart. Make one with New set, or from Preview with "Save as set".
- History and Undo (the clock at the top, or Ctrl+Z): every install and removal, with Undo. Before a font is removed Hallow Fonts
  keeps a copy of it, so Undo can put it back even after the Recycle Bin is emptied (the newest 50 changes).
- Size waterfall: a family's page shows your text from 8 to 96 pt.
- Compare: the rows line up across fonts, pick the style each font shows, a "Lines" view (one line per font), and add fonts from
  the Compare page itself.
- Categories (serif, sans serif, monospaced, script, display, symbols) come from the font's own data first, the family page says
  where from, and the filter chips show counts.
- Ctrl+1 ... Ctrl+8 open the tabs.

What's new in 1.3: preview fonts that aren't installed (a folder, or files you drop) and install only the ones you tick; drop to
preview; save a specimen sheet of a family as a PDF.

What's new in 1.2.1: closing the window could make the app crash and leave a crash report instead of quitting - fixed.

What's new in 1.2: sliders for a variable font's axes (weight, width, slant, optical size ...) on its page, with a live preview
and its named styles; search in the character map (type the character, its code like U+20AC, or its name); .woff web fonts can
be installed (as the .ttf inside them). .woff2 isn't supported yet - it needs Brotli, which isn't part of .NET Framework.

What's new in 1.1: a cleaner, calmer look matching Hallow Hub - text tabs along the top (collections in their own menu), borderless
cards, quiet filter pills and buttons, a slim status bar.

Install: double-click INSTALL.bat (no admin needed). Hallow Fonts goes to %LOCALAPPDATA%\Programs\Hallow Fonts with Start menu
and Desktop shortcuts, and an entry in Settings > Apps to uninstall it.

What it does
- Every installed font (system-wide and just-for-you) as families with their styles, in a fast grid of live previews with your
  own sample text and a size slider.
- Search; filters for serif / sans serif / monospaced / script / display / symbols, variable fonts, per-user or system,
  recently installed.
- A page per family: every style, all its characters (click one, copy it), designer, version, licence, embedding rights,
  file, supported scripts, variable axes.
- Compare 2 to 4 fonts in your own text, side by side or one line each.
- Install .ttf / .otf / .ttc files just for you - no admin: drop them on the window, use "Install fonts...", or open a font file
  with Hallow Fonts (Hallow Files: right-click > Install font).
- Uninstall your own fonts (to the Recycle Bin). Fonts installed for everyone need an admin step you click yourself, and
  Windows' own fonts (Segoe UI, Arial, Calibri, Consolas ...) are never removed.
- Duplicates: the same font installed more than once, or identical files - keep the newest, remove the rest.
- Favourites and collections; export a family's files to a folder.
- Preview font files that aren't installed, and install only the ones you tick; save a specimen sheet of a family as a PDF.
- Activation sets: switch font files on for this session without installing them. History of installs and removals, with Undo.

Light / dark follows Hallow (Settings > Look). Crash reports stay on this PC. Updates come from GitHub and ask first.

Uninstall: Windows Settings > Apps > Hallow Fonts. Fonts you installed stay installed.

Icons: Font Awesome Free by Fonticons, Inc. (CC BY 4.0) - see FontAwesome-LICENSE.txt.
