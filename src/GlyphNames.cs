// Hallow Fonts 1.6 - glyph names ("Euro", "Aacute", "uni20B4") for the character map: from the post table (format 1: the standard
// Macintosh names, format 2: the font's own list, format 3: none) or, for PostScript outlines, the CFF table's charset. Font files are
// untrusted: every offset and count is checked, sizes are limited, and a damaged table gives the names that could be read or none.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HallowFonts
{
    public class GlyphNames
    {
        string[] names = new string[0];               // by glyph number
        public Dictionary<int, int> Map = new Dictionary<int, int>();   // character -> glyph number
        public string From;                           // "post" / "CFF"; null = the font has no glyph names
        public bool Cid;                              // a CID-keyed CFF font: numbered glyphs, no names
        public bool Any { get { return names.Length > 0; } }
        public string Name(int glyph) { return glyph >= 0 && glyph < names.Length ? names[glyph] : null; }
        public int GlyphOf(int cp) { int g; return Map.TryGetValue(cp, out g) ? g : -1; }
        public string Of(int cp) { return Name(GlyphOf(cp)); }

        const int MaxPost = 34 + 2 * 65536 + 256 * 65536, MaxStrings = 8 * 1024 * 1024, MaxName = 100;
        public static GlyphNames Read(BE r)
        {
            var g = new GlyphNames(); long[] tb;
            if (r.Tables == null) return g;
            if (r.Tables.TryGetValue("post", out tb)) { g.names = Post(r, tb[0], Math.Min(tb[1], r.Length - tb[0])); if (g.Any) g.From = "post"; }
            if (!g.Any && r.Tables.TryGetValue("CFF ", out tb)) { g.names = Cff(r, tb[0], Math.Min(tb[1], r.Length - tb[0]), out g.Cid); if (g.Any) g.From = "CFF"; }
            if (r.Tables.TryGetValue("cmap", out tb)) g.Map = OpenType.CharGlyphs(r, tb[0]);
            return g;
        }
        // PostScript names are plain ASCII without spaces; anything else is shown as ?
        static string Clean(byte[] b, int at, int n)
        {
            if (n <= 0) return null;
            var sb = new StringBuilder(); for (int i = 0; i < n && i < MaxName; i++) sb.Append(b[at + i] > 0x20 && b[at + i] < 0x7F ? (char)b[at + i] : '?');
            return sb.ToString();
        }
        static readonly string[] None = new string[0];

        static string[] Post(BE r, long at, long len)
        {
            if (len < 32) return None;
            uint ver = r.U32(at);
            if (ver == 0x00010000) return Mac.ToArray();
            if (ver != 0x00020000 || len < 34) return None;   // 3 = no names; 2.5 and 4 are long gone
            var b = r.Bytes(at, (int)Math.Min(len, MaxPost)); if (b == null) return None;
            int n = Math.Min((b[32] << 8) | b[33], (b.Length - 34) / 2);
            var own = new List<string>();
            for (int p = 34 + 2 * n; p < b.Length && own.Count < 65536; ) { int k = b[p]; if (p + 1 + k > b.Length) break; own.Add(Clean(b, p + 1, k)); p += 1 + k; }
            var res = new string[n];
            for (int i = 0; i < n; i++) { int k = (b[34 + 2 * i] << 8) | b[35 + 2 * i]; res[i] = k < Mac.Length ? Mac[k] : k - Mac.Length < own.Count ? own[k - Mac.Length] : null; }
            return res.Any(x => x != null) ? res : None;
        }

        // ---- CFF 1: header, then the Name, Top DICT and String INDEXes; the Top DICT says where the charset and CharStrings are
        class Index
        {
            public int Count, Size; public long Offsets, Data, End;   // relative to the table
            public bool Item(BE r, long at, int i, out long from, out long n)
            {
                from = n = 0; if (i < 0 || i >= Count) return false;
                long a = Off(r, at, i), b = Off(r, at, i + 1);
                if (a < 1 || b < a || Data + b > End) return false;
                from = Data + a; n = b - a; return true;
            }
            public long Off(BE r, long at, int i) { long v = 0; for (int k = 0; k < Size; k++) v = (v << 8) | r.U8(at + Offsets + (long)i * Size + k); return v; }
        }
        static Index ReadIndex(BE r, long at, long len, long o)
        {
            if (o < 4 || o + 2 > len) return null;
            var x = new Index { Count = r.U16(at + o) }; if (x.Count == 0) { x.End = o + 2; return x; }
            if (o + 3 > len) return null;
            x.Size = r.U8(at + o + 2); x.Offsets = o + 3; if (x.Size < 1 || x.Size > 4) return null;
            x.Data = x.Offsets + (x.Count + 1L) * x.Size - 1; if (x.Data + 1 > len) return null;   // offsets count from 1
            long last = x.Off(r, at, x.Count); if (last < 1 || x.Data + last > len) return null;
            x.End = x.Data + last; return x;
        }
        static string[] Cff(BE r, long at, long len, out bool cid)
        {
            cid = false;
            if (len < 8 || r.U8(at) != 1) return None;
            var name = ReadIndex(r, at, len, r.U8(at + 2)); if (name == null) return None;
            var top = ReadIndex(r, at, len, name.End); if (top == null) return None;
            var strings = ReadIndex(r, at, len, top.End); if (strings == null) return None;
            long o, n; if (!top.Item(r, at, 0, out o, out n) || n > 65536) return None;
            var ops = TopDict(r.Bytes(at + o, (int)n)); if (ops == null) return None;
            if (ops.ContainsKey(1230)) { cid = true; return None; }
            long cs, set; if (!ops.TryGetValue(17, out cs)) return None;
            var glyphs = ReadIndex(r, at, len, cs); if (glyphs == null || glyphs.Count == 0) return None;
            if (!ops.TryGetValue(15, out set)) set = 0;
            var sids = Charset(r, at, len, set, glyphs.Count); if (sids == null) return None;
            // the font's own strings, read in one go
            byte[] sb = null; long sAt = 0;
            if (strings.Count > 0 && strings.End - strings.Offsets <= MaxStrings) { sAt = strings.Offsets; sb = r.Bytes(at + sAt, (int)(strings.End - sAt)); }
            var res = new string[glyphs.Count];
            for (int g = 0; g < res.Length; g++)
            {
                int sid = sids[g]; if (sid < 0) continue;
                if (sid < Standard.Length) { res[g] = Standard[sid]; continue; }
                int i = sid - Standard.Length; if (sb == null || i >= strings.Count) continue;
                long a = 0, b = 0; int p = i * strings.Size; for (int k = 0; k < strings.Size; k++) { a = (a << 8) | sb[p + k]; b = (b << 8) | sb[p + strings.Size + k]; }
                long from = strings.Data + a - sAt; if (a < 1 || b < a || strings.Data + b > strings.End) continue;
                res[g] = Clean(sb, (int)from, (int)(b - a));
            }
            return res;
        }
        // operator -> its last number (two-byte operators are 1200 + the second byte); null = not a DICT
        static Dictionary<int, long> TopDict(byte[] b)
        {
            if (b == null) return null;
            var ops = new Dictionary<int, long>(); long last = 0;
            for (int i = 0; i < b.Length; )
            {
                int v = b[i++];
                if (v <= 21) { int op = v; if (v == 12) { if (i >= b.Length) return null; op = 1200 + b[i++]; } ops[op] = last; last = 0; }
                else if (v == 28) { if (i + 2 > b.Length) return null; last = (short)((b[i] << 8) | b[i + 1]); i += 2; }
                else if (v == 29) { if (i + 4 > b.Length) return null; last = (b[i] << 24) | (b[i + 1] << 16) | (b[i + 2] << 8) | b[i + 3]; i += 4; }
                else if (v == 30) { while (i < b.Length) { int x = b[i++]; if ((x & 0xF) == 0xF || (x >> 4) == 0xF) break; } last = 0; }
                else if (v >= 32 && v <= 246) last = v - 139;
                else if (v >= 247 && v <= 254) { if (i >= b.Length) return null; last = v <= 250 ? (v - 247) * 256 + b[i++] + 108 : -(v - 251) * 256 - b[i++] - 108; }
                // 22-27, 31 and 255 are reserved: skipped
            }
            return ops;
        }
        // each glyph's string number (-1 = not said); glyph 0 is always .notdef
        static int[] Charset(BE r, long at, long len, long o, int glyphs)
        {
            var sids = new int[glyphs]; for (int i = 1; i < glyphs; i++) sids[i] = -1;
            if (o >= 0 && o <= 2)   // the three ready-made ones
            {
                for (int i = 1; i < glyphs; i++) { if (o == 0) { if (i <= 228) sids[i] = i; } else { var t = o == 1 ? Expert : ExpertSubset; if (i < t.Length) sids[i] = t[i]; } }
                return sids;
            }
            if (o < 4 || o >= len) return null;
            int fmt = r.U8(at + o); long p = o + 1; int g = 1;
            if (fmt == 0) { for (; g < glyphs && p + 2 <= len; g++, p += 2) sids[g] = r.U16(at + p); return sids; }
            if (fmt != 1 && fmt != 2) return null;
            int size = fmt == 1 ? 3 : 4;
            for (; g < glyphs && p + size <= len; p += size)
            {
                int first = r.U16(at + p), left = fmt == 1 ? r.U8(at + p + 2) : r.U16(at + p + 2);
                for (int k = 0; k <= left && g < glyphs; k++, g++) sids[g] = first + k;
            }
            return sids;
        }
        static int[] Runs(params int[] fromTo) { var l = new List<int>(); for (int i = 0; i < fromTo.Length; i += 2) for (int v = fromTo[i]; v <= fromTo[i + 1]; v++) l.Add(v); return l.ToArray(); }
        public static readonly int[] Expert = Runs(0, 1, 229, 238, 13, 15, 99, 99, 239, 248, 27, 28, 249, 266, 109, 110, 267, 318, 158, 158, 155, 155, 163, 163, 319, 326, 150, 150, 164, 164, 169, 169, 327, 378);
        public static readonly int[] ExpertSubset = Runs(0, 1, 231, 232, 235, 238, 13, 15, 99, 99, 239, 248, 27, 28, 249, 251, 253, 266, 109, 110, 267, 270, 272, 272, 300, 302, 305, 305, 314, 315, 158, 158, 155, 155, 163, 163, 320, 326, 150, 150, 164, 164, 169, 169, 327, 346);

        // the 258 standard Macintosh glyph names, in the order the post table numbers them
        public static readonly string[] Mac = (".notdef .null nonmarkingreturn space exclam quotedbl numbersign dollar percent ampersand quotesingle parenleft parenright asterisk plus comma hyphen period slash " +
            "zero one two three four five six seven eight nine colon semicolon less equal greater question at A B C D E F G H I J K L M N O P Q R S T U V W X Y Z bracketleft backslash bracketright asciicircum underscore grave " +
            "a b c d e f g h i j k l m n o p q r s t u v w x y z braceleft bar braceright asciitilde Adieresis Aring Ccedilla Eacute Ntilde Odieresis Udieresis aacute agrave acircumflex adieresis atilde aring ccedilla eacute egrave " +
            "ecircumflex edieresis iacute igrave icircumflex idieresis ntilde oacute ograve ocircumflex odieresis otilde uacute ugrave ucircumflex udieresis dagger degree cent sterling section bullet paragraph germandbls registered copyright " +
            "trademark acute dieresis notequal AE Oslash infinity plusminus lessequal greaterequal yen mu partialdiff summation product pi integral ordfeminine ordmasculine Omega ae oslash questiondown exclamdown logicalnot radical florin " +
            "approxequal Delta guillemotleft guillemotright ellipsis nonbreakingspace Agrave Atilde Otilde OE oe endash emdash quotedblleft quotedblright quoteleft quoteright divide lozenge ydieresis Ydieresis fraction currency guilsinglleft " +
            "guilsinglright fi fl daggerdbl periodcentered quotesinglbase quotedblbase perthousand Acircumflex Ecircumflex Aacute Edieresis Egrave Iacute Icircumflex Idieresis Igrave Oacute Ocircumflex apple Ograve Uacute Ucircumflex Ugrave " +
            "dotlessi circumflex tilde macron breve dotaccent ring cedilla hungarumlaut ogonek caron Lslash lslash Scaron scaron Zcaron zcaron brokenbar Eth eth Yacute yacute Thorn thorn minus multiply onesuperior twosuperior threesuperior " +
            "onehalf onequarter threequarters franc Gbreve gbreve Idotaccent Scedilla scedilla Cacute cacute Ccaron ccaron dcroat").Split(' ');
        // CFF's 391 standard strings
        public static readonly string[] Standard = (".notdef space exclam quotedbl numbersign dollar percent ampersand quoteright parenleft parenright asterisk plus comma hyphen period slash zero one two three four five six seven eight nine " +
            "colon semicolon less equal greater question at A B C D E F G H I J K L M N O P Q R S T U V W X Y Z bracketleft backslash bracketright asciicircum underscore quoteleft a b c d e f g h i j k l m n o p q r s t u v w x y z " +
            "braceleft bar braceright asciitilde exclamdown cent sterling fraction yen florin section currency quotesingle quotedblleft guillemotleft guilsinglleft guilsinglright fi fl endash dagger daggerdbl periodcentered paragraph bullet " +
            "quotesinglbase quotedblbase quotedblright guillemotright ellipsis perthousand questiondown grave acute circumflex tilde macron breve dotaccent dieresis ring cedilla hungarumlaut ogonek caron emdash AE ordfeminine Lslash Oslash OE " +
            "ordmasculine ae dotlessi lslash oslash oe germandbls onesuperior logicalnot mu trademark Eth onehalf plusminus Thorn onequarter divide brokenbar degree thorn threequarters twosuperior registered minus eth multiply threesuperior " +
            "copyright Aacute Acircumflex Adieresis Agrave Aring Atilde Ccedilla Eacute Ecircumflex Edieresis Egrave Iacute Icircumflex Idieresis Igrave Ntilde Oacute Ocircumflex Odieresis Ograve Otilde Scaron Uacute Ucircumflex Udieresis " +
            "Ugrave Yacute Ydieresis Zcaron aacute acircumflex adieresis agrave aring atilde ccedilla eacute ecircumflex edieresis egrave iacute icircumflex idieresis igrave ntilde oacute ocircumflex odieresis ograve otilde scaron uacute " +
            "ucircumflex udieresis ugrave yacute ydieresis zcaron exclamsmall Hungarumlautsmall dollaroldstyle dollarsuperior ampersandsmall Acutesmall parenleftsuperior parenrightsuperior twodotenleader onedotenleader zerooldstyle " +
            "oneoldstyle twooldstyle threeoldstyle fouroldstyle fiveoldstyle sixoldstyle sevenoldstyle eightoldstyle nineoldstyle commasuperior threequartersemdash periodsuperior questionsmall asuperior bsuperior centsuperior dsuperior " +
            "esuperior isuperior lsuperior msuperior nsuperior osuperior rsuperior ssuperior tsuperior ff ffi ffl parenleftinferior parenrightinferior Circumflexsmall hyphensuperior Gravesmall Asmall Bsmall Csmall Dsmall Esmall Fsmall " +
            "Gsmall Hsmall Ismall Jsmall Ksmall Lsmall Msmall Nsmall Osmall Psmall Qsmall Rsmall Ssmall Tsmall Usmall Vsmall Wsmall Xsmall Ysmall Zsmall colonmonetary onefitted rupiah Tildesmall exclamdownsmall centoldstyle Lslashsmall " +
            "Scaronsmall Zcaronsmall Dieresissmall Brevesmall Caronsmall Dotaccentsmall Macronsmall figuredash hypheninferior Ogoneksmall Ringsmall Cedillasmall questiondownsmall oneeighth threeeighths fiveeighths seveneighths onethird " +
            "twothirds zerosuperior foursuperior fivesuperior sixsuperior sevensuperior eightsuperior ninesuperior zeroinferior oneinferior twoinferior threeinferior fourinferior fiveinferior sixinferior seveninferior eightinferior " +
            "nineinferior centinferior dollarinferior periodinferior commainferior Agravesmall Aacutesmall Acircumflexsmall Atildesmall Adieresissmall Aringsmall AEsmall Ccedillasmall Egravesmall Eacutesmall Ecircumflexsmall Edieresissmall " +
            "Igravesmall Iacutesmall Icircumflexsmall Idieresissmall Ethsmall Ntildesmall Ogravesmall Oacutesmall Ocircumflexsmall Otildesmall Odieresissmall OEsmall Oslashsmall Ugravesmall Uacutesmall Ucircumflexsmall Udieresissmall " +
            "Yacutesmall Thornsmall Ydieresissmall 001.000 001.001 001.002 001.003 Black Bold Book Light Medium Regular Roman Semibold").Split(' ');
    }
}
