// Hallow Fonts - a small, read-only OpenType / TrueType reader (.ttf, .otf, .ttc / .otc). It reads only the tables the app needs:
// name (family, style, designer, version, licence ...), OS/2 (weight, width, embedding flags, PANOSE, family class, Unicode ranges),
// head (revision, dates), post (fixed pitch), fvar (variable axes), maxp (glyph count) and - on demand - cmap (which characters a
// face has). It never writes and never loads the font into Windows; WPF's GlyphTypeface draws the glyphs, this only describes them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HallowFonts
{
    public class VarAxis
    {
        public string Tag; public double Min, Default, Max;
        public override string ToString() { return Tag + " " + Fmt.Num(Min) + "-" + Fmt.Num(Max); }
    }

    // one face as read from the file (a .ttc has several)
    public class FaceInfo
    {
        public int Index;
        public bool Cff;                       // "OTTO": PostScript outlines
        public Dictionary<int, string> Names = new Dictionary<int, string>();
        public int Weight = 400, Width = 5, FsType, FamilyClass, FsSelection, MacStyle, Glyphs;
        public byte[] Panose = new byte[10];
        public uint[] UnicodeRange = new uint[4];
        public string Vendor;
        public bool FixedPitch, Variable, HasOs2;
        public double Revision;
        public DateTime? Created, Modified;
        public List<VarAxis> Axes = new List<VarAxis>();
        public int Instances;
        public string Name(int id) { string s; return Names.TryGetValue(id, out s) ? s : null; }
    }

    public static class OpenType
    {
        public static readonly string[] Extensions = { ".ttf", ".otf", ".ttc", ".otc" };
        public static bool IsFontExt(string path)
        {
            var e = (Path.GetExtension(path ?? "") ?? "").ToLowerInvariant();
            return Extensions.Contains(e);
        }
        // 1.2: what can be installed: the above plus WOFF (.woff - unpacked to .ttf / .otf); .woff2 is recognised so it can be refused with a reason
        public static bool IsInstallable(string path) { return IsFontExt(path) || Woff.IsWoff(path) || Woff.IsWoff2(path); }
        // the font file's bytes as an sfnt stream (a .woff is unpacked in memory)
        public static Stream OpenFont(string path)
        {
            var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var head = new byte[4]; int n = f.Read(head, 0, 4); f.Position = 0;
            if (n == 4 && head[0] == 'w' && head[1] == 'O' && head[2] == 'F')
            {
                using (f) { var all = new byte[f.Length]; int got = 0; while (got < all.Length) { int k = f.Read(all, got, all.Length - got); if (k <= 0) break; got += k; } return new MemoryStream(Woff.ToSfnt(all), false); }
            }
            return f;
        }

        // all faces in the file; throws InvalidDataException for anything that isn't an OpenType font
        public static List<FaceInfo> Read(string path)
        {
            using (var f = OpenFont(path))
                return Read(f);
        }
        public static List<FaceInfo> Read(Stream s)
        {
            var r = new BE(s);
            if (s.Length < 12) throw new InvalidDataException("too small");
            var tag = r.Tag(0);
            if (tag == "wOFF" || tag == "wOF2")   // 1.2: WOFF from a stream
            {
                var all = new byte[s.Length]; s.Position = 0; int got = 0; while (got < all.Length) { int k = s.Read(all, got, all.Length - got); if (k <= 0) break; got += k; }
                return Read(new MemoryStream(Woff.ToSfnt(all), false));
            }
            var list = new List<FaceInfo>();
            if (tag == "ttcf")
            {
                uint n = r.U32(8);
                if (n == 0 || n > 512) throw new InvalidDataException("bad collection");
                for (int i = 0; i < n; i++) { var fi = Face(r, r.U32(12 + 4 * i)); fi.Index = i; list.Add(fi); }
            }
            else list.Add(Face(r, 0));
            return list;
        }

        public static FaceInfo Face(BE r, long at)
        {
            var ver = r.U32(at);
            if (ver != 0x00010000 && ver != 0x4F54544F /*OTTO*/ && ver != 0x74727565 /*true*/) throw new InvalidDataException("not an OpenType font");
            int n = r.U16(at + 4);
            if (n == 0 || n > 200) throw new InvalidDataException("bad table count");
            var tables = new Dictionary<string, long[]>();
            for (int i = 0; i < n; i++)
            {
                long rec = at + 12 + 16 * i;
                var t = r.Tag(rec); long off = r.U32(rec + 8), len = r.U32(rec + 12);
                if (off + len > r.Length + 3) continue;   // a broken record is skipped (some fonts pad the last table)
                tables[t] = new[] { off, len };
            }
            if (!tables.ContainsKey("name") || !(tables.ContainsKey("glyf") || tables.ContainsKey("CFF ") || tables.ContainsKey("CFF2"))) throw new InvalidDataException("missing tables");
            var fi = new FaceInfo { Cff = ver == 0x4F54544F };
            long[] tb;
            ReadNames(r, tables["name"], fi.Names);
            if (tables.TryGetValue("OS/2", out tb) && tb[1] >= 68)
            {
                long o = tb[0]; fi.HasOs2 = true;
                fi.Weight = r.U16(o + 4); fi.Width = r.U16(o + 6); fi.FsType = r.U16(o + 8);
                fi.FamilyClass = r.I16(o + 30);
                for (int i = 0; i < 10; i++) fi.Panose[i] = r.U8(o + 32 + i);
                for (int i = 0; i < 4; i++) fi.UnicodeRange[i] = r.U32(o + 42 + 4 * i);
                fi.Vendor = r.Tag(o + 58).Trim('\0', ' ');
                fi.FsSelection = r.U16(o + 62);
            }
            if (tables.TryGetValue("head", out tb) && tb[1] >= 54)
            {
                fi.Revision = Math.Round(r.I32(tb[0] + 4) / 65536.0, 3);
                fi.Created = MacTime(r.I64(tb[0] + 20)); fi.Modified = MacTime(r.I64(tb[0] + 28));
                fi.MacStyle = r.U16(tb[0] + 44);
            }
            if (tables.TryGetValue("post", out tb) && tb[1] >= 16) fi.FixedPitch = r.U32(tb[0] + 12) != 0;
            if (tables.TryGetValue("maxp", out tb) && tb[1] >= 6) fi.Glyphs = r.U16(tb[0] + 4);
            if (tables.TryGetValue("fvar", out tb) && tb[1] >= 16)
            {
                fi.Variable = true;
                long o = tb[0]; int axesOff = r.U16(o + 4), axisCount = r.U16(o + 8), axisSize = r.U16(o + 10);
                fi.Instances = r.U16(o + 12);
                for (int i = 0; i < axisCount && i < 64; i++)
                {
                    long a = o + axesOff + (long)i * axisSize;
                    if (a + 20 > o + tb[1]) break;
                    fi.Axes.Add(new VarAxis { Tag = r.Tag(a).Trim(), Min = r.I32(a + 4) / 65536.0, Default = r.I32(a + 8) / 65536.0, Max = r.I32(a + 12) / 65536.0 });
                }
            }
            r.Tables = tables;
            return fi;
        }

        static DateTime? MacTime(long secs)
        {
            if (secs <= 0 || secs > 6000000000L) return null;
            try { return new DateTime(1904, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(secs); } catch { return null; }
        }

        // Windows English first, then any Windows language, then Unicode, then Mac Roman
        static void ReadNames(BE r, long[] tb, Dictionary<int, string> into) { ReadNames(r, tb, into, null); }
        // only: just these name IDs (1.6: the font's own names for stylistic sets)
        public static void ReadNames(BE r, long[] tb, Dictionary<int, string> into, HashSet<int> only)
        {
            long o = tb[0]; int count = r.U16(o + 2); long strings = o + r.U16(o + 4);
            var rank = new Dictionary<int, int>();
            for (int i = 0; i < count && i < (only == null ? 2000 : 20000); i++)
            {
                long rec = o + 6 + 12 * i;
                if (rec + 12 > o + tb[1]) break;
                int plat = r.U16(rec), enc = r.U16(rec + 2), lang = r.U16(rec + 4), id = r.U16(rec + 6), len = r.U16(rec + 8), off = r.U16(rec + 10);
                if (only == null ? id > 25 : !only.Contains(id) || len > 1024) continue;
                int score;
                if (plat == 3 && (enc == 1 || enc == 10 || enc == 0)) score = lang == 0x409 ? 4 : 3;
                else if (plat == 0) score = 2;
                else if (plat == 1 && enc == 0) score = lang == 0 ? 1 : 0;
                else continue;
                int have; if (rank.TryGetValue(id, out have) && have >= score) continue;
                var bytes = r.Bytes(strings + off, len); if (bytes == null) continue;
                string s;
                if (plat == 1) { var ch = new char[bytes.Length]; for (int k = 0; k < bytes.Length; k++) ch[k] = (char)bytes[k]; s = new string(ch); }   // Mac Roman ~ Latin-1 for names
                else s = Encoding.BigEndianUnicode.GetString(bytes);
                s = s.Replace("\0", "").Trim();
                if (s.Length == 0) continue;
                into[id] = s; rank[id] = score;
            }
        }

        // ---- cmap: every character the face maps to a real glyph (on demand: the detail view, scripts, compare)
        public static List<int> Characters(string path, int index)
        {
            using (var f = OpenFont(path))
            {
                var r = new BE(f);
                Face(r, FaceAt(r, index));
                long[] tb; if (r.Tables == null || !r.Tables.TryGetValue("cmap", out tb)) return new List<int>();
                var set = CharGlyphs(r, tb[0]).Keys.ToList(); set.Sort(); return set;
            }
        }
        // where a face's table directory is (a .ttc has several)
        public static long FaceAt(BE r, int index)
        {
            if (r.Tag(0) != "ttcf") return 0;
            if (index < 0 || index >= r.U32(8)) throw new InvalidDataException("no such face");
            return r.U32(12 + 4 * index);
        }
        // character -> glyph number. 1.6: a damaged or hostile table whose ranges repeat over and over is cut off (MaxCmapWork), not followed
        const int MaxCmapWork = 2 * 0x110000;
        public static Dictionary<int, int> CharGlyphs(BE r, long o)
        {
            int work = 0;
            int n = r.U16(o + 2);
            long best = -1; int bestScore = -1;
            for (int i = 0; i < n && i < 64; i++)
            {
                long rec = o + 4 + 8 * i; int plat = r.U16(rec), enc = r.U16(rec + 2); long sub = o + r.U32(rec + 4);
                int fmt = r.U16(sub); int score = -1;
                if (plat == 3 && enc == 10 && fmt == 12) score = 6;
                else if (plat == 0 && (enc == 4 || enc == 6) && fmt == 12) score = 5;
                else if (plat == 3 && enc == 1 && fmt == 4) score = 4;
                else if (plat == 0 && fmt == 4) score = 3;
                else if (plat == 3 && enc == 0 && fmt == 4) score = 2;
                if (score > bestScore) { bestScore = score; best = sub; }
            }
            var set = new Dictionary<int, int>();
            if (best < 0) return set;
            int format = r.U16(best);
            if (format == 12)
            {
                uint groups = r.U32(best + 12);
                for (uint g = 0; g < groups && g < 200000 && work < MaxCmapWork; g++)
                {
                    long gr = best + 16 + 12 * g; uint start = r.U32(gr), end = r.U32(gr + 4), glyph = r.U32(gr + 8);
                    if (end > 0x10FFFF || end < start) continue;
                    for (uint c = start; c <= end && work < MaxCmapWork; c++, work++) if (glyph + (c - start) != 0 && !set.ContainsKey((int)c)) set.Add((int)c, (int)Math.Min(glyph + (c - start), int.MaxValue));
                }
            }
            else if (format == 4)
            {
                int segX2 = r.U16(best + 6), seg = segX2 / 2;
                long ends = best + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
                for (int i = 0; i < seg && work < MaxCmapWork; i++)
                {
                    int end = r.U16(ends + 2 * i), start = r.U16(starts + 2 * i), delta = r.I16(deltas + 2 * i), ro = r.U16(ranges + 2 * i);
                    if (start > end) continue;
                    for (int c = start; c <= end && c != 0xFFFF && work < MaxCmapWork; c++, work++)
                    {
                        int glyph;
                        if (ro == 0) glyph = (c + delta) & 0xFFFF;
                        else
                        {
                            long ga = ranges + 2 * i + ro + 2 * (c - start);
                            glyph = r.U16(ga); if (glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                        }
                        if (glyph != 0 && !set.ContainsKey(c)) set.Add(c, glyph);
                    }
                }
            }
            return set;
        }
    }

    // big-endian reads at absolute offsets (out-of-range reads give 0 instead of throwing, so a slightly broken font still lists)
    public class BE
    {
        readonly Stream s; readonly byte[] b8 = new byte[8];
        public Dictionary<string, long[]> Tables;
        public BE(Stream s) { this.s = s; }
        public long Length { get { return s.Length; } }
        bool Get(long at, int n)
        {
            if (at < 0 || at + n > s.Length) { Array.Clear(b8, 0, 8); return false; }
            s.Position = at; int got = 0; while (got < n) { int k = s.Read(b8, got, n - got); if (k <= 0) break; got += k; }
            return got == n;
        }
        public byte U8(long at) { Get(at, 1); return b8[0]; }
        public int U16(long at) { Get(at, 2); return (b8[0] << 8) | b8[1]; }
        public int I16(long at) { return (short)U16(at); }
        public uint U32(long at) { Get(at, 4); return ((uint)b8[0] << 24) | ((uint)b8[1] << 16) | ((uint)b8[2] << 8) | b8[3]; }
        public int I32(long at) { return (int)U32(at); }
        public long I64(long at) { Get(at, 8); long v = 0; for (int i = 0; i < 8; i++) v = (v << 8) | b8[i]; return v; }
        public string Tag(long at) { Get(at, 4); return new string(new[] { (char)b8[0], (char)b8[1], (char)b8[2], (char)b8[3] }); }
        public byte[] Bytes(long at, int n)
        {
            if (n < 0 || at < 0 || at + n > s.Length) return null;
            var b = new byte[n]; s.Position = at; int got = 0; while (got < n) { int k = s.Read(b, got, n - got); if (k <= 0) break; got += k; }
            return b;
        }
    }
}
