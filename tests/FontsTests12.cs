// Hallow Fonts 1.2 tests: variable fonts drawn between their named styles (a tiny made-up variable font built here byte by byte - fvar,
// glyf, gvar with private point numbers and IUP - plus Bahnschrift COPIED from C:\Windows\Fonts into the test folder, read only), the
// axis sliders on a family's page, the character map's search (by character, code and name - names from a made-up list), WOFF read
// and installed on a FAKE store as the .ttf inside it, WOFF2 refused with the reason, and the update text's version. Nothing real is
// installed, removed or registered.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace HallowFonts.Tests
{
    public static class Tests12
    {
        static Action<bool, string> Ok;
        static string Inputs;

        public static void All(Action<bool, string> ok, string inputs, Func<string, FakeFontStore> newStore)
        {
            Ok = ok; Inputs = inputs;
            MadeUpVariable(); Bahnschrift(); Sliders(newStore); CharMapSearch(newStore); WoffFiles(newStore); UpdateText();
        }

        // ---------------- a made-up variable font: one square glyph on 'A', one weight axis, one tuple that moves one point
        static void P16(List<byte> b, int v) { b.Add((byte)(v >> 8)); b.Add((byte)v); }
        static void P32(List<byte> b, long v) { b.Add((byte)(v >> 24)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 8)); b.Add((byte)v); }
        static void Fx(List<byte> b, double v) { P32(b, (long)Math.Round(v * 65536)); }
        public static byte[] TinyVariable()
        {
            var tables = new SortedDictionary<string, List<byte>>(StringComparer.Ordinal);
            var head = new List<byte>(new byte[54]); head[18] = 0x03; head[19] = 0xE8; tables["head"] = head;   // 1000 units per em, short loca
            var hhea = new List<byte>(new byte[36]); hhea[4] = 0x03; hhea[5] = 0x20; hhea[6] = 0xFF; hhea[7] = 0x38; hhea[35] = 2; tables["hhea"] = hhea;   // ascender 800, descender -200
            var maxp = new List<byte>(new byte[6]); maxp[1] = 0x50; maxp[5] = 2; tables["maxp"] = maxp;
            var hmtx = new List<byte>(); P16(hmtx, 0); P16(hmtx, 0); P16(hmtx, 600); P16(hmtx, 0); tables["hmtx"] = hmtx;
            var glyf = new List<byte>(); P16(glyf, 1); P16(glyf, 0); P16(glyf, 0); P16(glyf, 500); P16(glyf, 500); P16(glyf, 3); P16(glyf, 0);
            for (int i = 0; i < 4; i++) glyf.Add(1);
            foreach (var x in new[] { 0, 0, 500, 0 }) P16(glyf, x); foreach (var y in new[] { 0, 500, 0, -500 }) P16(glyf, y);
            if (glyf.Count % 2 == 1) glyf.Add(0);
            tables["glyf"] = glyf;
            var loca = new List<byte>(); P16(loca, 0); P16(loca, 0); P16(loca, glyf.Count / 2); tables["loca"] = loca;
            var cmap = new List<byte>(); P16(cmap, 0); P16(cmap, 1); P16(cmap, 3); P16(cmap, 1); P32(cmap, 12);
            P16(cmap, 4); P16(cmap, 32); P16(cmap, 0); P16(cmap, 4); P16(cmap, 4); P16(cmap, 1); P16(cmap, 0);
            P16(cmap, 0x41); P16(cmap, 0xFFFF); P16(cmap, 0); P16(cmap, 0x41); P16(cmap, 0xFFFF); P16(cmap, (1 - 0x41) & 0xFFFF); P16(cmap, 1); P16(cmap, 0); P16(cmap, 0);
            tables["cmap"] = cmap;
            var fvar = new List<byte>(); P16(fvar, 1); P16(fvar, 0); P16(fvar, 16); P16(fvar, 2); P16(fvar, 1); P16(fvar, 20); P16(fvar, 2); P16(fvar, 8);
            P32(fvar, 0x77676874); Fx(fvar, 100); Fx(fvar, 400); Fx(fvar, 900); P16(fvar, 0); P16(fvar, 256);
            P16(fvar, 300); P16(fvar, 0); Fx(fvar, 900);
            P16(fvar, 301); P16(fvar, 0); Fx(fvar, 100);
            tables["fvar"] = fvar;
            // gvar: glyph 1 has one tuple at wght +1.0 (peak embedded, private points): point 2 moves x +100
            var gv = new List<byte>(); P16(gv, 1); P16(gv, 10);   // 1 tuple, data at 10
            P16(gv, 7); P16(gv, 0x8000 | 0x2000); P16(gv, 16384);
            gv.AddRange(new byte[] { 1, 0, 2, 0, 100, 0, 0 });
            if (gv.Count % 2 == 1) gv.Add(0);
            var gvar = new List<byte>(); P16(gvar, 1); P16(gvar, 0); P16(gvar, 1); P16(gvar, 0); P32(gvar, 0); P16(gvar, 2); P16(gvar, 0); P32(gvar, 26);
            P16(gvar, 0); P16(gvar, 0); P16(gvar, gv.Count / 2); gvar.AddRange(gv); tables["gvar"] = gvar;
            // the file
            var f = new List<byte>(); P32(f, 0x00010000); P16(f, tables.Count); P16(f, 0); P16(f, 0); P16(f, 0);
            int off = 12 + 16 * tables.Count; var body = new List<byte>();
            foreach (var kv in tables)
            {
                foreach (var ch in kv.Key) f.Add((byte)ch); P32(f, 0); P32(f, off + body.Count); P32(f, kv.Value.Count);
                body.AddRange(kv.Value); while (body.Count % 4 != 0) body.Add(0);
            }
            f.AddRange(body); return f.ToArray();
        }
        static void MadeUpVariable()
        {
            var v = VarFont.FromBytes(TinyVariable(), 0);
            Ok(v != null && v.Axes.Count == 1 && v.Axes[0].Tag == "wght" && v.Axes[0].Name == "Weight" && v.Axes[0].Min == 100 && v.Axes[0].Default == 400 && v.Axes[0].Max == 900 && v.CanDraw, "variable: fvar's axis (wght 100-400-900, named Weight when the font doesn't say)");
            Ok(v.Instances.Count == 2 && v.Instances[0].Coords[0] == 900, "variable: named instances and their coordinates");
            var n = v.Normalize(new[] { 900.0 }); var h = v.Normalize(new[] { 650.0 }); var l = v.Normalize(new[] { 100.0 }); var x = v.Normalize(new[] { 5000.0 });
            Ok(n[0] == 1 && h[0] == 0.5 && l[0] == -1 && x[0] == 1, "variable: user values normalized to -1..1 (and clamped)");
            int gid = v.GlyphFor('A');
            var d = v.Glyph(gid, v.Normalize(new[] { 400.0 }));
            var b = v.Glyph(gid, n); var m = v.Glyph(gid, h); var lo = v.Glyph(gid, l);
            Func<VarFont.Outline, string> xs = o => string.Join(",", o.Contours[0].Select(p => p.X));
            Ok(gid == 1 && xs(d) == "0,0,500,500" && d.Advance == 600, "variable: the default outline and advance (" + xs(d) + ")");
            Ok(xs(b) == "100,100,600,600", "variable: at wght 900 the tuple moves its point and IUP moves the rest of the contour with it (" + xs(b) + ")");
            Ok(xs(m) == "50,50,550,550", "variable: half way (650) - half the delta (" + xs(m) + ")");
            Ok(xs(lo) == "0,0,500,500" && b.Advance == 600, "variable: the other side of the default (no tuple there) and the advance (phantom points untouched) stay");
            Ok(v.InstanceAt(new[] { 900.0 }) != null && v.InstanceAt(new[] { 650.0 }) == null, "variable: which named style the sliders are on");
            Size ext; var geo = v.Draw("AA", new[] { 900.0 }, 100, 0, out ext);
            Ok(geo != null && Math.Abs(ext.Width - 120) < 0.01 && geo.Bounds.Left >= 9.99 && geo.Bounds.Right <= 120.01, "variable: a line of text as a geometry at 100 px (two squares, 60 px apart)");
            Ok(VarFont.FromBytes(Encoding.ASCII.GetBytes(new string('x', 200)), 0) == null, "variable: a file that isn't a font gives nothing (no exception)");
        }
        // ---------------- a real variable font (a read-only copy of Windows' Bahnschrift)
        static void Bahnschrift()
        {
            var p = Path.Combine(Inputs, "bahnschrift.ttf"); if (!File.Exists(p)) { Ok(true, "Bahnschrift isn't on this PC - skipped"); return; }
            var v = VarFont.Load(p, 0);
            Ok(v != null && v.Axes.Select(a => a.Tag).SequenceEqual(new[] { "wght", "wdth" }) && v.CanDraw && v.HasGvar, "Bahnschrift: weight and width axes, TrueType outlines with gvar");
            Ok(v.Instances.Count >= 10 && v.Instances.Any(i => i.Name == "Bold Condensed") && v.Instances.Any(i => i.Name == "Light"), "Bahnschrift: its named styles by name (" + v.Instances.Count + ")");
            int wi = v.Axes.FindIndex(a => a.Tag == "wght"), di = v.Axes.FindIndex(a => a.Tag == "wdth");
            Func<double, double, Rect> box = (w, wd) => { var u = v.Defaults(); u[wi] = w; u[di] = wd; Size e; return v.Draw("H", u, 100, 0, out e).Bounds; };
            Func<double, double, double> adv = (w, wd) => { var u = v.Defaults(); u[wi] = w; u[di] = wd; return v.Glyph(v.GlyphFor('H'), v.Normalize(u)).Advance; };
            var reg = box(400, 100); var bold = box(700, 100); var cond = box(400, 75);
            Ok(bold.Width > reg.Width && cond.Width < reg.Width, "Bahnschrift: bolder is wider, condensed is narrower (" + (int)reg.Width + " / " + (int)bold.Width + " / " + (int)cond.Width + ")");
            Ok(adv(400, 75) < adv(400, 100) && adv(700, 75) < adv(700, 100), "Bahnschrift: advance widths follow the width axis (gvar phantom points: " + adv(400, 75) + " / " + adv(400, 100) + ")");
        }
        // ---------------- the family page's axis card
        static void Sliders(Func<string, FakeFontStore> newStore)
        {
            var p = Path.Combine(Inputs, "bahnschrift.ttf"); if (!File.Exists(p)) return;
            var st = newStore("v12-sliders"); File.Copy(p, Path.Combine(st.UserDir, "bahnschrift.ttf")); File.SetAttributes(Path.Combine(st.UserDir, "bahnschrift.ttf"), FileAttributes.Normal);
            File.Copy(Path.Combine(Inputs, "arial.ttf"), Path.Combine(st.UserDir, "arial.ttf")); File.SetAttributes(Path.Combine(st.UserDir, "arial.ttf"), FileAttributes.Normal);
            var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            var w = new MainWindow(c) { ForceWidth = 1240 + Rail.W }; c.Win = w;   // 1.7: the page as wide as before the icon bar (the sample wraps by width)
            var g = c.Find("Bahnschrift"); w.OpenDetail(g);
            Ok(w.AxisPreview != null && w.AxisPreview.Data != null && w.AxisValues != null && w.AxisValues.Length == 2 && w.AxisState.Text.StartsWith("Regular"), "family page: axis sliders at the default, the preview drawn, on the named style Regular (" + (w.AxisState == null ? "" : w.AxisState.Text) + ")");
            var before = w.AxisPreview.Data.Bounds.Width;
            w.SetAxes(new[] { 700.0, 75.0 });
            Ok(w.AxisState.Text.StartsWith("Bold Condensed") && w.AxisPreview.Data.Bounds.Width < before, "moving the sliders redraws the preview and names the style they're on");
            w.SetAxes(new[] { 520.0, 90.0 });
            Ok(w.AxisState.Text.StartsWith("Between named styles"), "between named styles it says so");
            var ar = new MainWindow(c) { ForceWidth = 1240 }; ar.OpenDetail(c.Find("Arial"));
            Ok(ar.AxisPreview == null && ar.Detail.Name == "Arial", "no axis card on a font that isn't variable");
            w.ClosingForQuit = true; w.Close(); ar.ClosingForQuit = true; ar.Close();
        }
        // ---------------- the character map's search
        static void CharMapSearch(Func<string, FakeFontStore> newStore)
        {
            var names = new Dictionary<int, string> { { 0x20AC, "Euro Sign" }, { 0x24, "Dollar Sign" }, { 0x41, "Latin Capital Letter A" }, { 0xE9, "Latin Small Letter E With Acute" }, { 0x20AA, "New Sheqel Sign" } };
            CharSearch.NameSource = cp => { string n; return names.TryGetValue(cp, out n) ? n : null; };
            try
            {
                var chars = new List<int> { 0x24, 0x41, 0x42, 0xE9, 0x20AA, 0x20AC, 0x1F600 };
                Ok(CharSearch.Find(chars, "€").SequenceEqual(new[] { 0x20AC }) && CharSearch.Find(chars, "A")[0] == 0x41, "char search: the character itself");
                Ok(CharSearch.Find(chars, "U+20AC").SequenceEqual(new[] { 0x20AC }) && CharSearch.Find(chars, "20ac")[0] == 0x20AC && CharSearch.Find(chars, "0x20AC")[0] == 0x20AC && CharSearch.Find(chars, "U+1F600")[0] == 0x1F600, "char search: a code (U+20AC, 20ac, 0x20AC, U+1F600)");
                Ok(CharSearch.Find(chars, "U+20A").OrderBy(x => x).SequenceEqual(new[] { 0x20AA, 0x20AC }), "char search: the start of a code lists that block");
                Ok(CharSearch.Find(chars, "sign").OrderBy(x => x).SequenceEqual(new[] { 0x24, 0x20AA, 0x20AC }) && CharSearch.Find(chars, "e acute").SequenceEqual(new[] { 0xE9 }) && CharSearch.Find(chars, "euro").SequenceEqual(new[] { 0x20AC }), "char search: words of the name (every word, start of a word)");
                Ok(CharSearch.Find(chars, "8364").SequenceEqual(new[] { 0x20AC }), "char search: the decimal (Alt) code");
                Ok(CharSearch.Find(chars, "zzz").Count == 0 && CharSearch.Find(chars, "  ").Count == chars.Count, "char search: nothing matches -> empty; empty search -> all");
                // on the page
                var st = newStore("v12-chars"); var src = Path.Combine(Inputs, "georgia.ttf"); var dst = Path.Combine(st.UserDir, "georgia.ttf"); File.Copy(src, dst); File.SetAttributes(dst, FileAttributes.Normal);
                var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow();
                var w = new MainWindow(c) { ForceWidth = 1240 }; c.Win = w;
                w.OpenDetail(c.Find("Georgia")); int all = w.LastCharMatches.Count;
                w.CharQuery = "sign"; w.Rebuild();
                Ok(all > 200 && w.LastCharMatches.Count >= 2 && w.LastCharMatches.Count <= 3 && w.LastCharMatches.Contains(0x20AC), "family page: the map shows only the matches (" + all + " -> " + w.LastCharMatches.Count + ")");
                w.OpenDetail(c.Find("Georgia")); Ok(w.CharQuery == "" && w.LastCharMatches.Count == all, "opening a family starts with the whole map");
                w.ClosingForQuit = true; w.Close();
            }
            finally { CharSearch.NameSource = null; }
            var real = CharSearch.Name(0x20AC);
            Ok(real == null || real.ToLowerInvariant().Contains("euro"), "Windows' own character names when they're there (" + (real ?? "not on this PC") + ")");
        }
        // ---------------- WOFF in, WOFF2 refused
        static void WoffFiles(Func<string, FakeFontStore> newStore)
        {
            var src = Path.Combine(Inputs, "arial.ttf"); var sfnt = File.ReadAllBytes(src);
            var woff = Woff.FromSfnt(sfnt);
            Ok(Woff.HasSignature(woff) && woff.Length < sfnt.Length, "WOFF: made from a font copy (smaller - zlib)");
            var back = Woff.ToSfnt(woff);
            var a = OpenType.Read(new MemoryStream(sfnt)); var b = OpenType.Read(new MemoryStream(back));
            Ok(b.Count == 1 && b[0].Name(4) == a[0].Name(4) && b[0].Glyphs == a[0].Glyphs && b[0].Weight == a[0].Weight, "WOFF: unpacked back to a font with the same names and glyphs");
            var bad = (byte[])woff.Clone(); bad[11] ^= 1;   // the length in the header no longer matches
            string err = null; try { Woff.ToSfnt(bad); } catch (InvalidDataException) { err = "invalid"; } catch (Exception e) { err = e.GetType().Name; }
            Ok(err == "invalid", "WOFF: a damaged file is refused (" + (err ?? "accepted") + ")");
            var w2 = new byte[64]; w2[0] = (byte)'w'; w2[1] = (byte)'O'; w2[2] = (byte)'F'; w2[3] = (byte)'2';
            err = null; try { Woff.ToSfnt(w2); } catch (InvalidDataException e) { err = e.Message; }
            Ok(err != null && err.Contains("Brotli"), "WOFF2: refused, saying why (Brotli isn't in .NET Framework 4.8)");
            // install on a FAKE store
            var st = newStore("v12-woff");
            var wf = Path.Combine(Inputs, "Arial Web.woff"); File.WriteAllBytes(wf, woff);
            var wf2 = Path.Combine(Inputs, "Brand.woff2"); File.WriteAllBytes(wf2, w2);
            Ok(OpenType.Read(wf)[0].Name(4) == a[0].Name(4), "WOFF: read straight from a .woff file");
            var plan = Planner.Install(st, Catalog.Load(st), new[] { wf, wf2 });
            var v1 = plan.Files.First(f => f.Source == wf); var v2 = plan.Files.First(f => f.Source == wf2);
            Ok(v1.Status == "new" && v1.Dest.EndsWith("Arial Web.ttf") && plan.Steps.Any(s => s.Kind == StepKind.Copy && s.Describe().StartsWith("Unpack")), "install plan: a .woff goes in as the .ttf inside it (" + Path.GetFileName(v1.Dest) + ")");
            Ok(v2.Status == "notfont" && v2.Note.Contains("Brotli"), "install plan: a .woff2 is skipped with the reason");
            Ok(PlanRunner.Run(plan, st, false, null) == null && File.Exists(v1.Dest) && OpenType.Read(v1.Dest)[0].Name(4) == a[0].Name(4), "installed on the fake store: a real .ttf in the (fake) per-user folder");
            var head = new byte[4]; using (var f = File.OpenRead(v1.Dest)) f.Read(head, 0, 4);
            Ok(head[0] == 0 && head[1] == 1 && head[2] == 0 && head[3] == 0, "... it starts like a TrueType font, not a WOFF");
            var old = Woff.CacheDir; Woff.CacheDir = Path.Combine(Path.GetDirectoryName(Inputs), "woff-cache");
            var pv = Woff.PreviewPath(wf);
            Ok(pv != wf && pv.StartsWith(Woff.CacheDir) && File.Exists(pv) && Woff.PreviewPath(wf) == pv && Woff.PreviewPath(src) == src, "previews of a .woff use one unpacked copy in the local cache (ttf files are used as they are)");
            Woff.CacheDir = old;
            Ok(OpenType.IsInstallable("x.woff") && OpenType.IsInstallable("x.WOFF2") && !OpenType.IsFontExt("x.woff"), ".woff / .woff2 are offered for install (the installed-fonts list still only reads .ttf / .otf / .ttc)");
        }
        static void UpdateText()
        {
            Ok(Updater.Pretty(new Version(1, 4)) == "1.4" && Updater.Pretty(new Version(1, 4, 1)) == "1.4.1" && Updater.Pretty(new Version(1, 4, 0)) == "1.4" && Updater.Pretty(new Version(1, 4, 0, 0)) == "1.4", "update text: v1.4, v1.4.1 for a patch release, v1.4 for 1.4.0");
        }
    }
}
