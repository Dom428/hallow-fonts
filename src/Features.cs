// Hallow Fonts 1.6 - the OpenType features a face has (the feature lists of its GSUB and GPOS tables), in plain words, and how to show
// them: WPF's Typography properties can switch many of them on a piece of text; the rest are only listed. Read when a family's page is
// opened, never for the grid. The tables are untrusted: every offset and count is checked and there's a limit on everything.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Documents;

namespace HallowFonts
{
    public enum FeatureUse { Switch, Automatic, Listed }   // can be shown here; used by itself where the text needs it; only listed

    public class FontFeature
    {
        public string Tag, Name, Tip, Group, Own;   // Own: the font's own name for it (stylistic sets, character variants)
        public string Only;                          // switches with the same Only take turns (lining or old-style, never both)
        public FeatureUse Use; public bool DefaultOn, Sub, Pos;
        public override string ToString() { return Tag + " " + Name; }
    }

    public static class Features
    {
        public const int MaxFeatures = 256, MaxLabel = 60;
        public const string Private = "The font's own feature";   // a tag no standard describes
        public static readonly string[] Groups = { "Capitals", "Numbers", "Ligatures and alternates", "Stylistic sets", "East Asian", "Spacing" };

        class Def { public string Name, Tip, Group, Only; public FeatureUse Use; public bool On; }
        static Dictionary<string, Def> defs;
        static Dictionary<string, Def> Defs
        {
            get
            {
                if (defs != null) return defs;
                var d = new Dictionary<string, Def>(StringComparer.Ordinal);
                Action<string, string, string, string, string, bool> sw = (tag, name, tip, group, only, on) => d[tag] = new Def { Name = name, Tip = tip, Group = group, Only = only, Use = FeatureUse.Switch, On = on };
                Action<string, string> auto = (tag, name) => d[tag] = new Def { Name = name, Use = FeatureUse.Automatic };
                Action<string, string> list = (tag, name) => d[tag] = new Def { Name = name, Use = FeatureUse.Listed };
                string caps = Groups[0], num = Groups[1], lig = Groups[2], ea = Groups[4], space = Groups[5];
                sw("smcp", "Small caps", "Lowercase letters as small capitals", caps, "caps", false);
                sw("c2sc", "All small caps", "Capitals and lowercase letters both as small capitals", caps, "caps", false);
                sw("pcap", "Petite caps", "Lowercase letters as capitals a little smaller than small caps", caps, "caps", false);
                sw("c2pc", "All petite caps", "Capitals and lowercase letters both as petite capitals", caps, "caps", false);
                sw("unic", "Unicase", "Capitals and lowercase letters at one height", caps, "caps", false);
                sw("titl", "Titling capitals", "Capitals drawn for large headings", caps, "caps", false);
                sw("case", "Punctuation for capitals", "Brackets and dashes moved up to suit all-capitals text", caps, null, false);
                sw("lnum", "Lining numbers", "Numbers all as tall as capitals", num, "figures", false);
                sw("onum", "Old-style numbers", "Numbers that rise and dip like lowercase letters", num, "figures", false);
                sw("pnum", "Proportional numbers", "Each number as wide as it needs to be", num, "figurewidth", false);
                sw("tnum", "Tabular numbers", "Every number the same width, so columns line up", num, "figurewidth", false);
                sw("frac", "Fractions", "1/2 as one fraction with a slanted line", num, "fraction", false);
                sw("afrc", "Stacked fractions", "1/2 one above the other", num, "fraction", false);
                sw("zero", "Slashed zero", "A zero that can't be taken for the letter O", num, null, false);
                sw("sups", "Superscript", "Raised small letters and numbers", num, "position", false);
                sw("subs", "Subscript", "Lowered small letters and numbers", num, "position", false);
                sw("sinf", "Scientific inferiors", "Lowered numbers for chemistry, as in H2O", num, "position", false);
                sw("ordn", "Ordinals", "The raised letters of 1st and 2nd", num, "position", false);
                sw("mgrk", "Mathematical Greek", "Greek letters drawn for formulas", num, null, false);
                sw("liga", "Standard ligatures", "Joined letters such as fi and fl", lig, null, true);
                sw("clig", "Contextual ligatures", "Joined letters that depend on their neighbours", lig, null, true);
                sw("calt", "Contextual alternates", "Letter shapes that depend on their neighbours", lig, null, true);
                sw("dlig", "Decorative ligatures", "Extra joined letters such as ct and st", lig, null, false);
                sw("hlig", "Historical ligatures", "Joined letters from old printing", lig, null, false);
                sw("hist", "Historical forms", "Old letter shapes such as the long s", lig, null, false);
                sw("swsh", "Swashes", "Letters with flourishes", lig, null, false);
                sw("cswh", "Contextual swashes", "Flourishes where the neighbouring letters leave room", lig, null, false);
                sw("salt", "Stylistic alternates", "Other shapes for some letters (the first one is shown)", lig, null, false);
                sw("nalt", "Annotation forms", "Letters and numbers in circles, boxes or brackets", lig, null, false);
                sw("expt", "Expert forms", "Characters as experts would expect them", ea, null, false);
                sw("jp78", "JIS78 forms", "Japanese characters as in the 1978 standard", ea, "language", false);
                sw("jp83", "JIS83 forms", "Japanese characters as in the 1983 standard", ea, "language", false);
                sw("jp90", "JIS90 forms", "Japanese characters as in the 1990 standard", ea, "language", false);
                sw("jp04", "JIS2004 forms", "Japanese characters as in the 2004 standard", ea, "language", false);
                sw("hojo", "Hojo kanji forms", "Characters as in the additional Japanese standard", ea, "language", false);
                sw("nlck", "NLC kanji forms", "Characters as Japan's language council advises", ea, "language", false);
                sw("smpl", "Simplified forms", "Simplified Chinese characters", ea, "language", false);
                sw("trad", "Traditional forms", "Traditional Chinese characters", ea, "language", false);
                sw("tnam", "Traditional name forms", "Traditional characters used in names", ea, "language", false);
                sw("fwid", "Full widths", "Characters as wide as a square", ea, "width", false);
                sw("pwid", "Proportional widths", "Characters as wide as they need to be", ea, "width", false);
                sw("hwid", "Half widths", "Characters half as wide as a square", ea, "width", false);
                sw("twid", "Third widths", "Characters a third as wide as a square", ea, "width", false);
                sw("qwid", "Quarter widths", "Characters a quarter as wide as a square", ea, "width", false);
                sw("ruby", "Ruby", "Small characters for notes above the text", ea, "position", false);
                sw("kern", "Kerning", "Closer or wider gaps between certain pairs of letters", space, null, true);
                sw("cpsp", "Capital spacing", "A little more room between capitals", space, null, false);
                foreach (var a in new[] { "ccmp|Combined characters", "locl|Forms for a language", "rlig|Required ligatures", "rclt|Required alternates", "rvrn|Shapes for a variable font's settings", "mark|Accent placement", "mkmk|Accents on accents",
                    "curs|Joined-up placement", "dist|Required spacing", "init|First letter shapes", "medi|Middle letter shapes", "med2|Middle letter shapes 2", "fina|Last letter shapes", "fin2|Last letter shapes 2", "fin3|Last letter shapes 3", "isol|Letters on their own",
                    "nukt|Nukta forms", "akhn|Akhand forms", "rphf|Reph forms", "rkrf|Rakar forms", "pref|Forms before the base", "blwf|Forms below the base", "abvf|Forms above the base", "half|Half forms", "pstf|Forms after the base", "vatu|Vattu forms", "cjct|Conjunct forms",
                    "cfar|Conjunct forms after Ro", "pres|Signs before the base", "abvs|Signs above the base", "blws|Signs below the base", "psts|Signs after the base", "haln|Halant forms", "abvm|Marks above the base", "blwm|Marks below the base", "ljmo|Leading jamo", "vjmo|Vowel jamo", "tjmo|Trailing jamo",
                    "stch|Stretching", "mset|Marks placed by swapping", "vert|Vertical text forms", "vrt2|Vertical text forms, turned", "vrtr|Vertical text forms to turn", "ssty|Small script sizes in formulas", "flac|Flat accents in formulas", "dtls|Dotless letters in formulas", "ltra|Left-to-right forms", "ltrm|Left-to-right mirrored forms", "rtla|Right-to-left forms", "rtlm|Right-to-left mirrored forms" })
                    auto(a.Substring(0, 4), a.Substring(5));
                foreach (var a in new[] { "aalt|Every alternate", "numr|Numerators", "dnom|Denominators", "falt|Alternates at a line's end", "jalt|Justification alternates", "rand|Random alternates", "ital|Italic forms", "ornm|Ornaments", "hngl|Hangul for hanja", "pkna|Proportional kana", "hkna|Kana for horizontal text", "vkna|Kana for vertical text",
                    "halt|Half-width spacing", "palt|Proportional spacing", "vhal|Half-height spacing", "vpal|Proportional vertical spacing", "vkrn|Vertical kerning", "chws|Contextual half-width spacing", "vchw|Contextual half-height spacing", "apkn|Kerning for proportional spacing", "vapk|Vertical kerning for proportional spacing", "lfbd|Left edge alignment", "rtbd|Right edge alignment", "opbd|Optical edges", "size|Optical size" })
                    list(a.Substring(0, 4), a.Substring(5));
                return defs = d;
            }
        }

        // what a tag is, in plain words. "own" is the font's own name for a stylistic set / character variant (null = it gives none)
        public static FontFeature Describe(string tag, string own)
        {
            own = Label(own);
            var f = new FontFeature { Tag = tag, Own = own, Use = FeatureUse.Listed };
            Def d; int n = Number(tag);
            if (tag.StartsWith("ss", StringComparison.Ordinal) && n >= 1 && n <= 20)
            {
                f.Name = own == null ? "Set " + n : "Set " + n + ": " + own; f.Tip = "Stylistic set " + n + (own == null ? " - the font gives it no name" : ""); f.Group = Groups[3]; f.Use = FeatureUse.Switch;
            }
            else if (tag.StartsWith("cv", StringComparison.Ordinal) && n >= 1 && n <= 99) f.Name = "Character variant " + n + (own == null ? "" : ": " + own);
            else if (Defs.TryGetValue(tag, out d)) { f.Name = d.Name; f.Tip = d.Tip; f.Group = d.Group; f.Only = d.Only; f.Use = d.Use; f.DefaultOn = d.On; }
            else f.Name = Private;
            return f;
        }
        static int Number(string tag) { return tag.Length == 4 && tag[2] >= '0' && tag[2] <= '9' && tag[3] >= '0' && tag[3] <= '9' ? (tag[2] - '0') * 10 + tag[3] - '0' : -1; }
        // text out of a font, made safe to show in a label: one line, no control or direction characters, not too long; null = nothing left
        public static string Label(string s)
        {
            if (s == null) return null;
            var sb = new StringBuilder(); bool gap = false;
            for (int i = 0; i < s.Length && sb.Length < MaxLabel; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c) || char.IsControl(c)) { gap = sb.Length > 0; continue; }
                if (char.IsSurrogate(c))
                {
                    if (i + 1 >= s.Length || !char.IsSurrogatePair(c, s[i + 1])) continue;
                    if (gap) { sb.Append(' '); gap = false; } sb.Append(c).Append(s[++i]); continue;
                }
                var cat = char.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.Format || cat == UnicodeCategory.OtherNotAssigned || cat == UnicodeCategory.PrivateUse) continue;
                if (gap) { sb.Append(' '); gap = false; }
                sb.Append(c);
            }
            if (sb.Length == 0) return null;
            return sb.Length >= MaxLabel ? sb.ToString().TrimEnd() + "..." : sb.ToString();
        }

        // ---- reading: r.Tables must be there (OpenType.Face); a damaged table gives what could be read, never an exception
        public static List<FontFeature> Read(BE r)
        {
            var found = new Dictionary<string, FontFeature>(StringComparer.Ordinal); var nameIds = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var table in new[] { "GSUB", "GPOS" })
            {
                long[] tb; if (r.Tables == null || !r.Tables.TryGetValue(table, out tb)) continue;
                long at = tb[0], len = Math.Min(tb[1], r.Length - tb[0]);
                if (len < 10 || r.U16(at) != 1) continue;   // version 1.x
                long list = r.U16(at + 6); if (list < 10 || list + 2 > len) continue;
                int count = r.U16(at + list);
                var tries = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < count; i++)
                {
                    long rec = list + 2 + 6L * i; if (rec + 6 > len) break;
                    var tag = r.Tag(at + rec); if (!tag.All(c => c >= 0x20 && c <= 0x7E) || tag.Trim().Length == 0) continue;
                    FontFeature f;
                    if (!found.TryGetValue(tag, out f)) { if (found.Count >= MaxFeatures) continue; found[tag] = f = new FontFeature { Tag = tag }; }
                    if (table == "GSUB") f.Sub = true; else f.Pos = true;
                    // the font's own name for a stylistic set or character variant: the feature's parameters give a name ID
                    if (table != "GSUB" || nameIds.ContainsKey(tag) || Number(tag) < 0 || !(tag.StartsWith("ss", StringComparison.Ordinal) || tag.StartsWith("cv", StringComparison.Ordinal))) continue;
                    int tried; tries.TryGetValue(tag, out tried); if (tried >= 8) continue; tries[tag] = tried + 1;   // the same feature is listed once per script and language
                    long feat = list + r.U16(at + rec + 4); if (feat + 4 > len) continue;
                    int par = r.U16(at + feat); if (par == 0 || feat + par + 4 > len || r.U16(at + feat + par) != 0) continue;
                    int id = r.U16(at + feat + par + 2); if (id >= 256 && id < 0x8000) nameIds[tag] = id;
                }
            }
            var names = new Dictionary<int, string>(); long[] nt;
            if (nameIds.Count > 0 && r.Tables.TryGetValue("name", out nt)) OpenType.ReadNames(r, nt, names, new HashSet<int>(nameIds.Values));
            var res = new List<FontFeature>();
            foreach (var x in found.Values)
            {
                int id; string own = null; if (nameIds.TryGetValue(x.Tag, out id)) names.TryGetValue(id, out own);
                var f = Describe(x.Tag, own); f.Sub = x.Sub; f.Pos = x.Pos; res.Add(f);
            }
            return res.OrderBy(f => f.Use).ThenBy(f => Array.IndexOf(Groups, f.Group)).ThenBy(f => Order(f.Tag)).ThenBy(f => f.Tag, StringComparer.Ordinal).ToList();
        }
        static int Order(string tag) { int i = 0; foreach (var k in Defs.Keys) { if (k == tag) return i; i++; } return i; }

        // ---- the switches. "set" holds only what was changed from the font's defaults (tag -> on / off)
        public static bool IsOn(FontFeature f, IDictionary<string, bool> set) { bool on; return set != null && set.TryGetValue(f.Tag, out on) ? on : f.DefaultOn; }
        // switching one on switches off the ones it can't be combined with
        public static void Set(FontFeature f, bool on, IEnumerable<FontFeature> all, IDictionary<string, bool> set)
        {
            if (f.Use != FeatureUse.Switch) return;
            if (on && f.Only != null) foreach (var o in all) if (o.Only == f.Only) set.Remove(o.Tag);
            if (on == f.DefaultOn) set.Remove(f.Tag); else set[f.Tag] = on;
        }
        // puts the switches on a piece of text (only features the face has count; everything else goes back to WPF's default)
        public static void Apply(DependencyObject t, IEnumerable<FontFeature> all, IDictionary<string, bool> set)
        {
            var have = all.Where(f => f.Use == FeatureUse.Switch).ToDictionary(f => f.Tag, f => IsOn(f, set), StringComparer.Ordinal);
            Func<string, bool> on = tag => { bool b; return have.TryGetValue(tag, out b) && b; };
            Func<string, bool> notOff = tag => { bool b; return !have.TryGetValue(tag, out b) || b; };
            Typography.SetCapitals(t, on("c2sc") ? FontCapitals.AllSmallCaps : on("smcp") ? FontCapitals.SmallCaps : on("c2pc") ? FontCapitals.AllPetiteCaps : on("pcap") ? FontCapitals.PetiteCaps : on("unic") ? FontCapitals.Unicase : on("titl") ? FontCapitals.Titling : FontCapitals.Normal);
            Typography.SetCaseSensitiveForms(t, on("case")); Typography.SetCapitalSpacing(t, on("cpsp"));
            Typography.SetNumeralStyle(t, on("lnum") ? FontNumeralStyle.Lining : on("onum") ? FontNumeralStyle.OldStyle : FontNumeralStyle.Normal);
            Typography.SetNumeralAlignment(t, on("pnum") ? FontNumeralAlignment.Proportional : on("tnum") ? FontNumeralAlignment.Tabular : FontNumeralAlignment.Normal);
            Typography.SetFraction(t, on("frac") ? FontFraction.Slashed : on("afrc") ? FontFraction.Stacked : FontFraction.Normal);
            Typography.SetSlashedZero(t, on("zero")); Typography.SetMathematicalGreek(t, on("mgrk"));
            Typography.SetVariants(t, on("sups") ? FontVariants.Superscript : on("subs") ? FontVariants.Subscript : on("sinf") ? FontVariants.Inferior : on("ordn") ? FontVariants.Ordinal : on("ruby") ? FontVariants.Ruby : FontVariants.Normal);
            Typography.SetStandardLigatures(t, notOff("liga")); Typography.SetContextualLigatures(t, notOff("clig")); Typography.SetContextualAlternates(t, notOff("calt")); Typography.SetKerning(t, notOff("kern"));
            Typography.SetDiscretionaryLigatures(t, on("dlig")); Typography.SetHistoricalLigatures(t, on("hlig")); Typography.SetHistoricalForms(t, on("hist"));
            Typography.SetStandardSwashes(t, on("swsh") ? 1 : 0); Typography.SetContextualSwashes(t, on("cswh") ? 1 : 0); Typography.SetStylisticAlternates(t, on("salt") ? 1 : 0); Typography.SetAnnotationAlternates(t, on("nalt") ? 1 : 0);
            Typography.SetEastAsianExpertForms(t, on("expt"));
            Typography.SetEastAsianLanguage(t, on("jp78") ? FontEastAsianLanguage.Jis78 : on("jp83") ? FontEastAsianLanguage.Jis83 : on("jp90") ? FontEastAsianLanguage.Jis90 : on("jp04") ? FontEastAsianLanguage.Jis04 : on("hojo") ? FontEastAsianLanguage.HojoKanji
                : on("nlck") ? FontEastAsianLanguage.NlcKanji : on("smpl") ? FontEastAsianLanguage.Simplified : on("trad") ? FontEastAsianLanguage.Traditional : on("tnam") ? FontEastAsianLanguage.TraditionalNames : FontEastAsianLanguage.Normal);
            Typography.SetEastAsianWidths(t, on("fwid") ? FontEastAsianWidths.Full : on("pwid") ? FontEastAsianWidths.Proportional : on("hwid") ? FontEastAsianWidths.Half : on("twid") ? FontEastAsianWidths.Third : on("qwid") ? FontEastAsianWidths.Quarter : FontEastAsianWidths.Normal);
            for (int i = 1; i <= 20; i++) t.SetValue(Sets[i - 1], on("ss" + i.ToString("00", CultureInfo.InvariantCulture)));
        }
        static readonly DependencyProperty[] Sets = {
            Typography.StylisticSet1Property, Typography.StylisticSet2Property, Typography.StylisticSet3Property, Typography.StylisticSet4Property, Typography.StylisticSet5Property,
            Typography.StylisticSet6Property, Typography.StylisticSet7Property, Typography.StylisticSet8Property, Typography.StylisticSet9Property, Typography.StylisticSet10Property,
            Typography.StylisticSet11Property, Typography.StylisticSet12Property, Typography.StylisticSet13Property, Typography.StylisticSet14Property, Typography.StylisticSet15Property,
            Typography.StylisticSet16Property, Typography.StylisticSet17Property, Typography.StylisticSet18Property, Typography.StylisticSet19Property, Typography.StylisticSet20Property };
    }

    // ---- everything the family page reads on top of what the grid needs - from the file, when the page is opened
    public class FaceDetails
    {
        public List<FontFeature> Features = new List<FontFeature>();
        public GlyphNames Glyphs = new GlyphNames();
        public uint[] CodePages;   // OS/2 ulCodePageRange1 and 2; null = the font doesn't say
        public static FaceDetails Read(string path, int index)
        {
            using (var f = OpenType.OpenFont(path)) return Read(f, index);
        }
        public static FaceDetails Read(Stream s, int index)
        {
            var r = new BE(s); var d = new FaceDetails();
            OpenType.Face(r, OpenType.FaceAt(r, index));
            d.Features = HallowFonts.Features.Read(r);
            d.CodePages = FontFacts.ReadCodePages(r);
            d.Glyphs = GlyphNames.Read(r);
            return d;
        }
    }
}
