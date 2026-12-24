// Hallow Fonts 1.5 - the Unicode blocks of a face's character map: which blocks it has characters in and how many (nothing else is
// offered), and the characters of one of them. Works on the map's own list, so the numbers are what the map shows.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HallowFonts
{
    public class CharBlock
    {
        public int First, Last, Count; public string Name;
        public string Range { get { return Bits.CharName(First) + " - " + Bits.CharName(Last); } }
        public string Label { get { return Name + "  (" + Count.ToString("N0", CultureInfo.InvariantCulture) + ")"; } }
        public override string ToString() { return Label; }   // the picker's text (and what typing in it looks for)
    }
    public static partial class CharBlocks
    {
        public const int None = -1, Outside = 0x110000;   // no block picked; the "block" of characters that are in none
        static List<CharBlock> all;
        public static List<CharBlock> All
        {
            get
            {
                if (all != null) return all;
                var l = new List<CharBlock>();
                foreach (var line in Table.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int dash = line.IndexOf('-'), sp = line.IndexOf(' ');
                    l.Add(new CharBlock { First = int.Parse(line.Substring(0, dash), NumberStyles.HexNumber, CultureInfo.InvariantCulture), Last = int.Parse(line.Substring(dash + 1, sp - dash - 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture), Name = line.Substring(sp + 1) });
                }
                return all = l;
            }
        }
        // the block a character is in (null = none)
        public static CharBlock Of(int cp)
        {
            var l = All; int lo = 0, hi = l.Count - 1;
            while (lo <= hi) { int m = (lo + hi) / 2; if (cp < l[m].First) hi = m - 1; else if (cp > l[m].Last) lo = m + 1; else return l[m]; }
            return null;
        }
        // only the blocks these characters are in, in Unicode order, with how many are in each
        public static List<CharBlock> Covered(IEnumerable<int> chars)
        {
            var found = new Dictionary<int, CharBlock>(); CharBlock cur = null, src = null;
            foreach (var cp in chars ?? new int[0])
            {
                if (src == null || cp < src.First || cp > src.Last)   // characters come in order, so mostly the same block as the last one
                {
                    src = Of(cp); int key = src == null ? Outside : src.First;
                    if (!found.TryGetValue(key, out cur)) found[key] = cur = src == null ? new CharBlock { First = Outside, Last = Outside, Name = "Not in a named block" } : new CharBlock { First = src.First, Last = src.Last, Name = src.Name };
                }
                cur.Count++;
            }
            return found.Values.OrderBy(b => b.First).ToList();
        }
        // the characters in the block that starts at "first" (None = all of them), in the order given
        public static List<int> In(IEnumerable<int> chars, int first)
        {
            if (first == None) return chars.ToList();
            if (first == Outside) return chars.Where(c => Of(c) == null).ToList();
            var b = All.FirstOrDefault(x => x.First == first);
            return b == null ? new List<int>() : chars.Where(c => c >= b.First && c <= b.Last).ToList();
        }
    }
}
