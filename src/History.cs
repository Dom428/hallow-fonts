// Hallow Fonts 1.4 - history and Undo: every install and removal Hallow Fonts does is written down (what, when, which files), and
// can be undone. Before a removal runs, Hallow Fonts keeps its own copy of each file it removes (<local>\history\<id>\) - the file
// itself still goes to the Recycle Bin as before - so Undo can put it back in one click even after the Recycle Bin was emptied:
//   undo an install  -> the usual uninstall (to the Recycle Bin), with the usual confirm box
//   undo a removal   -> the usual install dialog for the kept copies (a removed SYSTEM font comes back for you only, no admin)
// The newest 50 entries are kept; older ones (and their kept copies) are dropped. Nothing here touches Windows' fonts directly -
// undo makes ordinary plans that run through the font store like any other change.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HallowFonts
{
    public class HistoryItem
    {
        public string Family, Style, File, RegName, Backup;   // File: where it was installed to / removed from; Backup: the kept copy (removals)
        public FontSource Scope;
        [ScriptIgnore] public string Label { get { return ((Family ?? Path.GetFileNameWithoutExtension(File ?? "")) + " " + (Style ?? "")).Trim(); } }
    }
    public class HistoryEntry
    {
        public string Id, When, Title, UndoOf, UndoneWhen;
        public List<HistoryItem> Installed = new List<HistoryItem>(), Removed = new List<HistoryItem>();
        public bool Undone;
        [ScriptIgnore] public DateTime Time { get { DateTime t; return DateTime.TryParse(When, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : DateTime.MinValue; } }
        [ScriptIgnore] public string Kind { get { return Installed.Count > 0 && Removed.Count > 0 ? "update" : Installed.Count > 0 ? "install" : "remove"; } }
    }

    public class HistoryStore
    {
        public const int Keep = 50;
        public List<HistoryEntry> Entries = new List<HistoryEntry>();   // newest first
        [ScriptIgnore] public string FilePath, BackupRoot;

        public static HistoryStore Load(string file, string backupRoot)
        {
            HistoryStore h = null;
            try { if (file != null && File.Exists(file)) h = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Deserialize<HistoryStore>(File.ReadAllText(file)); } catch { }
            if (h == null) h = new HistoryStore();
            if (h.Entries == null) h.Entries = new List<HistoryEntry>();
            h.Entries.RemoveAll(e => e == null || string.IsNullOrEmpty(e.Id));
            foreach (var e in h.Entries) { if (e.Installed == null) e.Installed = new List<HistoryItem>(); if (e.Removed == null) e.Removed = new List<HistoryItem>(); }
            h.FilePath = file; h.BackupRoot = backupRoot;
            return h;
        }
        public void Save()
        {
            if (FilePath == null || FontsSettings.Frozen) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Serialize(this), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch { }
        }
        public HistoryEntry Get(string id) { return Entries.FirstOrDefault(e => e.Id == id); }
        public void Add(HistoryEntry e)
        {
            Entries.Insert(0, e);
            foreach (var old in Entries.Skip(Keep).ToList()) { DropBackups(old); Entries.Remove(old); }
            Save();
        }
        // Clear history: the list and Hallow Fonts' own kept copies (the Recycle Bin is left alone)
        public int Clear()
        {
            int n = Entries.Count;
            foreach (var e in Entries) DropBackups(e);
            Entries.Clear(); Save();
            return n;
        }
        // removes an entry's kept copies, file by file, only inside the backup folder (never a recursive delete of a computed path)
        public void DropBackups(HistoryEntry e)
        {
            if (BackupRoot == null || e == null) return;
            foreach (var it in e.Removed)
            {
                if (string.IsNullOrEmpty(it.Backup) || !History.InsideRoot(it.Backup, BackupRoot)) continue;
                try { if (File.Exists(it.Backup)) { File.SetAttributes(it.Backup, FileAttributes.Normal); File.Delete(it.Backup); } } catch { }
            }
            try { var d = Path.Combine(BackupRoot, e.Id); if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d, false); } catch { }
        }
    }

    public static class History
    {
        public static bool InsideRoot(string path, string root)
        {
            try { var r = Path.GetFullPath(root).TrimEnd('\\') + "\\"; return Path.GetFullPath(path).StartsWith(r, StringComparison.OrdinalIgnoreCase); } catch { return false; }
        }
        public static string NewId(DateTime now) { return now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6); }

        // before a plan runs: a copy of every file it will remove (path -> kept copy). Nothing is kept when there's no backup folder (--snap).
        public static Dictionary<string, string> Prepare(FontPlan plan, IFontStore store, string backupRoot, string id)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (backupRoot == null || plan == null) return map;
            var dir = Path.Combine(backupRoot, id);
            foreach (var s in plan.Steps.Where(x => x.Kind == StepKind.DeleteFile && x.Path != null))
            {
                if (map.ContainsKey(s.Path)) continue;
                try
                {
                    if (!store.Exists(s.Path)) continue;
                    Directory.CreateDirectory(dir);
                    var name = Path.GetFileName(s.Path); var to = Path.Combine(dir, name);
                    for (int i = 2; File.Exists(to); i++) to = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + "_" + i + Path.GetExtension(name));
                    File.Copy(s.Path, to, false);
                    File.SetAttributes(to, FileAttributes.Normal);
                    map[s.Path] = to;
                }
                catch { }
            }
            return map;
        }
        // after it ran: what really happened (only the steps that worked). null when nothing changed.
        public static HistoryEntry Record(FontPlan plan, LoadResult before, Dictionary<string, string> backups, string id, DateTime now)
        {
            if (plan == null) return null;
            var e = new HistoryEntry { Id = id, When = now.ToString("s", CultureInfo.InvariantCulture), UndoOf = plan.UndoOf };
            foreach (var s in plan.Steps.Where(x => x.Ok && x.Kind == StepKind.Copy))
            {
                var v = plan.Files.FirstOrDefault(x => string.Equals(x.Dest, s.Path, StringComparison.OrdinalIgnoreCase));
                var reg = plan.Steps.FirstOrDefault(x => x.Kind == StepKind.SetValue && string.Equals(x.Path, s.Path, StringComparison.OrdinalIgnoreCase));
                var f = v != null ? v.Faces.FirstOrDefault() : null;
                e.Installed.Add(new HistoryItem { File = s.Path, Scope = FontSource.User, RegName = reg != null ? reg.Name : null, Family = f != null ? f.Family : null,
                    Style = f == null ? null : v.Faces.Count > 1 ? "(" + v.Faces.Count + " styles)" : f.Style });
            }
            foreach (var s in plan.Steps.Where(x => x.Ok && x.Kind == StepKind.DeleteFile))
            {
                var faces = before == null ? new List<FontFace>() : before.Faces.Where(x => string.Equals(x.File, s.Path, StringComparison.OrdinalIgnoreCase)).ToList();
                var f = faces.FirstOrDefault(); string bk; backups.TryGetValue(s.Path, out bk);
                e.Removed.Add(new HistoryItem { File = s.Path, Scope = s.Scope, Backup = bk, RegName = f != null ? f.RegName : null, Family = f != null ? f.Family : null,
                    Style = f == null ? null : faces.Count > 1 ? "(" + faces.Count + " styles)" : f.Style });
            }
            if (e.Installed.Count == 0 && e.Removed.Count == 0) return null;
            e.Title = Title(e);
            return e;
        }
        public static string Title(HistoryEntry e)
        {
            Func<List<HistoryItem>, string> names = l =>
            {
                var fams = l.Select(i => i.Family ?? Path.GetFileNameWithoutExtension(i.File ?? "")).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return fams.Count == 1 ? fams[0] : fams.Count == 2 ? fams[0] + " and " + fams[1] : fams[0] + " and " + (fams.Count - 1) + " more";
            };
            string t;
            if (e.Installed.Count > 0 && e.Removed.Count > 0) t = "Updated " + names(e.Installed);
            else if (e.Installed.Count > 0) t = "Installed " + names(e.Installed);
            else t = "Removed " + names(e.Removed);
            return (e.UndoOf != null ? "Undo: " : "") + t;
        }

        // ---- undo: what it would do, or why it can't
        public class UndoPlan
        {
            public List<FontFace> ToRemove = new List<FontFace>();   // installed by the entry and still installed
            public List<string> ToRestore = new List<string>();      // kept copies of what the entry removed
            public List<string> Notes = new List<string>();
            public string Why;                                       // can't undo (null = can)
            public bool Any { get { return ToRemove.Count > 0 || ToRestore.Count > 0; } }
        }
        public static UndoPlan Undo(HistoryEntry e, LoadResult cat)
        {
            var u = new UndoPlan();
            if (e == null) { u.Why = "Nothing to undo."; return u; }
            if (e.Undone) { u.Why = "Undone already."; return u; }
            foreach (var it in e.Installed)
            {
                var faces = cat.Faces.Where(f => string.Equals(f.File, it.File, StringComparison.OrdinalIgnoreCase)).ToList();
                if (faces.Count > 0) u.ToRemove.AddRange(faces); else u.Notes.Add(it.Label + " isn't installed any more");
            }
            foreach (var it in e.Removed)
            {
                if (string.IsNullOrEmpty(it.Backup) || !File.Exists(it.Backup)) { u.Notes.Add(it.Label + ": no copy was kept - restore it from the Recycle Bin"); continue; }
                if (cat.Faces.Any(f => string.Equals(f.File, it.File, StringComparison.OrdinalIgnoreCase))) { u.Notes.Add(it.Label + " is back already"); continue; }
                u.ToRestore.Add(it.Backup);
                if (it.Scope == FontSource.System) u.Notes.Add(it.Label + " was installed for everyone - it comes back for you only (no admin)");
            }
            if (!u.Any) u.Why = u.Notes.Count > 0 ? string.Join(". ", u.Notes) + "." : "Nothing left to undo.";
            return u;
        }
    }
}
