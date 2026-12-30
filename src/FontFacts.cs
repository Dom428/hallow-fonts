// Hallow Fonts 1.6 - what a font says about itself, in short: which licence its name table names (only the SIL Open Font License and the
// Apache License are recognised; anything else is "ask the maker" - a pointer, never legal advice), and the code pages and scripts its
// OS/2 table says it was made for.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace HallowFonts
{
    public enum LicenceKind { NotSaid, Unknown, Unclear, Ofl, Apache }
    public class LicenceNote { public LicenceKind Kind; public string Text; }

    public static class FontFacts
    {
        static readonly Regex Ofl = new Regex(@"\bopen\s+font\s+licen[sc]e\b|\bOFL\b|scripts\.sil\.org/OFL|\bopenfontlicense\.org\b", RegexOptions.IgnoreCase);
        static readonly Regex Apache = new Regex(@"\bapache(?:\s+software)?\s+licen[sc]e\b|\bapache[\s\-]+(?:v\.?\s*)?2(?:\.0)?\b|\bapache\.org/licenses\b", RegexOptions.IgnoreCase);
        static readonly Regex Not = new Regex(@"\b(?:not|never|nor|no longer|cannot|except|unless|until|without|instead of|rather than|other than|formerly|previously|similar to|based on)\b|n't\b", RegexOptions.IgnoreCase);
        static readonly Regex Limits = new Regex(@"\bpersonal use\b|\bnon[\s\-]?commercial\b|\bevaluation\b|\btrial\b|\bdemo\b", RegexOptions.IgnoreCase);
        const int MaxText = 20000;
        const string NotAdvice = " The full licence is what counts; this isn't legal advice.";

        // true = the text names it; null = it's named, but as something the font is not (or no longer) under
        static bool? Names(Regex what, string text)
        {
            var m = what.Match(text); if (!m.Success) return false;
            int from = Math.Max(text.LastIndexOfAny(new[] { '.', ';', '\n', '\r', '!', '?' }, Math.Max(0, m.Index - 1)) + 1, m.Index - 120);
            if (from < 0 || from > m.Index) from = 0;
            return Not.IsMatch(text.Substring(from, m.Index - from)) ? (bool?)null : true;
        }
        static LicenceKind FromLink(string url)
        {
            url = (url ?? "").Trim(); if (url.Length == 0 || url.Length > 2000) return LicenceKind.NotSaid;
            Uri u; if (!Uri.TryCreate(url.Contains("://") ? url : "http://" + url, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return LicenceKind.Unknown;
            var host = u.Host.ToLowerInvariant(); if (host.StartsWith("www.")) host = host.Substring(4);
            if (host == "openfontlicense.org" || (host == "scripts.sil.org" && Regex.IsMatch(u.AbsolutePath, @"^/(?:cms/scripts/page\.php)?(?:OFL\w*)?$", RegexOptions.IgnoreCase) && Regex.IsMatch(url, @"\bOFL", RegexOptions.IgnoreCase))) return LicenceKind.Ofl;
            if (host == "apache.org" && u.AbsolutePath.StartsWith("/licenses/LICENSE-2.0", StringComparison.OrdinalIgnoreCase)) return LicenceKind.Apache;
            return LicenceKind.Unknown;
        }
        // name table: 13 = licence, 14 = its link, 0 = copyright, 8 / 9 = the maker / designer
        public static LicenceNote Licence(string licence, string link, string copyright, string maker)
        {
            Func<string, string> cut = s => { s = (s ?? "").Trim(); return s.Length > MaxText ? s.Substring(0, MaxText) : s; };
            licence = cut(licence); copyright = cut(copyright);
            var who = Features.Label(maker); var ask = "ask the maker" + (who == null ? "" : " (" + who + ")");
            bool? ofl = Names(Ofl, licence), apache = Names(Apache, licence); string where = "Its licence text names";
            if (ofl == false && apache == false && licence.Length == 0)   // no licence text: its link, then the copyright line
            {
                var k = FromLink(link); where = "Its licence link is for";
                if (k == LicenceKind.Ofl) ofl = true; else if (k == LicenceKind.Apache) apache = true;
                else if (k == LicenceKind.NotSaid) { ofl = Names(Ofl, copyright); apache = Names(Apache, copyright); where = "Its copyright line names"; }
                else return new LicenceNote { Kind = LicenceKind.Unknown, Text = "Not a licence Hallow Fonts knows. Read it at the link below, and " + ask + " if anything is unclear." };
            }
            if (ofl == false && apache == false)
                return licence.Length == 0 ? new LicenceNote { Kind = LicenceKind.NotSaid, Text = "The font doesn't say. Before you share it or use it in something you publish, " + ask + "." }
                    : new LicenceNote { Kind = LicenceKind.Unknown, Text = "Not a licence Hallow Fonts knows. Read the text above, and " + ask + " if anything is unclear." };
            if (ofl != false && apache != false) return new LicenceNote { Kind = LicenceKind.Unclear, Text = "It names more than one licence. Read what the font says, or " + ask + "." };
            if (ofl == null || apache == null || Limits.IsMatch(licence) || Limits.IsMatch(copyright))
                return new LicenceNote { Kind = LicenceKind.Unclear, Text = "It mentions the " + (ofl != false ? "SIL Open Font License" : "Apache License") + ", but with conditions. Read what the font says, or " + ask + "." };
            return ofl == true ? new LicenceNote { Kind = LicenceKind.Ofl, Text = where + " the SIL Open Font License. That licence generally allows use in any work, paid work too, and sharing the font with its licence, but not selling it by itself." + NotAdvice }
                : new LicenceNote { Kind = LicenceKind.Apache, Text = where + " the Apache License. That licence generally allows use, changes and sharing, paid work too, when its text and notices are kept." + NotAdvice };
        }
        public static LicenceNote Licence(FontFace f) { return Licence(f.License, f.LicenseUrl, f.Copyright, f.Manufacturer ?? f.Designer); }

        // ---- OS/2: code pages (version 1 and later) and Unicode ranges
        public static uint[] ReadCodePages(BE r)
        {
            long[] tb; if (r.Tables == null || !r.Tables.TryGetValue("OS/2", out tb) || tb[1] < 86 || tb[0] + 86 > r.Length || r.U16(tb[0]) < 1) return null;
            return new[] { r.U32(tb[0] + 78), r.U32(tb[0] + 82) };
        }
        // bit | code page | name
        const string Pages = "0|1252|Western European;1|1250|Central European;2|1251|Cyrillic;3|1253|Greek;4|1254|Turkish;5|1255|Hebrew;6|1256|Arabic;7|1257|Baltic;8|1258|Vietnamese;16|874|Thai;17|932|Japanese;18|936|Simplified Chinese;" +
            "19|949|Korean;20|950|Traditional Chinese;21|1361|Korean Johab;29||Macintosh Roman;30||OEM characters;31||Symbols;48|869|DOS Greek;49|866|DOS Russian;50|865|DOS Nordic;51|864|DOS Arabic;52|863|DOS Canadian French;53|862|DOS Hebrew;" +
            "54|861|DOS Icelandic;55|860|DOS Portuguese;56|857|DOS Turkish;57|855|DOS Cyrillic;58|852|DOS Central European;59|775|DOS Baltic;60|737|DOS Greek;61|708|DOS Arabic;62|850|DOS Western European;63|437|DOS US";
        public static List<string> CodePages(uint[] bits)
        {
            var l = new List<string>(); if (bits == null || bits.Length < 2) return l;
            foreach (var p in Pages.Split(';')) { var x = p.Split('|'); if (Bit(bits, int.Parse(x[0]))) l.Add(x[2] + (x[1].Length == 0 ? "" : " (" + x[1] + ")")); }
            return l;
        }
        const string Ranges = "0,1,2,3,29|Latin;7,30|Greek;8|Coptic;9|Cyrillic;10|Armenian;11|Hebrew;13,63,67|Arabic;71|Syriac;72|Thaana;14|N'Ko;15|Devanagari;16|Bengali;17|Gurmukhi;18|Gujarati;19|Oriya;20|Tamil;21|Telugu;22|Kannada;23|Malayalam;73|Sinhala;24|Thai;25|Lao;" +
            "70|Tibetan;74|Myanmar;26|Georgian;75|Ethiopic;76|Cherokee;77|Canadian syllabics;78|Ogham;79|Runic;80|Khmer;81|Mongolian;83|Yi;28,52,56|Hangul;49,50|Kana;51|Bopomofo;59|CJK ideographs;12|Vai;27|Balinese;53|Phags-pa;58|Phoenician;84|Philippine scripts;85|Old Italic;86|Gothic;" +
            "87|Deseret;93|Limbu;94|Tai Le;95|New Tai Lue;96|Buginese;97|Glagolitic;98|Tifinagh;100|Syloti Nagri;101|Linear B;103|Ugaritic;104|Old Persian;105|Shavian;106|Osmanya;107|Cypriot;108|Kharoshthi;110|Cuneiform;112|Sundanese;113|Lepcha;114|Ol Chiki;115|Saurashtra;116|Kayah Li;" +
            "117|Rejang;118|Cham;121|Ancient Anatolian;82|Braille";
        public static List<string> DeclaredScripts(uint[] bits)
        {
            var l = new List<string>(); if (bits == null || bits.Length < 4) return l;
            foreach (var p in Ranges.Split(';')) { var x = p.Split('|'); if (x[0].Split(',').Any(b => Bit(bits, int.Parse(b)))) l.Add(x[1]); }
            return l;
        }
        static bool Bit(uint[] bits, int n) { return ((bits[n / 32] >> (n % 32)) & 1) != 0; }
        // the first few, and how many more
        public static string Some(IList<string> list, int max) { return list.Count == 0 ? "-" : list.Count <= max + 1 ? string.Join(", ", list) : string.Join(", ", list.Take(max)) + " and " + (list.Count - max) + " more"; }
    }
}
