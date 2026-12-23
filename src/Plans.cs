// Hallow Fonts - install / uninstall as PLANS: a list of steps worked out first (and shown), then run through the store.
//   install (per user, no admin): copy to %LOCALAPPDATA%\Microsoft\Windows\Fonts -> HKCU\...\Fonts "<Full name> (TrueType)" = <full path>
//                                 -> AddFontResource -> one WM_FONTCHANGE at the end
//   uninstall (per user):         RemoveFontResource -> delete the HKCU value -> the file to the Recycle Bin -> WM_FONTCHANGE
//   uninstall (system):           only after the user clicks "Remove with admin...": the same steps for HKLM / C:\Windows\Fonts, run by
//                                 this exe started again with Windows' admin prompt (--admin-helper), which re-checks every step.
//                                 Windows' own core fonts (Protected in Catalog.cs) are refused, here AND in the helper.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace HallowFonts
{
    public enum StepKind { Copy, SetValue, AddResource, RemoveResource, DeleteValue, DeleteFile, Broadcast }
    public class PlanStep
    {
        public StepKind Kind; public FontSource Scope; public string Path, From, Name, Data;
        public bool Ok; public string Error;
        public string Describe()
        {
            var f = System.IO.Path.GetFileName(Path ?? "");
            switch (Kind)
            {
                case StepKind.Copy:
                    if (Woff.IsWoff(From)) return "Unpack " + System.IO.Path.GetFileName(From ?? "") + " (WOFF) into your fonts folder as " + f;   // 1.2
                    return "Copy " + System.IO.Path.GetFileName(From ?? "") + " to your fonts folder" + (f != System.IO.Path.GetFileName(From ?? "") ? " as " + f : "");
                case StepKind.SetValue: return "Register \"" + Name + "\" for you";
                case StepKind.AddResource: return "Make " + f + " available now";
                case StepKind.RemoveResource: return "Unload " + f;
                case StepKind.DeleteValue: return "Unregister \"" + Name + "\"" + (Scope == FontSource.System ? " (system)" : "");
                case StepKind.DeleteFile: return "Move " + f + " to the Recycle Bin" + (Scope == FontSource.System ? " (system)" : "");
                default: return "Tell open apps the fonts changed";
            }
        }
    }
    public class FileVerdict
    {
        public string Source, Status, Note, Title, Dest, RegName;   // Status: new | update | installed | duplicate | notfont
        public List<FontFace> Faces = new List<FontFace>();
        public bool WillInstall { get { return Status == "new" || Status == "update"; } }
    }
    public class FontPlan
    {
        public string Title;
        public string UndoOf;   // 1.4: the history entry this plan undoes (null for an ordinary change)
        public List<PlanStep> Steps = new List<PlanStep>();
        public List<FileVerdict> Files = new List<FileVerdict>();
        public List<string> Refused = new List<string>(), Notes = new List<string>();
        public bool NeedsAdmin { get { return Steps.Any(s => s.Scope == FontSource.System && s.Kind != StepKind.Broadcast); } }
        public int UserSteps { get { return Steps.Count(s => s.Scope == FontSource.User && s.Kind != StepKind.Broadcast); } }
        public bool Empty { get { return !Steps.Any(s => s.Kind != StepKind.Broadcast); } }
    }

    public static class Planner
    {
        public static string RegName(IList<FaceInfo> faces, string path)
        {
            var names = faces.Select(f => f.Name(4) ?? ((f.Name(16) ?? f.Name(1) ?? Path.GetFileNameWithoutExtension(path)) + " " + (f.Name(17) ?? f.Name(2) ?? "Regular")).Trim()).Distinct().ToList();
            return string.Join(" & ", names) + (faces.Count > 0 && faces[0].Cff ? " (OpenType)" : " (TrueType)");
        }

        // ---- install: per user only
        public static FontPlan Install(IFontStore store, LoadResult cat, IEnumerable<string> sources)
        {
            var plan = new FontPlan { Title = "Install fonts" };
            var userDir = store.FontsDir(FontSource.User);
            var usedDest = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var batchKeys = new HashSet<string>();
            var userReg = store.ReadRegistry(FontSource.User);
            var installed = (cat == null ? new List<FontFace>() : cat.Faces).Where(f => !f.Bitmap).ToList();
            foreach (var src in sources.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var v = new FileVerdict { Source = src, Title = Path.GetFileName(src) };
                plan.Files.Add(v);
                if (Woff.IsWoff2(src)) { v.Status = "notfont"; v.Note = Woff.Woff2Note; continue; }   // 1.2: no Brotli in .NET Framework
                if (!OpenType.IsInstallable(src)) { v.Status = "notfont"; v.Note = "Not a .ttf, .otf, .ttc or .woff file"; continue; }
                List<FaceInfo> infos;
                try { infos = store.ReadFaces(src); } catch { v.Status = "notfont"; v.Note = "Not a font file (or it's damaged)"; continue; }
                v.Faces = infos.Select(i => { var f = Catalog.FromInfo(i, src); f.Source = FontSource.User; f.Collection = infos.Count > 1; return f; }).ToList();
                v.Title = v.Faces.Count == 1 ? v.Faces[0].Family + " " + v.Faces[0].Style : v.Faces[0].Family + " (" + v.Faces.Count + " styles)";
                var keys = v.Faces.Select(f => f.Key).ToList();
                if (keys.All(k => batchKeys.Contains(k))) { v.Status = "duplicate"; v.Note = "The same font as another file in this list"; continue; }
                var same = installed.Where(f => keys.Contains(f.Key)).ToList();
                double newVer = v.Faces.Max(f => f.Version);
                var older = new List<FontFace>();
                if (same.Count > 0)
                {
                    double have = same.Max(f => f.Version);
                    if (have >= newVer) { v.Status = "installed"; v.Note = "Already installed" + (have > newVer ? " (a newer version, " + Fmt.Num(have) + ")" : " (same version)"); continue; }
                    older = same.Where(f => f.Source == FontSource.User).ToList();
                    v.Status = older.Count > 0 ? "update" : "new";
                    v.Note = older.Count > 0 ? "Replaces your older copy (version " + Fmt.Num(older.Max(f => f.Version)) + ")" : "Newer than the system copy (version " + Fmt.Num(have) + ") - installed for you alongside it";
                }
                else { v.Status = "new"; v.Note = "Installed for you only - no admin needed"; }
                foreach (var k in keys) batchKeys.Add(k);
                // the old per-user copies go first (same steps as an uninstall)
                foreach (var file in older.GroupBy(f => f.File, StringComparer.OrdinalIgnoreCase))
                    plan.Steps.AddRange(RemoveSteps(store, file.First(), FontSource.User, plan));
                // where it goes: the file name, or name_2.ttf ... when that's taken
                var name = Woff.IsWoff(src) ? Woff.InstalledName(src) : Path.GetFileName(src); var dest = Path.Combine(userDir, name);   // 1.2: a .woff goes in as .ttf / .otf
                for (int i = 2; (store.Exists(dest) && !older.Any(o => string.Equals(o.File, dest, StringComparison.OrdinalIgnoreCase))) || usedDest.Contains(dest); i++)
                    dest = Path.Combine(userDir, Path.GetFileNameWithoutExtension(name) + "_" + i + Path.GetExtension(name));
                usedDest.Add(dest);
                var reg = RegName(infos, src); var regBase = reg;
                for (int i = 2; userReg.ContainsKey(reg) && !older.Any(o => o.RegName == reg); i++) reg = regBase.Replace(" (", " #" + i + " (");
                userReg[reg] = dest;
                v.Dest = dest; v.RegName = reg;
                plan.Steps.Add(new PlanStep { Kind = StepKind.Copy, Scope = FontSource.User, From = src, Path = dest });
                plan.Steps.Add(new PlanStep { Kind = StepKind.SetValue, Scope = FontSource.User, Name = reg, Data = dest, Path = dest });
                plan.Steps.Add(new PlanStep { Kind = StepKind.AddResource, Scope = FontSource.User, Path = dest });
            }
            if (!plan.Empty) plan.Steps.Add(new PlanStep { Kind = StepKind.Broadcast, Scope = FontSource.User });
            return plan;
        }

        // ---- uninstall: per-user files directly; system files as admin steps; Windows' core fonts refused
        public static FontPlan Uninstall(IFontStore store, LoadResult cat, IEnumerable<FontFace> faces, string title)
        {
            var plan = new FontPlan { Title = title ?? "Uninstall" };
            foreach (var file in faces.Where(f => f != null).GroupBy(f => f.File, StringComparer.OrdinalIgnoreCase))
            {
                var f = file.First();
                var inFile = cat == null ? file.ToList() : cat.Faces.Where(x => string.Equals(x.File, f.File, StringComparison.OrdinalIgnoreCase)).ToList();
                if (inFile.Count == 0) inFile = file.ToList();
                var label = f.Family + (inFile.Count == 1 ? " " + f.Style : "");
                if (f.Source == FontSource.System && Protected.FileIsCore(inFile)) { plan.Refused.Add(label + " is one of Windows' own fonts - kept"); continue; }
                if (inFile.Count > file.Count()) plan.Notes.Add(f.FileName + " holds " + inFile.Count + " styles - they all go together");
                plan.Steps.AddRange(RemoveSteps(store, f, f.Source, plan));
            }
            if (!plan.Empty) plan.Steps.Add(new PlanStep { Kind = StepKind.Broadcast, Scope = FontSource.User });
            return plan;
        }
        static IEnumerable<PlanStep> RemoveSteps(IFontStore store, FontFace f, FontSource scope, FontPlan plan)
        {
            var list = new List<PlanStep>();
            list.Add(new PlanStep { Kind = StepKind.RemoveResource, Scope = scope, Path = f.File });
            if (f.Registered && !string.IsNullOrEmpty(f.RegName)) list.Add(new PlanStep { Kind = StepKind.DeleteValue, Scope = scope, Name = f.RegName, Path = f.File });
            if (FontKeys.Inside(f.File, store.FontsDir(scope))) list.Add(new PlanStep { Kind = StepKind.DeleteFile, Scope = scope, Path = f.File });
            else plan.Notes.Add(f.FileName + " isn't in a Fonts folder - it's unregistered and left where it is");
            return list;
        }

        // ---- keep-newest for duplicate groups: every older copy
        public static FontPlan KeepNewest(IFontStore store, LoadResult cat, IEnumerable<DupGroup> groups)
        {
            var older = groups.SelectMany(g => g.Older).ToList();
            var keep = new HashSet<string>(groups.Select(g => g.Keep.File), StringComparer.OrdinalIgnoreCase);
            // never remove a file that is also the kept copy of another group
            older = older.Where(f => !keep.Contains(f.File)).ToList();
            return Uninstall(store, cat, older, "Remove older copies");
        }
    }

    // ---- running a plan
    public interface IAdminLauncher { AdminResult Run(List<PlanStep> steps); }
    public class AdminResult { public bool Started; public string Error; public List<PlanStep> Steps = new List<PlanStep>(); }

    public static class PlanRunner
    {
        // user steps run here; system steps only when adminConfirmed (the user clicked "Remove with admin...") - through the launcher
        public static string Run(FontPlan plan, IFontStore store, bool adminConfirmed, IAdminLauncher launcher)
        {
            var problems = new List<string>();
            var userFailed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in plan.Steps.Where(x => x.Scope == FontSource.User && x.Kind != StepKind.Broadcast))
            {
                // a failed copy: nothing else for that file
                if (s.Path != null && userFailed.Contains(s.Path)) { s.Error = "skipped"; continue; }
                try { Do(store, s); s.Ok = true; }
                catch (Exception e) { s.Error = Crash.NoPaths(e.Message); if (s.Kind == StepKind.Copy) userFailed.Add(s.Path); problems.Add(s.Describe() + ": " + s.Error); }
            }
            var sys = plan.Steps.Where(x => x.Scope == FontSource.System && x.Kind != StepKind.Broadcast).ToList();
            if (sys.Count > 0)
            {
                if (!adminConfirmed || launcher == null) { foreach (var s in sys) s.Error = "needs the admin step"; problems.Add("System fonts weren't touched (they need the admin step)."); }
                else
                {
                    var r = launcher.Run(sys);
                    if (!r.Started) { foreach (var s in sys) s.Error = r.Error ?? "admin step cancelled"; problems.Add(r.Error ?? "The admin step was cancelled - system fonts weren't touched."); }
                    else
                        for (int i = 0; i < sys.Count && i < r.Steps.Count; i++) { sys[i].Ok = r.Steps[i].Ok; sys[i].Error = r.Steps[i].Error; if (!sys[i].Ok) problems.Add(sys[i].Describe() + ": " + sys[i].Error); }
                }
            }
            var bc = plan.Steps.FirstOrDefault(x => x.Kind == StepKind.Broadcast);
            if (bc != null && plan.Steps.Any(x => x.Ok && x.Kind != StepKind.Broadcast)) { try { store.BroadcastFontChange(); bc.Ok = true; } catch (Exception e) { bc.Error = e.Message; } }
            return problems.Count == 0 ? null : string.Join("\n", problems.Distinct());
        }
        public static void Do(IFontStore store, PlanStep s)
        {
            switch (s.Kind)
            {
                case StepKind.Copy: store.CopyIn(s.From, s.Path); break;
                case StepKind.SetValue: store.SetValue(s.Scope, s.Name, s.Data); break;
                case StepKind.AddResource: if (!store.AddResource(s.Path)) throw new InvalidOperationException("Windows didn't load it"); break;
                case StepKind.RemoveResource: store.RemoveResource(s.Path); break;   // not loaded = fine
                case StepKind.DeleteValue: store.DeleteValue(s.Scope, s.Name); break;
                case StepKind.DeleteFile: if (store.Exists(s.Path)) store.DeleteFile(s.Path); break;
                case StepKind.Broadcast: store.BroadcastFontChange(); break;
            }
        }
    }

    // ---- the admin step: this exe again, with Windows' admin prompt, given an explicit list (and its SHA-256) - it re-checks every step
    public static class AdminHelper
    {
        static readonly StepKind[] Allowed = { StepKind.RemoveResource, StepKind.DeleteValue, StepKind.DeleteFile };
        public static string WritePlan(List<PlanStep> steps, out string sha)
        {
            Directory.CreateDirectory(Paths.Plans);
            var file = Path.Combine(Paths.Plans, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".json");
            var json = new JavaScriptSerializer().Serialize(steps);
            File.WriteAllText(file, json, new UTF8Encoding(false));
            sha = Sha(file); return file;
        }
        public static string Sha(string file) { using (var f = File.OpenRead(file)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); }
        public static string ResultFile(string plan) { return plan + ".result.json"; }

        // why a step is refused (null = fine)
        public static string Check(PlanStep s, IFontStore store)
        {
            if (s.Scope != FontSource.System) return "not a system step";
            if (!Allowed.Contains(s.Kind)) return "step not allowed";
            if (!FontKeys.Inside(s.Path, store.FontsDir(FontSource.System))) return "not in the Windows Fonts folder";
            if (s.Kind == StepKind.DeleteValue && string.IsNullOrWhiteSpace(s.Name)) return "no value name";
            try
            {
                if (store.Exists(s.Path))
                {
                    var ext = (Path.GetExtension(s.Path) ?? "").ToLowerInvariant();
                    if (ext == ".fon" || ext == ".fnt") return "one of Windows' own fonts";
                    var faces = store.ReadFaces(s.Path).Select(i => { var f = Catalog.FromInfo(i, s.Path); f.Source = FontSource.System; return f; }).ToList();
                    if (Protected.FileIsCore(faces)) return "one of Windows' own fonts";
                }
            }
            catch { return "couldn't read the font"; }
            return null;
        }
        // --admin-helper <plan> <sha>: 0 = ran (see the result file), 2 = refused
        public static int Main(string planFile, string sha, Func<IFontStore> storeFactory)
        {
            try
            {
                if (!File.Exists(planFile) || !FontKeys.Inside(planFile, Paths.Plans) || Sha(planFile) != (sha ?? "").ToLowerInvariant()) return 2;
                var steps = new JavaScriptSerializer().Deserialize<List<PlanStep>>(File.ReadAllText(planFile)) ?? new List<PlanStep>();
                var store = storeFactory();
                foreach (var s in steps)
                {
                    s.Ok = false; s.Error = Check(s, store);
                    if (s.Error != null) continue;
                    try { PlanRunner.Do(store, s); s.Ok = true; } catch (Exception e) { s.Error = Crash.NoPaths(e.Message); }
                }
                File.WriteAllText(ResultFile(planFile), new JavaScriptSerializer().Serialize(steps), new UTF8Encoding(false));
                return 0;
            }
            catch { return 2; }
        }
        public static AdminResult ReadResult(string planFile, int stepCount)
        {
            var r = new AdminResult { Started = true };
            try { r.Steps = new JavaScriptSerializer().Deserialize<List<PlanStep>>(File.ReadAllText(ResultFile(planFile))); }
            catch { r.Started = false; r.Error = "The admin step didn't report back - system fonts may not have changed."; }
            try { File.Delete(planFile); File.Delete(ResultFile(planFile)); } catch { }
            return r;
        }
    }

    // the real one: Windows' admin prompt (UAC). Only ever used outside test mode / --snap, and only from the "Remove with admin..." button.
    public class ElevatedLauncher : IAdminLauncher
    {
        public AdminResult Run(List<PlanStep> steps)
        {
            if (Paths.TestMode || Snap.On) return new AdminResult { Error = "No admin step in test mode." };
            string sha; var file = AdminHelper.WritePlan(steps, out sha);
            try
            {
                var p = Process.Start(new ProcessStartInfo(Program.ExePath, "--admin-helper \"" + file + "\" " + sha) { UseShellExecute = true, Verb = "runas" });
                if (p == null || !p.WaitForExit(120000)) return new AdminResult { Error = "The admin step didn't finish in time." };
                if (p.ExitCode != 0) return new AdminResult { Error = "The admin step refused the list." };
            }
            catch (System.ComponentModel.Win32Exception) { try { File.Delete(file); } catch { } return new AdminResult { Error = "The admin prompt was cancelled - system fonts weren't touched." }; }
            return AdminHelper.ReadResult(file, steps.Count);
        }
    }
    // tests / test mode: the same helper code, in this process, against the fake store (as if admin) - never a real prompt
    public class TestLauncher : IAdminLauncher
    {
        readonly Func<IFontStore> make; public bool Cancel; public int Runs;
        public TestLauncher(Func<IFontStore> make) { this.make = make; }
        public AdminResult Run(List<PlanStep> steps)
        {
            Runs++;
            if (Cancel) return new AdminResult { Error = "The admin prompt was cancelled - system fonts weren't touched." };
            string sha; var file = AdminHelper.WritePlan(steps, out sha);
            var code = AdminHelper.Main(file, sha, make);
            if (code != 0) return new AdminResult { Error = "The admin step refused the list." };
            return AdminHelper.ReadResult(file, steps.Count);
        }
    }
}
