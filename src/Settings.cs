// Hallow Fonts - where things live, the few settings it keeps, and collections / favourites.
//   %APPDATA%\HallowFonts        settings.json, collections.json, status.json (counts only), crashes\
//   %APPDATA%\HallowFonts        1.4: sets.json (activation sets), history.json (installs / removals, for Undo)
//   %LOCALAPPDATA%\HallowFonts   plans\ (the explicit list the admin step is given; removed after it ran)
//   %LOCALAPPDATA%\HallowFonts   1.4: history\<id>\ (copies of removed fonts, kept for Undo; the newest 50 changes)
// Test mode: HALLOW_FONTS_TESTDIR = a folder. Everything goes there, and the app uses a FAKE font store inside it
// (<test dir>\store\...): no real font is installed or removed, no real Fonts key is written, no WM_FONTCHANGE is sent.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HallowFonts
{
    public static class Paths
    {
        static string Env(string n) { var v = Environment.GetEnvironmentVariable(n); return string.IsNullOrWhiteSpace(v) ? null : v.Trim(); }
        public static string TestDir { get { return Env("HALLOW_FONTS_TESTDIR"); } }
        public static bool TestMode { get { return TestDir != null; } }
        public static string Dir { get { return TestDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HallowFonts"); } }
        public static string LocalDir { get { return TestMode ? Path.Combine(TestDir, "local") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HallowFonts"); } }
        public static string Plans { get { return Path.Combine(LocalDir, "plans"); } }
        public static string Collections { get { return Path.Combine(Dir, "collections.json"); } }
        public static string Sets { get { return Path.Combine(Dir, "sets.json"); } }                  // 1.4: activation sets
        public static string History { get { return Path.Combine(Dir, "history.json"); } }            // 1.4: what was installed / removed
        public static string HistoryCopies { get { return Path.Combine(LocalDir, "history"); } }     // 1.4: the kept copies of removed fonts (for Undo)
        public static string FakeStore { get { return TestMode ? Path.Combine(TestDir, "store") : null; } }
    }

    public class FontsSettings
    {
        public string Look = "follow";
        public bool UseHallowAccent = true;
        public string SampleText = "The quick brown fox jumps over the lazy dog";
        public double PreviewSize = 28;
        public bool ShowBitmap;
        public bool DropToPreview;   // 1.3: dropped font files open in Preview (nothing is installed) instead of the install dialog
        public string CompareView = "columns";   // 1.4: compare side by side ("columns") or one line per font ("lines")
        public bool SetsOffOnQuit;               // 1.4: switch activation sets off when Hallow Fonts closes (off: they stay on until you sign out)
        public string LastUpdateCheck, LastCrashShown;

        public static bool Frozen;   // --snap: nothing is written
        static string FilePath { get { return Path.Combine(Paths.Dir, "settings.json"); } }
        public static FontsSettings Load()
        {
            try { if (File.Exists(FilePath)) return new JavaScriptSerializer().Deserialize<FontsSettings>(File.ReadAllText(FilePath)) ?? new FontsSettings(); } catch { }
            return new FontsSettings();
        }
        public void Fix()
        {
            if (PreviewSize < 10 || PreviewSize > 120 || double.IsNaN(PreviewSize)) PreviewSize = 28;
            if (string.IsNullOrEmpty(SampleText)) SampleText = new FontsSettings().SampleText;
            Look = HallowFonts.Look.Normalize(Look);
            if (CompareView != "lines") CompareView = "columns";
        }
        public void Save()
        {
            if (Frozen) return;
            try { Directory.CreateDirectory(Paths.Dir); File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(this), new UTF8Encoding(false)); } catch { }
        }
    }

    // ---- favourites + named collections of families (by family name)
    public class FontCollection { public string Name; public List<string> Families = new List<string>(); }
    public class CollectionStore
    {
        public List<string> Favourites = new List<string>();
        public List<FontCollection> Collections = new List<FontCollection>();
        [ScriptIgnore] public string FilePath;

        public static CollectionStore Load(string file)
        {
            CollectionStore c = null;
            try { if (file != null && File.Exists(file)) c = new JavaScriptSerializer().Deserialize<CollectionStore>(File.ReadAllText(file)); } catch { }
            if (c == null) c = new CollectionStore();
            if (c.Favourites == null) c.Favourites = new List<string>();
            if (c.Collections == null) c.Collections = new List<FontCollection>();
            c.Collections.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Name));
            foreach (var x in c.Collections) if (x.Families == null) x.Families = new List<string>();
            c.FilePath = file;
            return c;
        }
        public void Save()
        {
            if (FilePath == null || FontsSettings.Frozen) return;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(this), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
        }
        static bool Same(string a, string b) { return string.Equals(Catalog.Norm(a), Catalog.Norm(b), StringComparison.Ordinal); }
        public bool IsFavourite(string family) { return Favourites.Any(f => Same(f, family)); }
        public bool ToggleFavourite(string family)
        {
            if (IsFavourite(family)) { Favourites.RemoveAll(f => Same(f, family)); Save(); return false; }
            Favourites.Add(family); Save(); return true;
        }
        public FontCollection Get(string name) { return Collections.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase)); }
        public FontCollection Create(string name)
        {
            name = (name ?? "").Trim(); if (name.Length == 0) return null;
            var c = Get(name); if (c != null) return c;
            c = new FontCollection { Name = name }; Collections.Add(c); Save(); return c;
        }
        public bool Rename(string from, string to)
        {
            var c = Get(from); to = (to ?? "").Trim();
            if (c == null || to.Length == 0 || (Get(to) != null && Get(to) != c)) return false;
            c.Name = to; Save(); return true;
        }
        public void Delete(string name) { Collections.RemoveAll(c => string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase)); Save(); }
        public void Add(string name, string family) { var c = Get(name) ?? Create(name); if (c == null) return; if (!c.Families.Any(f => Same(f, family))) { c.Families.Add(family); Save(); } }
        public void Remove(string name, string family) { var c = Get(name); if (c == null) return; c.Families.RemoveAll(f => Same(f, family)); Save(); }
        public bool Contains(string name, string family) { var c = Get(name); return c != null && c.Families.Any(f => Same(f, family)); }
        public List<string> In(string family) { return Collections.Where(c => c.Families.Any(f => Same(f, family))).Select(c => c.Name).ToList(); }
    }

    public static class Fmt
    {
        public static DateTime Now { get { return fixedNow ?? DateTime.Now; } set { fixedNow = value; } }
        static DateTime? fixedNow;
        public static string Num(double d) { return d.ToString(d == Math.Floor(d) ? "0" : "0.###", CultureInfo.InvariantCulture); }
        public static string Size(long b)
        {
            if (b < 0) return "-";
            if (b < 1024 * 1024) return Math.Max(1, b / 1024) + " KB";
            return (b / 1024.0 / 1024).ToString(b < 10L * 1024 * 1024 ? "0.0" : "0", CultureInfo.InvariantCulture) + " MB";
        }
        public static string Date(DateTime t) { return t <= DateTime.MinValue.AddDays(1) ? "-" : t.ToString("d MMM yyyy", CultureInfo.InvariantCulture); }
        public static string Count(int n, string one) { return n.ToString("N0", CultureInfo.InvariantCulture) + " " + (n == 1 ? one : (one.EndsWith("y") && !one.EndsWith("ey") ? one.Substring(0, one.Length - 1) + "ies" : one + "s")); }
        public static string Ago(DateTime t)
        {
            if (t <= DateTime.MinValue.AddDays(1)) return "-";
            var d = (Now.Date - t.Date).TotalDays;
            if (d < 1) return "today"; if (d < 2) return "yesterday"; if (d < 31) return (int)d + " days ago";
            if (d < 365) { var mo = Math.Max(1, (int)(d / 30.4)); return mo + (mo == 1 ? " month ago" : " months ago"); }
            return (int)(d / 365) + (d < 730 ? " year ago" : " years ago");
        }
        // "Version 2.07;210929233650" -> "Version 2.07"
        public static string Version(FontFace f)
        {
            var v = f.VersionText; if (string.IsNullOrWhiteSpace(v)) return Num(f.Version);
            int i = v.IndexOf(';'); if (i > 0) v = v.Substring(0, i);
            return v.Length > 40 ? v.Substring(0, 40) : v.Trim();
        }
        // a path for showing: the folder by its friendly name
        public static string Where(FontFace f)
        {
            if (f.Source == FontSource.System) return "Windows Fonts folder";
            return "Your fonts folder";
        }
    }

    // ---- export a family to a folder (a plain copy of its files; nothing installed or removed)
    public static class Exporter
    {
        public static int Export(FontGroup g, string folder, out string dest)
        {
            dest = Path.Combine(folder, Safe(g.Name));
            Directory.CreateDirectory(dest);
            int n = 0;
            foreach (var f in g.Files)
            {
                var to = Path.Combine(dest, Path.GetFileName(f));
                for (int i = 2; File.Exists(to); i++) to = Path.Combine(dest, Path.GetFileNameWithoutExtension(f) + "_" + i + Path.GetExtension(f));
                File.Copy(f, to, false);
                try { File.SetAttributes(to, FileAttributes.Normal); } catch { }
                n++;
            }
            return n;
        }
        public static string Safe(string name)
        {
            var s = new string((name ?? "Font").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
            return s.Length == 0 ? "Font" : s;
        }
    }
}
