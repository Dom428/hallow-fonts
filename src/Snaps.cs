// Hallow Fonts - "--snap <folder>": every page drawn to PNGs in dark and light, from a made-up font list. Windows' own Fonts folder
// is only READ (a fake registry lists a few of its files as "system"); the "per-user" fonts are copies in a temp folder that is
// removed afterwards. The fake store never writes outside that temp folder; no settings are saved; no pipe; no window is shown.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace HallowFonts
{
    public static class Demo
    {
        public static readonly DateTime Today = new DateTime(2026, 11, 28, 12, 0, 0);
        static readonly string[] SystemFiles = {
            "arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf", "bahnschrift.ttf", "calibri.ttf", "calibrib.ttf", "calibrii.ttf", "calibril.ttf", "cambria.ttc", "cambriab.ttf",
            "cambriai.ttf", "Candara.ttf", "Candarab.ttf", "Candarai.ttf", "comic.ttf", "comicbd.ttf", "consola.ttf", "consolab.ttf", "consolai.ttf", "consolaz.ttf", "cour.ttf", "courbd.ttf",
            "ebrima.ttf", "georgia.ttf", "georgiab.ttf", "georgiai.ttf", "georgiaz.ttf", "impact.ttf", "LeelawUI.ttf", "pala.ttf", "palab.ttf", "palai.ttf", "palabi.ttf",
            "segoepr.ttf", "segoesc.ttf", "seguiemj.ttf", "SegUIVar.ttf", "tahoma.ttf", "tahomabd.ttf", "times.ttf", "timesbd.ttf", "timesi.ttf", "timesbi.ttf", "trebuc.ttf", "trebucbd.ttf",
            "verdana.ttf", "verdanab.ttf", "webdings.ttf",
        };
        // per-user copies: (source in Windows' folder, name in the fake per-user folder, days before Today it was "installed")
        static readonly object[][] UserFiles = {
            new object[] { "Gabriola.ttf", "Gabriola.ttf", 2 }, new object[] { "Inkfree.ttf", "Inkfree.ttf", 9 }, new object[] { "sylfaen.ttf", "sylfaen.ttf", 75 },
            new object[] { "georgia.ttf", "georgia-2016.ttf", 400 }, new object[] { "verdana.ttf", "Verdana Regular.ttf", 120 }, new object[] { "arial.ttf", "arial-copy.ttf", 1 },
            new object[] { "impact.ttf", "Brand Headline.ttf", 60 },
        };
        public static string NewSource { get { return Path.Combine(WinFonts, "lucon.ttf"); } }
        public static string WinFonts { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts"); } }

        public static FakeFontStore Build(string root)
        {
            var st = new FakeFontStore(root, WinFonts) { ListFolders = false };
            st.Reg["HKLM"].Clear(); st.Reg["HKCU"].Clear();
            foreach (var f in SystemFiles)
            {
                var p = Path.Combine(WinFonts, f); if (!File.Exists(p)) continue;
                try { st.Reg["HKLM"][Planner.RegName(OpenType.Read(p), p)] = f; } catch { }
            }
            foreach (var u in UserFiles)
            {
                var src = Path.Combine(WinFonts, (string)u[0]); if (!File.Exists(src)) continue;
                var dst = Path.Combine(st.UserDir, (string)u[1]);
                if (!File.Exists(dst))
                {
                    // 1.5: an older Georgia, and a font renamed without changing its PostScript name (both made here, in the temp folder)
                    if ((string)u[1] == "georgia-2016.ttf") File.WriteAllBytes(dst, WithNames(File.ReadAllBytes(src), new Dictionary<int, string> { { 5, "Version 4.10" } }));
                    else if ((string)u[1] == "Brand Headline.ttf") File.WriteAllBytes(dst, WithNames(File.ReadAllBytes(src), new Dictionary<int, string> { { 1, "Brand Headline" }, { 4, "Brand Headline" }, { 16, "Brand Headline" } }));
                    else File.Copy(src, dst);
                }
                File.SetAttributes(dst, FileAttributes.Normal);
                st.AddedOverride[dst] = Today.AddDays(-(int)u[2]);
                try { st.Reg["HKCU"][Planner.RegName(OpenType.Read(dst), dst)] = dst; } catch { }
            }
            st.SaveReg();
            return st;
        }
        // 1.5: a font with some of its names changed (Windows ones; id -> text): a new name table is put at the end of the file
        public static byte[] WithNames(byte[] font, Dictionary<int, string> names)
        {
            Func<int, int> u16 = o => (font[o] << 8) | font[o + 1]; Func<int, int> u32 = o => (u16(o) << 16) | u16(o + 2);
            Action<byte[], int, int> put16 = (b, o, v) => { b[o] = (byte)(v >> 8); b[o + 1] = (byte)v; };
            int rec = -1; for (int i = 0; i < u16(4); i++) if (System.Text.Encoding.ASCII.GetString(font, 12 + 16 * i, 4) == "name") rec = 12 + 16 * i;
            int off = u32(rec + 8), len = u32(rec + 12);
            var table = font.Skip(off).Take(len).ToList(); int strings = u16(off + 4);
            for (int i = 0; i < u16(off + 2); i++)
            {
                int r = 6 + 12 * i; string text; if (u16(off + r) != 3 || !names.TryGetValue(u16(off + r + 6), out text)) continue;
                var t = System.Text.Encoding.BigEndianUnicode.GetBytes(text); var head = new byte[4]; put16(head, 0, t.Length); put16(head, 2, table.Count - strings);
                for (int k = 0; k < 4; k++) table[r + 8 + k] = head[k];
                table.AddRange(t);
            }
            var all = font.ToList(); while (all.Count % 4 != 0) all.Add(0);
            int at = all.Count; all.AddRange(table); var res = all.ToArray();
            put16(res, rec + 8, at >> 16); put16(res, rec + 10, at & 0xFFFF); put16(res, rec + 12, table.Count >> 16); put16(res, rec + 14, table.Count & 0xFFFF);
            return res;
        }
        public static void Fill(Controller c)
        {
            foreach (var f in new[] { "Georgia", "Bahnschrift", "Consolas", "Gabriola" }) if (c.Find(f) != null && !c.Coll.IsFavourite(f)) c.Coll.Favourites.Add(f);
            c.Coll.Collections.Add(new FontCollection { Name = "Headings", Families = new List<string> { "Impact", "Bahnschrift", "Georgia", "Segoe UI Variable" } });
            c.Coll.Collections.Add(new FontCollection { Name = "Code", Families = new List<string> { "Consolas", "Courier New" } });
            foreach (var f in new[] { "Georgia", "Palatino Linotype", "Bahnschrift", "Gabriola" }) if (c.Find(f) != null) c.Compare.Add(f);
        }
        // removes the temp folder file by file (only inside it - never a recursive delete of a computed path)
        public static void Clean(string root)
        {
            try
            {
                var r = Path.GetFullPath(root);
                if (!Path.GetFileName(r).StartsWith("HallowFontsSnap") || !r.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)) return;
                foreach (var f in Directory.GetFiles(r, "*", SearchOption.AllDirectories)) try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
                foreach (var d in Directory.GetDirectories(r, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) try { Directory.Delete(d, false); } catch { }
                Directory.Delete(r, false);
            }
            catch { }
        }
    }

    public static class Snaps
    {
        public static void All(Application app, string dir)
        {
            Directory.CreateDirectory(dir);
            Fmt.Now = Demo.Today;
            var root = Path.Combine(Path.GetTempPath(), "HallowFontsSnap" + Process.GetCurrentProcess().Id);
            LooseFonts.CacheDir = Path.Combine(root, "preview-cache"); Woff.CacheDir = Path.Combine(root, "woff-cache");   // 1.3: every preview copy stays in the temp folder
            try { Run(app, dir, root); }
            finally { Demo.Clean(root); }
        }
        static void Run(Application app, string dir, string root)
        {
            var junk = Path.Combine(root, "downloads", "notes.ttf");
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Accent.Hex = Accent.Own; Program.LoadTheme(app);
                var look = light ? "light" : "dark";
                foreach (var wide in new[] { 1240, 940 })
                {
                    double h = wide == 1240 ? 800 : 700; var tag = look + (wide == 1240 ? "" : "-narrow");
                    Controller c; MainWindow w;
                    Make(root, wide, out c, out w); w.Go("fonts"); Save(w, dir, "grid-" + tag, wide, h);
                    if (wide == 1240)
                    {
                        Make(root, wide, out c, out w); c.S.PreviewSize = 56; c.S.SampleText = "Hallow 0123"; w.ClassFilter = "serif"; w.Go("fonts"); Save(w, dir, "grid-serif-large-" + tag, wide, h);
                        Make(root, wide, out c, out w); w.Search = "seg"; w.Go("fonts"); Save(w, dir, "grid-search-" + tag, wide, h);
                        Make(root, wide, out c, out w); w.Go("favourites"); Save(w, dir, "favourites-" + tag, wide, h);
                        Make(root, wide, out c, out w); w.Go("recent"); Save(w, dir, "recent-" + tag, wide, h);
                    }
                    Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); Save(w, dir, "detail-" + tag, wide, h);
                    if (wide == 1240)
                    {
                        Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); w.SelectedChar = 0x20AC; w.Rebuild(); Save(w, dir, "detail-full-" + tag, wide, 0);
                        Make(root, wide, out c, out w); var bahn = c.Find("Bahnschrift"); if (bahn != null) { w.OpenDetail(bahn); Save(w, dir, "detail-variable-" + tag, wide, h); }
                        Make(root, wide, out c, out w); var emo = c.Find("Segoe UI Emoji"); if (emo != null) { w.OpenDetail(emo); Save(w, dir, "detail-emoji-" + tag, wide, h); }
                        // 1.2: the character map's search, by name and by the start of a code
                        Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); w.CharQuery = "sign"; w.SelectedChar = 0x20AC; Save(w, dir, "detail-charsearch-name-" + tag, wide, 0);
                        Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); w.CharQuery = "U+20A"; Save(w, dir, "detail-charsearch-code-" + tag, wide, 0);
                        Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); w.CharQuery = "zzz"; Save(w, dir, "detail-charsearch-none-" + tag, wide, 0);
                    }
                    // 1.2: axis sliders on a variable family, moved away from the default (Bahnschrift: bolder and condensed; Segoe UI Variable: bold, small optical size)
                    foreach (var vn in new[] { "Bahnschrift", "Segoe UI Variable" })
                    {
                        Make(root, wide, out c, out w); var vg = c.Find(vn) ?? c.Cat.Families.FirstOrDefault(x => x.Name.StartsWith(vn)); if (vg == null) continue;
                        w.OpenDetail(vg); var vf = VarFont.Load(vg.Main.File, vg.Main.Index); if (vf == null) continue;
                        w.SetAxes(vf.Axes.Select(a => a.Tag == "wdth" || a.Tag == "opsz" ? a.Min : a.Default + (a.Max - a.Default) * 0.7).ToArray());
                        Save(w, dir, "detail-axes-" + vn.Replace(" ", "").ToLowerInvariant() + "-" + tag, wide, h);
                    }
                    Make(root, wide, out c, out w); w.Go("compare"); Save(w, dir, "compare-" + tag, wide, h);
                    Make(root, wide, out c, out w); w.Go("duplicates"); Save(w, dir, "duplicates-" + tag, wide, h);
                    // 1.5: the whole Duplicates page; the character map jumped to a block, a search inside a block, one that's only elsewhere
                    Make(root, wide, out c, out w); w.Go("duplicates"); Save(w, dir, "duplicates15-full-" + tag, wide, 0);
                    Make(root, wide, out c, out w); c.SameFilesHook = x => x.Open = p => { if (p.IndexOf("verdana", StringComparison.OrdinalIgnoreCase) < 0) x.Stop(); return File.OpenRead(p); }; w.Go("duplicates"); Save(w, dir, "duplicates15-stopped-" + tag, wide, h);
                    Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); w.CharBlockAt = 0x0370; Save(w, dir, "detail15-block-" + tag, wide, 0);
                    // 1.6: OpenType features (a few switched on; a font with none), glyph names in the character map, the licence in short
                    Make(root, wide, out c, out w); w.OpenDetail(c.Find("Gabriola")); foreach (var t in new[] { "ss04", "lnum", "smcp" }) w.FeatureSet[t] = true; Save(w, dir, "detail16-features-" + tag, wide, 0);
                    Make(root, wide, out c, out w); w.OpenDetail(c.Find("Calibri")); w.FeatureSet["onum"] = true; w.FeatureSet["liga"] = false; Save(w, dir, "detail16-features-calibri-" + tag, wide, 0);
                    Make(root, wide, out c, out w); w.OpenDetail(c.Find("Bahnschrift")); w.CharQuery = "aacute"; Save(w, dir, "detail16-glyphname-" + tag, wide, 0);
                    Make(root, wide, out c, out w); { var ink = c.Find("Ink Free"); if (ink != null) { foreach (var x in ink.Faces) { x.License = "This Font Software is licensed under the SIL Open Font License, Version 1.1."; x.LicenseUrl = "https://openfontlicense.org"; } w.OpenDetail(ink); Save(w, dir, "detail16-licence-" + tag, wide, 0); } }
                    if (wide == 1240)
                    {
                        Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); w.CharBlockAt = 0x0400; w.CharQuery = "U+041"; Save(w, dir, "detail15-block-search-" + tag, wide, 0);
                        Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); w.CharBlockAt = 0x0400; w.CharQuery = "U+20AC"; Save(w, dir, "detail15-block-elsewhere-" + tag, wide, 0);
                    }
                    if (wide == 1240)
                    {
                        Make(root, wide, out c, out w); c.Compare.Clear(); w.Go("compare"); Save(w, dir, "compare-empty-" + tag, wide, h);
                        Make(root, wide, out c, out w); w.Go("settings"); Save(w, dir, "settings-" + tag, wide, h);
                        Make(root, wide, out c, out w); c.Message = "Removed 1 file (in the Recycle Bin)."; w.GoCollection("Headings"); Save(w, dir, "collection-" + tag, wide, h);
                    }
                }
                // the install dialog: new / already installed / not a font, then the steps, then done (run on the FAKE store)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(junk)); File.WriteAllText(junk, "this is not a font");
                    Controller c; MainWindow w; Make(root, 1240, out c, out w);
                    var files = new List<string> { Demo.NewSource, Path.Combine(Demo.WinFonts, "Candaraz.ttf"), Path.Combine(Demo.WinFonts, "georgia.ttf"), junk };
                    var d = new InstallDialog(c, c.PlanInstall(files));
                    Snap.Save(d, Path.Combine(dir, "install-" + look + ".png"), 640, 560); d.Close();
                    d = new InstallDialog(c, c.PlanInstall(files)) { ShowSteps = true }; d.Build();
                    Snap.Save(d, Path.Combine(dir, "install-steps-" + look + ".png"), 640, 0); d.Close();
                    var plan = c.PlanInstall(files); c.RunNow(plan, false);
                    d = new InstallDialog(c, plan); d.ShowDone("Installed 2 fonts for you. Apps that were already open may need a restart to show them.");
                    Snap.Save(d, Path.Combine(dir, "install-done-" + look + ".png"), 640, 560); d.Close();
                    w.ClosingForQuit = true; w.Close();
                    // reset the per-user folder for the next look
                    foreach (var s in plan.Steps.Where(x => x.Kind == StepKind.Copy && x.Ok)) try { File.Delete(s.Path); } catch { }
                }
                // 1.2: a .woff (unpacked to a .ttf when it's installed) and a .woff2 (refused, with the reason) - both made here
                {
                    var cor = Path.Combine(Demo.WinFonts, "corbel.ttf");
                    if (File.Exists(cor))
                    {
                        Woff.CacheDir = Path.Combine(root, "woff-cache");
                        var woff = Path.Combine(root, "downloads", "Corbel.woff"); var woff2 = Path.Combine(root, "downloads", "Brand-Sans.woff2");
                        Directory.CreateDirectory(Path.GetDirectoryName(woff));
                        File.WriteAllBytes(woff, Woff.FromSfnt(File.ReadAllBytes(cor))); File.WriteAllBytes(woff2, new byte[] { (byte)'w', (byte)'O', (byte)'F', (byte)'2', 0, 1, 0, 0 });
                        Controller c; MainWindow w; Make(root, 1240, out c, out w);
                        var files = new List<string> { woff, woff2 };
                        var d = new InstallDialog(c, c.PlanInstall(files)) { ShowSteps = true }; d.Build();
                        Snap.Save(d, Path.Combine(dir, "install-woff-" + look + ".png"), 640, 0); d.Close();
                        w.ClosingForQuit = true; w.Close();
                    }
                }
                // 1.3: Preview - a folder of fonts that aren't installed (copies in the temp folder), two of them ticked; and the empty page
                {
                    LooseFonts.CacheDir = Path.Combine(root, "preview-cache"); Woff.CacheDir = Path.Combine(root, "woff-cache");
                    var folder = PreviewFolder(root);
                    foreach (var wide in new[] { 1240, 940 })
                    {
                        Controller c; MainWindow w; Make(root, wide, out c, out w);
                        c.PreviewFolder(folder);
                        foreach (var v in c.Loose.Verdicts.Where(x => x.WillInstall).Take(2)) c.Loose.Ticked.Add(v.Source);
                        Save(w, dir, "preview-" + look + (wide == 1240 ? "" : "-narrow"), wide, wide == 1240 ? 800 : 700);
                    }
                    // dropped: a folder (a .woff, a .woff2, two fonts), a file that isn't a font, one that's installed
                    { Controller c; MainWindow w; Make(root, 1240, out c, out w); c.PreviewFiles(new[] { Path.Combine(folder, "Brand kit"), Path.Combine(folder, "readme-not-a-font.ttf"), Path.Combine(folder, "georgia.ttf") }, false); Save(w, dir, "preview-dropped-" + look, 1240, 800); }
                    { Controller c; MainWindow w; Make(root, 1240, out c, out w); c.S.DropToPreview = true; w.Go("preview"); Save(w, dir, "preview-empty-" + look, 1240, 800); }
                }
                // 1.4: activation sets (one on, one with a missing file), history with Undo, compare's new views, the waterfall, empty pages
                {
                    var folder = PreviewFolder(root);
                    foreach (var wide in new[] { 1240, 940 })
                    {
                        var tag = look + (wide == 1240 ? "" : "-narrow"); double h = wide == 1240 ? 800 : 700;
                        Controller c; MainWindow w;
                        Make(root, wide, out c, out w); DemoSets(c, folder); w.Go("sets"); Save(w, dir, "sets-" + tag, wide, h);
                        Make(root, wide, out c, out w); DemoHistory(c, root); w.Go("history"); Save(w, dir, "history-" + tag, wide, h);
                        Make(root, wide, out c, out w); c.CompareStyle[Catalog.Norm("Georgia")] = "Bold"; w.Go("compare"); Save(w, dir, "compare14-columns-" + tag, wide, h);
                        Make(root, wide, out c, out w); c.S.CompareView = "lines"; w.Go("compare"); Save(w, dir, "compare14-lines-" + tag, wide, h);
                        Make(root, wide, out c, out w); w.OpenDetail(c.Find("Georgia")); Save(w, dir, "detail14-full-georgia-" + tag, wide, 0);   // the whole page: the waterfall under the styles
                        if (wide == 1240)
                        {
                            Make(root, wide, out c, out w); c.Compare.Clear(); c.Compare.Add("Georgia"); w.compareQuery = "ca"; w.Go("compare"); Save(w, dir, "compare14-add-" + tag, wide, h);
                            Make(root, wide, out c, out w); w.Go("sets"); Save(w, dir, "sets-empty-" + tag, wide, h);
                            Make(root, wide, out c, out w); w.Go("history"); Save(w, dir, "history-empty-" + tag, wide, h);
                            Make(root, wide, out c, out w); w.OpenDetail(c.Find("Consolas")); w.Rebuild(); Save(w, dir, "detail14-full-consolas-" + tag, wide, 0);
                            Make(root, wide, out c, out w); c.PreviewFolder(folder); Save(w, dir, "preview14-saveset-" + tag, wide, h);
                            Make(root, wide, out c, out w); w.ClassFilter = "mono"; w.Go("fonts"); Save(w, dir, "grid14-mono-" + tag, wide, h);
                        }
                    }
                }
                // the confirm boxes: a per-user uninstall, and the explicit admin step for a system font
                {
                    var d = new ConfirmDialog("Uninstall Gabriola?", "It's removed for your account and its files go to the Recycle Bin. Apps that are open may keep showing it until they restart.", new[] { "Gabriola.ttf" }, "Uninstall", null, false);
                    Snap.Save(d, Path.Combine(dir, "confirm-uninstall-" + look + ".png"), 520, 0); d.Close();
                    d = new ConfirmDialog("Remove a system font?", "Old Corp Sans is installed for everyone on this PC. Removing it needs admin rights: when you click \"Remove with admin...\", Windows asks for permission, then only the files below are removed (to the Recycle Bin). Windows' own fonts are never touched.", new[] { "oldcorp.ttf (system)", "oldcorpb.ttf (system)" }, "Remove with admin...", null, true);
                    Snap.Save(d, Path.Combine(dir, "confirm-admin-" + look + ".png"), 520, 0); d.Close();
                }
            }
            Specimens(dir, root);
        }
        // 1.3: a made-up "downloaded fonts" folder: copies of some of Windows' fonts that the demo doesn't list as installed, one that it
        // does (Georgia), a .woff, a .woff2 and a file that isn't a font - all inside the temp folder
        public static string PreviewFolder(string root)
        {
            var folder = Path.Combine(root, "Downloads", "Fonts to try"); var sub = Path.Combine(folder, "Brand kit");
            Directory.CreateDirectory(sub);
            foreach (var n in new[] { "lucon.ttf", "Candaraz.ttf", "constan.ttf", "framd.ttf", "gadugi.ttf", "georgia.ttf", "Nirmala.ttc", "javatext.ttf" })
            {
                var src = Path.Combine(Demo.WinFonts, n); var dst = Path.Combine(n == "framd.ttf" || n == "gadugi.ttf" ? sub : folder, n);
                if (File.Exists(src) && !File.Exists(dst)) { File.Copy(src, dst); File.SetAttributes(dst, FileAttributes.Normal); }
            }
            var cor = Path.Combine(Demo.WinFonts, "corbel.ttf");
            if (File.Exists(cor)) File.WriteAllBytes(Path.Combine(sub, "Corbel Web.woff"), Woff.FromSfnt(File.ReadAllBytes(cor)));
            File.WriteAllBytes(Path.Combine(sub, "Brand-Sans.woff2"), new byte[] { (byte)'w', (byte)'O', (byte)'F', (byte)'2', 0, 1, 0, 0 });
            File.WriteAllText(Path.Combine(folder, "readme-not-a-font.ttf"), "this is not a font");
            return folder;
        }
        // 1.4: two made-up sets of the temp folder's fonts - "Poster project" switched on (through the FAKE store's log), "Client X brand" off
        static void DemoSets(Controller c, string folder)
        {
            c.Sets = new SetStore { Session = WinSession.Key() };
            int sk; var files = LooseFonts.Scan(folder, out sk);
            c.Sets.AddFiles("Poster project", files.Where(f => f.EndsWith("lucon.ttf") || f.EndsWith("Candaraz.ttf") || f.EndsWith("constan.ttf") || f.EndsWith("framd.ttf") || f.EndsWith("georgia.ttf")));
            c.Sets.AddFiles("Client X brand", files.Where(f => f.EndsWith("gadugi.ttf") || f.EndsWith("javatext.ttf") || f.EndsWith(".woff") || f.EndsWith("Nirmala.ttc")));
            c.Sets.Get("Client X brand").Files.Add(Path.Combine(folder, "Brand kit", "Brand-Display.otf"));   // a file that's gone
            c.SwitchSet(c.Sets.Get("Poster project"), true, null);
            c.Message = "\"Poster project\" is on: " + c.Sets.Get("Poster project").Note + " Apps that were already open may need a restart to show the fonts.";
        }
        // 1.4: a made-up history: an install (undoable), a removal with its kept copy (undoable), an update that was undone, and its undo
        static void DemoHistory(Controller c, string root)
        {
            var copies = Path.Combine(root, "history-copies");
            c.Hist = new HistoryStore { BackupRoot = copies };
            var gab = c.Find("Gabriola"); var ink = c.Find("Ink Free");
            var kept = Path.Combine(copies, "demo-2", "oldcorp.ttf"); Directory.CreateDirectory(Path.GetDirectoryName(kept));
            var src = Path.Combine(Demo.WinFonts, "constan.ttf"); if (File.Exists(src) && !File.Exists(kept)) { File.Copy(src, kept); File.SetAttributes(kept, FileAttributes.Normal); }
            Func<double, string> at = hours => Demo.Today.AddHours(-hours).ToString("s", System.Globalization.CultureInfo.InvariantCulture);
            var e4 = new HistoryEntry { Id = "demo-4", When = at(240), Installed = { new HistoryItem { Family = "Verdana", Style = "Regular", File = "Verdana Regular.ttf", Scope = FontSource.User } }, Removed = { new HistoryItem { Family = "Verdana", Style = "Regular", File = "verdana-old.ttf", Scope = FontSource.User } }, Undone = true, UndoneWhen = at(200) };
            var e3 = new HistoryEntry { Id = "demo-3", When = at(200), UndoOf = "demo-4", Removed = { new HistoryItem { Family = "Verdana", Style = "Regular", File = "Verdana Regular.ttf", Scope = FontSource.User } } };
            var e2 = new HistoryEntry { Id = "demo-2", When = at(26), Removed = { new HistoryItem { Family = "Old Corp Sans", Style = "Regular", File = Path.Combine(c.Store.FontsDir(FontSource.User), "oldcorp.ttf"), Backup = kept, Scope = FontSource.User } } };
            var e1 = new HistoryEntry { Id = "demo-1", When = at(2) };
            if (gab != null) e1.Installed.Add(new HistoryItem { Family = gab.Name, Style = "Regular", File = gab.Main.File, Scope = FontSource.User });
            if (ink != null) e1.Installed.Add(new HistoryItem { Family = ink.Name, Style = "Regular", File = ink.Main.File, Scope = FontSource.User });
            foreach (var e in new[] { e4, e3, e2, e1 }) { e.Title = History.Title(e); c.Hist.Entries.Insert(0, e); }
        }
        // 1.3: the specimen sheets (paper: the same in light and dark) as PNGs of each page, and the PDF itself
        static void Specimens(string dir, string root)
        {
            Controller c; MainWindow w; Make(root, 1240, out c, out w);
            foreach (var name in new[] { "Georgia", "Bahnschrift" })
            {
                var g = c.Find(name); if (g == null) continue;
                var tag = name.ToLowerInvariant();
                var pages = Specimen.Pages(g, c.S.SampleText, c.Characters, Demo.Today, Specimen.A4);
                for (int i = 0; i < pages.Count; i++)
                {
                    var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(Specimen.Render(pages[i], 96)));
                    using (var f = File.Create(Path.Combine(dir, "specimen-" + tag + "-p" + (i + 1) + ".png"))) enc.Save(f);
                }
                Specimen.SavePdf(g, c.S.SampleText, c.Characters, Path.Combine(dir, "specimen-" + tag + ".pdf"), Demo.Today, Specimen.A4);
            }
            Specimen.SavePdf(c.Find("Georgia"), c.S.SampleText, c.Characters, Path.Combine(dir, "specimen-georgia-letter.pdf"), Demo.Today, Specimen.Letter);
            w.ClosingForQuit = true; w.Close();
        }
        static void Make(string root, double wide, out Controller c, out MainWindow w)
        {
            c = new Controller(Demo.Build(root), new FontsSettings(), true);
            c.LoadNow(); Demo.Fill(c);
            w = new MainWindow(c) { ForceWidth = wide, Width = wide }; c.Win = w;
        }
        static void Save(MainWindow w, string dir, string name, double wide, double h)
        {
            w.ForceWidth = wide; w.Rebuild();
            Snap.Save(w, Path.Combine(dir, name + ".png"), wide, h);
            w.ClosingForQuit = true; w.Close();
        }
    }
}
