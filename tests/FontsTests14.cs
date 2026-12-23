// Hallow Fonts 1.4 tests: activation sets, history + Undo, the size waterfall, categories from the font's own data, compare. Every
// store is a FAKE store in the test folder and every font file a COPY of one from C:\Windows\Fonts: switching a set on is checked to
// load fonts ONLY through the fake store's log (no copy into a Fonts folder, no registry value); nothing real is loaded, installed,
// removed or registered, and the real store is checked to refuse a session load in test mode. History's kept copies live in the
// test folder; nothing goes to the real Recycle Bin.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HallowFonts.Tests
{
    public static class Tests14
    {
        static Action<bool, string> Ok;
        static string Inputs, Root;
        static Func<string, FakeFontStore> NewStore;

        public static void All(Action<bool, string> ok, string inputs, Func<string, FakeFontStore> newStore)
        {
            Ok = ok; Inputs = inputs; Root = Path.GetDirectoryName(inputs); NewStore = newStore;
            LooseFonts.CacheDir = Path.Combine(Root, "preview-cache14"); Woff.CacheDir = Path.Combine(Root, "woff-cache14");
            var oldKey = WinSession.Key;
            try
            {
                WinSession.Key = () => "1|" + new DateTime(2026, 12, 1, 8, 0, 0).Ticks;
                Sessions();
                SetStoreFile();
                SwitchSets();
                BigSet();
                SetsInTheApp();
                HistoryAndUndo();
                HistoryLimits();
                Waterfall();
                Categories();
                Compare();
                Shortcuts();
                OldSettings();
            }
            finally { WinSession.Key = oldKey; LooseFonts.CacheDir = null; Woff.CacheDir = null; }
        }
        static string In(string f) { return Path.Combine(Inputs, f); }
        static string Put(string from, string to) { Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(from, to, true); File.SetAttributes(to, FileAttributes.Normal); return to; }
        static void PutSystem(FakeFontStore st, string file, string asName)
        {
            var dst = Put(file.Contains("\\") ? file : In(file), Path.Combine(st.SystemDir, asName ?? Path.GetFileName(file)));
            st.Reg["HKLM"][Planner.RegName(OpenType.Read(dst), dst)] = Path.GetFileName(dst); st.SaveReg();
        }
        static void PutUser(FakeFontStore st, string file, string asName)
        {
            var dst = Put(file.Contains("\\") ? file : In(file), Path.Combine(st.UserDir, asName ?? Path.GetFileName(file)));
            st.Reg["HKCU"][Planner.RegName(OpenType.Read(dst), dst)] = dst; st.SaveReg();
        }
        // a copy with a name swapped (same length, UTF-16BE and ASCII) - a family that isn't one of Windows' own
        static string Renamed(string file, string from, string to, string asName)
        {
            var b = File.ReadAllBytes(In(file));
            foreach (var enc in new Encoding[] { Encoding.BigEndianUnicode, Encoding.ASCII })
            {
                var f = enc.GetBytes(from); var t = enc.GetBytes(to);
                for (int i = 0; i + f.Length <= b.Length; i++) { bool m = true; for (int k = 0; k < f.Length && m; k++) m = b[i + k] == f[k]; if (m) { Array.Copy(t, 0, b, i, t.Length); i += f.Length - 1; } }
            }
            var dst = Path.Combine(Root, "renamed14", asName); Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.WriteAllBytes(dst, b); return dst;
        }
        static Controller App(FakeFontStore st, out MainWindow w)
        {
            var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            w = new MainWindow(c) { ForceWidth = 1240 }; c.Win = w;
            return c;
        }

        // ---------------- which Windows session it is
        static void Sessions()
        {
            var t = new DateTime(2026, 12, 1, 8, 0, 0).Ticks;
            Ok(WinSession.Same("1|" + t, "1|" + (t + TimeSpan.FromSeconds(70).Ticks)), "the same session: same session id, the boot time a minute apart (clock drift)");
            Ok(!WinSession.Same("1|" + t, "2|" + t) && !WinSession.Same("1|" + t, "1|" + (t + TimeSpan.FromHours(5).Ticks)) && !WinSession.Same(null, "1|" + t) && !WinSession.Same("junk", "1|" + t),
                "a different session: signed out (another session id), restarted (another boot time), or nothing saved");
            var real = new RealFontStore(true);
            bool refused = false; try { real.LoadForSession(In("lucon.ttf")); } catch (InvalidOperationException) { refused = true; }
            bool refused2 = false; try { real.UnloadForSession(In("lucon.ttf")); } catch (InvalidOperationException) { refused2 = true; }
            Ok(refused && refused2 && !real.WritesAllowed, "the REAL store refuses to load or unload a font for the session in test mode (nothing reaches Windows)");
        }

        // ---------------- sets.json: create, add, rename, persist; sets that were on in another session come back off
        static void SetStoreFile()
        {
            var file = Path.Combine(Root, "sets14", "sets.json");
            var st = SetStore.Load(file, WinSession.Key());
            Ok(st.Sets.Count == 0 && st.ForgottenAtStart == 0, "no sets.json yet: no sets");
            var kit = Path.Combine(Root, "sets14", "kit");
            var a = Put(In("lucon.ttf"), Path.Combine(kit, "lucon.ttf")); var b = Put(In("comic.ttf"), Path.Combine(kit, "comic.ttf"));
            File.WriteAllText(Path.Combine(kit, "notes.txt"), "x");
            st.Create("Client X");
            Ok(st.AddFiles("Client X", new[] { a, b, a, Path.Combine(kit, "notes.txt") }) == 2 && st.Get("client x").Files.Count == 2, "add files: font files once each (not a .txt), names match without case");
            Ok(st.Create("Client X") == st.Get("Client X") && st.Sets.Count == 1, "a second set with the same name isn't made");
            Ok(st.Rename("Client X", "Client Y") && st.Get("Client Y") != null && !st.Rename("Nope", "Z"), "rename");
            st.Get("Client Y").On = true; st.Get("Client Y").Loaded.Add(a); st.Session = WinSession.Key(); st.Save();
            var again = SetStore.Load(file, WinSession.Key());
            Ok(again.Sets.Count == 1 && again.Get("Client Y").On && again.Get("Client Y").Loaded.Count == 1 && again.ForgottenAtStart == 0, "saved and read back; still on in the same session");
            var after = SetStore.Load(file, "1|" + new DateTime(2026, 12, 2, 9, 0, 0).Ticks);
            Ok(!after.Get("Client Y").On && after.Get("Client Y").Loaded.Count == 0 && after.ForgottenAtStart == 1, "after a restart / sign-out: shown as off (Windows has dropped its fonts) - and the app says so");
            Ok(after.RemoveMissing("Client Y", f => f != b) == 1 && after.Get("Client Y").Files.Count == 1, "remove missing files");
            File.WriteAllText(file, "{ not json");
            Ok(SetStore.Load(file, WinSession.Key()).Sets.Count == 0, "a damaged sets.json: no sets, no crash");
        }

        // ---------------- switching on and off through the FAKE store
        static FakeFontStore setStore; static string kitDir;
        static void SwitchSets()
        {
            var st = NewStore("v14-sets"); setStore = st;
            PutSystem(st, "georgia.ttf", null);
            kitDir = Path.Combine(Root, "v14-kit");
            var lucon = Put(In("lucon.ttf"), Path.Combine(kitDir, "lucon.ttf")); var comic = Put(In("comic.ttf"), Path.Combine(kitDir, "comic.ttf"));
            var geo = Put(In("georgia.ttf"), Path.Combine(kitDir, "georgia.ttf"));                                       // installed already
            var woff = Path.Combine(kitDir, "Arial Web.woff"); File.WriteAllBytes(woff, Woff.FromSfnt(File.ReadAllBytes(In("arial.ttf"))));
            var junk = Path.Combine(kitDir, "junk.ttf"); File.WriteAllText(junk, "not a font");
            var gone = Path.Combine(kitDir, "gone.ttf");
            var cat = Catalog.Load(st);
            var sets = new SetStore { Session = WinSession.Key() };
            var set = sets.Create("Poster");
            set.Files.AddRange(new[] { lucon, comic, geo, woff, junk, gone });
            var checks = Activation.Check(st, cat, set);
            Func<string, string> S = f => checks.First(x => x.File == f).Status;
            Ok(S(lucon) == "load" && S(comic) == "load" && S(geo) == "installed" && S(woff) == "woff" && S(junk) == "notfont" && S(gone) == "missing",
                "what each file is: ready, installed already, a WOFF (can't be loaded for a session), not a font, missing");
            Ok(Activation.Summary(checks) == "6 files: 2 can be switched on, 1 installed already, 1 WOFF (install instead), 1 missing, 1 skipped.", "the summary line: " + Activation.Summary(checks));

            int logBefore = st.Log.Count; var regBefore = File.ReadAllText(st.RegFile); var userBefore = Directory.GetFiles(st.UserDir).Length;
            Ok(Activation.SwitchOn(st, cat, sets, set) == null && set.On && set.Loaded.Count == 2 && st.SessionLoaded.Contains(lucon) && st.SessionLoaded.Contains(comic), "switch on: the 2 ready fonts are loaded for the session");
            var added = st.Log.Skip(logBefore).ToList();
            Ok(added.Count(l => l.StartsWith("AddFontResourceEx (this session)")) == 2 && added.Count(l => l == "WM_FONTCHANGE") == 1 && !added.Any(l => l.StartsWith("copy") || l.StartsWith("set ") || l.StartsWith("AddFontResource ")),
                "... with AddFontResourceEx only (and one WM_FONTCHANGE) - no copy, no registry value, no install");
            Ok(File.ReadAllText(st.RegFile) == regBefore && Directory.GetFiles(st.UserDir).Length == userBefore && File.Exists(lucon), "nothing installed: the registry and the fonts folders are unchanged, the files stay where they are");
            Ok(set.Note == "2 fonts on for this session, 4 left out.", "what it says: " + set.Note);

            // a second set with one of the same files: shared, not loaded twice; switching the first off leaves it to the second
            var other = sets.Create("Shared"); other.Files.AddRange(new[] { lucon });
            logBefore = st.Log.Count;
            Ok(Activation.SwitchOn(st, cat, sets, other) == null && other.On && other.Loaded.Count == 0 && st.Log.Count == logBefore && other.Note.Contains("already on through another set"), "a file another set has on isn't loaded twice");
            Activation.SwitchOff(st, sets, set);
            Ok(!set.On && set.Loaded.Count == 0 && st.SessionLoaded.Contains(lucon) && !st.SessionLoaded.Contains(comic) && other.Loaded.Contains(lucon), "switch off: its fonts unloaded - except the one the other set still has on");
            Ok(Activation.AllOff(st, sets) == 1 && st.SessionLoaded.Count == 0 && sets.OnCount == 0, "switch all off: nothing loaded any more");

            // Windows refuses: the set stays off and says why
            st.FailLoad = true;
            var p = Activation.SwitchOn(st, cat, sets, set);
            Ok(p != null && !set.On && p.Contains("Nothing could be switched on") && p.Contains("Windows didn't load"), "when Windows doesn't load them: the set stays off, with the reason (" + p + ")");
            st.FailLoad = false;
            var empty = sets.Create("Empty");
            Ok(Activation.SwitchOn(st, cat, sets, empty) != null && !empty.On, "an empty set can't be switched on");
        }

        // ---------------- a big set (300 files) is read and drawn quickly
        static void BigSet()
        {
            var st = NewStore("v14-bigset"); var dir = Path.Combine(Root, "v14-big");
            var names = new[] { "lucon.ttf", "comic.ttf", "consola.ttf", "pala.ttf", "times.ttf", "impact.ttf" };
            var files = new List<string>();
            for (int i = 0; i < 300; i++) files.Add(Put(In(names[i % names.Length]), Path.Combine(dir, "font" + i.ToString("000") + ".ttf")));
            MainWindow w; var c = App(st, out w);
            c.Sets = new SetStore { Session = WinSession.Key() }; c.Sets.AddFiles("Library", files);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var checks = c.ChecksFor(c.Sets.Get("Library"));
            long read = sw.ElapsedMilliseconds;
            Ok(checks.Count == 300 && checks.Count(x => x.CanLoad) == names.Length && checks.Count(x => x.Status == "duplicate") == 300 - names.Length, "a 300-file set: each font once, the repeats marked (" + read + " ms to read)");
            sw.Restart(); w.Go("sets"); long page = sw.ElapsedMilliseconds;
            Ok(read < 15000 && page < 3000, "... read in " + read + " ms, the page built in " + page + " ms");
            sw.Restart(); c.SwitchSet(c.Sets.Get("Library"), true, null); long on = sw.ElapsedMilliseconds;
            Ok(c.Sets.Get("Library").Loaded.Count == names.Length && on < 15000, "switched on: only the 6 different fonts are loaded (" + on + " ms)");
            Activation.AllOff(st, c.Sets);
            w.ClosingForQuit = true; w.Close();
        }

        // ---------------- the Sets page, the Controller, Preview > Save as set, pipe / status
        static void SetsInTheApp()
        {
            var st = setStore; MainWindow w; var c = App(st, out w);
            c.Sets = new SetStore { Session = WinSession.Key() };
            w.Go("sets");
            Ok(w.Page == "sets" && w.Content != null, "the Sets page with no sets (its empty state)");
            c.PreviewFolder(kitDir);
            var files = w.LooseForSet();
            Ok(files.Count == 4 && !files.Any(f => f.EndsWith("junk.ttf")), "Preview > Save as set takes every readable file when nothing is ticked (" + files.Count + ")");
            c.Loose.Ticked.Add(files.First(f => f.EndsWith("lucon.ttf")));
            Ok(w.LooseForSet().Count == 1, "... or just the ticked ones");
            c.Sets.AddFiles("Kit", files);
            w.Go("sets");
            Ok(w.SetSwitches.ContainsKey("Kit") && w.SetSwitches["Kit"].IsChecked == false && w.SetSwitches["Kit"].IsEnabled, "the set's card with its on / off switch");
            string said = "x";
            c.SwitchSet(c.Sets.Get("Kit"), true, pr => said = pr);
            Ok(said == null && c.Sets.Get("Kit").On && c.Sets.OnCount == 1, "switch on from the app");
            w.Go("sets");
            Ok(w.SetSwitches["Kit"].IsChecked == true, "the switch shows it's on");
            var status = c.StatusJson();
            Ok(status.Contains("\"sets\":1") && status.Contains("\"setsOn\":1") && !status.Contains("Kit") && !status.Contains("lucon"), "status.json: how many sets and how many are on - no names or paths");
            Ok(c.Open("sets") == null && w.Page == "sets" && c.Invoke("history") == null && w.Page == "history" && c.MenuItems().Count >= 7, "pipe: open sets / history, and both are in the menu");
            c.S.SetsOffOnQuit = false; Ok(c.SetsOffForQuit() == 0 && c.Sets.OnCount == 1, "closing with \"switch sets off when Hallow Fonts closes\" off (the default): sets stay on");
            c.S.SetsOffOnQuit = true;
            Ok(c.SetsOffForQuit() == 2 && c.Sets.OnCount == 0 && st.SessionLoaded.Count == 0, "... and on: closing unloads them (Quit runs this)");
            w.ClosingForQuit = true; w.Close();
            c.ClearLoose();
        }

        // ---------------- history: install, remove (a kept copy), undo both ways
        static void HistoryAndUndo()
        {
            var st = NewStore("v14-history");
            PutSystem(st, Renamed("georgia.ttf", "Georgia", "Qeorgia", "qeorgia.ttf"), null);   // a system font that isn't one of Windows' own
            MainWindow w; var c = App(st, out w);
            c.Hist = HistoryStore.Load(Path.Combine(Root, "hist14", "history.json"), Path.Combine(Root, "hist14", "copies"));
            Ok(c.LastUndoable() == null, "no history yet: nothing to undo");
            // an install
            var plan = c.PlanInstall(new[] { In("lucon.ttf"), In("comic.ttf") });
            Ok(c.RunNow(plan, false) == null && c.Hist.Entries.Count == 1, "an install is written down");
            var e1 = c.Hist.Entries[0];
            Ok(e1.Kind == "install" && e1.Installed.Count == 2 && e1.Removed.Count == 0 && e1.Title == "Installed Lucida Console and Comic Sans MS" && e1.Installed.All(i => i.File.StartsWith(st.UserDir) && i.RegName != null), "... what, where and how it was registered: " + e1.Title);
            // a removal (per-user): a copy is kept, the file goes (the fake store's "Recycle Bin" is a delete)
            var comic = c.Find("Comic Sans MS");
            var rm = Planner.Uninstall(st, c.Cat, comic.Faces, "Uninstall");
            Ok(c.RunNow(rm, false) == null && c.Hist.Entries.Count == 2 && c.Find("Comic Sans MS") == null, "a removal is written down too");
            var e2 = c.Hist.Entries[0];
            Ok(e2.Kind == "remove" && e2.Removed.Count == 1 && e2.Removed[0].Family == "Comic Sans MS" && File.Exists(e2.Removed[0].Backup) && History.InsideRoot(e2.Removed[0].Backup, c.Hist.BackupRoot), "... with a copy of the removed file kept in Hallow Fonts' own folder");
            Ok(c.LastUndoable() == e2, "Ctrl+Z: the newest change is the one undone");
            // undo the removal: the install dialog for the kept copy, then the usual install
            var u = c.UndoFor(e2);
            Ok(u.Why == null && u.ToRestore.Count == 1 && u.ToRemove.Count == 0, "undoing a removal: put back the kept copy");
            c.LastInstallPlan = null; c.UndoRestore(e2, u);
            var back = c.LastInstallPlan;
            Ok(back != null && back.UndoOf == e2.Id && back.Files.Count == 1 && back.Files[0].Status == "new" && st.Log.Count(l => l.StartsWith("copy comic")) == 1, "... through the usual install dialog (nothing happens until \"Install for me\")");
            Ok(c.RunNow(back, false) == null && c.Find("Comic Sans MS") != null && e2.Undone && c.Hist.Entries[0].UndoOf == e2.Id && c.Hist.Entries[0].Title.StartsWith("Undo: "), "... and after the click: it's back, the removal is marked undone, the undo itself is in the history");
            Ok(c.UndoFor(e2).Why == "Undone already.", "an undone change can't be undone twice");
            // undo the first install: the usual uninstall of what it installed (Comic Sans MS is a newer file now, so only Lucida Console)
            var u1 = c.UndoFor(e1);
            Ok(u1.Why == null && u1.ToRemove.Select(f => f.Family).Distinct().Count() == 2, "undoing an install: what it installed and is still there (both files)");
            var up = c.UndoRemovePlan(e1, u1);
            Ok(up.UndoOf == e1.Id && !up.NeedsAdmin && c.RunNow(up, false) == null && c.Find("Lucida Console") == null && e1.Undone, "... runs as an ordinary per-user uninstall; the install is marked undone");
            // a SYSTEM font removed with the admin step (the test launcher, on the fake store) comes back for you only
            var q = c.Find("Qeorgia");
            var sys = Planner.Uninstall(st, c.Cat, q.Faces, "Uninstall Qeorgia");
            Ok(sys.NeedsAdmin && c.RunNow(sys, true) == null && c.Find("Qeorgia") == null, "a system font removed (admin step on the fake store)");
            var e3 = c.Hist.Entries[0]; var u3 = c.UndoFor(e3);
            Ok(e3.Removed[0].Scope == FontSource.System && u3.ToRestore.Count == 1 && u3.Notes.Any(n => n.Contains("comes back for you only")), "undoing it: it comes back per user (no admin) - and says so");
            // persisted
            var again = HistoryStore.Load(c.Hist.FilePath, c.Hist.BackupRoot);
            Ok(again.Entries.Count == c.Hist.Entries.Count && again.Entries.Any(x => x.Id == e1.Id && x.Undone) && again.Entries[0].Removed[0].Backup == e3.Removed[0].Backup, "history.json: saved and read back");
            // the page and Ctrl+Z don't run anything by themselves
            w.Go("history");
            Ok(w.Page == "history", "the History page lists the changes");
            int log = st.Log.Count; c.LastInstallPlan = null;
            w.UndoLast();
            Ok(c.LastInstallPlan != null && c.LastInstallPlan.UndoOf == e3.Id && st.Log.Count == log, "Ctrl+Z on the removal opens the install dialog for it - nothing is installed yet");
            // a kept copy that disappeared
            File.Delete(e3.Removed[0].Backup);
            Ok(c.UndoFor(e3).Why != null && c.UndoFor(e3).Why.Contains("Recycle Bin"), "no kept copy any more: can't undo, and it points to the Recycle Bin");
            Ok(c.StatusJson().Contains("\"historyEntries\":" + c.Hist.Entries.Count), "status.json: how many changes are in the history");
            w.ClosingForQuit = true; w.Close();
        }

        // ---------------- the newest 50 changes are kept; Clear
        static void HistoryLimits()
        {
            var root = Path.Combine(Root, "hist14b"); var copies = Path.Combine(root, "copies");
            var h = HistoryStore.Load(Path.Combine(root, "history.json"), copies);
            string firstCopy = null;
            for (int i = 0; i < HistoryStore.Keep + 3; i++)
            {
                var id = "2026120" + (i % 9) + "-000000-" + i.ToString("000000");
                var bk = Path.Combine(copies, id, "f.ttf"); Directory.CreateDirectory(Path.GetDirectoryName(bk)); File.WriteAllText(bk, "x");
                if (i == 0) firstCopy = bk;
                h.Add(new HistoryEntry { Id = id, When = "2026-12-01T10:00:00", Title = "Removed F", Removed = new List<HistoryItem> { new HistoryItem { File = "f.ttf", Backup = bk } } });
            }
            Ok(h.Entries.Count == HistoryStore.Keep && !File.Exists(firstCopy) && !Directory.Exists(Path.GetDirectoryName(firstCopy)), "only the newest 50 changes are kept - the oldest one's kept copy is deleted with it");
            var outside = Path.Combine(root, "outside.ttf"); File.WriteAllText(outside, "keep me");
            h.Entries[0].Removed.Add(new HistoryItem { File = "x.ttf", Backup = outside });
            Ok(h.Clear() == HistoryStore.Keep && h.Entries.Count == 0 && File.Exists(outside) && Directory.GetFiles(copies, "*", SearchOption.AllDirectories).Length == 0, "Clear: the list and the kept copies go - never a file outside the copies folder");
        }

        // ---------------- the size waterfall on a family's page
        static void Waterfall()
        {
            var st = NewStore("v14-waterfall"); PutSystem(st, "georgia.ttf", null); PutSystem(st, "georgiab.ttf", null);
            MainWindow w; var c = App(st, out w);
            w.OpenDetail(c.Find("Georgia"));
            Ok(w.WaterfallRows == MainWindow.WaterfallSizes.Length && MainWindow.WaterfallSizes.First() == 8 && MainWindow.WaterfallSizes.Last() == 96, "the family page draws the sample at every size from 8 to 96 pt (" + w.WaterfallRows + " sizes)");
            w.DetailFace = c.Find("Georgia").Faces.First(f => f.Weight >= 700); w.Rebuild();
            Ok(w.WaterfallRows == MainWindow.WaterfallSizes.Length, "... in the style that's picked (Bold)");
            w.ClosingForQuit = true; w.Close();
        }

        // ---------------- categories from the font's own data
        static FontFace P(string name, byte kind, byte serif, byte prop, int cls, bool fixedPitch)
        {
            var f = new FontFace { Family = name, LegacyFamily = name, FixedPitch = fixedPitch, FamilyClass = cls << 8 };
            f.Panose[0] = kind; f.Panose[1] = serif; f.Panose[3] = prop; return f;
        }
        static void Categories()
        {
            Func<string, FontFace> real = f => Catalog.FromInfo(OpenType.Read(In(f))[0], In(f));
            Ok(real("consola.ttf").ClassWhy == "the fixed-pitch flag (post table)" && real("webdings.ttf").ClassWhy.StartsWith("PANOSE") && real("arial.ttf").ClassWhy == "PANOSE: sans serif style" && real("georgia.ttf").ClassWhy == "PANOSE: serif style",
                "real files: the category comes from the font's own data (Consolas: fixed pitch; Webdings: PANOSE; Arial / Georgia: PANOSE serif style)");
            string why;
            Ok(Catalog.Classify(P("Zork", 2, 14, 3, 0, false), out why) == FontClass.Sans && why == "PANOSE: sans serif style", "PANOSE flared (14, like Candara or Optima) = sans serif");
            Ok(Catalog.Classify(P("Helvetica Clone", 0, 0, 0, 0, false), out why) == FontClass.Sans && why == "its name" && Catalog.Classify(P("Arialish", 2, 2, 0, 0, false), out why) == FontClass.Serif && why == "PANOSE: serif style",
                "a well-known name only decides when the font has no data (its PANOSE wins over a name like \"Arial...\")");
            Ok(Catalog.Classify(P("Zork", 0, 0, 0, 9, false), out why) == FontClass.Display && why == "OS/2 family class: ornamental" && Catalog.Classify(P("Zork", 0, 0, 0, 12, false), out why) == FontClass.Symbol, "OS/2 family class: 9 ornamental = display, 12 = symbols");
            var zork = P("Zork", 0, 0, 0, 0, false); zork.Class = Catalog.Classify(zork);
            Ok(Catalog.ClassText(zork) == "Other - nothing in the font says what it is" && Catalog.ClassText(real("consola.ttf")) == "Monospaced - from the fixed-pitch flag (post table)", "the family page's line: " + Catalog.ClassText(real("consola.ttf")));
            // the chips: counts for what's shown, and the Other chip
            var st = NewStore("v14-classes");
            foreach (var f in new[] { "arial.ttf", "georgia.ttf", "times.ttf", "consola.ttf", "segoesc.ttf", "impact.ttf", "webdings.ttf" }) PutSystem(st, f, null);
            MainWindow w; var c = App(st, out w);
            w.Go("fonts"); w.Filtered();
            Ok(w.ClassCounts[FontClass.Serif] == 2 && w.ClassCounts[FontClass.Sans] == 1 && w.ClassCounts[FontClass.Mono] == 1 && w.ClassCounts[FontClass.Script] == 1 && w.ClassCounts[FontClass.Display] == 1 && w.ClassCounts[FontClass.Symbol] == 1,
                "the category chips count what each would show (serif 2, sans 1, mono 1, script 1, display 1, symbols 1)");
            w.Search = "times"; w.Filtered();
            Ok(w.ClassCounts.Count == 1 && w.ClassCounts[FontClass.Serif] == 1, "... and follow the search");
            w.Search = ""; w.ClassFilter = "mono";
            Ok(w.Filtered().Select(g => g.Name).SequenceEqual(new[] { "Consolas" }) && w.ClassCounts[FontClass.Serif] == 2, "filter by a category (the counts still show the others)");
            w.ClassFilter = "other"; Ok(w.Filtered().Count == 0, "the Other filter");
            w.ClosingForQuit = true; w.Close();
        }

        // ---------------- compare: lined-up rows, a style per font, lines view, adding from the page
        static void Compare()
        {
            var st = NewStore("v14-compare");
            foreach (var f in new[] { "arial.ttf", "arialbd.ttf", "ariali.ttf", "georgia.ttf", "georgiab.ttf", "consola.ttf", "Gabriola.ttf" }) PutSystem(st, f, null);
            MainWindow w; var c = App(st, out w);
            c.Coll.Favourites.Clear(); c.Coll.Favourites.Add("Consolas");
            c.Compare.Clear(); c.CompareStyle.Clear(); c.Compare.Add("Arial"); c.Compare.Add("Georgia"); c.Compare.Add("Gabriola");
            c.S.CompareView = "columns"; w.Go("compare");
            var g = w.CompareGrid;
            Ok(g != null && g.ColumnDefinitions.Count == 5 && g.RowDefinitions.Count == 7, "side by side: a column per font (3, with gaps) and one row per section");
            bool aligned = true;
            for (int col = 0; col < 5; col += 2) for (int r = 0; r < 7; r++) if (!g.Children.Cast<UIElement>().Any(e => Grid.GetColumn(e) == col && Grid.GetRow(e) == r && Grid.GetRowSpan(e) == 1)) aligned = false;
            Ok(aligned, "every font has every section on the same row - Bold, Italic, Alphabet line up even when a font has no bold (Gabriola)");
            Ok(w.CompareFace(c.Find("Arial")).Style == "Regular", "each font shows its Regular by default");
            c.CompareStyle[Catalog.Norm("Arial")] = "Bold"; w.Rebuild();
            Ok(w.CompareFace(c.Find("Arial")).Style == "Bold" && w.CompareFace(c.Find("Georgia")).Style == "Regular", "a style picked for one font (Arial Bold) - the others keep theirs");
            c.CompareStyle[Catalog.Norm("Arial")] = "No Such Style"; Ok(w.CompareFace(c.Find("Arial")).Style == "Regular", "a style that isn't there falls back to Regular");
            Ok(w.CompareSuggestions != null && w.CompareSuggestions.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>().Any(b => ((string)b.Content).Contains("Consolas")), "add a font from the page: with the box empty, favourites are offered");
            w.compareQuery = "geo"; w.Rebuild();
            Ok(!w.CompareSuggestions.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>().Any(), "typing matches fonts not in compare yet (Georgia is in already: nothing)");
            w.compareQuery = "cons"; w.Rebuild();
            var add = w.CompareSuggestions.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>().FirstOrDefault();
            Ok(add != null && ((string)add.Content) == "+ Consolas", "typing \"cons\" offers Consolas");
            add.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Ok(c.Compare.Count == 4 && c.InCompare("Consolas") && w.compareQuery == "" && w.CompareSuggestions == null, "clicking it adds it; with 4 fonts the add box goes away");
            c.S.CompareView = "lines"; w.Rebuild();
            Ok(w.CompareGrid == null && w.Page == "compare" && w.Content != null, "the lines view builds (no column grid)");
            var s = new FontsSettings(); s.CompareView = "weird"; s.Fix(); Ok(s.CompareView == "columns", "an unknown compare view setting falls back to side by side");
            w.ClosingForQuit = true; w.Close();
        }

        static void Shortcuts()
        {
            Ok(MainWindow.TabFor(Key.D1) == "fonts" && MainWindow.TabFor(Key.D5) == "compare" && MainWindow.TabFor(Key.D7) == "sets" && MainWindow.TabFor(Key.NumPad8) == "history" && MainWindow.TabFor(Key.D9) == null && MainWindow.TabFor(Key.A) == null,
                "Ctrl+1 ... Ctrl+8 open the tabs (All fonts ... Sets, History)");
        }
        static void OldSettings()
        {
            var json = "{\"Look\":\"dark\",\"UseHallowAccent\":true,\"SampleText\":\"Hi\",\"PreviewSize\":30,\"ShowBitmap\":false,\"DropToPreview\":true}";   // a 1.3 settings.json
            var s = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<FontsSettings>(json); s.Fix();
            Ok(s.CompareView == "columns" && !s.SetsOffOnQuit && s.DropToPreview && s.SampleText == "Hi", "a 1.3 settings.json loads: the new settings get their defaults");
        }
    }
}
