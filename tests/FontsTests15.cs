// Hallow Fonts 1.5 tests: Unicode blocks in the character map, identical files (size, then SHA-256; stoppable) and fonts that share a
// PostScript name. Every store is a FAKE store in the test folder and every font a COPY; nothing real is removed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace HallowFonts.Tests
{
    public static class Tests15
    {
        static Action<bool, string> Ok;
        static string Inputs, Root;
        static Func<string, FakeFontStore> NewStore;

        public static void All(Action<bool, string> ok, string inputs, Func<string, FakeFontStore> newStore)
        {
            Ok = ok; Inputs = inputs; Root = Path.GetDirectoryName(inputs); NewStore = newStore;
            BlockTable();
            BlocksOnThePage();
            SameFiles();
            StopTheScan();
            Reports();
            DuplicatesPage();
            OddFonts();
        }
        static string In(string f) { return Path.Combine(Inputs, f); }
        static string Write(string path, byte[] b) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, b); return path; }
        static byte[] Bytes(string f) { return File.ReadAllBytes(In(f)); }
        static byte[] Named(string f, string family, string version)
        {
            var n = new Dictionary<int, string>(); if (family != null) { n[1] = family; n[4] = family; n[16] = family; } if (version != null) n[5] = version;
            return Demo.WithNames(Bytes(f), n);
        }
        static void PutUser(FakeFontStore st, string name, byte[] b) { var p = Write(Path.Combine(st.UserDir, name), b); st.Reg["HKCU"][Path.GetFileNameWithoutExtension(name) + " (TrueType)"] = p; st.SaveReg(); }
        static void PutSystem(FakeFontStore st, string name, byte[] b) { Write(Path.Combine(st.SystemDir, name), b); st.Reg["HKLM"][Path.GetFileNameWithoutExtension(name) + " (TrueType)"] = name; st.SaveReg(); }
        static Controller App(FakeFontStore st, out MainWindow w)
        {
            var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            w = new MainWindow(c) { ForceWidth = 1240 }; c.Win = w;
            return c;
        }

        // ---------------- the block list and what a set of characters covers
        static void BlockTable()
        {
            var a = CharBlocks.All; bool sane = a.Count > 300;
            for (int i = 0; i < a.Count; i++) if (a[i].First > a[i].Last || a[i].First % 16 != 0 || a[i].Last % 16 != 15 || (i > 0 && a[i].First <= a[i - 1].Last) || a[i].Name.Trim().Length == 0) sane = false;
            Ok(sane && a[0].Name == "Basic Latin" && a.Last().Last == 0x10FFFF, "Unicode blocks: " + a.Count + " in order, none overlapping, whole columns, up to U+10FFFF");
            Ok(CharBlocks.Of('A').Name == "Basic Latin" && CharBlocks.Of(0x20AC).Name == "Currency Symbols" && CharBlocks.Of(0x3FF).Name == "Greek and Coptic" && CharBlocks.Of(0x400).Name == "Cyrillic" && CharBlocks.Of(0x1F600).Name == "Emoticons" && CharBlocks.Of(0x2FE0) == null && CharBlocks.Of(-5) == null,
                "a character's block, at the edges too; none for a code outside every block");
            var chars = new List<int> { 'A', 'B', 0x3B1, 0x20AC, 0x2FE0, 0x1F600 }; var c = CharBlocks.Covered(chars);
            Ok(string.Join("; ", c.Select(b => b.Name + "=" + b.Count)) == "Basic Latin=2; Greek and Coptic=1; Currency Symbols=1; Emoticons=1; Not in a named block=1", "only the blocks that are covered, in order, with how many characters each");
            Ok(CharBlocks.Covered(new[] { 0x3B1, 'A', 0x3B2, 'B' }).Select(b => b.Count).SequenceEqual(new[] { 2, 2 }) && CharBlocks.Covered(new int[0]).Count == 0 && CharBlocks.Covered(null).Count == 0 && CharBlocks.All[0].Count == 0, "characters out of order count right; no characters = no blocks; the list itself stays untouched");
            Ok(CharBlocks.In(chars, 0x370).SequenceEqual(new[] { 0x3B1 }) && CharBlocks.In(chars, CharBlocks.None).Count == 6 && CharBlocks.In(chars, CharBlocks.Outside).SequenceEqual(new[] { 0x2FE0 }) && CharBlocks.In(chars, 0x371).Count == 0, "the characters of one block; all of them; the ones in none; a wrong block start = nothing");
        }
        static void BlocksOnThePage()
        {
            var st = NewStore("v15-blocks"); PutUser(st, "georgia.ttf", Bytes("georgia.ttf")); PutUser(st, "georgiab.ttf", Bytes("georgiab.ttf")); PutUser(st, "webdings.ttf", Bytes("webdings.ttf"));
            MainWindow w; var c = App(st, out w);
            w.OpenDetail(c.Find("Georgia")); int all = w.LastCharMatches.Count;
            var blocks = w.BlockPicker.Items.OfType<CharBlock>().ToList();
            Ok(blocks.Count > 5 && blocks.Sum(b => b.Count) == all && blocks.All(b => b.Count > 0) && !blocks.Any(b => b.Name == "Hebrew") && w.BlockPicker.SelectedIndex == 0, "the picker lists only Georgia's blocks (" + blocks.Count + "), their counts add up to the map (" + all + "), All blocks first");
            var greek = blocks.First(b => b.Name == "Greek and Coptic");
            w.BlockPicker.SelectedItem = greek;
            Ok(w.LastCharMatches.Count == greek.Count && w.LastCharMatches.All(x => x >= 0x370 && x <= 0x3FF) && w.LastCharMatches.Contains(w.SelectedChar), "choosing Greek and Coptic shows its " + greek.Count + " characters and selects one of them");
            w.CharQuery = "U+03B"; w.Rebuild();
            Ok(w.CharBlockAt == 0x370 && ((CharBlock)w.BlockPicker.SelectedItem).Name == "Greek and Coptic" && w.LastCharMatches.Count == 16 && w.LastCharMatches.All(x => x >> 4 == 0x3B), "search and block together: only matches inside the block, and a redraw keeps both");
            w.CharQuery = "U+20AC"; w.Rebuild(); int none = w.LastCharMatches.Count;
            w.BlockPicker.SelectedIndex = 0;
            Ok(none == 0 && w.CharBlockAt == CharBlocks.None && w.LastCharMatches.SequenceEqual(new[] { 0x20AC }), "a match that's only in another block: nothing here, and All blocks finds it");
            w.CharQuery = ""; w.CharBlockAt = 0x370; w.DetailFace = c.Find("Georgia").Bold; w.Rebuild();
            Ok(w.CharBlockAt == 0x370 && w.LastCharMatches.Count > 0, "another style that has the block keeps it");
            w.DetailFace = c.Find("Webdings").Main; w.Rebuild();
            Ok(w.CharBlockAt == CharBlocks.None && w.BlockPicker.SelectedIndex == 0 && w.LastCharMatches.Count > 100, "a style without the block goes back to the whole map");
            w.OpenDetail(c.Find("Georgia")); w.CharBlockAt = 0x370; w.OpenDetail(c.Find("Georgia"));
            Ok(w.CharBlockAt == CharBlocks.None && w.LastCharMatches.Count == all, "opening a family starts with all blocks");
            w.ClosingForQuit = true; w.Close();
        }

        // ---------------- identical files
        static FontFace F(string path) { return new FontFace { File = path, Size = File.Exists(path) ? new FileInfo(path).Length : 5000, Family = Path.GetFileNameWithoutExtension(path), Style = "Regular" }; }
        static string Names(SameFileScan s) { return string.Join(" | ", s.Groups.Select(g => string.Join("+", g.Select(Path.GetFileName)))); }
        static void SameFiles()
        {
            var d = Path.Combine(Root, "v15-same"); var x = new byte[5000]; new Random(1).NextBytes(x); var y = (byte[])x.Clone(); y[4999] ^= 1;
            var a = Write(Path.Combine(d, "a.ttf"), x); var b = Write(Path.Combine(d, "b.ttf"), x); var o = Write(Path.Combine(d, "other.ttf"), y); var z = Write(Path.Combine(d, "z.ttf"), new byte[4000]);
            var read = new List<string>();
            Func<IEnumerable<string>, SameFileScan> scan = files => { var s = new SameFileScan(files.Select(F)); var open = s.Open; s.Open = p => { read.Add(Path.GetFileName(p)); return open(p); }; s.Run(null); return s; };
            var r = scan(new[] { a, b, o, z });
            Ok(Names(r) == "a.ttf+b.ttf" && r.Finished && r.Total == 3 && r.Done == 3, "identical files under different names are found; the same size with one byte different isn't (" + Names(r) + ")");
            Ok(!read.Contains("z.ttf"), "a file with a size of its own is never read");
            Ok(scan(new[] { a, a.ToUpperInvariant() }).Groups.Count == 0, "one file listed twice isn't its own copy");
            var gone = scan(new[] { a, Path.Combine(d, "gone.ttf"), b });
            Ok(Names(gone) == "a.ttf+b.ttf" && gone.Unreadable == 1 && gone.Finished, "a file that can't be read is counted and skipped, the rest still compared");
            using (new FileStream(o, FileMode.Open, FileAccess.Read, FileShare.None)) { var l = scan(new[] { a, o }); Ok(l.Groups.Count == 0 && l.Unreadable == 1, "a locked file: no claim about it"); }
            Ok(scan(new string[0]).Finished && new SameFileScan(new[] { new FontFace { File = a, Size = 0 }, new FontFace { File = b, Size = 0 } }).Total == 0, "nothing to check; files without a known size are left out");
            File.Delete(a); File.Delete(b); Ok(!File.Exists(a) && !File.Exists(b), "the check leaves no file open");
        }
        class Endless : Stream   // a file that never ends - only Stop gets out of it
        {
            public ManualResetEvent Started = new ManualResetEvent(false);
            public override int Read(byte[] b, int o, int n) { Started.Set(); Thread.Sleep(1); return n; }
            public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } }
            public override long Length { get { return 1; } } public override long Position { get { return 0; } set { } }
            public override void Flush() { } public override long Seek(long o, SeekOrigin s) { return 0; } public override void SetLength(long v) { } public override void Write(byte[] b, int o, int n) { }
        }
        static void StopTheScan()
        {
            var d = Path.Combine(Root, "v15-stop"); var small = new byte[100]; var big = new byte[200];
            var files = new[] { Write(Path.Combine(d, "s1.ttf"), small), Write(Path.Combine(d, "s2.ttf"), small), Write(Path.Combine(d, "b1.ttf"), big), Write(Path.Combine(d, "b2.ttf"), big) };
            var s = new SameFileScan(files.Select(F)); var open = s.Open; var endless = new Endless(); int steps = 0;
            s.Open = p => Path.GetFileName(p) == "b1.ttf" ? endless : open(p);
            var t = new Thread(() => s.Run(() => steps++)) { IsBackground = true }; t.Start();
            bool inside = endless.Started.WaitOne(5000); bool still = !s.Finished; s.Stop(); bool ended = t.Join(5000);
            Ok(inside && still && ended && s.Cancelled && !s.Finished, "Stop works in the middle of a big file, on its background thread");
            Ok(Names(s) == "s1.ttf+s2.ttf" && s.Done == 2 && steps == 2, "what was already sure is kept (" + Names(s) + "), and it doesn't say it finished");
        }

        // ---------------- the groups and why they're listed
        static void Reports()
        {
            var st = NewStore("v15-report");
            PutSystem(st, "georgia.ttf", Bytes("georgia.ttf"));                                                                        // Windows' own
            PutUser(st, "geo copy.ttf", Bytes("georgia.ttf"));                                                                         // the same file
            PutUser(st, "gab.ttf", Bytes("Gabriola.ttf")); PutUser(st, "gab-old1.ttf", Named("Gabriola.ttf", null, "Version 1.00")); PutUser(st, "gab-old2.ttf", Named("Gabriola.ttf", null, "Version 1.00"));   // a newer one and two identical older ones
            PutUser(st, "cam1.ttc", Bytes("cambria.ttc")); PutUser(st, "cam2.ttc", Bytes("cambria.ttc"));                              // a collection twice
            PutSystem(st, "impact.ttf", Bytes("impact.ttf")); PutUser(st, "brand.ttf", Named("impact.ttf", "Brand Headline", null));   // the same PostScript name
            var cat = Catalog.Load(st); var dups = Duplicates.Find(cat.Faces); var scan = new SameFileScan(cat.Faces); scan.Run(null);
            var r = DupReport.Make(cat, dups, scan.Groups);
            var id = r.Of(DupKind.Identical).ToList(); var sty = r.Of(DupKind.SameStyle).ToList(); var ps = r.Of(DupKind.SamePostScript).ToList();
            var geo = id.FirstOrDefault(x => x.Title.StartsWith("Georgia")); var cam = id.FirstOrDefault(x => x.Title.StartsWith("Cambria"));
            Ok(id.Count == 2 && geo != null && geo.Why.Contains("byte for byte") && geo.Why.Contains("different names") && geo.Keep.Source == FontSource.System, "identical files: listed once with the reason, the system copy kept");
            Ok(cam != null && cam.Files.Count == 2 && cam.Title.Contains("Cambria Math"), "a collection there twice is one group naming both fonts, not one group per font");
            Ok(sty.Count == 1 && sty[0].Title.StartsWith("Gabriola") && sty[0].Files.Count == 3 && sty[0].Keep.FileName == "gab.ttf" && sty[0].Why.StartsWith("The same family and style") && sty[0].Why.Contains("gab-old1.ttf") && sty[0].Why.Contains("gab-old2.ttf") && !sty[0].Why.Contains("gab.ttf"), "same family and style: says so, and which of its files are identical");
            Ok(ps.Count == 1 && ps[0].Title == "Impact" && ps[0].Why.Contains("Brand Headline and Impact") && ps[0].Keep == null && !ps[0].Extra.Any(), "the same PostScript name in two families: its own group, naming both; nothing is \"extra\"");
            var go = r.Removable(FontSource.User).Select(f => f.FileName).OrderBy(x => x).ToList();
            Ok(string.Join(",", go) == "cam2.ttc,gab-old1.ttf,gab-old2.ttf,geo copy.ttf" || string.Join(",", go) == "cam1.ttc,gab-old1.ttf,gab-old2.ttf,geo copy.ttf", "removable: the extra copies only - never the PostScript-name fonts (" + string.Join(",", go) + ")");
            var before = DupReport.Make(cat, dups, new List<List<string>>());
            Ok(!before.Of(DupKind.Identical).Any() && before.Of(DupKind.SameStyle).Count() == dups.Count && before.Of(DupKind.SamePostScript).Count() == 1, "before the files are read: everything under the same family and style, no claim that files are identical");
            // Windows' own as the extra copy: refused in the report AND by the plan
            var st2 = NewStore("v15-core"); PutSystem(st2, "arial.ttf", Bytes("arial.ttf")); PutSystem(st2, "arial2.ttf", Bytes("arial.ttf"));
            var cat2 = Catalog.Load(st2); var s2 = new SameFileScan(cat2.Faces); s2.Run(null); var r2 = DupReport.Make(cat2, Duplicates.Find(cat2.Faces), s2.Groups);
            Ok(r2.Cards.Count == 1 && r2.CoreExtras == 1 && r2.Removable(FontSource.System).Count == 0 && Planner.Uninstall(st2, cat2, r2.Cards[0].Extra, "x").Empty, "an identical copy of one of Windows' own fonts in the system folder is shown, never offered, and refused by the plan");
        }

        // ---------------- the page, removing through the usual plan, and Undo's history
        static void DuplicatesPage()
        {
            var st = NewStore("v15-page");
            PutUser(st, "one.ttf", Named("comic.ttf", "Holiday Hand", null)); PutUser(st, "two.ttf", Named("comic.ttf", "Holiday Hand", null));
            PutSystem(st, "impact.ttf", Bytes("impact.ttf")); PutUser(st, "brand.ttf", Named("impact.ttf", "Brand Headline", null));
            MainWindow w; var c = App(st, out w); w.Go("duplicates"); w.Rebuild();
            Ok(w.Report.Cards.Count == 2 && w.RemoveExtraButton != null && w.RemoveAdminButton == null && w.StopCheckButton == null && c.DupCount == 1, "the page: one identical pair and one shared PostScript name; the tab counts only the pair");
            var plan = Planner.Uninstall(st, c.Cat, w.Report.Removable(FontSource.User), "Remove extra copies");
            Ok(plan.Steps.Count(s => s.Kind == StepKind.DeleteFile) == 1 && !plan.NeedsAdmin && File.Exists(Path.Combine(st.UserDir, "one.ttf")) && File.Exists(Path.Combine(st.UserDir, "two.ttf")), "the plan removes one of the two, nothing before it's confirmed");
            int h = c.Hist.Entries.Count; var err = c.RunNow(plan, false); w.Rebuild();
            var left = Directory.GetFiles(st.UserDir).Select(Path.GetFileName).OrderBy(x => x).ToList();
            Ok(err == null && left.Count == 2 && left.Contains("brand.ttf") && c.Hist.Entries.Count == h + 1 && c.UndoFor(c.Hist.Entries[0]).ToRestore.Count == 1, "removed: one copy left, the PostScript-name font untouched, and History can undo it");
            Ok(w.RemoveExtraButton == null && w.Report.Cards.Single().Kind == DupKind.SamePostScript && c.DupCount == 0, "after the fonts are read again the check starts over: only the information group is left, with nothing to remove");
            // for real: on a background thread, Stop on the page, then Check again
            PutUser(st, "three.ttf", Named("comic.ttf", "Holiday Hand", null)); c.LoadNow();
            var endless = new Endless(); c.SameFilesHook = s => s.Open = p => endless; c.Headless = false; w.Rebuild();
            var stop = w.StopCheckButton; bool runs = stop != null && endless.Started.WaitOne(5000) && w.Report.Of(DupKind.Identical).Count() == 0 && w.Report.Of(DupKind.SameStyle).Count() == 1;
            var running = c.SameFiles();
            if (stop != null) stop.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Ok(runs && running.Cancelled && c.SameFiles() == running && w.StopCheckButton == null, "the check runs in the background while the page is usable; Stop on the page ends it, and it doesn't restart by itself");
            c.SameFilesHook = null; c.DropSameFiles(); var again = c.SameFiles();
            for (int i = 0; i < 1000 && !(again.Finished && w.Report.Of(DupKind.Identical).Any()); i++) { System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => { })); Thread.Sleep(5); }
            Ok(again != running && again.Finished && w.Report.Of(DupKind.Identical).Count() == 1, "checked again: when it's done the page redraws itself with the identical pair");
            c.Headless = true; w.ClosingForQuit = true; w.Close();
        }
        static void OddFonts()
        {
            // bitmap fonts: identical ones are shown, never offered (Undo couldn't install a .fon again)
            var st = NewStore("v15-odd"); var fon = new byte[3000]; new Random(2).NextBytes(fon);
            PutUser(st, "old.fon", fon); PutUser(st, "old copy.fon", fon);
            var cat = Catalog.Load(st); var s = new SameFileScan(cat.Faces); s.Run(null); var r = DupReport.Make(cat, Duplicates.Find(cat.Faces), s.Groups);
            Ok(r.Cards.Count == 1 && r.Cards[0].Kind == DupKind.Identical && r.Removable(FontSource.User).Count == 0, "identical bitmap fonts: shown, not offered for removal");
            Func<string, string, string, FontFace> f = (file, fam, ps) => new FontFace { File = file, Family = fam, Style = "Regular", PostScript = ps };
            Ok(DupReport.SamePostScript(new[] { f("a", "X", null), f("b", "Y", null), f("c", "X", " "), f("d", "Y", "") }).Count == 0, "fonts without a PostScript name aren't \"the same\"");
            Ok(DupReport.SamePostScript(new[] { f("a", "My Font", "MyFont"), f("b", "my-font", "MyFont") }).Count == 0, "the same family written differently isn't a different family");
            Ok(DupReport.SamePostScript(new[] { f("a", "X", "Name"), f("b", "Y", "name") }).Single().Count == 2, "PostScript names are compared without case");
            // a registry value with forward slashes is the same file as the one in the folder
            var st2 = NewStore("v15-slash"); var p = Write(Path.Combine(st2.UserDir, "lucon.ttf"), Bytes("lucon.ttf")); st2.Reg["HKCU"]["Lucida (TrueType)"] = p.Replace('\\', '/'); st2.SaveReg();
            var cat2 = Catalog.Load(st2); Ok(cat2.Faces.Count == 1 && cat2.Faces[0].Registered && Duplicates.Find(cat2.Faces).Count == 0, "a font registered as C:/... isn't listed as its own duplicate");
        }
    }
}
