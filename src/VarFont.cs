// Hallow Fonts 1.2 - variable fonts drawn at any point of their design space, for the axis sliders on a family's page. WPF (and the
// DirectWrite it ships with on .NET Framework) only draws a variable font's default or named styles, so this reads the outlines itself:
// fvar (axes and named instances), avar (axis mapping), glyf / loca (TrueType outlines, simple and composite), gvar (the per-glyph
// deltas: shared and private point numbers, intermediate regions, and IUP - untouched points interpolated), hmtx plus gvar's phantom
// points (the advance widths at those settings) and cmap. The result is a WPF Geometry; nothing is installed or loaded into Windows.
// CFF2 (PostScript-outline) variable fonts aren't drawn here - their axes and named styles are still listed. No kerning (GPOS) and no
// shaping: it's a preview of the letters, not a text engine.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace HallowFonts
{
    public class VarAxisInfo { public string Tag, Name; public double Min, Default, Max; public bool Hidden; }
    public class VarInstance { public string Name; public double[] Coords; }

    public class VarFont
    {
        readonly byte[] b;
        readonly Dictionary<string, int[]> t = new Dictionary<string, int[]>();
        public int UnitsPerEm = 1000, Ascender, Descender, Glyphs;
        public List<VarAxisInfo> Axes = new List<VarAxisInfo>();
        public List<VarInstance> Instances = new List<VarInstance>();
        public bool CanDraw;          // TrueType outlines (glyf) - CFF2 can't be drawn here
        public bool HasGvar;
        int numHMetrics, locFormat;
        Dictionary<int, int> cmap;
        List<double[]>[] avar;        // per axis: (from, to) pairs in normalized units

        // ---- reading
        int U8(int at) { return at >= 0 && at < b.Length ? b[at] : 0; }
        int U16(int at) { return at >= 0 && at + 1 < b.Length ? (b[at] << 8) | b[at + 1] : 0; }
        int I16(int at) { return (short)U16(at); }
        int I8(int at) { return (sbyte)U8(at); }
        uint U32(int at) { return at >= 0 && at + 3 < b.Length ? ((uint)b[at] << 24) | ((uint)b[at + 1] << 16) | ((uint)b[at + 2] << 8) | b[at + 3] : 0; }
        double Fixed(int at) { return (int)U32(at) / 65536.0; }
        double F2(int at) { return I16(at) / 16384.0; }
        string Tag(int at) { return at >= 0 && at + 3 < b.Length ? Encoding.ASCII.GetString(b, at, 4) : ""; }
        int T(string tag) { int[] x; return t.TryGetValue(tag, out x) ? x[0] : -1; }
        int TLen(string tag) { int[] x; return t.TryGetValue(tag, out x) ? x[1] : 0; }

        static readonly Dictionary<string, VarFont> cache = new Dictionary<string, VarFont>(StringComparer.OrdinalIgnoreCase);
        // the face's variation data (null when it isn't a variable font or can't be read); cached per file and face
        public static VarFont Load(string path, int index)
        {
            var key = path + "#" + index;
            lock (cache)
            {
                VarFont v; if (cache.TryGetValue(key, out v)) return v;
                try
                {
                    byte[] data; using (var s = OpenType.OpenFont(path)) { var ms = new MemoryStream(); s.CopyTo(ms); data = ms.ToArray(); }
                    v = FromBytes(data, index);
                }
                catch { v = null; }
                cache[key] = v; return v;
            }
        }
        public static VarFont FromBytes(byte[] data, int index)
        {
            var v = new VarFont(data, index);
            return v.Axes.Count == 0 ? null : v;
        }
        VarFont(byte[] data, int index)
        {
            b = data;
            int at = 0;
            if (Tag(0) == "ttcf") at = (int)U32(12 + 4 * index);
            int n = U16(at + 4);
            for (int i = 0; i < n && i < 200; i++) { int rec = at + 12 + 16 * i; t[Tag(rec)] = new[] { (int)U32(rec + 8), (int)U32(rec + 12) }; }
            int head = T("head"), hhea = T("hhea"), maxp = T("maxp");
            if (head >= 0) { UnitsPerEm = Math.Max(16, U16(head + 18)); locFormat = I16(head + 50); }
            if (hhea >= 0) { Ascender = I16(hhea + 4); Descender = I16(hhea + 6); numHMetrics = U16(hhea + 34); }
            if (maxp >= 0) Glyphs = U16(maxp + 4);
            if (Ascender == 0) Ascender = UnitsPerEm * 8 / 10;
            ReadFvar(); ReadAvar();
            HasGvar = T("gvar") >= 0;
            CanDraw = T("glyf") >= 0 && T("loca") >= 0 && T("hmtx") >= 0;
        }

        // ---- fvar: the axes (with their names) and the named instances
        void ReadFvar()
        {
            int o = T("fvar"); if (o < 0 || TLen("fvar") < 16) return;
            int axesOff = U16(o + 4), count = U16(o + 8), axisSize = U16(o + 10), instCount = U16(o + 12), instSize = U16(o + 14);
            for (int i = 0; i < count && i < 64; i++)
            {
                int a = o + axesOff + i * axisSize;
                var ax = new VarAxisInfo { Tag = Tag(a).Trim(), Min = Fixed(a + 4), Default = Fixed(a + 8), Max = Fixed(a + 12), Hidden = (U16(a + 16) & 1) != 0 };
                ax.Name = Name(U16(a + 18)) ?? FriendlyAxis(ax.Tag);
                if (ax.Min > ax.Default) ax.Min = ax.Default; if (ax.Max < ax.Default) ax.Max = ax.Default;
                Axes.Add(ax);
            }
            int instAt = o + axesOff + count * axisSize;
            for (int i = 0; i < instCount && i < 1000; i++)
            {
                int p = instAt + i * instSize;
                var c = new double[count]; for (int k = 0; k < count; k++) c[k] = Fixed(p + 4 + 4 * k);
                Instances.Add(new VarInstance { Name = Name(U16(p)) ?? ("Style " + (i + 1)), Coords = c });
            }
        }
        // the usual names for the registered axes (when the font doesn't name them)
        public static string FriendlyAxis(string tag)
        {
            switch (tag)
            {
                case "wght": return "Weight"; case "wdth": return "Width"; case "slnt": return "Slant"; case "ital": return "Italic"; case "opsz": return "Optical size";
                case "GRAD": return "Grade"; case "XTRA": return "Counter width"; case "YOPQ": return "Thin stroke"; case "XOPQ": return "Thick stroke";
                default: return tag;
            }
        }
        // name table: Windows English first, then any Windows / Unicode entry
        public string Name(int id)
        {
            int o = T("name"); if (o < 0) return null;
            int count = U16(o + 2), strings = o + U16(o + 4); string best = null; int bestScore = -1;
            for (int i = 0; i < count && i < 4000; i++)
            {
                int rec = o + 6 + 12 * i;
                int plat = U16(rec), enc = U16(rec + 2), lang = U16(rec + 4), nid = U16(rec + 6), len = U16(rec + 8), off = U16(rec + 10);
                if (nid != id) continue;
                int score = plat == 3 && (enc == 1 || enc == 10) ? (lang == 0x409 ? 3 : 2) : plat == 0 ? 1 : -1;
                if (score <= bestScore || strings + off + len > b.Length) continue;
                best = Encoding.BigEndianUnicode.GetString(b, strings + off, len).Replace("\0", "").Trim(); bestScore = score;
            }
            return string.IsNullOrEmpty(best) ? null : best;
        }
        void ReadAvar()
        {
            int o = T("avar"); if (o < 0) return;
            int count = U16(o + 6); if (count != Axes.Count) return;
            avar = new List<double[]>[count]; int p = o + 8;
            for (int i = 0; i < count; i++)
            {
                int n = U16(p); p += 2; avar[i] = new List<double[]>();
                for (int k = 0; k < n; k++) { avar[i].Add(new[] { F2(p), F2(p + 2) }); p += 4; }
            }
        }

        // ---- user values (wght 350 ...) -> normalized -1..1, then through avar
        public double[] Normalize(double[] user)
        {
            var n = new double[Axes.Count];
            for (int i = 0; i < Axes.Count; i++)
            {
                var a = Axes[i]; double v = user != null && i < user.Length ? user[i] : a.Default;
                v = Math.Max(a.Min, Math.Min(a.Max, v));
                double x = v < a.Default ? (a.Default == a.Min ? 0 : (v - a.Default) / (a.Default - a.Min)) : v > a.Default ? (a.Max == a.Default ? 0 : (v - a.Default) / (a.Max - a.Default)) : 0;
                if (avar != null && avar[i] != null && avar[i].Count >= 2)
                {
                    var m = avar[i];
                    for (int k = 1; k < m.Count; k++)
                        if (x <= m[k][0])
                        {
                            double f0 = m[k - 1][0], f1 = m[k][0], t0 = m[k - 1][1], t1 = m[k][1];
                            x = f1 == f0 ? t1 : t0 + (t1 - t0) * (x - f0) / (f1 - f0); break;
                        }
                }
                n[i] = Math.Round(x * 16384) / 16384;   // F2Dot14, as the font's own maths does
            }
            return n;
        }
        public double[] Defaults() { return Axes.Select(a => a.Default).ToArray(); }

        // ---- cmap: character -> glyph
        public int GlyphFor(int cp)
        {
            if (cmap == null) cmap = ReadCmap();
            int g; return cmap.TryGetValue(cp, out g) ? g : 0;
        }
        Dictionary<int, int> ReadCmap()
        {
            var d = new Dictionary<int, int>(); int o = T("cmap"); if (o < 0) return d;
            int n = U16(o + 2), best = -1, bestScore = -1;
            for (int i = 0; i < n && i < 64; i++)
            {
                int rec = o + 4 + 8 * i, plat = U16(rec), enc = U16(rec + 2), sub = o + (int)U32(rec + 4), fmt = U16(sub), score = -1;
                if (plat == 3 && enc == 10 && fmt == 12) score = 6; else if (plat == 0 && fmt == 12) score = 5; else if (plat == 3 && enc == 1 && fmt == 4) score = 4; else if (plat == 0 && fmt == 4) score = 3;
                if (score > bestScore) { bestScore = score; best = sub; }
            }
            if (best < 0) return d;
            if (U16(best) == 12)
            {
                uint groups = U32(best + 12);
                for (uint gi = 0; gi < groups && gi < 200000; gi++)
                {
                    int gr = best + 16 + 12 * (int)gi; uint s = U32(gr), e = U32(gr + 4), g0 = U32(gr + 8);
                    if (e > 0x10FFFF || e < s || e - s > 0x10000) continue;
                    for (uint c = s; c <= e; c++) d[(int)c] = (int)(g0 + c - s);
                }
            }
            else
            {
                int segX2 = U16(best + 6), seg = segX2 / 2, ends = best + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
                for (int i = 0; i < seg; i++)
                {
                    int end = U16(ends + 2 * i), start = U16(starts + 2 * i), delta = I16(deltas + 2 * i), ro = U16(ranges + 2 * i);
                    for (int c = start; c <= end && c != 0xFFFF; c++)
                    {
                        int g = ro == 0 ? (c + delta) & 0xFFFF : U16(ranges + 2 * i + ro + 2 * (c - start));
                        if (ro != 0 && g != 0) g = (g + delta) & 0xFFFF;
                        if (g != 0) d[c] = g;
                    }
                }
            }
            return d;
        }

        // ---- one glyph at these normalized coordinates: contours of (x, y, on-curve) in font units, and the advance width
        public class Pt { public double X, Y; public bool On; }
        public class Outline { public List<List<Pt>> Contours = new List<List<Pt>>(); public double Advance; }
        public Outline Glyph(int gid, double[] norm) { return Glyph(gid, norm, 0); }
        Outline Glyph(int gid, double[] norm, int depth)
        {
            var res = new Outline();
            if (!CanDraw || gid < 0 || gid >= Math.Max(1, Glyphs) || depth > 8) return res;
            int adv, lsb; Hmtx(gid, out adv, out lsb);
            int glyf = T("glyf"), loca = T("loca");
            int start = locFormat == 0 ? U16(loca + 2 * gid) * 2 : (int)U32(loca + 4 * gid);
            int end = locFormat == 0 ? U16(loca + 2 * gid + 2) * 2 : (int)U32(loca + 4 * gid + 4);
            if (end <= start) { res.Advance = adv + PhantomAdvanceDelta(gid, norm, 0, 0, adv); return res; }   // a space
            int g = glyf + start;
            int nc = I16(g); int xMin = I16(g + 2);
            if (nc >= 0)
            {
                var ends = new int[nc]; for (int i = 0; i < nc; i++) ends[i] = U16(g + 10 + 2 * i);
                int np = nc == 0 ? 0 : ends[nc - 1] + 1; if (np > 65535) return res;
                int p = g + 10 + 2 * nc; p += 2 + U16(p);
                var flags = new byte[np];
                for (int i = 0; i < np; )
                {
                    byte f = (byte)U8(p++); flags[i++] = f;
                    if ((f & 8) != 0) { int r = U8(p++); for (int k = 0; k < r && i < np; k++) flags[i++] = f; }
                }
                var xs = new double[np + 4]; var ys = new double[np + 4]; int v = 0;
                for (int i = 0; i < np; i++) { var f = flags[i]; if ((f & 2) != 0) { int d = U8(p++); v += (f & 16) != 0 ? d : -d; } else if ((f & 16) == 0) { v += I16(p); p += 2; } xs[i] = v; }
                v = 0;
                for (int i = 0; i < np; i++) { var f = flags[i]; if ((f & 4) != 0) { int d = U8(p++); v += (f & 32) != 0 ? d : -d; } else if ((f & 32) == 0) { v += I16(p); p += 2; } ys[i] = v; }
                // phantom points: left side bearing and advance
                xs[np] = xMin - lsb; xs[np + 1] = xs[np] + adv;
                ApplyGvar(gid, norm, xs, ys, np + 4, ends, true);
                int c0 = 0;
                foreach (var e in ends)
                {
                    var c = new List<Pt>(); for (int i = c0; i <= e && i < np; i++) c.Add(new Pt { X = xs[i], Y = ys[i], On = (flags[i] & 1) != 0 });
                    if (c.Count > 0) res.Contours.Add(c); c0 = e + 1;
                }
                res.Advance = xs[np + 1] - xs[np];
                return res;
            }
            // composite: each component's offset can move too (one variation "point" per component)
            var comps = new List<int[]>(); var mats = new List<double[]>(); int q = g + 10; bool more = true;
            while (more && comps.Count < 256)
            {
                int fl = U16(q), cg = U16(q + 2); q += 4; int a1, a2;
                if ((fl & 1) != 0) { a1 = I16(q); a2 = I16(q + 2); q += 4; } else { a1 = I8(q); a2 = I8(q + 1); q += 2; }
                double m00 = 1, m01 = 0, m10 = 0, m11 = 1;
                if ((fl & 8) != 0) { m00 = m11 = F2(q); q += 2; }
                else if ((fl & 0x40) != 0) { m00 = F2(q); m11 = F2(q + 2); q += 4; }
                else if ((fl & 0x80) != 0) { m00 = F2(q); m01 = F2(q + 2); m10 = F2(q + 4); m11 = F2(q + 6); q += 8; }
                comps.Add(new[] { cg, (fl & 2) != 0 ? a1 : 0, (fl & 2) != 0 ? a2 : 0 }); mats.Add(new[] { m00, m01, m10, m11 });
                more = (fl & 0x20) != 0;
            }
            int n2 = comps.Count;
            var cx = new double[n2 + 4]; var cy = new double[n2 + 4];
            for (int i = 0; i < n2; i++) { cx[i] = comps[i][1]; cy[i] = comps[i][2]; }
            cx[n2] = xMin - lsb; cx[n2 + 1] = cx[n2] + adv;
            ApplyGvar(gid, norm, cx, cy, n2 + 4, null, false);
            for (int i = 0; i < n2; i++)
            {
                var sub = Glyph(comps[i][0], norm, depth + 1); var m = mats[i];
                foreach (var c in sub.Contours)
                    res.Contours.Add(c.Select(pt => new Pt { X = pt.X * m[0] + pt.Y * m[2] + cx[i], Y = pt.X * m[1] + pt.Y * m[3] + cy[i], On = pt.On }).ToList());
            }
            res.Advance = cx[n2 + 1] - cx[n2];
            return res;
        }
        void Hmtx(int gid, out int adv, out int lsb)
        {
            int h = T("hmtx"); int nh = Math.Max(1, numHMetrics);
            if (gid < nh) { adv = U16(h + 4 * gid); lsb = I16(h + 4 * gid + 2); }
            else { adv = U16(h + 4 * (nh - 1)); lsb = I16(h + 4 * nh + 2 * (gid - nh)); }
        }
        // an empty glyph (a space) still has phantom points whose deltas change its width
        double PhantomAdvanceDelta(int gid, double[] norm, double xMin, double lsb, int adv)
        {
            var xs = new double[4]; var ys = new double[4]; xs[0] = 0; xs[1] = adv;
            ApplyGvar(gid, norm, xs, ys, 4, null, false);
            return (xs[1] - xs[0]) - adv;
        }

        // ---- gvar: add every tuple's deltas, scaled by how much of its region these coordinates are in
        void ApplyGvar(int gid, double[] norm, double[] xs, double[] ys, int count, int[] ends, bool iup)
        {
            int o = T("gvar"); if (o < 0 || norm == null || norm.All(x => x == 0)) return;
            int axisCount = U16(o + 4), sharedCount = U16(o + 6); int shared = o + (int)U32(o + 8);
            int glyphCount = U16(o + 12), flags = U16(o + 14); int dataArr = o + (int)U32(o + 16);
            if (gid >= glyphCount || axisCount != norm.Length) return;
            bool longOff = (flags & 1) != 0;
            int s = dataArr + (longOff ? (int)U32(o + 20 + 4 * gid) : U16(o + 20 + 2 * gid) * 2);
            int e = dataArr + (longOff ? (int)U32(o + 20 + 4 * gid + 4) : U16(o + 20 + 2 * gid + 2) * 2);
            if (e <= s) return;
            int tc = U16(s), dataOff = U16(s + 2); int nTuples = tc & 0x0FFF; bool sharedPts = (tc & 0x8000) != 0;
            int hdr = s + 4, data = s + dataOff;
            int[] sharedPoints = null;
            var x0 = (double[])xs.Clone(); var y0 = (double[])ys.Clone();   // IUP works from the default outline
            if (sharedPts) sharedPoints = Points(ref data, count);
            for (int ti = 0; ti < nTuples; ti++)
            {
                int size = U16(hdr), idx = U16(hdr + 2); hdr += 4;
                var peak = new double[axisCount];
                if ((idx & 0x8000) != 0) { for (int k = 0; k < axisCount; k++) peak[k] = F2(hdr + 2 * k); hdr += 2 * axisCount; }
                else { int si = idx & 0x0FFF; if (si >= sharedCount) { data += size; continue; } for (int k = 0; k < axisCount; k++) peak[k] = F2(shared + (si * axisCount + k) * 2); }
                double[] lo = null, hi = null;
                if ((idx & 0x4000) != 0) { lo = new double[axisCount]; hi = new double[axisCount]; for (int k = 0; k < axisCount; k++) lo[k] = F2(hdr + 2 * k); hdr += 2 * axisCount; for (int k = 0; k < axisCount; k++) hi[k] = F2(hdr + 2 * k); hdr += 2 * axisCount; }
                int next = data + size;
                double scalar = Scalar(norm, peak, lo, hi);
                if (scalar != 0)
                {
                    int p = data;
                    var pts = (idx & 0x2000) != 0 ? Points(ref p, count) : sharedPoints;
                    int n = pts == null ? count : pts.Length;
                    var dx = Deltas(ref p, n); var dy = Deltas(ref p, n);
                    if (pts == null) { for (int i = 0; i < n && i < count; i++) { xs[i] += dx[i] * scalar; ys[i] += dy[i] * scalar; } }
                    else
                    {
                        var ax = new double[count]; var ay = new double[count]; var touched = new bool[count];
                        for (int i = 0; i < n; i++) { int pi = pts[i]; if (pi < 0 || pi >= count) continue; ax[pi] += dx[i]; ay[pi] += dy[i]; touched[pi] = true; }
                        if (iup && ends != null) { Iup(x0, ax, touched, ends); Iup(y0, ay, touched, ends); }
                        for (int i = 0; i < count; i++) { xs[i] += ax[i] * scalar; ys[i] += ay[i] * scalar; }
                    }
                }
                data = next;
            }
        }
        static double Scalar(double[] c, double[] peak, double[] lo, double[] hi)
        {
            double s = 1;
            for (int k = 0; k < c.Length; k++)
            {
                double p = peak[k], v = c[k];
                if (p == 0) continue;
                if (v == 0) return 0;
                if (lo == null)
                {
                    if (v < Math.Min(0, p) || v > Math.Max(0, p)) return 0;
                    s *= v / p;
                }
                else
                {
                    double a = lo[k], z = hi[k];
                    if (a > p || p > z || (a < 0 && z > 0)) continue;   // an invalid region is ignored on that axis
                    if (v < a || v > z) return 0;
                    s *= v == p ? 1 : v < p ? (v - a) / (p - a) : (z - v) / (z - p);
                }
            }
            return s;
        }
        // packed point numbers (null = all points)
        int[] Points(ref int p, int count)
        {
            int n = U8(p++); if (n == 0) return null;
            if ((n & 0x80) != 0) n = ((n & 0x7F) << 8) | U8(p++);
            var r = new int[n]; int i = 0, last = 0;
            while (i < n)
            {
                int ctl = U8(p++); int run = (ctl & 0x7F) + 1; bool words = (ctl & 0x80) != 0;
                for (int k = 0; k < run && i < n; k++) { last += words ? U16(p) : U8(p); p += words ? 2 : 1; r[i++] = last; }
            }
            return r;
        }
        double[] Deltas(ref int p, int n)
        {
            var r = new double[n]; int i = 0;
            while (i < n && p < b.Length)
            {
                int ctl = U8(p++); int run = (ctl & 0x3F) + 1;
                if ((ctl & 0x80) != 0) { i += run; continue; }
                bool words = (ctl & 0x40) != 0;
                for (int k = 0; k < run && i < n; k++) { r[i++] = words ? I16(p) : I8(p); p += words ? 2 : 1; }
            }
            return r;
        }
        // IUP: points a tuple didn't list move with their touched neighbours in the same contour (interpolated between them,
        // or shifted like the nearer one when outside); a contour with no touched point doesn't move
        static void Iup(double[] orig, double[] d, bool[] touched, int[] ends)
        {
            int start = 0;
            foreach (var end in ends)
            {
                var refs = new List<int>(); for (int i = start; i <= end && i < touched.Length; i++) if (touched[i]) refs.Add(i);
                if (refs.Count == 1) { for (int i = start; i <= end && i < touched.Length; i++) if (!touched[i]) d[i] = d[refs[0]]; }
                else if (refs.Count > 1 && refs.Count < end - start + 1)
                {
                    for (int r = 0; r < refs.Count; r++)
                    {
                        int a = refs[r], z = refs[(r + 1) % refs.Count];
                        for (int i = a == end ? start : a + 1; i != z; i = i == end ? start : i + 1)
                        {
                            double oa = orig[a], oz = orig[z], da = d[a], dz = d[z], v = orig[i];
                            if (oa == oz) d[i] = da == dz ? da : 0;
                            else
                            {
                                double lo = Math.Min(oa, oz), hi = Math.Max(oa, oz), dlo = oa < oz ? da : dz, dhi = oa < oz ? dz : da;
                                d[i] = v <= lo ? dlo : v >= hi ? dhi : dlo + (dhi - dlo) * (v - lo) / (hi - lo);
                            }
                        }
                    }
                }
                start = end + 1;
            }
        }

        // ---- a line (or lines) of text at these user values, as a WPF geometry: size in px, wrapped at maxWidth
        public Geometry Draw(string text, double[] user, double size, double maxWidth, out Size extent)
        {
            var norm = Normalize(user); double s = size / UnitsPerEm, lineH = (Ascender - Descender) * s * 1.1;
            var sg = new StreamGeometry { FillRule = FillRule.Nonzero };
            double maxX = 0; int lines = 1;
            using (var ctx = sg.Open())
            {
                double pen = 0, baseline = Ascender * s;
                var words = (text ?? "").Split(' ');
                double space = Glyph(GlyphFor(' '), norm).Advance * s; if (space <= 0) space = size * 0.25;
                for (int wi = 0; wi < words.Length; wi++)
                {
                    var w = words[wi]; var outs = new List<Outline>(); double wlen = 0;
                    for (int i = 0; i < w.Length; i++)
                    {
                        int cp = char.IsHighSurrogate(w[i]) && i + 1 < w.Length ? char.ConvertToUtf32(w[i], w[++i]) : w[i];
                        var o = Glyph(GlyphFor(cp), norm); outs.Add(o); wlen += o.Advance * s;
                    }
                    if (pen > 0 && maxWidth > 0 && pen + wlen > maxWidth) { pen = 0; baseline += lineH; lines++; }
                    foreach (var o in outs)
                    {
                        foreach (var c in o.Contours) Contour(ctx, c, pen, baseline, s);
                        pen += o.Advance * s;
                    }
                    maxX = Math.Max(maxX, pen);
                    if (wi < words.Length - 1) pen += space;
                }
            }
            sg.Freeze();
            extent = new Size(maxX, lines * lineH);
            return sg;
        }
        // a TrueType contour: on-curve points joined by lines, off-curve points are quadratic control points (two in a row imply
        // an on-curve point half way)
        static void Contour(StreamGeometryContext ctx, List<Pt> c, double ox, double oy, double s)
        {
            int n = c.Count; if (n < 2) return;
            Func<Pt, Point> P = p => new Point(ox + p.X * s, oy - p.Y * s);
            Func<Pt, Pt, Pt> Mid = (a, z) => new Pt { X = (a.X + z.X) / 2, Y = (a.Y + z.Y) / 2, On = true };
            int first = c.FindIndex(p => p.On);
            Pt start; var seq = new List<Pt>();
            if (first >= 0) { start = c[first]; for (int k = 1; k < n; k++) seq.Add(c[(first + k) % n]); }
            else { start = Mid(c[0], c[1]); for (int k = 1; k < n; k++) seq.Add(c[k]); seq.Add(c[0]); }   // all off-curve: start half way
            seq.Add(start);
            ctx.BeginFigure(P(start), true, true);
            Pt ctrl = null;
            foreach (var pt in seq)
            {
                if (pt.On) { if (ctrl != null) ctx.QuadraticBezierTo(P(ctrl), P(pt), true, false); else ctx.LineTo(P(pt), true, false); ctrl = null; }
                else { if (ctrl != null) ctx.QuadraticBezierTo(P(ctrl), P(Mid(ctrl, pt)), true, false); ctrl = pt; }
            }
        }

        // the named instance these values match (null = in between)
        public VarInstance InstanceAt(double[] user)
        {
            return Instances.FirstOrDefault(i => i.Coords.Length == user.Length && i.Coords.Select((v, k) => Math.Abs(v - user[k]) < 0.5).All(x => x));
        }
        public static string Num(double v) { return Math.Abs(v - Math.Round(v)) < 0.05 ? Math.Round(v).ToString(CultureInfo.InvariantCulture) : v.ToString("0.#", CultureInfo.InvariantCulture); }
    }
}
