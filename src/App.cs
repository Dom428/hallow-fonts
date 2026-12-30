// Hallow Fonts - a better font manager. Part of the Hallow family: a normal window (no tray icon), the family pipe
// "HallowFamily.Fonts.<user>" (counts only), status.json, theme.json light / dark + accent, crash reports that stay on this PC (paths
// scrubbed), updates from GitHub that ask first, --snap for developer screenshots.
//   HallowFonts.exe                           the window (a second start brings the first one up)
//   HallowFonts.exe <font file(s)>            the install dialog for those files (Hallow Files' "Install font" uses this)
//   HallowFonts.exe --cmd <line>              a family-pipe command (ping / status / open / menu / invoke / quit)
//   HallowFonts.exe --admin-helper <plan> <sha>  the admin step for removing a SYSTEM font (started by the app with Windows' prompt)
//   HallowFonts.exe --snap <folder>           PNGs of every page, dark and light, from a made-up font list (read only, nothing saved)
//   HallowFonts.exe --probe                   read-only counts of this PC's fonts (developer check; changes nothing)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Hallow Fonts")]
[assembly: AssemblyProduct("Hallow Fonts")]
[assembly: AssemblyCompany("Hallow")]
[assembly: AssemblyDescription("A better font manager: live previews, compare, install per user, duplicates")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]

namespace HallowFonts
{
    public static class Program
    {
        public const string Version = "1.6";
        [STAThread]
        public static int Main(string[] args)
        {
            int ci = Array.IndexOf(args, "--cmd");
            if (ci >= 0) return Family.RunCmd(ci + 1 < args.Length ? string.Join(" ", args.Skip(ci + 1)) : "");
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Crash.Write(e.ExceptionObject as Exception, "app"); Environment.Exit(1); };
            int hi = Array.IndexOf(args, "--admin-helper");
            if (hi >= 0)
            {
                if (hi + 2 >= args.Length) return 2;
                return AdminHelper.Main(args[hi + 1], args[hi + 2], HelperStore);
            }
            if (args.Contains("--probe")) return Probe.Run();
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => { Crash.Write(e.Exception, "background task"); e.SetObserved(); };
            int si = Array.IndexOf(args, "--snap");
            if (si >= 0 && si + 1 < args.Length)
            {
                Snap.On = true; FontsSettings.Frozen = true;
                var sa = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Snaps.All(sa, args[si + 1]); return 0;
            }
            var files = args.Where(a => !a.StartsWith("--")).Select(a => { try { return Path.GetFullPath(a.Trim('"')); } catch { return a; } }).ToList();
            var startS = FontsSettings.Load(); startS.Fix();
            Accent.Hex = Accent.Pick(startS.UseHallowAccent);
            Look.IsLight = Look.Resolve(startS.Look, Accent.FilePath);
            var leaf = Paths.TestMode ? ".Test" + (Paths.TestDir.ToLowerInvariant().GetHashCode() & 0x7FFFFFFF) : "";
            bool created;
            var mutex = new Mutex(true, @"Local\HallowFonts" + leaf, out created);
            if (!created)
            {
                var lines = files.Count == 0 ? new List<string> { "open" } : files.Select(f => "open " + f).ToList();
                foreach (var line in lines)
                {
                    string r = null;
                    for (int i = 0; i < 12 && r == null; i++) { r = Family.Send("Fonts", line, 5000); if (r == null) Thread.Sleep(250); }
                    if (r == null) return 2;
                }
                return 0;
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; LoadTheme(app);
            app.DispatcherUnhandledException += (s, e) => { Crash.Write(e.Exception, "window"); e.Handled = true; Environment.Exit(1); };
            var c = new Controller(MakeStore(), startS, false);
            c.Start(files);
            app.Run();
            GC.KeepAlive(mutex);
            return 0;
        }
        // test mode: a FAKE store in the test folder - never Windows' fonts
        public static IFontStore MakeStore()
        {
            if (Paths.TestMode) return new FakeFontStore(Paths.FakeStore);
            return new RealFontStore(true);
        }
        static IFontStore HelperStore()
        {
            if (Paths.TestMode) return new FakeFontStore(Paths.FakeStore) { Elevated = true };
            return new RealFontStore(true);
        }
        public static void LoadTheme(Application app)
        {
            string xaml; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HallowFonts.Theme.xaml")) using (var r = new StreamReader(s)) xaml = r.ReadToEnd();
            xaml = xaml.Replace(";assembly=HallowFonts\"", ";assembly=" + Assembly.GetExecutingAssembly().GetName().Name + "\"");   // the tests' exe has its own name
            using (var m = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Accent.Themed(xaml))))
            {
                var d = (ResourceDictionary)XamlReader.Load(m);
                var fill = (Color)ColorConverter.ConvertFromString(Accent.FillHex); var line = (Color)ColorConverter.ConvertFromString(Accent.TextHex);
                d["SelBg"] = Frozen(Color.FromArgb((byte)(Look.IsLight ? 0x38 : 0x40), fill.R, fill.G, fill.B));
                d["SelLine"] = Frozen(Color.FromArgb(0xB0, line.R, line.G, line.B));
                d["HoverBg"] = Frozen(Look.IsLight ? Color.FromArgb(0x0E, 0, 0, 0) : Color.FromArgb(0x10, 255, 255, 255));
                app.Resources.MergedDictionaries.Clear(); app.Resources.MergedDictionaries.Add(d);
            }
        }
        static SolidColorBrush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static ImageSource icon;
        public static ImageSource AppIcon()
        {
            if (icon != null) return icon;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HallowFonts.hallow.ico"))
            {
                if (s == null) return null;
                var d = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                icon = d.Frames.OrderByDescending(f => f.PixelWidth).First(); icon.Freeze(); return icon;
            }
        }
        public static string ExePath { get { return Assembly.GetExecutingAssembly().Location; } }
    }

    public class Controller
    {
        public static Controller Current;
        public readonly FontsSettings S;
        public IFontStore Store;
        public IAdminLauncher Launcher;
        public readonly bool SnapMode;
        public LoadResult Cat = new LoadResult();
        public List<DupGroup> Dups = new List<DupGroup>();
        public CollectionStore Coll;
        public readonly List<string> Compare = new List<string>();
        public readonly Dictionary<string, string> CompareStyle = new Dictionary<string, string>();   // 1.4: the style each compared family shows (normalised family -> style)
        public bool Loading, Busy; public DateTime? LastLoad;
        public bool Headless;              // tests: windows are built but never shown
        public FontPlan LastInstallPlan;   // what the install dialog was opened with
        public int Installs, Uninstalls;   // this session (status counts)
        public MainWindow Win;
        public event Action Changed;
        public string Message;
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        readonly Dictionary<string, List<int>> chars = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        DispatcherTimer statusSoon; string lastStatus; bool exiting;

        public Controller(IFontStore store, FontsSettings s, bool snap)
        {
            Current = this; Store = store; S = s ?? new FontsSettings(); S.Fix(); SnapMode = snap;
            Coll = snap ? new CollectionStore() : CollectionStore.Load(Paths.Collections);
            Sets = snap ? new SetStore { Session = WinSession.Key() } : SetStore.Load(Paths.Sets, WinSession.Key());   // 1.4
            Hist = snap ? new HistoryStore() : HistoryStore.Load(Paths.History, Paths.HistoryCopies);
            Launcher = Paths.TestMode || snap || store.IsFake ? (IAdminLauncher)new TestLauncher(() => { var f = store as FakeFontStore; return new FakeFontStore(f != null ? f.Root : Paths.FakeStore, f != null ? f.SystemDir : null) { Elevated = true }; }) : new ElevatedLauncher();
        }
        public void Start(List<string> files)
        {
            Family.Serve("Fonts", Command);
            Win = new MainWindow(this); Win.Show();
            var look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; look.Tick += (s, e) => ApplyLook(false); look.Start();
            ShowCrashNotice();
            if (Sets.ForgottenAtStart > 0 && Message == null) Message = (Sets.ForgottenAtStart == 1 ? "An activation set was" : Sets.ForgottenAtStart + " activation sets were") + " on before Windows was restarted or you signed out, so " + (Sets.ForgottenAtStart == 1 ? "it's" : "they're") + " off now. Switch " + (Sets.ForgottenAtStart == 1 ? "it" : "them") + " on again in Sets.";   // 1.4
            new Thread(() => LooseFonts.CleanCache()) { IsBackground = true, Name = "preview cache" }.Start();   // 1.3: last session's private preview copies
            Reload(() => { if (files != null && files.Count > 0) OpenInstall(files); });
            DateTime lastCheck;
            if (!Paths.TestMode && (!DateTime.TryParse(S.LastUpdateCheck, out lastCheck) || (DateTime.Now - lastCheck).TotalHours > 20)) CheckForUpdate(false);
        }
        public void Fire() { var h = Changed; if (h != null) h(); WriteStatus(false); }
        public void Say(string msg) { Message = msg; Fire(); }

        // ================================================================ the catalogue (read only)
        public void Reload(Action then)
        {
            if (Loading) return;
            Loading = true; Fire();
            if (SnapMode) { LoadNow(); Loading = false; Fire(); if (then != null) then(); return; }
            var store = Store;
            new Thread(() =>
            {
                LoadResult r = null; string err = null;
                try { r = Catalog.Load(store); } catch (Exception e) { err = e.Message; }
                ui.BeginInvoke(new Action(() =>
                {
                    Loading = false;
                    if (r != null) { Cat = r; Dups = Duplicates.Find(r.Faces); LastLoad = DateTime.Now; DropSameFiles(); lock (chars) chars.Clear(); if (Loose.Files.Count > 0) PlanLoose(); }
                    if (err != null) Message = "Reading the fonts didn't finish: " + Crash.NoPaths(err);
                    Compare.RemoveAll(n => Find(n) == null);
                    Fire();
                    if (then != null) then();
                }));
            }) { IsBackground = true, Name = "read fonts" }.Start();
        }
        public void LoadNow() { Cat = Catalog.Load(Store); Dups = Duplicates.Find(Cat.Faces); LastLoad = DateTime.Now; DropSameFiles(); lock (chars) chars.Clear(); if (Loose.Files.Count > 0) PlanLoose(); }
        // 1.5: which font files are identical - read when the Duplicates page is first opened, in the background (Stop on the page); a new
        // read of the fonts starts over
        SameFileScan same; public Action SameFilesStep; public Action<SameFileScan> SameFilesHook;   // hook: tests
        public SameFileScan SameFiles()
        {
            if (same != null) return same;
            var scan = same = new SameFileScan(Cat.Faces); if (SameFilesHook != null) SameFilesHook(scan);
            if (scan.Total == 0 || SnapMode || Headless) { scan.Run(null); return scan; }
            new Thread(() =>
            {
                try { scan.Run(() => ui.BeginInvoke(new Action(() => { if (scan == same && !scan.Cancelled && !scan.Finished && SameFilesStep != null) SameFilesStep(); }))); } catch (Exception e) { Crash.Write(e, "identical files"); scan.Stop(); }
                ui.BeginInvoke(new Action(() => { if (scan == same) { SameFilesStep = null; Fire(); } }));
            }) { IsBackground = true, Name = "identical files" }.Start();
            return scan;
        }
        public void DropSameFiles() { if (same != null) same.Stop(); same = null; SameFilesStep = null; }
        // the tab's number: fonts installed twice - as the page shows them once the identical files are known
        public int DupCount { get { return same == null || same.Groups.Count == 0 ? Dups.Count : DupReport.Make(Cat, Dups, same.Groups).Cards.Count(c => c.Kind != DupKind.SamePostScript); } }
        public FontGroup Find(string family) { return Cat.Families.FirstOrDefault(g => string.Equals(Catalog.Norm(g.Name), Catalog.Norm(family), StringComparison.Ordinal)); }
        public List<int> Characters(FontFace f)
        {
            if (f == null || f.Bitmap) return new List<int>();
            var key = f.File + "#" + f.Index; List<int> l;
            lock (chars) if (chars.TryGetValue(key, out l)) return l;
            try { l = OpenType.Characters(f.File, f.Index); } catch { l = new List<int>(); }
            lock (chars) chars[key] = l;
            return l;
        }
        // 1.6: a face's features, glyph names and code pages - read when its page is opened (the last few are kept), never for the grid
        readonly Dictionary<string, FaceDetails> details = new Dictionary<string, FaceDetails>(StringComparer.OrdinalIgnoreCase);
        public FaceDetails Details(FontFace f)
        {
            if (f == null || f.Bitmap) return new FaceDetails();
            var key = f.File + "#" + f.Index + "#" + LastLoad.GetValueOrDefault().Ticks; FaceDetails d;
            if (details.TryGetValue(key, out d)) return d;
            try { d = FaceDetails.Read(f.File, f.Index); } catch { d = new FaceDetails(); }
            if (details.Count >= 8) details.Clear();
            return details[key] = d;
        }
        public List<FontGroup> Visible { get { return Cat.Families.Where(g => S.ShowBitmap || !g.Bitmap).ToList(); } }

        // ================================================================ compare (2-4 families)
        public bool InCompare(string family) { return Compare.Any(n => Catalog.Norm(n) == Catalog.Norm(family)); }
        public string ToggleCompare(string family)
        {
            if (InCompare(family)) { Compare.RemoveAll(n => Catalog.Norm(n) == Catalog.Norm(family)); Fire(); return null; }
            if (Compare.Count >= 4) return "You can compare up to 4 fonts - take one out first.";
            Compare.Add(family); Fire(); return null;
        }

        // ================================================================ install / uninstall
        public void OpenInstall(List<string> files) { OpenInstall(files, null); }
        public void OpenInstall(List<string> files, string undoOf)
        {
            if (Win == null) return;
            Win.Bring();
            var plan = Planner.Install(Store, Cat, files); LastInstallPlan = plan;
            if (undoOf != null) { plan.UndoOf = undoOf; plan.Title = "Undo a removal"; }   // 1.4: putting removed fonts back
            var d = new InstallDialog(this, plan);
            if (SnapMode || Headless) return;
            d.Owner = Win;
            d.ShowDialog();
        }
        public FontPlan PlanInstall(IEnumerable<string> files) { return Planner.Install(Store, Cat, files); }

        // ================================================================ 1.3: fonts that aren't installed (Preview) - nothing is installed here
        public LooseSet Loose = new LooseSet();
        public void PreviewFolder(string folder)
        {
            int skipped; var files = LooseFonts.Scan(folder, out skipped);
            SetLoose(files, folder, skipped);
        }
        // dropped files / folders (drop-to-preview), or files picked with "Add files..." (added to what's shown)
        public void PreviewFiles(IEnumerable<string> paths, bool add)
        {
            int skipped; var files = LooseFonts.Expand(paths, out skipped);
            if (add && Loose.Files.Count > 0) { files = Loose.Files.Concat(files).Distinct(StringComparer.OrdinalIgnoreCase).Take(LooseFonts.MaxFiles).ToList(); SetLoose(files, Loose.Folder, Loose.Skipped + skipped); }
            else SetLoose(files, null, skipped);
        }
        void SetLoose(List<string> files, string folder, int skipped)
        {
            var keep = Loose.Ticked.ToList();
            Loose = new LooseSet { Folder = folder, Files = files, Skipped = skipped };
            foreach (var t in keep) if (files.Contains(t, StringComparer.OrdinalIgnoreCase)) Loose.Ticked.Add(t);
            PlanLoose();
            if (Win != null) Win.Go("preview");
        }
        public void ClearLoose() { Loose = new LooseSet(); Fire(); }
        // what each file is (read only), on a background thread except in --snap / tests; worked out again after the catalogue changes
        public void PlanLoose()
        {
            var set = Loose; var cat = Cat; var store = Store;
            if (set.Files.Count == 0) { set.Plan = new FontPlan(); set.PlannedWith = cat; return; }
            if (SnapMode || Headless) { set.Plan = LooseFonts.Verdicts(store, cat, set.Files); set.PlannedWith = cat; LooseFonts.Prune(set); Fire(); return; }
            set.Reading = true; Fire();
            new Thread(() =>
            {
                FontPlan p = null; try { p = LooseFonts.Verdicts(store, cat, set.Files); } catch (Exception e) { Crash.Write(e, "preview"); }
                ui.BeginInvoke(new Action(() => { set.Reading = false; set.Plan = p ?? new FontPlan(); set.PlannedWith = cat; LooseFonts.Prune(set); Fire(); }));
            }) { IsBackground = true, Name = "preview fonts" }.Start();
        }
        // "Install ticked": the usual install dialog for them (it shows the steps; nothing happens until "Install for me")
        public void InstallTicked()
        {
            var files = LooseFonts.ToInstall(Loose);
            if (files.Count > 0) OpenInstall(files);
        }
        // runs a plan in the background; done(problem or null). adminConfirmed = the user clicked "Remove with admin..."
        public void Run(FontPlan plan, bool adminConfirmed, Action<string> done)
        {
            if (Busy) { done("Hallow Fonts is still busy with the last change."); return; }
            Busy = true; Fire();
            var store = Store; var launcher = Launcher;
            var id = History.NewId(DateTime.Now); var before = Cat; var root = SnapMode ? null : Hist.BackupRoot; Dictionary<string, string> kept = null;   // 1.4: history
            Action<string> finish = problem =>
            {
                Busy = false; Count(plan); Remember(plan, before, kept, id);
                Fire(); done(problem); Reload(null);
            };
            if (SnapMode) { kept = History.Prepare(plan, store, root, id); finish(PlanRunner.Run(plan, store, adminConfirmed, launcher)); return; }
            new Thread(() =>
            {
                string problem;
                try { kept = History.Prepare(plan, store, root, id); problem = PlanRunner.Run(plan, store, adminConfirmed, launcher); } catch (Exception e) { problem = Crash.NoPaths(e.Message); }
                ui.BeginInvoke(new Action(() => finish(problem)));
            }) { IsBackground = true, Name = "font change" }.Start();
        }
        // tests: the same, on this thread
        public string RunNow(FontPlan plan, bool adminConfirmed)
        {
            var id = History.NewId(DateTime.Now); var before = Cat;
            var kept = History.Prepare(plan, Store, SnapMode ? null : Hist.BackupRoot, id);
            var p = PlanRunner.Run(plan, Store, adminConfirmed, Launcher);
            Count(plan); Remember(plan, before, kept, id); LoadNow(); Fire(); return p;
        }

        // ================================================================ 1.4: history + undo
        public HistoryStore Hist;
        // writes down what a plan really did (an undo also marks the entry it undid); copies kept for steps that didn't happen are dropped
        void Remember(FontPlan plan, LoadResult before, Dictionary<string, string> kept, string id)
        {
            kept = kept ?? new Dictionary<string, string>();
            HistoryEntry e = null;
            try { e = History.Record(plan, before, kept, id, DateTime.Now); } catch (Exception x) { Crash.Write(x, "history"); }
            var used = new HashSet<string>(e == null ? new string[0] : e.Removed.Where(i => i.Backup != null).Select(i => i.Backup), StringComparer.OrdinalIgnoreCase);
            foreach (var k in kept.Values.Where(v => !used.Contains(v))) { try { if (Hist.BackupRoot != null && History.InsideRoot(k, Hist.BackupRoot)) File.Delete(k); } catch { } }
            if (e == null) { if (kept.Count > 0) Hist.DropBackups(new HistoryEntry { Id = id }); return; }
            if (plan.UndoOf != null) { var o = Hist.Get(plan.UndoOf); if (o != null) { o.Undone = true; o.UndoneWhen = e.When; } }
            Hist.Add(e);
        }
        public History.UndoPlan UndoFor(HistoryEntry e) { return History.Undo(e, Cat); }
        // the newest change that can still be undone (Ctrl+Z)
        public HistoryEntry LastUndoable() { return Hist.Entries.FirstOrDefault(e => !e.Undone && UndoFor(e).Any); }
        public FontPlan UndoRemovePlan(HistoryEntry e, History.UndoPlan u)
        {
            var p = Planner.Uninstall(Store, Cat, u.ToRemove, "Undo: " + e.Title); p.UndoOf = e.Id; return p;
        }
        // undoing a removal: the usual install dialog for the kept copies (nothing happens until "Install for me")
        public void UndoRestore(HistoryEntry e, History.UndoPlan u) { OpenInstall(u.ToRestore, e.Id); }

        // ================================================================ 1.4: activation sets
        public SetStore Sets;
        class SetView { public List<SetCheck> Checks; public LoadResult With; public int Files; public bool Reading; }
        readonly Dictionary<ActivationSet, SetView> setViews = new Dictionary<ActivationSet, SetView>();
        // what each file in a set is (null while it's being read - the page shows "Reading...")
        public List<SetCheck> ChecksFor(ActivationSet s)
        {
            if (s == null) return new List<SetCheck>();
            SetView v; var cat = Cat;
            if (setViews.TryGetValue(s, out v) && v.With == cat && v.Files == s.Files.Count && v.Checks != null) return v.Checks;
            if (v != null && v.Reading) return null;
            v = new SetView { With = cat, Files = s.Files.Count }; setViews[s] = v;
            if (SnapMode || Headless) { v.Checks = Activation.Check(Store, cat, s); return v.Checks; }
            v.Reading = true; var store = Store;
            new Thread(() =>
            {
                List<SetCheck> r = null; try { r = Activation.Check(store, cat, s); } catch (Exception e) { Crash.Write(e, "sets"); }
                ui.BeginInvoke(new Action(() => { v.Reading = false; v.Checks = r ?? new List<SetCheck>(); Fire(); }));
            }) { IsBackground = true, Name = "read set" }.Start();
            return null;
        }
        public bool SwitchingSet;
        // on / off; done(problem or null). In the background except in --snap / tests.
        public void SwitchSet(ActivationSet s, bool on, Action<string> done)
        {
            if (s == null || SwitchingSet) { if (done != null) done(s == null ? "No such set." : "Still switching the last set."); return; }
            SwitchingSet = true; Fire();
            var store = Store; var cat = Cat; var sets = Sets;
            Func<string> work = () => { if (on) return Activation.SwitchOn(store, cat, sets, s); Activation.SwitchOff(store, sets, s); return null; };
            Action<string> finish = p => { SwitchingSet = false; Fire(); if (done != null) done(p); };
            if (SnapMode || Headless) { string p; try { p = work(); } catch (Exception e) { p = Crash.NoPaths(e.Message); } finish(p); return; }
            new Thread(() =>
            {
                string p; try { p = work(); } catch (Exception e) { p = Crash.NoPaths(e.Message); }
                ui.BeginInvoke(new Action(() => finish(p)));
            }) { IsBackground = true, Name = "switch set" }.Start();
        }
        public void DeleteSet(ActivationSet s)
        {
            if (s == null) return;
            if (s.On) Activation.SwitchOff(Store, Sets, s);
            Sets.Sets.Remove(s); setViews.Remove(s); Sets.Save(); Fire();
        }
        void Count(FontPlan plan)
        {
            Installs += plan.Steps.Count(s => s.Ok && s.Kind == StepKind.Copy);
            Uninstalls += plan.Steps.Count(s => s.Ok && s.Kind == StepKind.DeleteFile);
        }
        public void OpenFolder(string dir) { if (SnapMode || Paths.TestMode) return; try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { } }
        public void ShowFile(string file) { if (SnapMode || Paths.TestMode) return; try { Process.Start("explorer.exe", "/select,\"" + file + "\""); } catch { } }

        // ================================================================ look
        public void ApplyLook(bool force)
        {
            var light = Look.Resolve(S.Look, Accent.FilePath); var acc = Accent.Pick(S.UseHallowAccent);
            if (!force && light == Look.IsLight && acc == Accent.Hex) return;
            Look.IsLight = light; Accent.Hex = acc; Program.LoadTheme(Application.Current); Look.TitleBars();
            if (Win != null) Win.Rebuild();
            WriteStatus(false);
        }
        void ShowCrashNotice()
        {
            var f = Crash.Files().FirstOrDefault(); if (f == null || f.Name == S.LastCrashShown) return;
            S.LastCrashShown = f.Name; S.Save();
            if (f.LastWriteTime < DateTime.Now.AddDays(-30)) return;
            Message = "Hallow Fonts closed unexpectedly last time. A crash report was saved on this PC (Settings > About). Nothing was sent anywhere.";
        }

        // ================================================================ the family pipe (counts only)
        bool OnUi(Action a) { var op = ui.BeginInvoke(a); return op.Wait(TimeSpan.FromSeconds(10)) == DispatcherOperationStatus.Completed; }
        static string Ok(Dictionary<string, object> d) { return "ok " + Family.Json(d); }
        public string Command(string line)
        {
            var l = (line ?? "").Trim(); if (l.Length == 0) return "error no command";
            int sp = l.IndexOf(' '); var cmd = (sp < 0 ? l : l.Substring(0, sp)).ToLowerInvariant(); var arg = sp < 0 ? "" : l.Substring(sp + 1).Trim();
            if (cmd == "ping") return Ok(new Dictionary<string, object> { { "app", "Fonts" }, { "version", Program.Version }, { "look", Look.IsLight ? "light" : "dark" } });
            if (cmd == "status") { string json = null; return OnUi(() => json = StatusJson()) && json != null ? "ok " + json : "error busy"; }
            if (cmd == "open") { string err = null; if (!OnUi(() => err = Open(arg))) return "error busy"; return err == null ? "ok" : "error " + err; }
            if (cmd == "menu") { List<object> items = null; return OnUi(() => items = MenuItems()) ? Ok(new Dictionary<string, object> { { "app", "Fonts" }, { "items", items } }) : "error busy"; }
            if (cmd == "invoke") { string err = null; if (!OnUi(() => err = Invoke(arg.ToLowerInvariant()))) return "error busy"; return err == null ? "ok" : "error " + err; }
            if (cmd == "quit") { if (Busy) return "error busy"; new Timer(_ => ui.BeginInvoke(new Action(Quit)), null, 300, Timeout.Infinite); return "ok"; }
            return "error unknown command";
        }
        static readonly string[] Pages = { "fonts", "favourites", "recent", "duplicates", "compare", "preview", "sets", "history", "settings" };   // 1.4: sets, history
        // a page, or a font file (the install dialog opens a moment later, so the pipe answers at once)
        public string Open(string arg)
        {
            var a = (arg ?? "").Trim().Trim('"');
            if (Win == null) return "no window";
            if (a.Length == 0 || Pages.Contains(a.ToLowerInvariant())) { Win.Go(a.Length == 0 ? "fonts" : a.ToLowerInvariant()); Win.Bring(); return null; }
            if (!OpenType.IsInstallable(a)) return "not a font file (.ttf, .otf, .ttc, .woff)";
            if (!File.Exists(a)) return "no such file";
            if (Busy) return "busy";
            var file = a;
            ui.BeginInvoke(new Action(() => { if (Loading) Reload(() => OpenInstall(new List<string> { file })); else OpenInstall(new List<string> { file }); }), DispatcherPriority.Background);
            return null;
        }
        public List<object> MenuItems()
        {
            Func<string, string, Dictionary<string, object>> it = (id, label) => new Dictionary<string, object> { { "id", id }, { "label", label } };
            return new List<object> { it("fonts", "All fonts"), it("favourites", "Favourites (" + Coll.Favourites.Count + ")"), it("duplicates", "Duplicates (" + Dups.Count + ")"),
                it("sets", "Activation sets (" + Sets.OnCount + " on)"), it("history", "History"),   // 1.4
                new Dictionary<string, object> { { "id", "-" } }, it("rescan", "Rescan"), it("settings", "Settings") };
        }
        public string Invoke(string id)
        {
            switch (id)
            {
                case "fonts": case "favourites": case "recent": case "duplicates": case "compare": case "preview": case "sets": case "history": case "settings": return Open(id);
                case "rescan": Reload(null); return null;
            }
            return "unknown item";
        }
        public string StatusJson()
        {
            var fams = Cat.Families.Where(g => !g.Bitmap).ToList();
            return Family.Json(new Dictionary<string, object> {
                { "app", "Fonts" }, { "version", Program.Version }, { "updated", Family.Time(DateTime.Now) }, { "running", !exiting },
                { "families", fams.Count }, { "styles", Cat.Faces.Count(f => !f.Bitmap) }, { "files", Cat.Files },
                { "systemFiles", Cat.SystemFiles }, { "userFiles", Cat.UserFiles }, { "bitmapFiles", Cat.BitmapFiles },
                { "variableFamilies", fams.Count(g => g.Variable) }, { "recentlyInstalled", fams.Count(g => Catalog.Recent(g, Fmt.Now)) },
                { "duplicateGroups", Dups.Count }, { "favourites", Coll.Favourites.Count }, { "collections", Coll.Collections.Count }, { "comparing", Compare.Count },
                { "installedThisSession", Installs }, { "uninstalledThisSession", Uninstalls }, { "previewing", Loose.Files.Count },
                { "sets", Sets.Sets.Count }, { "setsOn", Sets.OnCount }, { "historyEntries", Hist.Entries.Count },   // 1.4 (counts only)
                { "loading", Loading }, { "busy", Busy },
                { "look", Look.IsLight ? "light" : "dark" }, { "lastCrash", Crash.Last().HasValue ? Family.Time(Crash.Last().Value) : null } });
        }
        public void WriteStatus(bool force)
        {
            if (SnapMode) return;
            if (statusSoon == null) { statusSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; statusSoon.Tick += (s, e) => { statusSoon.Stop(); var json = StatusJson(); var key = System.Text.RegularExpressions.Regex.Replace(json, "\"updated\":\"[^\"]*\"", ""); if (key == lastStatus && !force) return; lastStatus = key; new Thread(() => Family.WriteStatus(json)) { IsBackground = true }.Start(); }; }
            if (force) lastStatus = null;
            statusSoon.Stop(); statusSoon.Start();
        }
        public void WriteStatusNow() { Family.WriteStatus(StatusJson()); }
        public Action ShutdownApp; public bool Exiting { get { return exiting; } }   // 1.2.1: tests (closing the window without ending the test run)
        // 1.4: "switch activation sets off when Hallow Fonts closes"
        public int SetsOffForQuit() { if (!S.SetsOffOnQuit || Sets.OnCount == 0) return 0; try { return Activation.AllOff(Store, Sets); } catch { return 0; } }
        public void Quit()
        {
            if (exiting) return; exiting = true;
            SetsOffForQuit();   // 1.4
            try { Family.WriteStatus(StatusJson()); } catch { }
            DropSameFiles(); Family.Stopping = true;
            if (Win != null) { Win.ClosingForQuit = true; Win.Close(); }
            if (ShutdownApp != null) ShutdownApp(); else Application.Current.Shutdown();
        }

        // ================================================================ updates
        GhRelease pending; public string UpdateText;
        public void CheckForUpdate(bool manual)
        {
            if (Paths.TestMode || SnapMode) return;
            if (manual) UpdateText = "Checking GitHub for a newer Hallow Fonts...";
            new Thread(() =>
            {
                var r = Updater.Latest();
                ui.BeginInvoke(new Action(() =>
                {
                    S.LastUpdateCheck = DateTime.Now.ToString("s"); S.Save();
                    if (r == null) { if (manual) UpdateText = "Couldn't reach GitHub - try again later."; }
                    else if (!Updater.IsNewer(r)) { if (manual) UpdateText = "You have the newest version (v" + Program.Version + ")."; }
                    else { pending = r; UpdateText = "Hallow Fonts v" + Updater.Pretty(r.Version) + " is available."; if (!manual) Message = UpdateText + " Settings > About installs it."; }
                    Fire();
                }));
            }) { IsBackground = true }.Start();
        }
        public bool HasUpdate { get { return pending != null; } }
        public void InstallUpdate(Window owner)
        {
            if (pending == null) return;
            if (Busy) { MessageBox.Show(owner, "A font install or removal is still running - update when it's done.", "Update Hallow Fonts"); return; }
            if (MessageBox.Show(owner, "Install Hallow Fonts v" + Updater.Pretty(pending.Version) + " now?\n\nIt downloads from GitHub, checks the file, and reopens by itself.", "Update Hallow Fonts", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var r = pending; UpdateText = "Updating..."; Fire();
            new Thread(() => { var err = Updater.Install(r); ui.BeginInvoke(new Action(() => { UpdateText = err ?? "Installing - Hallow Fonts reopens by itself."; Fire(); })); }) { IsBackground = true }.Start();
        }
    }

    // ---- "--probe": read-only counts of this PC's fonts (developer check). Counts only - no names, no paths.
    public static class Probe
    {
        public static int Run()
        {
            var o = Family.ConsoleOut();
            try
            {
                if (Paths.TestMode) { o.WriteLine("probe reads the real PC - not in test mode"); return 1; }
                var store = new RealFontStore(false);   // read only: every write method refuses
                var sw = Stopwatch.StartNew();
                var r = Catalog.Load(store);
                var dups = Duplicates.Find(r.Faces);
                var fams = r.Families.Where(g => !g.Bitmap).ToList();
                o.WriteLine("read in " + sw.ElapsedMilliseconds + " ms (read only)");
                o.WriteLine("font files: " + r.Files + " (system " + r.SystemFiles + ", per-user " + r.UserFiles + ", legacy bitmap .fon " + r.BitmapFiles + ", unreadable " + r.Unreadable + ", registered but missing " + r.Missing + ")");
                o.WriteLine("families: " + fams.Count + ", styles: " + r.Faces.Count(f => !f.Bitmap) + ", variable families: " + fams.Count(g => g.Variable));
                foreach (FontClass c in Enum.GetValues(typeof(FontClass))) o.WriteLine("  " + Catalog.ClassLabel(c).ToLowerInvariant() + ": " + fams.Count(g => g.Class == c));
                o.WriteLine("protected (Windows' own) styles: " + r.Faces.Count(Protected.IsCore) + ", duplicate groups: " + dups.Count);
                return 0;
            }
            catch (Exception e) { o.WriteLine("probe failed: " + Crash.NoPaths(e.Message)); return 1; }
        }
    }
}
