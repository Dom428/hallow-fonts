// Hallow Fonts 1.5 - more duplicate checks. Reading only: nothing here changes a font.
//   identical files:      files of the same size are read and compared by SHA-256 (in the background, can be stopped)
//   same PostScript name: fonts whose families differ but that carry the same PostScript name - for information, never offered for removal
// DupReport puts these together with the same-family-and-style groups (Duplicates in Catalog.cs), each with why it's listed. What can
// be removed is worked out here too; removing itself is still Planner.Uninstall (Windows' own fonts refused) + the confirm box + History.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace HallowFonts
{
    // one check: made for a list of faces, run once (on a background thread)
    public class SameFileScan
    {
        public volatile bool Cancelled, Finished;
        public int Total, Done, Unreadable;                            // files that share their size with another one; read so far
        public volatile List<List<string>> Groups = new List<List<string>>();   // the files that are the same, byte for byte
        public Func<string, Stream> Open = p => new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
        readonly List<List<string>> bySize;

        public SameFileScan(IEnumerable<FontFace> faces)
        {
            bySize = faces.Where(f => f.Size > 0 && !string.IsNullOrEmpty(f.File)).GroupBy(f => f.File, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .GroupBy(f => f.Size).Where(g => g.Count() > 1).OrderBy(g => g.Key).Select(g => g.Select(f => f.File).ToList()).ToList();
            Total = bySize.Sum(g => g.Count);
        }
        public void Stop() { Cancelled = true; }
        // step: after each file. What was found is published size by size, so a stopped check still shows what it was sure of.
        public void Run(Action step)
        {
            foreach (var files in bySize)
            {
                var byHash = new Dictionary<string, List<string>>();
                foreach (var file in files)
                {
                    string sha = null;
                    if (!Cancelled) { try { sha = Hash(file); } catch { Unreadable++; } }   // gone, or in use by something that locks it
                    if (Cancelled) return;
                    Done++; if (step != null) step();
                    if (sha == null) continue;
                    List<string> l; if (!byHash.TryGetValue(sha, out l)) byHash[sha] = l = new List<string>();
                    l.Add(file);
                }
                var same = byHash.Values.Where(l => l.Count > 1).ToList();
                if (same.Count > 0) Groups = Groups.Concat(same).ToList();
            }
            Finished = true;
        }
        string Hash(string file)
        {
            using (var s = Open(file)) using (var h = SHA256.Create())
            {
                var buf = new byte[1 << 18]; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) { if (Cancelled) return null; h.TransformBlock(buf, 0, n, null, 0); }
                h.TransformFinalBlock(buf, 0, 0);
                return BitConverter.ToString(h.Hash);
            }
        }
    }

    public enum DupKind { Identical, SameStyle, SamePostScript }
    public class DupCard
    {
        public DupKind Kind; public string Title, Why;
        public List<FontFace> Files = new List<FontFace>();   // Identical / SameStyle: one per file, the first is the one kept
        public FontFace Keep { get { return Kind == DupKind.SamePostScript ? null : Files[0]; } }
        public IEnumerable<FontFace> Extra { get { return Kind == DupKind.SamePostScript ? Enumerable.Empty<FontFace>() : Files.Skip(1); } }
    }
    public class DupReport
    {
        public List<DupCard> Cards = new List<DupCard>();
        public IEnumerable<DupCard> Of(DupKind k) { return Cards.Where(c => c.Kind == k); }
        readonly HashSet<string> core = new HashSet<string>(StringComparer.OrdinalIgnoreCase), kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static DupReport Make(LoadResult cat, List<DupGroup> dups, List<List<string>> same)
        {
            var r = new DupReport();
            var set = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);   // file -> which set of identical files it's in
            for (int i = 0; i < same.Count; i++) foreach (var f in same[i]) set[f] = i;
            Func<FontFace, int> setOf = f => { int i; return set.TryGetValue(f.File, out i) ? i : -1; };
            var whole = new Dictionary<int, DupCard>(); var styles = new List<DupCard>();
            foreach (var d in dups)
            {
                int first = setOf(d.Copies[0]); var name = d.Family + " " + d.Style;
                if (first >= 0 && d.Copies.All(f => setOf(f) == first))
                {
                    DupCard c; if (whole.TryGetValue(first, out c)) c.Title += ", " + name;   // a collection: the same two files hold several fonts
                    else whole[first] = new DupCard { Kind = DupKind.Identical, Title = name, Files = d.Copies.ToList() };
                    continue;
                }
                var why = "The same family and style in different files.";
                foreach (var g in d.Copies.Where(f => setOf(f) >= 0).GroupBy(setOf).Where(g => g.Count() > 1)) why += " " + And(g.Select(f => f.FileName)) + " are the same file, byte for byte.";
                styles.Add(new DupCard { Kind = DupKind.SameStyle, Title = name, Why = why, Files = d.Copies.ToList() });
            }
            // identical files the style check can't see: bitmap fonts, and fonts without a name (listed by their file names)
            var byFile = cat.Faces.GroupBy(f => f.File, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            var inStyles = new HashSet<string>(dups.SelectMany(d => d.Copies).Select(f => f.File), StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < same.Count; i++)
            {
                if (whole.ContainsKey(i) || same[i].Any(inStyles.Contains)) continue;
                var files = Duplicates.Newest(same[i].Where(byFile.ContainsKey).Select(f => byFile[f][0])); if (files.Count < 2) continue;
                whole[i] = new DupCard { Kind = DupKind.Identical, Title = files[0].Family + " " + files[0].Style, Files = files };
            }
            foreach (var c in whole.Values)
                c.Why = "The same file, byte for byte (same size and SHA-256), " + (c.Files.Select(f => f.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1 ? "under different names." : "in two places.");
            r.Cards.AddRange(whole.Values.OrderBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase));
            r.Cards.AddRange(styles);
            // the same PostScript name in different families (not when they're just copies of one file)
            foreach (var g in SamePostScript(cat.Faces))
            {
                if (setOf(g[0]) >= 0 && g.All(f => setOf(f) == setOf(g[0]))) continue;
                r.Cards.Add(new DupCard { Kind = DupKind.SamePostScript, Title = g[0].PostScript.Trim(), Files = g, Why = And(g.Select(f => f.Family).Distinct(StringComparer.OrdinalIgnoreCase)) + " are different families with the same PostScript name inside. Apps and PDFs that look a font up by that name can pick the wrong one." });
            }
            foreach (var kv in byFile) if (Protected.FileIsCore(kv.Value)) r.core.Add(kv.Key);
            foreach (var c in r.Cards) if (c.Keep != null) r.kept.Add(c.Keep.File);
            return r;
        }
        // faces with the same PostScript name whose family names differ, one per file and family
        public static List<List<FontFace>> SamePostScript(IEnumerable<FontFace> faces)
        {
            return faces.Where(f => !f.Bitmap && !string.IsNullOrWhiteSpace(f.PostScript)).GroupBy(f => f.PostScript.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Select(f => Catalog.Norm(f.Family)).Distinct().Count() > 1)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.GroupBy(f => f.File.ToLowerInvariant() + "|" + Catalog.Norm(f.Family)).Select(x => x.First()).OrderBy(f => f.Family, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(f => f.Version).ToList()).ToList();
        }
        public bool IsCore(FontFace f) { return core.Contains(f.File); }
        // an extra copy that may be offered for removal: never Windows' own, never a file another group keeps, never a bitmap font (Undo couldn't put it back)
        public bool CanGo(DupCard c, FontFace f) { return c.Kind != DupKind.SamePostScript && c.Files.IndexOf(f) > 0 && !f.Bitmap && !IsCore(f) && !kept.Contains(f.File); }
        public List<FontFace> Removable(FontSource s)
        {
            return Cards.SelectMany(c => c.Extra.Where(f => f.Source == s && CanGo(c, f))).GroupBy(f => f.File, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }
        public int CoreExtras { get { return Cards.SelectMany(c => c.Extra).Where(IsCore).Select(f => f.File.ToLowerInvariant()).Distinct().Count(); } }
        static string And(IEnumerable<string> names)
        {
            var l = names.ToList(); if (l.Count < 2) return string.Join("", l);
            return string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1];
        }
    }
}
