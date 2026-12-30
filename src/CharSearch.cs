// Hallow Fonts 1.2 - searching a face's character map: type the character itself, its code (U+20AC, 20ac, 0x20AC; the start of a code
// lists that block), or words of its name. Names come from Windows' own Unicode name list - getuname.dll, the one Character Map uses -
// when it's there (Basic Multilingual Plane only); otherwise search works by character and code. 1.6: also the font's own glyph names.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace HallowFonts
{
    public static class CharSearch
    {
        [DllImport("getuname.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int GetUName(ushort wCharCode, StringBuilder lpBuf);

        static bool? have;
        static readonly Dictionary<int, string> names = new Dictionary<int, string>();
        // tests and --snap can hand in their own names (null = Windows' list)
        public static Func<int, string> NameSource;

        // the character's name ("Euro Sign"), or null when it isn't known
        public static string Name(int cp)
        {
            if (NameSource != null) return NameSource(cp);
            lock (names)
            {
                string n; if (names.TryGetValue(cp, out n)) return n;
                n = null;
                if (cp >= 0 && cp <= 0xFFFF && have != false)
                {
                    try
                    {
                        var sb = new StringBuilder(256); int len = GetUName((ushort)cp, sb); have = true;
                        n = len > 0 ? sb.ToString(0, Math.Min(len, sb.Length)) : null;
                        if (n != null && (n.Length == 0 || n.StartsWith("Undefined", StringComparison.OrdinalIgnoreCase))) n = null;
                    }
                    catch (DllNotFoundException) { have = false; }
                    catch (EntryPointNotFoundException) { have = false; }
                    catch { }
                }
                names[cp] = n; return n;
            }
        }
        public static bool NamesAvailable { get { if (NameSource != null) return true; Name('A'); return have == true; } }

        static readonly Regex Code = new Regex(@"^(?:u\+|U\+|0x|0X|\\u|&#x)?([0-9a-fA-F]{2,6});?$");
        // the characters (from this face's list) that match the search, best first: the character itself, an exact code, codes
        // that start with it, then names with every word
        public static List<int> Find(IList<int> chars, string query) { return Find(chars, query, null); }
        // 1.6: glyphName gives the font's own name for a character's glyph ("Aacute", "uni20B4"; null = none): a whole name comes right
        // after exact codes, the start of one last
        public static List<int> Find(IList<int> chars, string query, Func<int, string> glyphName)
        {
            var q = (query ?? "").Trim();
            if (q.Length == 0) return chars.ToList();
            var exact = new List<int>(); var prefix = new List<int>(); var named = new List<int>();
            var set = new HashSet<int>(chars);
            // the character itself (one character, or a surrogate pair)
            if (q.Length == 1 || (q.Length == 2 && char.IsSurrogatePair(q[0], q[1])))
            {
                int cp = char.ConvertToUtf32(q, 0); if (set.Contains(cp)) exact.Add(cp);
            }
            var m = Code.Match(q);
            bool codeLike = m.Success && (Regex.IsMatch(q, @"^(u\+|0x|\\u|&#x)", RegexOptions.IgnoreCase) || Regex.IsMatch(q, "[0-9]"));   // "face" is a word; "U+face", "00fe", "20ac" are codes
            if (m.Success && codeLike)
            {
                var hex = m.Groups[1].Value.ToUpperInvariant();
                int v; if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) && set.Contains(v) && !exact.Contains(v)) exact.Add(v);
                // the start of a code lists that block: 20A -> U+20A0..U+20AF (two digits is just that code)
                if (hex.Length >= 3) foreach (var c in chars) { if (exact.Contains(c)) continue; var h = c.ToString(c > 0xFFFF ? "X5" : "X4"); if (h.Length > hex.Length && h.StartsWith(hex, StringComparison.Ordinal)) prefix.Add(c); }
            }
            // decimal ("8364") too, as Alt codes are decimal
            int dec; if (Regex.IsMatch(q, "^[0-9]{2,7}$") && int.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out dec) && set.Contains(dec) && !exact.Contains(dec)) exact.Add(dec);
            // names: every word
            var words = Regex.Split(q.ToLowerInvariant(), @"[\s\-_]+").Where(w => w.Length > 0).ToList();
            if (words.Count > 0 && !codeLike)
                foreach (var c in chars)
                {
                    if (exact.Contains(c)) continue;
                    var n = Name(c); if (n == null) continue;
                    var low = n.ToLowerInvariant();
                    if (words.All(w => Regex.IsMatch(low, @"(^|[\s\-])" + Regex.Escape(w)))) named.Add(c);
                }
            var glyph = new List<int>(); var glyphStart = new List<int>();
            if (glyphName != null && !q.Any(char.IsWhiteSpace))
                foreach (var c in chars)
                {
                    var g = glyphName(c); if (g == null || !g.StartsWith(q, StringComparison.OrdinalIgnoreCase)) continue;
                    if (g.Length == q.Length) glyph.Insert(g == q ? 0 : glyph.Count, c);   // "Aacute" before "aacute" when that's what was typed
                    else if (q.Length > 1) glyphStart.Add(c);
                }
            return exact.Concat(glyph).Concat(prefix).Concat(named.Except(prefix)).Concat(glyphStart).Distinct().ToList();
        }
    }
}
