// Hallow Fonts - the catalogue: every installed font face (system-wide: C:\Windows\Fonts + HKLM ...\Fonts; per user:
// %LOCALAPPDATA%\Microsoft\Windows\Fonts + HKCU ...\Fonts), grouped into families with their styles, classified (serif / sans /
// mono / script / display / symbol from PANOSE, the OS/2 family class, fixed pitch and the name), plus scripts, duplicates and
// Windows' own protected core fonts. Everything here only READS; the store (Store.cs) is the one place that could change anything.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace HallowFonts
{
    public enum FontSource { System, User }
    public enum FontClass { Serif, Sans, Mono, Script, Display, Symbol, Other }

    public class FontFace
    {
        public string File; public int Index; public FontSource Source; public string RegName; public bool Registered = true;
        public bool Bitmap;   // a legacy .fon (listed, never drawn)
        public string Family, Style, LegacyFamily, LegacyStyle, FullName, PostScript, VersionText, Designer, Manufacturer, Copyright, License, LicenseUrl,
            Description, VendorUrl, DesignerUrl, Trademark, Vendor;
        public double Version; public int Weight = 400, Width = 5, FsType, FamilyClass, Glyphs, Instances; public bool Italic, FixedPitch, Variable, Cff, Collection;
        public byte[] Panose = new byte[10]; public uint[] UnicodeRange = new uint[4];
        public List<VarAxis> Axes = new List<VarAxis>();
        public DateTime Added; public long Size;
        public FontClass Class; public string ClassWhy;   // 1.4: what decided the category (PANOSE, OS/2 family class, the fixed-pitch flag, the name)
        public string Key { get { return Catalog.Norm(Family) + "|" + Catalog.Norm(Style); } }
        public string FileName { get { return Path.GetFileName(File ?? ""); } }
        public string Format { get { return Bitmap ? "Bitmap (.fon)" : (Collection ? "Collection, " : "") + (Cff ? "OpenType (PostScript outlines)" : "TrueType"); } }
        public override string ToString() { return Family + " " + Style; }
    }

    public class FontGroup
    {
        public string Name; public List<FontFace> Faces = new List<FontFace>();
        public FontClass Class;
        public bool HasUser { get { return Faces.Any(f => f.Source == FontSource.User); } }
        public bool HasSystem { get { return Faces.Any(f => f.Source == FontSource.System); } }
        public bool Variable { get { return Faces.Any(f => f.Variable); } }
        public bool Bitmap { get { return Faces.All(f => f.Bitmap); } }
        public DateTime Added { get { return Faces.Count == 0 ? DateTime.MinValue : Faces.Max(f => f.Added); } }
        public List<string> Files { get { return Faces.Select(f => f.File).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); } }
        // the face previews use: Regular (system copy first, so a duplicate per-user file isn't the one drawn), else the first
        public FontFace Main
        {
            get
            {
                return Faces.OrderBy(f => f.Italic ? 1 : 0).ThenBy(f => Math.Abs(f.Weight - 400)).ThenBy(f => f.Source == FontSource.System ? 0 : 1).FirstOrDefault();
            }
        }
        public FontFace Bold { get { return Faces.Where(f => !f.Italic && f.Weight >= 600).OrderBy(f => Math.Abs(f.Weight - 700)).FirstOrDefault(); } }
        public FontFace ItalicFace { get { return Faces.Where(f => f.Italic).OrderBy(f => Math.Abs(f.Weight - 400)).FirstOrDefault(); } }
        public int StyleCount { get { return Faces.Select(f => Catalog.Norm(f.Style)).Distinct().Count(); } }
    }

    public class LoadResult
    {
        public List<FontFace> Faces = new List<FontFace>();
        public List<FontGroup> Families = new List<FontGroup>();
        public int Files, SystemFiles, UserFiles, BitmapFiles, Unreadable, Missing;
    }

    public static class Catalog
    {
        public static string Norm(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[\s\-_]+", " ").Trim(); }

        // ---- loading through the store (read only)
        public static LoadResult Load(IFontStore store)
        {
            var res = new LoadResult();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var src in new[] { FontSource.System, FontSource.User })
            {
                var dir = store.FontsDir(src);
                var reg = store.ReadRegistry(src);
                var files = new List<KeyValuePair<string, string>>();   // path, registry name
                foreach (var kv in reg)
                {
                    var data = (kv.Value ?? "").Trim(); if (data.Length == 0) continue;
                    string path;
                    // 1.5: the full path, so one file spelled two ways ("C:/Windows/...") is never listed as its own duplicate
                    try { path = Path.GetFullPath(Path.IsPathRooted(data) ? data : Path.Combine(dir, data)); } catch { continue; }
                    files.Add(new KeyValuePair<string, string>(path, kv.Key));
                }
                foreach (var f in store.ListDir(src))
                    if (!files.Any(x => string.Equals(x.Key, f, StringComparison.OrdinalIgnoreCase))) files.Add(new KeyValuePair<string, string>(f, null));
                foreach (var kv in files)
                {
                    var path = kv.Key;
                    if (!seen.Add(path)) continue;   // a file listed twice (or under both keys) counts once
                    if (!store.Exists(path)) { res.Missing++; continue; }
                    var ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
                    // the source is where the file lives: a per-user key pointing into Windows' folder is still a system file
                    var where = InDir(path, store.FontsDir(FontSource.System)) ? FontSource.System : InDir(path, store.FontsDir(FontSource.User)) ? FontSource.User : src;
                    if (ext == ".fon" || ext == ".fnt")
                    {
                        res.BitmapFiles++; res.Files++; if (where == FontSource.System) res.SystemFiles++; else res.UserFiles++;
                        var nm = BitmapName(kv.Value, path);
                        res.Faces.Add(new FontFace { File = path, Source = where, RegName = kv.Value, Registered = kv.Value != null, Bitmap = true, Family = nm, Style = "Regular", LegacyFamily = nm, LegacyStyle = "Regular", FullName = nm, Class = FontClass.Other, Added = store.Added(path), Size = store.Size(path) });
                        continue;
                    }
                    if (!OpenType.IsFontExt(path)) continue;
                    List<FaceInfo> faces;
                    try { faces = store.ReadFaces(path); } catch { res.Unreadable++; continue; }
                    res.Files++; if (where == FontSource.System) res.SystemFiles++; else res.UserFiles++;
                    var added = store.Added(path); var size = store.Size(path);
                    foreach (var fi in faces)
                    {
                        var face = FromInfo(fi, path); face.Source = where; face.RegName = kv.Value; face.Registered = kv.Value != null; face.Added = added; face.Size = size;
                        face.Collection = faces.Count > 1 || ext == ".ttc" || ext == ".otc";
                        res.Faces.Add(face);
                    }
                }
            }
            res.Families = Group(res.Faces);
            return res;
        }
        static bool InDir(string path, string dir)
        {
            if (string.IsNullOrEmpty(dir)) return false;
            try { return string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)).TrimEnd('\\'), Path.GetFullPath(dir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); } catch { return false; }
        }
        static string BitmapName(string regName, string path)
        {
            var n = regName ?? Path.GetFileNameWithoutExtension(path);
            n = Regex.Replace(n, @"\s*\([^)]*\)\s*$", "");
            n = Regex.Replace(n, @"\s+\d+(,\d+)*$", "");   // "Courier 10,12,15" -> "Courier"
            return n.Trim().Length == 0 ? Path.GetFileNameWithoutExtension(path) : n.Trim();
        }

        public static FontFace FromInfo(FaceInfo fi, string path)
        {
            var f = new FontFace { File = path, Index = fi.Index, Cff = fi.Cff };
            f.LegacyFamily = fi.Name(1) ?? Path.GetFileNameWithoutExtension(path);
            f.LegacyStyle = fi.Name(2) ?? "Regular";
            f.Family = fi.Name(16) ?? f.LegacyFamily;
            f.Style = fi.Name(17) ?? f.LegacyStyle;
            f.FullName = fi.Name(4) ?? (f.Family + " " + f.Style);
            f.PostScript = fi.Name(6); f.VersionText = fi.Name(5); f.Copyright = fi.Name(0); f.Trademark = fi.Name(7); f.Manufacturer = fi.Name(8);
            f.Designer = fi.Name(9); f.Description = fi.Name(10); f.VendorUrl = fi.Name(11); f.DesignerUrl = fi.Name(12); f.License = fi.Name(13); f.LicenseUrl = fi.Name(14);
            f.Vendor = fi.Vendor;
            f.Version = ParseVersion(f.VersionText, fi.Revision);
            f.Weight = fi.HasOs2 && fi.Weight > 0 ? fi.Weight : (Regex.IsMatch(f.Style, "bold", RegexOptions.IgnoreCase) ? 700 : 400);
            f.Width = fi.Width; f.FsType = fi.FsType; f.FamilyClass = fi.FamilyClass; f.Glyphs = fi.Glyphs;
            f.Italic = (fi.FsSelection & 1) != 0 || (fi.MacStyle & 2) != 0 || Regex.IsMatch(f.Style, "italic|oblique", RegexOptions.IgnoreCase);
            f.FixedPitch = fi.FixedPitch; f.Variable = fi.Variable; f.Axes = fi.Axes; f.Instances = fi.Instances;
            f.Panose = fi.Panose; f.UnicodeRange = fi.UnicodeRange;
            string why; f.Class = Classify(f, out why); f.ClassWhy = why;
            return f;
        }
        // "Version 7.00" / "Version 1.300;PS 1.0" / "6.96" -> 7.00, 1.3, 6.96; else the head table's revision
        public static double ParseVersion(string text, double revision)
        {
            var m = Regex.Match(text ?? "", @"(\d+)\.(\d+)");
            double v;
            if (m.Success && double.TryParse(m.Groups[1].Value + "." + m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return revision;
        }

        // ---- families: typographic family (name 16, else 1); styles ordered by weight, then upright before italic
        public static List<FontGroup> Group(IEnumerable<FontFace> faces)
        {
            var groups = new Dictionary<string, FontGroup>();
            foreach (var f in faces)
            {
                var k = Norm(f.Family); FontGroup g;
                if (!groups.TryGetValue(k, out g)) { g = new FontGroup { Name = f.Family }; groups[k] = g; }
                g.Faces.Add(f);
            }
            foreach (var g in groups.Values)
            {
                g.Faces = g.Faces.OrderBy(f => f.Width == 5 ? 0 : Math.Abs(f.Width - 5)).ThenBy(f => f.Weight).ThenBy(f => f.Italic ? 1 : 0).ThenBy(f => f.Style, StringComparer.OrdinalIgnoreCase).ToList();
                // the family's class: what most of its faces are (the main face wins a tie)
                var main = g.Main;
                g.Class = g.Faces.GroupBy(f => f.Class).OrderByDescending(x => x.Count()).ThenBy(x => main != null && x.Key == main.Class ? 0 : 1).First().Key;
            }
            return groups.Values.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // ---- classification: symbol, then mono, then script / display, then serif / sans (PANOSE, OS/2 family class, the name)
        static readonly Regex SymbolName = new Regex(@"symbol|wingding|webding|dings|emoji|mdl2|fluent icons|icons?\b|marlett|holo|assets|bookshelf|ornament", RegexOptions.IgnoreCase);
        static readonly Regex MonoName = new Regex(@"\bmono|\bcode\b|consol|courier|terminal|typewriter|fixed|cascadia|lucida console|\bsimsun\b|gothic.*\bms\b|\bms gothic|nsimsun", RegexOptions.IgnoreCase);
        static readonly Regex ScriptName = new Regex(@"script|hand|brush|calligraph|\bink\b|inkfree|signature|gabriola|pristina|vivaldi|kunstler|freestyle|edwardian|mistral|segoe print|comic|chiller|\bpen\b", RegexOptions.IgnoreCase);
        static readonly Regex DisplayName = new Regex(@"display|poster|stencil|impact|headline|black ?letter|old english|jokerman|showcard|broadway|bauhaus|algerian|ravie|snap itc|curlz|\bdeco\b", RegexOptions.IgnoreCase);
        static readonly Regex SansName = new Regex(@"\bsans\b|grotesk|grotesque|gothic|\bui\b|arial|helvetica|verdana|tahoma|calibri|segoe|bahnschrift|candara|corbel|trebuchet|franklin|gill|futura|\bhei\b|yahei|jhenghei|malgun|meiryo|nirmala|leelawadee|ebrima|gadugi|selawik|\binter\b|roboto|open sans|noto sans", RegexOptions.IgnoreCase);
        static readonly Regex SerifName = new Regex(@"serif|times|georgia|cambria|garamond|palatino|book antiqua|constantia|sylfaen|baskerville|bodoni|century|\bsong\b|simsun|mincho|minion|caslon|sitka|\bsong\b", RegexOptions.IgnoreCase);
        static readonly Regex SansWord = new Regex(@"\bsans\b|grotesk|grotesque", RegexOptions.IgnoreCase), SerifWord = new Regex(@"\bserif\b", RegexOptions.IgnoreCase);   // 1.4
        public static FontClass Classify(FontFace f) { string why; return Classify(f, out why); }
        // 1.4: also says WHY (shown on the family page): which of the font's own data - or its name - decided it
        public static FontClass Classify(FontFace f, out string why)
        {
            var name = (f.Family ?? "") + " " + (f.LegacyFamily ?? "");
            byte kind = f.Panose != null && f.Panose.Length > 0 ? f.Panose[0] : (byte)0;
            byte serifStyle = f.Panose != null && f.Panose.Length > 1 ? f.Panose[1] : (byte)0;
            byte proportion = f.Panose != null && f.Panose.Length > 3 ? f.Panose[3] : (byte)0;
            int cls = (f.FamilyClass >> 8) & 0xFF;
            if (kind == 5) { why = "PANOSE: symbol / pictorial"; return FontClass.Symbol; }
            if (cls == 12) { why = "OS/2 family class: symbolic"; return FontClass.Symbol; }
            if (SymbolName.IsMatch(name)) { why = "its name"; return FontClass.Symbol; }
            if (f.FixedPitch) { why = "the fixed-pitch flag (post table)"; return FontClass.Mono; }
            if (kind == 2 && proportion == 9) { why = "PANOSE: monospaced proportion"; return FontClass.Mono; }
            if (MonoName.IsMatch(name)) { why = "its name"; return FontClass.Mono; }
            if (kind == 3) { why = "PANOSE: handwritten"; return FontClass.Script; }
            if (cls == 10) { why = "OS/2 family class: script"; return FontClass.Script; }
            if (ScriptName.IsMatch(name)) { why = "its name"; return FontClass.Script; }
            if (kind == 4) { why = "PANOSE: decorative"; return FontClass.Display; }
            if (cls == 9) { why = "OS/2 family class: ornamental"; return FontClass.Display; }
            if (DisplayName.IsMatch(name)) { why = "its name"; return FontClass.Display; }
            // explicit words in the name ("Open Sans", "Noto Serif", "... Grotesk") are the designer's own statement, then the font's data,
            // then well-known family names (Arial, Georgia ...) for fonts that carry no PANOSE / family class
            bool serifWord = SerifWord.IsMatch(name);
            if (SansWord.IsMatch(name) && !serifWord) { why = "its name"; return FontClass.Sans; }
            if (serifWord) { why = "its name"; return FontClass.Serif; }
            if (kind == 2)
            {
                if (serifStyle >= 11 && serifStyle <= 15) { why = "PANOSE: sans serif style"; return FontClass.Sans; }   // 1.4: 14 (flared, e.g. Candara / Optima) is a sans
                if (serifStyle >= 2 && serifStyle <= 10) { why = "PANOSE: serif style"; return FontClass.Serif; }
            }
            if (cls == 8) { why = "OS/2 family class: sans serif"; return FontClass.Sans; }
            if (cls >= 1 && cls <= 7) { why = "OS/2 family class: serif"; return FontClass.Serif; }
            if (SansName.IsMatch(name)) { why = "its name"; return FontClass.Sans; }
            if (SerifName.IsMatch(name)) { why = "its name"; return FontClass.Serif; }
            why = "nothing in the font says";
            return FontClass.Other;
        }
        // 1.4: the category and where it came from, for the family page ("Sans serif - from PANOSE: sans serif style")
        public static string ClassText(FontFace f)
        {
            if (f == null) return "-";
            if (f.Class == FontClass.Other) return "Other - nothing in the font says what it is";
            return ClassLabel(f.Class) + (string.IsNullOrEmpty(f.ClassWhy) ? "" : " - from " + f.ClassWhy);
        }
        public static string ClassLabel(FontClass c)
        {
            switch (c) { case FontClass.Serif: return "Serif"; case FontClass.Sans: return "Sans serif"; case FontClass.Mono: return "Monospaced"; case FontClass.Script: return "Script"; case FontClass.Display: return "Display"; case FontClass.Symbol: return "Symbols"; default: return "Other"; }
        }

        // ---- embedding (OS/2 fsType)
        public static string Embedding(int fs)
        {
            var kind = (fs & 0x000E);
            string s;
            if ((kind & 0x2) != 0 && (kind & 0xC) == 0) s = "Restricted - can't be embedded";
            else if ((kind & 0x8) != 0) s = "Editable embedding";
            else if ((kind & 0x4) != 0) s = "Preview & print embedding";
            else s = "Installable - can be embedded";
            if ((fs & 0x100) != 0) s += ", no subsetting";
            if ((fs & 0x200) != 0) s += ", bitmap only";
            return s;
        }

        // ---- scripts a face covers (from its characters)
        static readonly object[][] ScriptRanges = {
            new object[] { "Latin", 0x0041, 0x024F, 40 }, new object[] { "Greek", 0x0370, 0x03FF, 40 }, new object[] { "Cyrillic", 0x0400, 0x052F, 60 },
            new object[] { "Armenian", 0x0530, 0x058F, 30 }, new object[] { "Hebrew", 0x0590, 0x05FF, 22 }, new object[] { "Arabic", 0x0600, 0x06FF, 40 },
            new object[] { "Syriac", 0x0700, 0x074F, 20 }, new object[] { "Thaana", 0x0780, 0x07BF, 20 }, new object[] { "N'Ko", 0x07C0, 0x07FF, 20 },
            new object[] { "Devanagari", 0x0900, 0x097F, 40 }, new object[] { "Bengali", 0x0980, 0x09FF, 40 }, new object[] { "Gurmukhi", 0x0A00, 0x0A7F, 30 },
            new object[] { "Gujarati", 0x0A80, 0x0AFF, 30 }, new object[] { "Oriya", 0x0B00, 0x0B7F, 30 }, new object[] { "Tamil", 0x0B80, 0x0BFF, 30 },
            new object[] { "Telugu", 0x0C00, 0x0C7F, 30 }, new object[] { "Kannada", 0x0C80, 0x0CFF, 30 }, new object[] { "Malayalam", 0x0D00, 0x0D7F, 30 },
            new object[] { "Sinhala", 0x0D80, 0x0DFF, 30 }, new object[] { "Thai", 0x0E00, 0x0E7F, 40 }, new object[] { "Lao", 0x0E80, 0x0EFF, 30 },
            new object[] { "Tibetan", 0x0F00, 0x0FFF, 40 }, new object[] { "Myanmar", 0x1000, 0x109F, 40 }, new object[] { "Georgian", 0x10A0, 0x10FF, 30 },
            new object[] { "Ethiopic", 0x1200, 0x137F, 60 }, new object[] { "Cherokee", 0x13A0, 0x13FF, 40 }, new object[] { "Canadian syllabics", 0x1400, 0x167F, 60 },
            new object[] { "Khmer", 0x1780, 0x17FF, 40 }, new object[] { "Mongolian", 0x1800, 0x18AF, 40 }, new object[] { "Javanese", 0xA980, 0xA9DF, 30 },
            new object[] { "Hangul", 0xAC00, 0xD7A3, 500 }, new object[] { "Kana", 0x3040, 0x30FF, 80 }, new object[] { "CJK ideographs", 0x4E00, 0x9FFF, 1000 },
            new object[] { "Symbols", 0x2190, 0x2BFF, 60 }, new object[] { "Emoji", 0x1F300, 0x1FAFF, 100 }, new object[] { "Private use", 0xE000, 0xF8FF, 30 },
        };
        public static List<string> Scripts(IList<int> chars)
        {
            var list = new List<string>();
            if (chars == null || chars.Count == 0) return list;
            foreach (var r in ScriptRanges)
            {
                int lo = (int)r[1], hi = (int)r[2], need = (int)r[3];
                int n = CountIn(chars, lo, hi);
                if (n >= need) list.Add((string)r[0]);
            }
            return list;
        }
        static int CountIn(IList<int> sorted, int lo, int hi)
        {
            int a = Lower(sorted, lo), b = Lower(sorted, hi + 1);
            return b - a;
        }
        static int Lower(IList<int> s, int v) { int lo = 0, hi = s.Count; while (lo < hi) { int m = (lo + hi) / 2; if (s[m] < v) lo = m + 1; else hi = m; } return lo; }

        // ---- filters
        public static bool Matches(FontGroup g, string search)
        {
            if (string.IsNullOrWhiteSpace(search)) return true;
            var words = search.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var hay = (g.Name + " " + string.Join(" ", g.Faces.Select(f => f.Style + " " + f.FullName + " " + (f.Designer ?? "") + " " + (f.Manufacturer ?? "")).Distinct())).ToLowerInvariant();
            return words.All(w => hay.Contains(w));
        }
        // installed in the last 30 days - Windows' own fonts don't count (a Windows update rewrites them, that isn't "installing")
        public static bool Recent(FontGroup g, DateTime now) { return g.Faces.Any(f => !Protected.IsCore(f) && f.Added > now.AddDays(-30) && f.Added <= now.AddDays(1)); }
    }

    // ---- Windows' own core fonts: never uninstalled by Hallow Fonts (not even with admin)
    public static class Protected
    {
        public static readonly HashSet<string> Families = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Segoe UI", "Segoe UI Variable", "Segoe UI Variable Display", "Segoe UI Variable Text", "Segoe UI Variable Small", "Segoe UI Symbol", "Segoe UI Emoji",
            "Segoe UI Historic", "Segoe MDL2 Assets", "Segoe Fluent Icons", "Segoe Print", "Segoe Script", "Segoe UI Black", "Segoe UI Light", "Segoe UI Semibold",
            "Segoe UI Semilight", "Arial", "Times New Roman", "Courier New", "Calibri", "Cambria", "Cambria Math", "Consolas", "Tahoma", "Verdana", "Georgia",
            "Trebuchet MS", "Marlett", "Symbol", "Wingdings", "Webdings", "Microsoft Sans Serif", "Lucida Console", "Lucida Sans Unicode", "Palatino Linotype",
            "MS Gothic", "MS UI Gothic", "MS PGothic", "Yu Gothic", "Yu Gothic UI", "Meiryo", "Meiryo UI", "Malgun Gothic", "Microsoft YaHei", "Microsoft YaHei UI",
            "Microsoft JhengHei", "Microsoft JhengHei UI", "SimSun", "NSimSun", "SimSun-ExtB", "SimSun-ExtG", "Nirmala UI", "Nirmala Text", "Ebrima", "Gadugi",
            "Leelawadee UI", "Javanese Text", "Mongolian Baiti", "Myanmar Text", "Microsoft Himalaya", "Microsoft New Tai Lue", "Microsoft PhagsPa", "Microsoft Tai Le",
            "Microsoft Yi Baiti", "Sylfaen", "Bahnschrift", "Gabriola", "Ink Free", "Impact", "Comic Sans MS", "Franklin Gothic", "Franklin Gothic Medium",
            "Corbel", "Candara", "Constantia", "Sitka", "Sitka Text", "Sitka Small", "Sitka Display", "Sitka Heading", "Sitka Subheading", "Sitka Banner",
            "HoloLens MDL2 Assets", "Cascadia Code", "Cascadia Mono", "Arial Nova", "Georgia Pro", "Gill Sans Nova", "Neue Haas Grotesk Text Pro", "Rockwell Nova",
            "Verdana Pro", "Segoe UI Emoji", "Microsoft Uighur", "Aldhabi", "Andalus", "Arabic Typesetting", "Simplified Arabic", "Traditional Arabic", "Urdu Typesetting",
        };
        public static bool IsCore(FontFace f)
        {
            if (f == null || f.Source != FontSource.System) return false;
            if (f.Bitmap) return true;   // the legacy .fon files Windows itself uses (system, terminal, MS Sans Serif ...)
            if (Families.Contains(f.Family) || Families.Contains(f.LegacyFamily)) return true;
            var fam = Catalog.Norm(f.Family);
            return fam.StartsWith("segoe") || fam.StartsWith("sitka") || fam.StartsWith("microsoft ");
        }
        public static bool FileIsCore(IEnumerable<FontFace> facesInFile) { return facesInFile.Any(IsCore); }
    }

    // ---- duplicates: the same family + style in more than one file (another version, a per-user copy of a system font ...)
    public class DupGroup
    {
        public string Family, Style, Key;
        public List<FontFace> Copies = new List<FontFace>();   // newest first; Copies[0] is the one kept
        public FontFace Keep { get { return Copies[0]; } }
        public IEnumerable<FontFace> Older { get { return Copies.Skip(1); } }
    }
    public static class Duplicates
    {
        public static List<DupGroup> Find(IEnumerable<FontFace> faces)
        {
            var list = new List<DupGroup>();
            foreach (var g in faces.Where(f => !f.Bitmap).GroupBy(f => f.Key + (f.Variable ? "|var" : "")))
            {
                // one face per file (a collection counts once)
                var byFile = g.GroupBy(f => f.File, StringComparer.OrdinalIgnoreCase).Select(x => x.First()).ToList();
                if (byFile.Count < 2) continue;
                var first = byFile[0];
                list.Add(new DupGroup { Family = first.Family, Style = first.Style, Key = g.Key, Copies = Newest(byFile) });
            }
            return list.OrderBy(d => d.Family, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.Style).ToList();
        }
        // newest version first; the same version: the system copy is kept (the per-user one is the redundant copy, and it can go
        // without admin), then the newer file
        public static List<FontFace> Newest(IEnumerable<FontFace> copies)
        {
            return copies.OrderByDescending(f => f.Version).ThenBy(f => f.Source == FontSource.System ? 0 : 1).ThenByDescending(f => f.Added).ThenBy(f => f.File, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
