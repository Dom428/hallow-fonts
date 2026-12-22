// Hallow Fonts 1.3 - fonts that aren't installed: "Preview a folder" (and drop-to-preview) lists font files with a preview of each, and
// installs only the ones you tick, through the same install dialog and per-user steps as everything else.
// Previewing NEVER installs or registers anything: no copy into a Fonts folder, no registry value, no AddFontResource, no WM_FONTCHANGE.
// The files are only read: their headers with Hallow Fonts' own reader (opened, read, closed), and their glyphs by WPF from a PRIVATE
// COPY in <local>\preview-cache - WPF keeps a font file it has drawn open until the app quits, so drawing from a copy leaves the
// original free to be moved, renamed or deleted while it's previewed. The cache is emptied when Hallow Fonts starts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace HallowFonts
{
    // what the Preview page shows: the files, what each one is (from an install plan that is worked out but never run) and the ticks
    public class LooseSet
    {
        public string Folder;                       // the folder that was picked (null for dropped files)
        public List<string> Files = new List<string>();
        public FontPlan Plan;                       // verdicts only - never run
        public LoadResult PlannedWith;              // the catalogue the verdicts were worked out against
        public readonly HashSet<string> Ticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int Skipped;                         // files over the cap
        public bool Reading;
        public List<FileVerdict> Verdicts { get { return Plan == null ? new List<FileVerdict>() : Plan.Files; } }
    }

    public static class LooseFonts
    {
        public const int MaxFiles = 2000, MaxDepth = 6;
        // what a folder holds: every .ttf / .otf / .ttc / .otc / .woff / .woff2 in it and its sub-folders (a few levels), sorted.
        // Hidden / system folders and links are skipped; folders that can't be read are skipped quietly.
        public static List<string> Scan(string folder, out int skipped)
        {
            skipped = 0;
            var found = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return found;
            var queue = new Queue<Tuple<string, int>>(); queue.Enqueue(Tuple.Create(Path.GetFullPath(folder), 0));
            while (queue.Count > 0)
            {
                var d = queue.Dequeue();
                string[] files = new string[0], dirs = new string[0];
                try { files = Directory.GetFiles(d.Item1); } catch { }
                foreach (var f in files.Where(OpenType.IsInstallable).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    if (found.Count >= MaxFiles) { skipped++; continue; }
                    found.Add(f);
                }
                if (d.Item2 >= MaxDepth) continue;
                try { dirs = Directory.GetDirectories(d.Item1); } catch { }
                foreach (var sub in dirs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        var a = File.GetAttributes(sub);
                        if ((a & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    }
                    catch { continue; }
                    queue.Enqueue(Tuple.Create(sub, d.Item2 + 1));
                }
            }
            return found;
        }
        // dropped things: font files as they are, folders scanned
        public static List<string> Expand(IEnumerable<string> paths, out int skipped)
        {
            skipped = 0;
            var all = new List<string>();
            foreach (var p in (paths ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                if (Directory.Exists(p)) { int s; all.AddRange(Scan(p, out s)); skipped += s; }
                else if (OpenType.IsInstallable(p) && File.Exists(p)) all.Add(Path.GetFullPath(p));
            }
            var list = all.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (list.Count > MaxFiles) { skipped += list.Count - MaxFiles; list = list.Take(MaxFiles).ToList(); }
            return list;
        }
        // what each file is, compared with what's installed - the install planner's verdicts (new / update / installed / duplicate / notfont).
        // The plan's steps are NOT run: installing the ticked ones makes a fresh plan in the install dialog.
        public static FontPlan Verdicts(IFontStore store, LoadResult cat, IEnumerable<string> files)
        {
            var plan = Planner.Install(store, cat, files);
            foreach (var f in plan.Files) Register(f.Source);
            return plan;
        }
        // the files to hand to the install dialog: ticked, and installable (new or an update)
        public static List<string> ToInstall(LooseSet set)
        {
            if (set == null || set.Plan == null) return new List<string>();
            return set.Plan.Files.Where(v => v.WillInstall && set.Ticked.Contains(v.Source)).Select(v => v.Source).ToList();
        }
        // ticks that still make sense after the verdicts changed (an installed font can't stay ticked)
        public static void Prune(LooseSet set)
        {
            if (set == null || set.Plan == null) return;
            var ok = new HashSet<string>(set.Plan.Files.Where(v => v.WillInstall).Select(v => v.Source), StringComparer.OrdinalIgnoreCase);
            set.Ticked.RemoveWhere(t => !ok.Contains(t));
        }
        public static string Summary(LooseSet set)
        {
            var v = set == null ? new List<FileVerdict>() : set.Verdicts;
            if (v.Count == 0) return "No font files.";
            int fresh = v.Count(x => x.Status == "new"), upd = v.Count(x => x.Status == "update"), inst = v.Count(x => x.Status == "installed"), dup = v.Count(x => x.Status == "duplicate"), bad = v.Count(x => x.Status == "notfont");
            var parts = new List<string>();
            if (fresh > 0) parts.Add(fresh + " not installed");
            if (upd > 0) parts.Add(upd + " newer than yours");
            if (inst > 0) parts.Add(inst + " already installed");
            if (dup > 0) parts.Add(dup + " repeated");
            if (bad > 0) parts.Add(bad + " can't be read");
            return Fmt.Count(v.Count, "file") + ": " + string.Join(", ", parts) + "." + (set.Skipped > 0 ? " " + Fmt.Count(set.Skipped, "more file") + " not shown (the first " + MaxFiles + " are)." : "");
        }

        // ---- drawing from a private copy
        public static string CacheDir;   // --snap / tests: their own folder
        public static string Cache { get { return CacheDir ?? Path.Combine(Paths.LocalDir, "preview-cache"); } }
        static readonly DateTime Started = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime();
        static readonly HashSet<string> loose = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> copies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // a file that's previewed but not installed: WPF draws it from a copy
        public static void Register(string file) { if (string.IsNullOrEmpty(file)) return; lock (loose) loose.Add(Path.GetFullPath(file)); }
        public static bool IsLoose(string file) { if (string.IsNullOrEmpty(file)) return false; try { lock (loose) return loose.Contains(Path.GetFullPath(file)); } catch { return false; } }
        // the file WPF should draw: a .woff's unpacked copy, a loose file's private copy, else the file itself (installed fonts)
        public static string DrawPath(string file)
        {
            if (Woff.IsWoff(file)) return Woff.PreviewPath(file);   // already a copy in a cache
            if (!IsLoose(file)) return file;
            lock (copies)
            {
                string p; if (copies.TryGetValue(file, out p) && File.Exists(p)) return p;
                try { p = CopyOf(file); copies[file] = p; return p; }
                catch { return null; }   // no copy, no preview (never the original)
            }
        }
        // reads the whole file (the handle is closed straight away) and writes it to the cache, named by its SHA-256
        public static string CopyOf(string file)
        {
            byte[] bytes;
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (f.Length > 256L * 1024 * 1024) throw new InvalidDataException("too big to preview");
                bytes = new byte[f.Length]; int got = 0;
                while (got < bytes.Length) { int k = f.Read(bytes, got, bytes.Length - got); if (k <= 0) break; got += k; }
            }
            string hash; using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").Substring(0, 24).ToLowerInvariant();
            var dir = Cache; Directory.CreateDirectory(dir);
            var ext = (Path.GetExtension(file) ?? ".ttf").ToLowerInvariant();
            var p = Path.Combine(dir, hash + ext);
            if (!File.Exists(p)) { var tmp = p + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".tmp"; File.WriteAllBytes(tmp, bytes); try { File.Move(tmp, p); } catch { try { File.Delete(tmp); } catch { } } }
            return p;
        }
        // empties the cache, file by file (files WPF still has open are left for next time); only inside the cache folder, never recursive
        public static int CleanCache()
        {
            int n = 0;
            try
            {
                var dir = Cache; if (!Directory.Exists(dir)) return 0;
                foreach (var f in Directory.GetFiles(dir))
                {
                    lock (copies) if (copies.Values.Any(v => string.Equals(v, f, StringComparison.OrdinalIgnoreCase))) continue;
                    try { if (File.GetLastWriteTimeUtc(f) > Started) continue; } catch { continue; }   // made by this session
                    try { File.Delete(f); n++; } catch { }
                }
            }
            catch { }
            return n;
        }
        // tests: forget what was registered
        public static void Reset() { lock (loose) loose.Clear(); lock (copies) copies.Clear(); }
    }
}
