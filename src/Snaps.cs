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
                if (!File.Exists(dst)) File.Copy(src, dst);
                File.SetAttributes(dst, FileAttributes.Normal);
                st.AddedOverride[dst] = Today.AddDays(-(int)u[2]);
                try { st.Reg["HKCU"][Planner.RegName(OpenType.Read(dst), dst)] = dst; } catch { }
            }
            st.SaveReg();
            return st;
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
                // the confirm boxes: a per-user uninstall, and the explicit admin step for a system font
                {
                    var d = new ConfirmDialog("Uninstall Gabriola?", "It's removed for your account and its files go to the Recycle Bin. Apps that are open may keep showing it until they restart.", new[] { "Gabriola.ttf" }, "Uninstall", null, false);
                    Snap.Save(d, Path.Combine(dir, "confirm-uninstall-" + look + ".png"), 520, 0); d.Close();
                    d = new ConfirmDialog("Remove a system font?", "Old Corp Sans is installed for everyone on this PC. Removing it needs admin rights: when you click \"Remove with admin...\", Windows asks for permission, then only the files below are removed (to the Recycle Bin). Windows' own fonts are never touched.", new[] { "oldcorp.ttf (system)", "oldcorpb.ttf (system)" }, "Remove with admin...", null, true);
                    Snap.Save(d, Path.Combine(dir, "confirm-admin-" + look + ".png"), 520, 0); d.Close();
                }
            }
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
