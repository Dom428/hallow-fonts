// Hallow Fonts 1.4 - activation sets: a named list of font FILES (fonts that aren't installed - a client's kit, a project folder) that
// can be switched on for this Windows session and off again, without installing anything. Switching on loads each file with
// AddFontResourceEx (not FR_PRIVATE, so every app in this session sees it): nothing is copied, no registry value is written, the
// files stay where they are. Windows forgets them at sign-out or restart; Hallow Fonts notices (the session changed) and shows the
// sets as off again. Switching off unloads exactly what this set loaded. All of it goes through the font store, so tests and --snap
// use the fake store's log instead of Windows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HallowFonts
{
    public class ActivationSet
    {
        public string Name;
        public List<string> Files = new List<string>();
        public bool On;
        public List<string> Loaded = new List<string>();   // what switching on loaded (switching off unloads these)
        public string Note;                                // the last switch-on's summary ("11 fonts on, 1 already installed")
    }

    // what a file in a set is, for switching on
    public class SetCheck
    {
        public string File, Status, Note;   // Status: load | installed | woff | missing | notfont | duplicate
        public List<FontFace> Faces = new List<FontFace>();
        public bool CanLoad { get { return Status == "load"; } }
    }

    // ---- which Windows session this is (fonts loaded for the session last until sign-out / restart)
    public static class WinSession
    {
        public static Func<string> Key = Real;   // tests: a made-up session
        static string Real()
        {
            long boot = 0;
            try { boot = DateTime.UtcNow.AddMilliseconds(-(double)Native.GetTickCount64()).Ticks; } catch { }
            int sid = 0; try { sid = System.Diagnostics.Process.GetCurrentProcess().SessionId; } catch { }
            return sid + "|" + boot;
        }
        // the same session: the same session id, booted at the same time (give or take a few minutes of clock drift)
        public static bool Same(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            var x = a.Split('|'); var y = b.Split('|');
            if (x.Length != 2 || y.Length != 2 || x[0] != y[0]) return false;
            long p, q; if (!long.TryParse(x[1], out p) || !long.TryParse(y[1], out q)) return false;
            return Math.Abs(p - q) < TimeSpan.FromMinutes(3).Ticks;
        }
    }

    public class SetStore
    {
        public const int MaxFiles = 2000;
        public List<ActivationSet> Sets = new List<ActivationSet>();
        public string Session;                 // the session the sets that are on were switched on in
        [ScriptIgnore] public string FilePath;
        [ScriptIgnore] public int ForgottenAtStart;   // sets that were on in an earlier session (Windows has dropped their fonts)

        public static SetStore Load(string file, string session)
        {
            SetStore st = null;
            try { if (file != null && File.Exists(file)) st = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 }.Deserialize<SetStore>(File.ReadAllText(file)); } catch { }
            if (st == null) st = new SetStore();
            if (st.Sets == null) st.Sets = new List<ActivationSet>();
            st.Sets.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Name));
            foreach (var x in st.Sets) { if (x.Files == null) x.Files = new List<string>(); if (x.Loaded == null) x.Loaded = new List<string>(); }
            st.FilePath = file;
            if (!WinSession.Same(st.Session, session))
            {
                foreach (var x in st.Sets.Where(x => x.On)) { st.ForgottenAtStart++; x.On = false; x.Loaded.Clear(); x.Note = null; }
                st.Session = session;
                if (st.ForgottenAtStart > 0) st.Save();
            }
            return st;
        }
        public void Save()
        {
            if (FilePath == null || FontsSettings.Frozen) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 }.Serialize(this), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch { }
        }
        public ActivationSet Get(string name) { return Sets.FirstOrDefault(c => string.Equals(c.Name, (name ?? "").Trim(), StringComparison.CurrentCultureIgnoreCase)); }
        public ActivationSet Create(string name)
        {
            name = (name ?? "").Trim(); if (name.Length == 0) return null;
            var s = Get(name); if (s != null) return s;
            s = new ActivationSet { Name = name }; Sets.Add(s); Save(); return s;
        }
        public bool Rename(string from, string to)
        {
            var s = Get(from); to = (to ?? "").Trim();
            if (s == null || to.Length == 0 || (Get(to) != null && Get(to) != s)) return false;
            s.Name = to; Save(); return true;
        }
        // font files (and .woff) are kept once each, up to MaxFiles; returns how many were added
        public int AddFiles(string name, IEnumerable<string> files)
        {
            var s = Get(name) ?? Create(name); if (s == null) return 0;
            int n = 0;
            foreach (var f in (files ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                string full; try { full = Path.GetFullPath(f); } catch { continue; }
                if (!OpenType.IsInstallable(full) || s.Files.Contains(full, StringComparer.OrdinalIgnoreCase)) continue;
                if (s.Files.Count >= MaxFiles) break;
                s.Files.Add(full); n++;
            }
            if (n > 0) Save();
            return n;
        }
        public int RemoveMissing(string name, Func<string, bool> exists)
        {
            var s = Get(name); if (s == null) return 0;
            int n = s.Files.RemoveAll(f => !exists(f));
            if (n > 0) Save();
            return n;
        }
        [ScriptIgnore] public int OnCount { get { return Sets.Count(x => x.On); } }
    }

    public static class Activation
    {
        // what each file in the set is: loadable, already installed (switching it on would load a second copy), a WOFF (Windows can't
        // load those for a session - install it instead), missing, or not a font. Read only.
        public static List<SetCheck> Check(IFontStore store, LoadResult cat, ActivationSet set)
        {
            var list = new List<SetCheck>();
            if (set == null) return list;
            var present = set.Files.Where(f => store.Exists(f)).ToList();
            var plan = LooseFonts.Verdicts(store, cat, present);   // the install planner's verdicts (never run); registers them for drawing
            foreach (var f in set.Files)
            {
                var c = new SetCheck { File = f };
                var v = plan.Files.FirstOrDefault(x => string.Equals(x.Source, f, StringComparison.OrdinalIgnoreCase));
                if (v == null) { c.Status = "missing"; c.Note = "The file isn't there any more"; }
                else
                {
                    c.Faces = v.Faces;
                    if (v.Status == "notfont") { c.Status = "notfont"; c.Note = v.Note; }
                    else if (v.Status == "installed") { c.Status = "installed"; c.Note = "Installed already - left as it is"; }
                    else if (v.Status == "update") { c.Status = "installed"; c.Note = "An older version is installed - install this one instead (Preview)"; }
                    else if (v.Status == "duplicate") { c.Status = "duplicate"; c.Note = "The same font as another file in this set"; }
                    else if (!OpenType.IsFontExt(f)) { c.Status = "woff"; c.Note = "Windows can't switch a WOFF on for a session - install it instead"; }
                    else if (v.Status == "new" && v.Note != null && v.Note.StartsWith("Newer than the system copy")) { c.Status = "installed"; c.Note = "Another version is installed for everyone - install this one instead"; }
                    else c.Status = "load";
                }
                list.Add(c);
            }
            return list;
        }
        public static string Summary(List<SetCheck> checks)
        {
            if (checks.Count == 0) return "No fonts in this set yet.";
            int load = checks.Count(x => x.CanLoad), inst = checks.Count(x => x.Status == "installed"), woff = checks.Count(x => x.Status == "woff"),
                miss = checks.Count(x => x.Status == "missing"), bad = checks.Count(x => x.Status == "notfont" || x.Status == "duplicate");
            var parts = new List<string> { load + " can be switched on" };
            if (inst > 0) parts.Add(inst + " installed already");
            if (woff > 0) parts.Add(woff + " WOFF (install instead)");
            if (miss > 0) parts.Add(miss + " missing");
            if (bad > 0) parts.Add(bad + " skipped");
            return Fmt.Count(checks.Count, "file") + ": " + string.Join(", ", parts) + ".";
        }

        // switch a set on: every loadable file that no other set that's on has loaded already. One WM_FONTCHANGE at the end.
        public static string SwitchOn(IFontStore store, LoadResult cat, SetStore sets, ActivationSet set)
        {
            if (set == null) return "No such set.";
            var checks = Check(store, cat, set);
            var others = new HashSet<string>(sets.Sets.Where(x => x != set && x.On).SelectMany(x => x.Loaded), StringComparer.OrdinalIgnoreCase);
            int loaded = 0, shared = 0, failed = 0;
            set.Loaded.Clear();
            foreach (var c in checks.Where(x => x.CanLoad))
            {
                if (others.Contains(c.File)) { shared++; continue; }
                bool ok; try { ok = store.LoadForSession(c.File); } catch { ok = false; }
                if (ok) { set.Loaded.Add(c.File); loaded++; } else failed++;
            }
            if (loaded > 0) { try { store.BroadcastFontChange(); } catch { } }
            set.On = loaded > 0 || shared > 0;
            int skipped = checks.Count(x => !x.CanLoad);
            var note = new List<string>();
            note.Add(set.On ? Fmt.Count(loaded + shared, "font") + " on for this session" : "Nothing could be switched on");
            if (shared > 0) note.Add(shared + " already on through another set");
            if (failed > 0) note.Add(failed + " Windows didn't load");
            if (skipped > 0) note.Add(skipped + " left out");
            set.Note = string.Join(", ", note) + ".";
            sets.Save();
            return set.On ? null : set.Note;
        }
        // switch a set off: unload what it loaded - unless another set that's on has the same file (then that set keeps it loaded)
        public static int SwitchOff(IFontStore store, SetStore sets, ActivationSet set)
        {
            if (set == null) return 0;
            int n = 0;
            foreach (var f in set.Loaded.ToList())
            {
                var keeper = sets.Sets.FirstOrDefault(x => x != set && x.On && x.Files.Contains(f, StringComparer.OrdinalIgnoreCase));
                if (keeper != null) { if (!keeper.Loaded.Contains(f, StringComparer.OrdinalIgnoreCase)) keeper.Loaded.Add(f); continue; }
                try { store.UnloadForSession(f); } catch { }
                n++;
            }
            if (n > 0) { try { store.BroadcastFontChange(); } catch { } }
            set.On = false; set.Loaded.Clear(); set.Note = null;
            sets.Save();
            return n;
        }
        public static int AllOff(IFontStore store, SetStore sets)
        {
            int n = 0;
            foreach (var s in sets.Sets.Where(x => x.On).ToList()) n += SwitchOff(store, sets, s);
            return n;
        }
    }
}
