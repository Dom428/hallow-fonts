// Hallow Fonts 1.6 tests: OpenType features (made-up GSUB / GPOS tables, Windows' fonts copied, and what WPF really draws), glyph names
// (post 1 / 2 / 3, CFF), the licence summary and OS/2 code pages - and damaged, cut-off and hostile tables for all of them.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowFonts.Tests
{
    public static class Tests16
    {
        static Action<bool, string> Ok;
        static string Inputs, Root;
        static Func<string, FakeFontStore> NewStore;

        public static void All(Action<bool, string> ok, string inputs, Func<string, FakeFontStore> newStore)
        {
            Ok = ok; Inputs = inputs; Root = Path.GetDirectoryName(inputs); NewStore = newStore;
            FeatureWords();
            FeatureReading();
            FeatureSwitching();
            WhatWpfDraws();
            PostNames();
            CffNames();
            NameSearch();
            Licences();
            Os2();
            Hostile();
            OnThePage();
        }

        // ---------------- a made-up font: only the tables given, plus the ones the reader insists on
        class W
        {
            public List<byte> B = new List<byte>();
            public W U8(params int[] v) { foreach (var x in v) B.Add((byte)x); return this; }
            public W U16(params int[] v) { foreach (var x in v) { B.Add((byte)(x >> 8)); B.Add((byte)x); } return this; }
            public W U32(params long[] v) { foreach (var x in v) U16((int)(x >> 16) & 0xFFFF, (int)x & 0xFFFF); return this; }
            public W S(string s) { B.AddRange(Encoding.ASCII.GetBytes(s)); return this; }
            public W Add(byte[] b) { B.AddRange(b); return this; }
            public byte[] Done { get { return B.ToArray(); } }
        }
        static byte[] Font(bool otto, params object[] tagAndBytes)
        {
            var t = new List<KeyValuePair<string, byte[]>>();
            for (int i = 0; i < tagAndBytes.Length; i += 2) t.Add(new KeyValuePair<string, byte[]>((string)tagAndBytes[i], (byte[])tagAndBytes[i + 1]));
            if (!t.Any(x => x.Key == "name")) t.Add(new KeyValuePair<string, byte[]>("name", Names(1, "Made Up", 2, "Regular")));
            if (!t.Any(x => x.Key == "CFF " || x.Key == "glyf")) t.Add(new KeyValuePair<string, byte[]>("glyf", new byte[4]));
            var w = new W().U32(otto ? 0x4F54544F : 0x00010000).U16(t.Count, 0, 0, 0); int at = 12 + 16 * t.Count;
            foreach (var x in t) { w.S(x.Key).U32(0, at, x.Value.Length); at += x.Value.Length; }
            foreach (var x in t) w.Add(x.Value);
            return w.Done;
        }
        static byte[] Names(params object[] idAndText)
        {
            int n = idAndText.Length / 2; var recs = new W().U16(0, n, 6 + 12 * n); var data = new W();
            for (int i = 0; i < n; i++) { var b = Encoding.BigEndianUnicode.GetBytes((string)idAndText[2 * i + 1]); recs.U16(3, 1, 0x409, (int)idAndText[2 * i], b.Length, data.B.Count); data.Add(b); }
            return recs.Add(data.Done).Done;
        }
        // a GSUB / GPOS table with these features; "ss01:256" = with parameters pointing at name 256
        static byte[] Layout(params string[] features)
        {
            var list = new W().U16(features.Length); var tables = new W(); int first = 2 + 6 * features.Length;
            foreach (var f in features)
            {
                list.S(f.Substring(0, 4)).U16(first + tables.B.Count); int id = f.Length > 5 ? int.Parse(f.Substring(5)) : 0;
                if (id == 0) tables.U16(0, 0); else tables.U16(4, 0).U16(0, id);
            }
            return new W().U32(0x00010000).U16(10, 14, 12).U16(0).U16(0).Add(list.Add(tables.Done).Done).Done;
        }
        static byte[] Cmap(params int[] charAndGlyph)   // format 12, one group per character
        {
            int n = charAndGlyph.Length / 2; var w = new W().U16(0, 1).U16(3, 10).U32(12).U16(12, 0).U32(16 + 12 * n, 0, n);
            for (int i = 0; i < n; i++) w.U32(charAndGlyph[2 * i], charAndGlyph[2 * i], charAndGlyph[2 * i + 1]);
            return w.Done;
        }
        static FaceDetails Read(byte[] font) { return FaceDetails.Read(new MemoryStream(font, false), 0); }
        static string In(string f) { return Path.Combine(Inputs, f); }
        static string Tags(IEnumerable<FontFeature> f) { return string.Join(" ", f.Select(x => x.Tag)); }

        // ---------------- features
        static void FeatureWords()
        {
            Ok(Features.Describe("smcp", null).Name == "Small caps" && Features.Describe("onum", null).Name == "Old-style numbers" && Features.Describe("frac", null).Name == "Fractions" && Features.Describe("liga", null).DefaultOn && !Features.Describe("dlig", null).DefaultOn, "features in plain words; standard ligatures are on by default, decorative ones aren't");
            Ok(Features.Describe("ss03", "Open g").Name == "Set 3: Open g" && Features.Describe("ss03", null).Name == "Set 3" && Features.Describe("ss20", null).Use == FeatureUse.Switch && Features.Describe("ss21", null).Use == FeatureUse.Listed && Features.Describe("ss00", null).Use == FeatureUse.Listed, "stylistic sets 1-20 with the font's own name; there is no set 0 or 21");
            Ok(Features.Describe("cv07", "Slashed zero").Name == "Character variant 7: Slashed zero" && Features.Describe("cv07", null).Use == FeatureUse.Listed && Features.Describe("ZZZZ", null).Use == FeatureUse.Listed && Features.Describe("mark", null).Use == FeatureUse.Automatic, "character variants and unknown features are only listed; accent placement works by itself");
            Ok(Features.Label(" a\r\n\tb\u202E\u0007 c ") == "a b c" && Features.Label("\u200B \0") == null && Features.Label(new string('x', 5000)).Length == Features.MaxLabel + 3 && Features.Label("\uD800x") == "x", "a name out of a font: one line, no control or direction characters, not endless");
        }
        static void FeatureReading()
        {
            var name = Names(1, "Made Up", 2, "Regular", 256, "Round dots", 257, "Tall\u202E one");
            var d = Read(Font(false, "GSUB", Layout("liga", "liga", "ss01:256", "ss02", "cv01:257", "ccmp", "smcp", "QQQQ"), "GPOS", Layout("kern", "mark"), "name", name));
            Ok(Tags(d.Features) == "smcp liga ss01 ss02 kern ccmp mark QQQQ cv01", "both tables read, each feature once, in a fixed order (" + Tags(d.Features) + ")");
            Ok(d.Features.First(f => f.Tag == "ss01").Name == "Set 1: Round dots" && d.Features.First(f => f.Tag == "ss02").Own == null && d.Features.First(f => f.Tag == "cv01").Name == "Character variant 1: Tall one", "the font's own names for a stylistic set and a character variant");
            Ok(d.Features.First(f => f.Tag == "kern").Pos && !d.Features.First(f => f.Tag == "kern").Sub, "which table a feature is in");
            Ok(Read(Font(false)).Features.Count == 0 && Read(Font(false, "GSUB", new byte[0])).Features.Count == 0 && Read(Font(false, "GSUB", new W().U16(2, 0, 10, 14, 12, 0, 0, 1).Done)).Features.Count == 0, "no tables, an empty one, an unknown version: no features");
            Ok(Read(Font(false, "GSUB", Layout("ss01:999", "ss02:5"), "name", name)).Features.All(f => f.Own == null), "a name number that isn't there, or is one of the usual names, isn't used");
            var many = Enumerable.Range(0, 3000).Select(i => "" + (char)('A' + i % 26) + (char)('A' + i / 26 % 26) + (char)('A' + i / 676) + "x").ToArray();
            Ok(Read(Font(false, "GSUB", Layout(many))).Features.Count == Features.MaxFeatures, "a font that claims thousands of features is cut off at " + Features.MaxFeatures);
            var gab = FaceDetails.Read(In("Gabriola.ttf"), 0).Features;
            Ok(gab.Count(f => f.Tag.StartsWith("ss")) >= 6 && gab.Any(f => f.Tag == "onum" || f.Tag == "lnum") && gab.Any(f => f.Tag == "liga"), "Gabriola: " + Tags(gab));
            var cam = FaceDetails.Read(In("cambria.ttc"), 1); Ok(cam.Features.Count > 3, "the second font of a collection: " + Tags(cam.Features));
        }
        static void FeatureSwitching()
        {
            var all = new[] { "smcp", "c2sc", "lnum", "onum", "liga", "ss01", "kern", "mark" }.Select(t => Features.Describe(t, null)).ToList();
            Func<string, FontFeature> f = t => all.First(x => x.Tag == t); var set = new Dictionary<string, bool>(); var tb = new TextBlock();
            Features.Apply(tb, all, set);
            Ok(Typography.GetStandardLigatures(tb) && Typography.GetKerning(tb) && Typography.GetCapitals(tb) == FontCapitals.Normal, "nothing switched: the font's defaults");
            Features.Set(f("lnum"), true, all, set); Features.Set(f("onum"), true, all, set); Features.Set(f("ss01"), true, all, set); Features.Set(f("liga"), false, all, set); Features.Apply(tb, all, set);
            Ok(!Features.IsOn(f("lnum"), set) && Typography.GetNumeralStyle(tb) == FontNumeralStyle.OldStyle && Typography.GetStylisticSet1(tb) && !Typography.GetStylisticSet2(tb) && !Typography.GetStandardLigatures(tb), "old-style numbers take over from lining ones; other switches combine; a default can be switched off");
            Features.Set(f("smcp"), true, all, set); Features.Set(f("c2sc"), true, all, set); Features.Apply(tb, all, set); bool allSmall = Typography.GetCapitals(tb) == FontCapitals.AllSmallCaps && !Features.IsOn(f("smcp"), set);
            foreach (var x in all.ToList()) Features.Set(x, x.DefaultOn, all, set); Features.Apply(tb, all, set);
            Ok(allSmall && set.Count == 0 && Typography.GetCapitals(tb) == FontCapitals.Normal && Typography.GetStandardLigatures(tb) && !Typography.GetStylisticSet1(tb), "switched back: nothing is remembered and the text is as before");
            Features.Set(f("mark"), true, all, set); set["dlig"] = true; Features.Apply(tb, all, set);
            Ok(!set.ContainsKey("mark") && !Typography.GetDiscretionaryLigatures(tb), "a feature that isn't a switch, or that this style hasn't got, changes nothing");
        }
        static byte[] Pixels(FontFace face, string text, List<FontFeature> all, Dictionary<string, bool> set)
        {
            var t = FaceFonts.Preview(face, text, 40, false); t.Foreground = Brushes.Black; Features.Apply(t, all, set);
            var b = new Border { Background = Brushes.White, Child = t, Width = 900, Height = 110 }; b.Measure(new Size(900, 110)); b.Arrange(new Rect(0, 0, 900, 110)); b.UpdateLayout();
            var bmp = new RenderTargetBitmap(900, 110, 96, 96, PixelFormats.Pbgra32); bmp.Render(b); var px = new byte[900 * 110 * 4]; bmp.CopyPixels(px, 900 * 4, 0); return px;
        }
        static void WhatWpfDraws()
        {
            var face = Catalog.FromInfo(OpenType.Read(In("Gabriola.ttf"))[0], In("Gabriola.ttf")); var all = FaceDetails.Read(In("Gabriola.ttf"), 0).Features;
            var plain = Pixels(face, MainWindow.FeatureLine, all, new Dictionary<string, bool>()); var change = new List<string>(); var same = new List<string>();
            foreach (var f in all.Where(x => x.Use == FeatureUse.Switch))
            {
                var set = new Dictionary<string, bool>(); Features.Set(f, !f.DefaultOn, all, set);
                (plain.SequenceEqual(Pixels(face, MainWindow.FeatureLine, all, set)) ? same : change).Add(f.Tag);
            }
            Ok(plain.SequenceEqual(Pixels(face, MainWindow.FeatureLine, all, new Dictionary<string, bool>())) && change.Count(t => t.StartsWith("ss")) >= 5 && change.Contains("smcp"), "Gabriola's switches really change what's drawn: " + string.Join(" ", change) + " (no change in this text: " + string.Join(" ", same) + ")");
        }

        // ---------------- glyph names
        static byte[] Post(long version, int[] index, params string[] own)
        {
            var w = new W().U32(version, 0).U16(0, 0).U32(0, 0, 0, 0, 0); if (index != null) { w.U16(index.Length).U16(index); foreach (var s in own) w.U8(s.Length).S(s); }
            return w.Done;
        }
        static void PostNames()
        {
            Ok(GlyphNames.Mac.Length == 258 && GlyphNames.Mac[36] == "A" && GlyphNames.Mac[257] == "dcroat" && GlyphNames.Mac.Distinct().Count() == 258, "the standard Macintosh list: 258 different names");
            var map = Cmap('A', 1, 0x20AC, 2, 0x20B4, 3, 'B', 9);
            var g = Read(Font(false, "cmap", map, "post", Post(0x20000, new[] { 0, 36, 258, 259 }, "Euro", "uni 20B4\u0007"))).Glyphs;
            Ok(g.From == "post" && g.Of('A') == "A" && g.Of(0x20AC) == "Euro" && g.GlyphOf(0x20AC) == 2 && g.Name(0) == ".notdef", "post format 2: standard names and the font's own");
            Ok(g.Of(0x20B4) == "uni?20B4?" && g.Of('B') == null && g.Of('C') == null && g.GlyphOf('C') == -1 && g.Name(-1) == null, "odd characters in a name are shown as ?; a glyph past the list, or a character that isn't there, has none");
            var one = Read(Font(false, "cmap", map, "post", Post(0x10000, null))).Glyphs; Ok(one.Name(36) == "A" && one.Name(258) == null, "post format 1: the standard list");
            var three = Read(Font(false, "cmap", map, "post", Post(0x30000, null))).Glyphs; Ok(!three.Any && three.From == null && three.GlyphOf('A') == 1, "post format 3: no names, the glyph number is still known");
            var cut = Post(0x20000, new[] { 0, 258, 259, 400 }, "Euro", "Hryvnia"); cut = cut.Take(cut.Length - 3).ToArray(); var c = Read(Font(false, "cmap", map, "post", cut)).Glyphs;
            Ok(c.Of('A') == "Euro" && c.Of(0x20AC) == null && c.Of(0x20B4) == null, "a table cut off in the middle of a name: the names before it still work, a number past the list gives none");
            var ar = FaceDetails.Read(In("bahnschrift.ttf"), 0).Glyphs; bool letters = true; foreach (var ch in "ABCXYZabcxyz") if (ar.Of(ch) != ch.ToString()) letters = false;
            Ok(ar.From == "post" && letters && ar.Of('0') == "zero" && ar.Of('&') == "ampersand" && ar.Of(0xC1) == "Aacute" && ar.Of(0x20AC) == "Euro" && ar.Of(0x17E) == "zcaron", "Bahnschrift's names match its characters");
            Ok(OpenType.Characters(In("bahnschrift.ttf"), 0).SequenceEqual(ar.Map.Keys.OrderBy(x => x)), "the character map is the same list with and without glyph numbers");
        }
        static byte[] Ix(params byte[][] items)
        {
            var w = new W().U16(items.Length); if (items.Length == 0) return w.Done; w.U8(2); int o = 1; w.U16(o); foreach (var i in items) { o += i.Length; w.U16(o); } foreach (var i in items) w.Add(i); return w.Done;
        }
        static byte[] A(string s) { return Encoding.ASCII.GetBytes(s); }
        // a CFF table: charset -1 = write this one, 0-2 = ready-made
        static byte[] CffTable(byte[] charset, int ready, int glyphs, bool cid, params string[] strings)
        {
            Func<int, byte[]> num = v => new W().U8(29).U32(v).Done;
            var head = new byte[] { 1, 0, 4, 2 }; var name = Ix(A("MadeUp")); var str = Ix(strings.Select(A).ToArray()); var gsub = Ix();
            Func<int, int, byte[]> top = (cs, ch) => { var w = new W(); if (cid) w.Add(num(0)).Add(num(0)).Add(num(0)).U8(12, 30); return Ix(w.U8(30, 0x1A, 0x2F, 12, 3).Add(num(ch)).U8(15).Add(num(cs)).U8(17).Done); };
            int at = head.Length + name.Length + top(0, 0).Length + str.Length + gsub.Length; var cst = Ix(Enumerable.Range(0, glyphs).Select(i => new byte[] { 14 }).ToArray());
            return new W().Add(head).Add(name).Add(top(at, ready >= 0 ? ready : at + cst.Length)).Add(str).Add(gsub).Add(cst).Add(charset ?? new byte[0]).Done;
        }
        static string[] CffNamesOf(byte[] cff, int n) { var g = Read(Font(true, "CFF ", cff, "post", Post(0x30000, null))).Glyphs; return Enumerable.Range(0, n).Select(g.Name).ToArray(); }
        static void CffNames()
        {
            Ok(GlyphNames.Standard.Length == 391 && GlyphNames.Standard[34] == "A" && GlyphNames.Standard[66] == "a" && GlyphNames.Standard[228] == "zcaron" && GlyphNames.Standard[229] == "exclamsmall" && GlyphNames.Standard[378] == "Ydieresissmall" && GlyphNames.Standard[390] == "Semibold" && GlyphNames.Standard.Distinct().Count() == 391, "CFF's standard strings: 391 different names, the known ones in place");
            Ok(GlyphNames.Expert.Length == 166 && GlyphNames.ExpertSubset.Length == 87 && GlyphNames.ExpertSubset.All(x => GlyphNames.Expert.Contains(x)), "CFF's ready-made expert sets: 166 and 87 glyphs");
            Ok(string.Join(" ", CffNamesOf(CffTable(new W().U8(0).U16(34, 391, 392).Done, -1, 4, false, "Euro.alt", "f_f_i"), 5)) == ".notdef A Euro.alt f_f_i ", "CFF charset format 0, with the font's own strings");
            Ok(string.Join(" ", CffNamesOf(CffTable(new W().U8(1).U16(34).U8(2).U16(391).U8(9).Done, -1, 6, false, "one.a", "one.b"), 6)) == ".notdef A B C one.a one.b", "charset format 1: runs, cut off at the font's glyphs");
            Ok(string.Join(" ", CffNamesOf(CffTable(new W().U8(2).U16(66, 60000).Done, -1, 4, false), 4)) == ".notdef a b c" && string.Join(" ", CffNamesOf(CffTable(null, 0, 3, false), 3)) == ".notdef space exclam" && CffNamesOf(CffTable(null, 1, 3, false), 3)[2] == "exclamsmall", "charset format 2 and the ready-made ones");
            var g = Read(Font(true, "CFF ", CffTable(new W().U8(0).U16(1000).Done, -1, 2, true))).Glyphs; Ok(g.Cid && !g.Any && g.Name(1) == null, "a font that numbers its glyphs (CID) has no names");
            var n = CffNamesOf(CffTable(new W().U8(0).U16(34).Done, -1, 4, false), 4); Ok(n[1] == "A" && n[2] == null && n[3] == null, "a charset that stops early: the rest have no name");
            Ok(CffNamesOf(CffTable(new W().U8(0).U16(5000).Done, -1, 2, false, "x"), 2)[1] == null && CffNamesOf(CffTable(new W().U8(7).U16(34).Done, -1, 2, false), 2)[1] == null, "a string that isn't there, an unknown charset format: no name");
        }
        static void NameSearch()
        {
            var names = new Dictionary<int, string> { { 'A', "A" }, { 0xC1, "Aacute" }, { 0xE1, "aacute" }, { 0x20AC, "Euro" }, { 0x20B4, "uni20B4" }, { 0x20A0, "Eurocurrency" } };
            var chars = names.Keys.OrderBy(x => x).ToList(); Func<int, string> gn = c => names[c]; var old = CharSearch.NameSource; CharSearch.NameSource = c => c == 0x20AC ? "Euro Sign" : c == 0x20A0 ? "Euro-Currency Sign" : null;
            try
            {
                Ok(CharSearch.Find(chars, "Aacute", gn).SequenceEqual(new[] { 0xC1, 0xE1 }) && CharSearch.Find(chars, "aacute", gn).SequenceEqual(new[] { 0xE1, 0xC1 }), "a glyph name finds its character - the one spelled exactly that way first");
                Ok(CharSearch.Find(chars, "uni20", gn).SequenceEqual(new[] { 0x20B4 }) && CharSearch.Find(chars, "uni20").Count == 0, "the start of a glyph name; without the font's names there's nothing to find");
                Ok(CharSearch.Find(chars, "euro", gn).SequenceEqual(new[] { 0x20AC, 0x20A0 }) && CharSearch.Find(chars, "euro sign", gn).SequenceEqual(new[] { 0x20A0, 0x20AC }), "both kinds of name together: every character once");
                Ok(CharSearch.Find(chars, "A", gn).SequenceEqual(new[] { (int)'A' }) && CharSearch.Find(chars, "20AC", gn).SequenceEqual(new[] { 0x20AC }) && CharSearch.Find(chars, "", gn).Count == chars.Count && CharSearch.Find(chars, "zz", c => null).Count == 0, "single characters, codes and an empty search work as before");
            }
            finally { CharSearch.NameSource = old; }
        }

        // ---------------- the licence in short
        static LicenceKind L(string text, string link, string copyright) { return FontFacts.Licence(text, link, copyright, "Example Type").Kind; }
        static void Licences()
        {
            Ok(L("This Font Software is licensed under the SIL Open Font License, Version 1.1. This license is available with a FAQ at: https://scripts.sil.org/OFL", "https://scripts.sil.org/OFL", "Copyright 2020") == LicenceKind.Ofl && L("SIL OFL 1.1", null, null) == LicenceKind.Ofl, "OFL recognised from the licence text");
            Ok(L("Licensed under the Apache License, Version 2.0", null, null) == LicenceKind.Apache && L("", "http://www.apache.org/licenses/LICENSE-2.0", "") == LicenceKind.Apache && L(null, "openfontlicense.org", null) == LicenceKind.Ofl && L(null, null, "Copyright 2015 Example. Released under the Open Font License.") == LicenceKind.Ofl, "Apache from the text or the link; OFL from the link or the copyright line when there's no licence text");
            Ok(L(null, null, "Copyright 2020") == LicenceKind.NotSaid && L("  ", "", null) == LicenceKind.NotSaid && L("You may use this font as permitted by the EULA.", null, null) == LicenceKind.Unknown && L(null, "https://example.com/eula", null) == LicenceKind.Unknown, "nothing said, or a licence that isn't known");
            Ok(L("This font is not licensed under the SIL Open Font License.", null, null) == LicenceKind.Unclear && L("Formerly OFL. Now sold by Example Type.", null, null) == LicenceKind.Unclear && L("Apache License 2.0 or SIL Open Font License", null, null) == LicenceKind.Unclear && L("SIL Open Font License, free for personal use only", null, null) == LicenceKind.Unclear, "\"not under the OFL\", two licences, or extra conditions: never called open");
            Ok(L(null, "https://evil.example/?u=scripts.sil.org/OFL", null) == LicenceKind.Unknown && L(null, "https://scripts.sil.org.evil.example/OFL", null) == LicenceKind.Unknown && L(null, "file:///C:/OFL", null) == LicenceKind.Unknown && L("All rights reserved.", "https://openfontlicense.org", null) == LicenceKind.Unknown, "a link that only looks like the OFL's isn't it, and a link doesn't overrule the text");
            Ok(L("SOFLY Apache helicopters", null, null) == LicenceKind.Unknown, "part of a word isn't a licence");
            var texts = new[] { FontFacts.Licence("OFL", null, null, null).Text, FontFacts.Licence("Apache License", null, null, null).Text };
            Ok(texts.All(t => t.Contains("isn't legal advice") && t.Contains("generally")) && FontFacts.Licence(null, null, null, "Example\nType").Text.Contains("ask the maker (Example Type)") && FontFacts.Licence("EULA", null, null, null).Text.Contains("ask the maker"), "careful words: no legal advice for a known licence, \"ask the maker\" for the rest");
            var sw = Stopwatch.StartNew(); L(string.Concat(Enumerable.Repeat("open font not ", 200000)), new string('/', 100000), new string('n', 1000000)); Ok(sw.ElapsedMilliseconds < 2000, "a huge licence text doesn't hold the page up (" + sw.ElapsedMilliseconds + " ms)");
        }
        static byte[] Os2Table(int version, uint cp1, uint cp2, int length) { var b = new W().U16(version).Add(new byte[76]).U32(cp1, cp2).Add(new byte[40]).Done; return b.Take(length).ToArray(); }
        static void Os2()
        {
            var cp = Read(Font(false, "OS/2", Os2Table(4, 0x20000005, 0x80000000, 96))).CodePages;
            Ok(string.Join("; ", FontFacts.CodePages(cp)) == "Western European (1252); Cyrillic (1251); Macintosh Roman; DOS US (437)", "code pages from OS/2: " + string.Join("; ", FontFacts.CodePages(cp)));
            Ok(Read(Font(false, "OS/2", Os2Table(0, 5, 0, 96))).CodePages == null && Read(Font(false, "OS/2", Os2Table(4, 5, 0, 78))).CodePages == null && Read(Font(false)).CodePages == null && FontFacts.CodePages(null).Count == 0, "version 0, a short table or none: the font doesn't say");
            Ok(string.Join(" ", FontFacts.DeclaredScripts(new uint[] { 0x00000283, 0, 0x40, 1u << 25 })) == "Latin Greek Cyrillic Tibetan Ancient Anatolian" && FontFacts.DeclaredScripts(new uint[4]).Count == 0 && FontFacts.DeclaredScripts(new uint[2]).Count == 0, "scripts from OS/2's Unicode ranges, Latin named once");
            Ok(FontFacts.DeclaredScripts(new[] { uint.MaxValue, uint.MaxValue, uint.MaxValue, uint.MaxValue }).Count > 50 && FontFacts.CodePages(new[] { uint.MaxValue, uint.MaxValue }).Count == 34, "every bit set is fine");
            var ar = FaceDetails.Read(In("arial.ttf"), 0); Ok(FontFacts.CodePages(ar.CodePages).Contains("Greek (1253)") && FontFacts.DeclaredScripts(OpenType.Read(In("arial.ttf"))[0].UnicodeRange).Contains("Hebrew"), "Arial says Greek and Hebrew");
            Ok(FontFacts.Some(new[] { "a", "b", "c", "d" }, 2) == "a, b and 2 more" && FontFacts.Some(new[] { "a", "b", "c" }, 2) == "a, b, c" && FontFacts.Some(new string[0], 2) == "-", "a long list is shortened, never by just one");
        }

        // ---------------- damaged and hostile files: an answer or "not a font", quickly
        static string Try(byte[] font) { try { Read(font); return null; } catch (InvalidDataException) { return null; } catch (Exception e) { return e.GetType().Name + ": " + e.Message; } }
        static void Hostile()
        {
            var good = Font(true, "GSUB", Layout("liga", "ss01:256", "cv01:257"), "GPOS", Layout("kern"), "name", Names(1, "Made Up", 256, "One", 257, "Two"), "cmap", Cmap('A', 1, 'B', 2), "OS/2", Os2Table(4, 5, 5, 96),
                "post", Post(0x30000, null), "CFF ", CffTable(new W().U8(1).U16(34).U8(1).U16(391).U8(1).Done, -1, 5, false, "aa", "bb"));
            var post = Font(false, "cmap", Cmap('A', 1), "post", Post(0x20000, new[] { 0, 258, 259 }, "aa", "bb")); string bad = null; var sw = Stopwatch.StartNew(); int n = 0;
            foreach (var f in new[] { good, post })
            {
                for (int len = 0; len < f.Length; len++) { bad = bad ?? Try(f.Take(len).ToArray()); n++; }
                for (int i = 0; i < f.Length; i++) foreach (var v in new byte[] { 0, 1, 0x7F, 0x80, 0xFF }) { var b = (byte[])f.Clone(); b[i] = v; bad = bad ?? Try(b); n++; }
            }
            Ok(bad == null && sw.ElapsedMilliseconds < 20000, n + " cut-off and changed fonts: no crash, " + sw.ElapsedMilliseconds + " ms" + (bad == null ? "" : " - " + bad));
            // real tables with random damage
            var real = File.ReadAllBytes(In("Gabriola.ttf")); var rnd = new Random(16); sw.Restart(); bad = null; long worst = 0; var t = new Dictionary<string, long[]>(); { var r = new BE(new MemoryStream(real)); OpenType.Face(r, 0); t = r.Tables; }
            for (int k = 0; k < 150; k++)
            {
                var b = (byte[])real.Clone(); foreach (var tag in new[] { "GSUB", "GPOS", "post", "cmap", "name", "OS/2" }) { long[] x; if (t.TryGetValue(tag, out x)) for (int j = 0; j < 12; j++) b[x[0] + rnd.Next((int)Math.Min(x[1], j < 8 ? 64 : x[1]))] = (byte)rnd.Next(256); }
                var one = Stopwatch.StartNew(); bad = bad ?? Try(b); worst = Math.Max(worst, one.ElapsedMilliseconds);
            }
            Ok(bad == null && worst < 3000, "150 copies of a real font with random damage: no crash, the slowest " + worst + " ms" + (bad == null ? "" : " - " + bad));
            // tables made to waste time: ranges that repeat, counts far past the end, offsets that all point at one long string
            var g12 = new W().U16(0, 1).U16(3, 10).U32(12).U16(12, 0).U32(16 + 12 * 50000, 0, 50000); for (int i = 0; i < 50000; i++) g12.U32(0, 0x10FFFF, 1);
            sw.Restart(); var map = Read(Font(false, "cmap", g12.Done)).Glyphs.Map; Ok(map.Count > 1000000 && sw.ElapsedMilliseconds < 8000, "a cmap whose 50,000 ranges all cover everything is cut off (" + sw.ElapsedMilliseconds + " ms)");
            int seg = 16000; var g4 = new W().U16(0, 1).U16(3, 1).U32(12).U16(4, 0, 0, seg * 2, 0, 0, 0); for (int i = 0; i < seg; i++) g4.U16(0xFFFE); g4.U16(0); for (int i = 0; i < seg; i++) g4.U16(0); for (int i = 0; i < seg; i++) g4.U16(1); for (int i = 0; i < seg; i++) g4.U16(0);
            sw.Restart(); map = Read(Font(false, "cmap", g4.Done)).Glyphs.Map; Ok(map.Count > 60000 && sw.ElapsedMilliseconds < 8000, "the same trick with the older cmap format (" + sw.ElapsedMilliseconds + " ms)");
            var huge = new W().U32(0x00010000).U16(10, 10, 10, 65535).Add(Enumerable.Repeat(A("ss01\0\0"), 65535).SelectMany(x => x).ToArray());
            sw.Restart(); var hf = Read(Font(false, "GSUB", huge.Done)).Features; Ok(hf.Count == 1 && sw.ElapsedMilliseconds < 4000, "65,535 copies of one feature are one feature (" + sw.ElapsedMilliseconds + " ms)");
            var big = new byte[60000]; for (int i = 0; i < big.Length; i++) big[i] = (byte)'x'; var strs = new W().U16(30001).U8(2).U16(Enumerable.Range(0, 30002).Select(i => i == 0 || i % 2 == 0 ? 1 : 60001).ToArray()).Add(big);
            // (offsets that go up and down: half the strings are 60,000 letters, half run backwards)
            Func<int, byte[]> num = v => new W().U8(29).U32(v).Done; Func<int, int, byte[]> top = (cs, ch) => Ix(new W().Add(num(ch)).U8(15).Add(num(cs)).U8(17).Done);
            int at = 4 + Ix(A("X")).Length + top(0, 0).Length + strs.B.Count + 2; var glyphs = Ix(Enumerable.Range(0, 30001).Select(i => new byte[] { 14 }).ToArray());
            var cff = new W().U8(1, 0, 4, 2).Add(Ix(A("X"))).Add(top(at, at + glyphs.Length)).Add(strs.Done).U16(0).Add(glyphs).U8(2).U16(391, 65535).Done;
            sw.Restart(); var hc = Read(Font(true, "CFF ", cff)).Glyphs; Ok(hc.Name(1) != null && hc.Name(1).Length <= 100 && hc.Name(2) == null && sw.ElapsedMilliseconds < 4000, "30,000 glyph names that are all one long string stay short (" + sw.ElapsedMilliseconds + " ms)");
            Ok(Try(Font(true, "CFF ", new W().U8(1, 0, 255, 4).U16(0xFFFF).U8(4).Done)) == null && Throws(() => FaceDetails.Read(In("cambria.ttc"), 99)) && Throws(() => FaceDetails.Read(In("cambria.ttc"), -1)), "an index with nothing behind it; a font number a collection doesn't have");
        }
        static bool Throws(Action a) { try { a(); return false; } catch (InvalidDataException) { return true; } }

        // ---------------- on the family page
        static void Press(ToggleButton b) { ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(b).GetPattern(PatternInterface.Toggle)).Toggle(); }
        static void OnThePage()
        {
            var st = NewStore("v16-page"); foreach (var f in new[] { "Gabriola.ttf", "georgia.ttf", "bahnschrift.ttf", "webdings.ttf" }) { var p = Path.Combine(st.UserDir, f); File.Copy(In(f), p); File.SetAttributes(p, FileAttributes.Normal); st.Reg["HKCU"][Path.GetFileNameWithoutExtension(f) + " (TrueType)"] = p; } st.SaveReg();
            var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow(); var w = new MainWindow(c) { ForceWidth = 1240 }; c.Win = w;
            w.OpenDetail(c.Find("Gabriola"));
            Ok(w.FeatureSwitches.ContainsKey("ss04") && w.FeaturePreviews.Count == 2 && w.FeatureSwitches["liga"].IsChecked == true && w.FeatureSwitches["ss04"].IsChecked == false && w.FeatureSwitches.Values.All(b => b is SwitchToggle), "Gabriola's page has switches (" + w.FeatureSwitches.Count + ") and a preview; the defaults are on");
            Press(w.FeatureSwitches["ss04"]); Press(w.FeatureSwitches["liga"]);
            Ok(w.FeaturePreviews.All(t => Typography.GetStylisticSet4(t) && !Typography.GetStandardLigatures(t)) && w.FeatureSet.Count == 2, "pressing a switch changes the preview text");
            w.Rebuild(); bool kept = w.FeatureSwitches["ss04"].IsChecked == true && w.FeaturePreviews.All(t => Typography.GetStylisticSet4(t)); w.OpenDetail(c.Find("Gabriola"));
            Ok(kept && w.FeatureSet.Count == 0 && w.FeatureSwitches["ss04"].IsChecked == false, "a redraw keeps the switches; opening a family again starts with the defaults");
            w.SelectedChar = 0x20AC; w.Rebuild(); Ok(w.GlyphText != null && w.GlyphText.Text.StartsWith("Glyph "), "the selected character says its glyph: " + w.GlyphText.Text);
            w.OpenDetail(c.Find("Bahnschrift")); var gn = c.Details(c.Find("Bahnschrift").Main).Glyphs; w.CharQuery = "Aacute"; w.Rebuild();
            Ok(gn.Any && w.LastCharMatches.Count > 0 && w.LastCharMatches[0] == 0xC1 && w.GlyphText.Text.Contains("Aacute"), "searching the map for the glyph name Aacute: " + w.GlyphText.Text);
            w.OpenDetail(c.Find("Georgia")); Ok(w.LicenceShort.Text.Contains("ask the maker"), "Georgia's licence isn't one of the open ones: " + w.LicenceShort.Text);
            Ok(object.ReferenceEquals(c.Details(c.Find("Georgia").Main), c.Details(c.Find("Georgia").Main)), "a style's details are read once");
            File.Delete(Path.Combine(st.UserDir, "webdings.ttf")); w.OpenDetail(c.Find("Webdings")); Ok(w.FeatureSwitches.Count == 0 && w.FeaturePreviews.Count == 0, "a file that went away: the page still opens, with no features");
            w.ClosingForQuit = true; w.Close();
        }
    }
}
