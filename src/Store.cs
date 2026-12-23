// Hallow Fonts - the font store: the ONLY place that touches Windows' fonts. Everything else (the catalogue, plans, the window) goes
// through IFontStore, so tests and --snap use FakeFontStore (folders + a JSON "registry" in a temp folder, and a log instead of
// AddFontResource / WM_FONTCHANGE). RealFontStore reads the real fonts freely, but its WRITE methods refuse to run in test mode,
// in --snap, or when it was made read-only (the developer --probe); every write also checks the path is inside the right Fonts folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace HallowFonts
{
    public interface IFontStore
    {
        bool IsFake { get; }
        string FontsDir(FontSource s);
        Dictionary<string, string> ReadRegistry(FontSource s);   // value name ("Arial Bold (TrueType)") -> data (file name or full path)
        List<string> ListDir(FontSource s);                      // font files in the folder (registered or not)
        bool Exists(string path);
        DateTime Added(string path);
        long Size(string path);
        List<FaceInfo> ReadFaces(string path);
        // writes (install / uninstall only)
        void CopyIn(string from, string to);
        void DeleteFile(string path);                            // the real store sends it to the Recycle Bin
        void SetValue(FontSource s, string name, string data);
        void DeleteValue(FontSource s, string name);
        bool AddResource(string path);
        bool RemoveResource(string path);
        void BroadcastFontChange();
        bool IsElevated { get; }
        // 1.4: activation sets - a font file loaded for this Windows session only (AddFontResourceEx: no copy, no registry value;
        // Windows forgets it at sign-out / restart). Unload takes it out again.
        bool LoadForSession(string path);
        bool UnloadForSession(string path);
    }

    public static class FontKeys
    {
        public const string Sub = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";
        public static string Hive(FontSource s) { return s == FontSource.System ? "HKLM" : "HKCU"; }
        public static bool Inside(string path, string dir)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(dir)) return false;
            try
            {
                var d = Path.GetFullPath(dir).TrimEnd('\\') + "\\"; var p = Path.GetFullPath(path);
                return p.StartsWith(d, StringComparison.OrdinalIgnoreCase) && p.IndexOf('\\', d.Length) < 0;   // directly in the folder
            }
            catch { return false; }
        }
    }

    // ================================================================ the real store
    public class RealFontStore : IFontStore
    {
        readonly bool writes;
        public RealFontStore(bool allowWrites)
        {
            writes = allowWrites && !Paths.TestMode && !Snap.On;
        }
        public bool IsFake { get { return false; } }
        public bool WritesAllowed { get { return writes; } }
        public string FontsDir(FontSource s)
        {
            return s == FontSource.System ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts");
        }
        public Dictionary<string, string> ReadRegistry(FontSource s)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var root = s == FontSource.System ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64) : Registry.CurrentUser;
                using (var k = root.OpenSubKey(FontKeys.Sub, false))
                {
                    if (k == null) return d;
                    foreach (var n in k.GetValueNames()) { var v = k.GetValue(n) as string; if (v != null) d[n] = v; }
                }
            }
            catch { }
            return d;
        }
        public List<string> ListDir(FontSource s)
        {
            try
            {
                var dir = FontsDir(s); if (!Directory.Exists(dir)) return new List<string>();
                return Directory.EnumerateFiles(dir).Where(f => OpenType.IsFontExt(f) || f.EndsWith(".fon", StringComparison.OrdinalIgnoreCase)).ToList();
            }
            catch { return new List<string>(); }
        }
        public bool Exists(string path) { try { return File.Exists(path); } catch { return false; } }
        public DateTime Added(string path) { try { return File.GetCreationTime(path); } catch { return DateTime.MinValue; } }
        public long Size(string path) { try { return new FileInfo(path).Length; } catch { return 0; } }
        public List<FaceInfo> ReadFaces(string path) { return OpenType.Read(path); }

        void Guard(FontSource s, string path)
        {
            if (!writes) throw new InvalidOperationException("Font changes are switched off here (test mode, snapshots or read-only).");
            if (path != null && !FontKeys.Inside(path, FontsDir(s))) throw new InvalidOperationException("Refused: that file isn't in the " + (s == FontSource.System ? "Windows" : "per-user") + " Fonts folder.");
            if (s == FontSource.System && !IsElevated) throw new InvalidOperationException("System fonts need the admin step.");
        }
        public void CopyIn(string from, string to)
        {
            Guard(FontSource.User, to);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (Woff.IsWoff(from)) Woff.Unpack(from, to);   // 1.2: the .ttf / .otf inside the WOFF
            else File.Copy(from, to, false);
        }
        public void DeleteFile(string path)
        {
            var s = FontKeys.Inside(path, FontsDir(FontSource.System)) ? FontSource.System : FontSource.User;
            Guard(s, path);
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        public void SetValue(FontSource s, string name, string data)
        {
            Guard(s, null);
            if (s == FontSource.System) throw new InvalidOperationException("Hallow Fonts only installs per user.");
            using (var k = Registry.CurrentUser.CreateSubKey(FontKeys.Sub)) k.SetValue(name, data, RegistryValueKind.String);
        }
        public void DeleteValue(FontSource s, string name)
        {
            Guard(s, null);
            var root = s == FontSource.System ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64) : Registry.CurrentUser;
            using (var k = root.OpenSubKey(FontKeys.Sub, true)) if (k != null) k.DeleteValue(name, false);
        }
        public bool AddResource(string path)
        {
            Guard(FontSource.User, path);
            return Native.AddFontResource(path) > 0;
        }
        public bool RemoveResource(string path)
        {
            if (!writes) throw new InvalidOperationException("Font changes are switched off here.");
            return Native.RemoveFontResource(path);
        }
        public void BroadcastFontChange()
        {
            if (!writes) throw new InvalidOperationException("Font changes are switched off here.");
            IntPtr res; Native.SendMessageTimeout(new IntPtr(0xFFFF), 0x001D /*WM_FONTCHANGE*/, IntPtr.Zero, IntPtr.Zero, 0x0002 /*ABORTIFHUNG*/, 3000, out res);
        }
        public bool LoadForSession(string path)
        {
            if (!writes) throw new InvalidOperationException("Font changes are switched off here (test mode, snapshots or read-only).");
            if (!OpenType.IsFontExt(path) || !File.Exists(path)) throw new InvalidOperationException("Not a font file.");
            return Native.AddFontResourceEx(path, 0, IntPtr.Zero) > 0;   // not FR_PRIVATE: every app in this session sees it
        }
        public bool UnloadForSession(string path)
        {
            if (!writes) throw new InvalidOperationException("Font changes are switched off here.");
            bool any = false;
            for (int i = 0; i < 16 && Native.RemoveFontResourceEx(path, 0, IntPtr.Zero); i++) any = true;   // loaded twice = removed twice
            return any;
        }
        public bool IsElevated
        {
            get { try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } catch { return false; } }
        }
    }

    // ================================================================ the fake store (tests, --snap)
    // <root>\Windows\Fonts, <root>\LocalAppData\Microsoft\Windows\Fonts, <root>\fake-registry.json, <root>\fake-store.log.
    // A different system folder can be given for --snap (Windows' own, READ ONLY: the fake store never writes outside <root>).
    public class FakeFontStore : IFontStore
    {
        public readonly string Root, SystemDir, UserDir, RegFile, LogFile;
        public bool ListFolders = true;              // --snap: only what the fake registry lists
        public bool Elevated;                        // what the admin step would be
        public readonly List<string> Log = new List<string>();
        public Dictionary<string, Dictionary<string, string>> Reg;
        public Dictionary<string, DateTime> AddedOverride = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public FakeFontStore(string root, string systemDir)
        {
            Root = Path.GetFullPath(root);
            SystemDir = systemDir ?? Path.Combine(Root, "Windows", "Fonts");
            UserDir = Path.Combine(Root, "LocalAppData", "Microsoft", "Windows", "Fonts");
            RegFile = Path.Combine(Root, "fake-registry.json"); LogFile = Path.Combine(Root, "fake-store.log");
            Directory.CreateDirectory(Root);
            if (Inside(SystemDir)) Directory.CreateDirectory(SystemDir);
            Directory.CreateDirectory(UserDir);
            LoadReg();
        }
        public FakeFontStore(string root) : this(root, null) { }
        bool Inside(string p) { try { return Path.GetFullPath(p).StartsWith(Root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); } catch { return false; } }
        void Check(string p) { if (!Inside(p)) throw new InvalidOperationException("Fake store refused a path outside its test folder."); }

        public void LoadReg()
        {
            Reg = null;
            try { if (File.Exists(RegFile)) Reg = new JavaScriptSerializer().Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(RegFile)); } catch { }
            if (Reg == null) Reg = new Dictionary<string, Dictionary<string, string>>();
            foreach (var h in new[] { "HKLM", "HKCU" }) if (!Reg.ContainsKey(h)) Reg[h] = new Dictionary<string, string>();
        }
        public void SaveReg() { File.WriteAllText(RegFile, new JavaScriptSerializer().Serialize(Reg), new UTF8Encoding(false)); }
        void Note(string s) { Log.Add(s); try { File.AppendAllText(LogFile, s + Environment.NewLine); } catch { } }

        public bool IsFake { get { return true; } }
        public string FontsDir(FontSource s) { return s == FontSource.System ? SystemDir : UserDir; }
        public Dictionary<string, string> ReadRegistry(FontSource s) { return new Dictionary<string, string>(Reg[FontKeys.Hive(s)], StringComparer.OrdinalIgnoreCase); }
        public List<string> ListDir(FontSource s)
        {
            if (!ListFolders) return new List<string>();
            var d = FontsDir(s); if (!Directory.Exists(d)) return new List<string>();
            return Directory.GetFiles(d).Where(f => OpenType.IsFontExt(f) || f.EndsWith(".fon", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }
        public bool Exists(string path) { return File.Exists(path); }
        public DateTime Added(string path) { DateTime t; if (AddedOverride.TryGetValue(path, out t)) return t; try { return File.GetCreationTime(path); } catch { return DateTime.MinValue; } }
        public long Size(string path) { try { return new FileInfo(path).Length; } catch { return 0; } }
        public List<FaceInfo> ReadFaces(string path) { return OpenType.Read(path); }

        public void CopyIn(string from, string to)
        {
            Check(to); if (!FontKeys.Inside(to, UserDir)) throw new InvalidOperationException("Installs only go to the per-user folder.");
            if (Woff.IsWoff(from)) Woff.Unpack(from, to);   // 1.2: the .ttf / .otf inside the WOFF
            else File.Copy(from, to, false);
            File.SetAttributes(to, FileAttributes.Normal);
            Note((Woff.IsWoff(from) ? "unpack " : "copy ") + Path.GetFileName(from) + " -> " + Rel(to));
        }
        public void DeleteFile(string path)
        {
            Check(path);
            bool sys = FontKeys.Inside(path, SystemDir);
            if (sys && !Elevated) throw new InvalidOperationException("System fonts need the admin step.");
            if (!sys && !FontKeys.Inside(path, UserDir)) throw new InvalidOperationException("Not a font folder.");
            File.SetAttributes(path, FileAttributes.Normal); File.Delete(path);
            Note("delete " + Rel(path));
        }
        public void SetValue(FontSource s, string name, string data)
        {
            if (s == FontSource.System) throw new InvalidOperationException("Hallow Fonts only installs per user.");
            Reg[FontKeys.Hive(s)][name] = data; SaveReg(); Note("set " + FontKeys.Hive(s) + " " + name);
        }
        public void DeleteValue(FontSource s, string name)
        {
            if (s == FontSource.System && !Elevated) throw new InvalidOperationException("System fonts need the admin step.");
            Reg[FontKeys.Hive(s)].Remove(name); SaveReg(); Note("unset " + FontKeys.Hive(s) + " " + name);
        }
        public bool AddResource(string path) { Note("AddFontResource " + Rel(path)); return true; }
        public bool RemoveResource(string path) { Note("RemoveFontResource " + Rel(path)); return true; }
        public void BroadcastFontChange() { Note("WM_FONTCHANGE"); }
        public bool IsElevated { get { return Elevated; } }
        public readonly HashSet<string> SessionLoaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // 1.4: what "this session" has loaded
        public bool FailLoad;                                                                                 // tests: Windows refuses
        public bool LoadForSession(string path)
        {
            if (!OpenType.IsFontExt(path) || !File.Exists(path)) throw new InvalidOperationException("Not a font file.");
            if (FailLoad) return false;
            SessionLoaded.Add(Path.GetFullPath(path)); Note("AddFontResourceEx (this session) " + Rel(path)); return true;
        }
        public bool UnloadForSession(string path) { Note("RemoveFontResourceEx " + Rel(path)); return SessionLoaded.Remove(Path.GetFullPath(path)); }
        string Rel(string p) { return Inside(p) ? p.Substring(Root.Length).TrimStart('\\') : Path.GetFileName(p); }
    }

    public static partial class Native
    {
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern int AddFontResource(string file);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern bool RemoveFontResource(string file);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern int AddFontResourceEx(string file, uint flags, IntPtr reserved);       // 1.4
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern bool RemoveFontResourceEx(string file, uint flags, IntPtr reserved);
        [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam, int flags, int timeout, out IntPtr result);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    }
}
