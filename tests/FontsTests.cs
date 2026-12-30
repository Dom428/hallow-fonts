// Hallow Fonts tests. Strict rules: NO real font is installed or removed, NO real Fonts registry key is written, NO WM_FONTCHANGE
// is sent. HALLOW_FONTS_TESTDIR = %TEMP%\HallowFontsTest<pid>; every font operation goes through a FakeFontStore inside it (folders +
// a JSON registry + a log in place of AddFontResource / WM_FONTCHANGE). The only thing read from the real PC is a handful of font
// files from C:\Windows\Fonts, COPIED into the test folder (read only) as inputs. The test folder is removed file by file at the end.
//   tests\FontsTests.exe
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace HallowFonts.Tests
{
    public static partial class Run
    {
        static int pass, fail;
        static void Ok(bool c, string name) { if (c) { pass++; Console.WriteLine("ok   " + name); } else { fail++; Console.WriteLine("FAIL " + name); } }
        static string Dir, Inputs, WinFonts;

        [STAThread]
        public static int Main(string[] args)
        {
            Dir = Path.Combine(Path.GetTempPath(), "HallowFontsTest" + Process.GetCurrentProcess().Id);
            Environment.SetEnvironmentVariable("HALLOW_FONTS_TESTDIR", Dir);
            Environment.SetEnvironmentVariable("HALLOW_SYSTEM_LIGHT", "0");
            Directory.CreateDirectory(Dir);
            WinFonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts");
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Program.LoadTheme(app);
            try
            {
                Ok(Paths.TestMode && Paths.Dir == Dir && FontKeys.Inside(Paths.FakeStore, Dir), "test mode is on (data and the fake store in the temp folder)");
                Inputs = Path.Combine(Dir, "inputs"); Directory.CreateDirectory(Inputs);
                foreach (var f in new[] { "arial.ttf", "arialbd.ttf", "ariali.ttf", "georgia.ttf", "georgiab.ttf", "consola.ttf", "cambria.ttc", "bahnschrift.ttf", "segoesc.ttf",
                    "Gabriola.ttf", "impact.ttf", "webdings.ttf", "times.ttf", "lucon.ttf", "comic.ttf", "Inkfree.ttf", "pala.ttf" })
                {
                    var src = Path.Combine(WinFonts, f); var dst = Path.Combine(Inputs, f);
                    if (File.Exists(src)) { File.Copy(src, dst); File.SetAttributes(dst, FileAttributes.ReadOnly); }   // a READ of Windows' folder; the copy is read only
                }
                Ok(File.Exists(In("arial.ttf")) && File.Exists(In("cambria.ttc")) && File.Exists(In("bahnschrift.ttf")), "test fonts copied from C:\\Windows\\Fonts into the temp folder (read only)");
                Safety();
                Reader();
                Versions();
                Grouping();
                Classification();
                Scripts();
                Metadata();
                CatalogOnFakeStore();
                InstallPlans();
                InstallRun();
                UninstallPlans();
                AdminStep();
                DuplicatesAndKeepNewest();
                Collections();
                Export();
                UiAndFilters();
                PipeAndStatus();
                Tests12.All(Ok, Inputs, NewStore);   // tests\FontsTests12.cs (1.2: variable axes, character search, WOFF, update text)
                Tests13.All(Ok, Inputs, NewStore);   // tests\FontsTests13.cs (1.3: Preview - fonts that aren't installed - and the specimen PDF)
                Tests14.All(Ok, Inputs, NewStore);   // tests\FontsTests14.cs (1.4: activation sets, history + Undo, waterfall, categories, compare)
                Tests15.All(Ok, Inputs, NewStore);   // tests\FontsTests15.cs (1.5: Unicode blocks, identical files, the same PostScript name)
                Tests16.All(Ok, Inputs, NewStore);   // tests\FontsTests16.cs (1.6: OpenType features, glyph names, licence summary, code pages)
                Tests17.All(Ok, Inputs, NewStore);   // tests\FontsTests17.cs (1.7: the icon bar, "Copy the code")
                CloseQuits();   // tests\QuitTests.cs (1.2.1: closing the window no longer crashes) - last: quitting stops the app's pipe
            }
            catch (Exception e) { fail++; Console.WriteLine("FAIL exception: " + e); }
            Family.Stopping = true;
            Cleanup();
            Console.WriteLine();
            Console.WriteLine(pass + " passed, " + fail + " failed");
            return fail == 0 ? 0 : 1;
        }
        static string In(string f) { return Path.Combine(Inputs, f); }

        static void Cleanup()   // waits a moment first: a status.json write started on a background thread can still be finishing
        {
            System.Threading.Thread.Sleep(600);
            CleanupNow();
        }
        static void CleanupNow()
        {
            try
            {
                var root = Path.GetFullPath(Dir);
                if (!Path.GetFileName(root).StartsWith("HallowFontsTest") || !root.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)) return;
                foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
                foreach (var d in Directory.GetDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) try { Directory.Delete(d, false); } catch { }
                Directory.Delete(root, false);
            }
            catch { }
        }
        static bool Pump(Func<bool> until, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (!until() && sw.ElapsedMilliseconds < ms)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(5);
            }
            return until();
        }
        static bool Throws(Action a) { try { a(); return false; } catch { return true; } }

        // a fresh fake store: <dir>\<name>\Windows\Fonts + LocalAppData\...\Fonts + fake-registry.json
        static FakeFontStore NewStore(string name) { return new FakeFontStore(Path.Combine(Dir, name)); }
        static void PutSystem(FakeFontStore st, string file, string asName)
        {
            var dst = Path.Combine(st.SystemDir, asName ?? file); File.Copy(In(file), dst, true); File.SetAttributes(dst, FileAttributes.Normal);
            st.Reg["HKLM"][Planner.RegName(OpenType.Read(dst), dst)] = Path.GetFileName(dst); st.SaveReg();
        }
        static void PutUser(FakeFontStore st, string srcPath, string asName)
        {
            var dst = Path.Combine(st.UserDir, asName ?? Path.GetFileName(srcPath)); File.Copy(srcPath, dst, true); File.SetAttributes(dst, FileAttributes.Normal);
            st.Reg["HKCU"][Planner.RegName(OpenType.Read(dst), dst)] = dst; st.SaveReg();
        }
        // a copy with some name text swapped (same length, UTF-16BE and ASCII) - e.g. an "older" version or a non-Windows family name
        static string Patched(string file, string from, string to, string asName)
        {
            var b = File.ReadAllBytes(In(file));
            Swap(b, Encoding.BigEndianUnicode.GetBytes(from), Encoding.BigEndianUnicode.GetBytes(to));
            Swap(b, Encoding.ASCII.GetBytes(from), Encoding.ASCII.GetBytes(to));
            var dst = Path.Combine(Dir, "patched", asName); Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.WriteAllBytes(dst, b); return dst;
        }
        static void Swap(byte[] b, byte[] from, byte[] to)
        {
            for (int i = 0; i + from.Length <= b.Length; i++)
            {
                bool m = true; for (int k = 0; k < from.Length && m; k++) m = b[i + k] == from[k];
                if (m) { Array.Copy(to, 0, b, i, to.Length); i += from.Length - 1; }
            }
        }

        // ================================================================ safety
        static void Safety()
        {
            var st = Program.MakeStore();
            Ok(st is FakeFontStore && FontKeys.Inside(((FakeFontStore)st).UserDir, Dir) == false && ((FakeFontStore)st).UserDir.StartsWith(Dir, StringComparison.OrdinalIgnoreCase), "test mode: the app's store is the FAKE store inside the test folder");
            var real = new RealFontStore(true);
            Ok(!real.WritesAllowed, "the real store refuses every write in test mode");
            Ok(Throws(() => real.CopyIn(In("arial.ttf"), Path.Combine(Dir, "x.ttf"))) && !File.Exists(Path.Combine(Dir, "x.ttf")), "real store: CopyIn throws before doing anything");
            Ok(new RealFontStore(true).FontsDir(FontSource.System).EndsWith("\\Fonts", StringComparison.OrdinalIgnoreCase) && new RealFontStore(true).FontsDir(FontSource.User).EndsWith(@"Microsoft\Windows\Fonts", StringComparison.OrdinalIgnoreCase), "real store: Windows\\Fonts and %LOCALAPPDATA%\\Microsoft\\Windows\\Fonts");
            var fk = NewStore("safety");
            Ok(Throws(() => fk.CopyIn(In("arial.ttf"), Path.Combine(Path.GetTempPath(), "outside.ttf"))), "fake store refuses a path outside its folder");
            Ok(Throws(() => fk.SetValue(FontSource.System, "X (TrueType)", "x.ttf")), "nobody writes HKLM: installs are per user only");
            var sys = Path.Combine(fk.SystemDir, "sys.ttf"); File.Copy(In("arial.ttf"), sys); File.SetAttributes(sys, FileAttributes.Normal);
            Ok(Throws(() => fk.DeleteFile(sys)) && File.Exists(sys), "system files can't be deleted without the admin step");
            Ok(new ElevatedLauncher().Run(new List<PlanStep>()).Started == false, "the real admin launcher never starts in test mode");
        }

        // ================================================================ the OpenType reader (real font files, copied)
        static void Reader()
        {
            var a = OpenType.Read(In("arial.ttf"));
            Ok(a.Count == 1 && a[0].Name(1) == "Arial" && a[0].Name(2) == "Regular" && a[0].Weight == 400 && !a[0].Cff, "arial.ttf: one face, Arial Regular, weight 400, TrueType outlines");
            Ok(a[0].Glyphs > 1000 && a[0].Panose[0] == 2 && a[0].HasOs2, "arial.ttf: glyph count, PANOSE family kind 2 (Latin text)");
            var b = OpenType.Read(In("arialbd.ttf"))[0]; var i = OpenType.Read(In("ariali.ttf"))[0];
            Ok(b.Weight == 700 && b.Name(2) == "Bold" && (i.FsSelection & 1) == 1, "arialbd.ttf weight 700 'Bold', ariali.ttf italic bit");
            var c = OpenType.Read(In("cambria.ttc"));
            Ok(c.Count == 2 && c[0].Index == 0 && c[1].Index == 1 && c.Any(x => x.Name(1) == "Cambria Math"), "cambria.ttc: a collection with 2 faces (Cambria, Cambria Math)");
            var v = OpenType.Read(In("bahnschrift.ttf"))[0];
            Ok(v.Variable && v.Axes.Any(x => x.Tag == "wght" && x.Min < x.Max) && v.Instances > 0, "bahnschrift.ttf: variable (fvar), wght axis, named instances");
            Ok(OpenType.Read(In("consola.ttf"))[0].FixedPitch && !a[0].FixedPitch, "consola.ttf: fixed pitch (post table); Arial isn't");
            var chars = OpenType.Characters(In("arial.ttf"), 0);
            Ok(chars.Contains('A') && chars.Contains(0x20AC) && chars.Contains(0x0416) && !chars.Contains(0xFFFF) && chars.Count > 500, "cmap: Arial has A, the euro sign, Cyrillic Zhe");
            var cm = OpenType.Characters(In("cambria.ttc"), 1);
            Ok(cm.Contains(0x222B) && cm.Count > 0, "cmap of the 2nd face in a collection (Cambria Math has the integral sign)");
            var junk = Path.Combine(Dir, "junk.ttf"); File.WriteAllText(junk, "not a font at all, just text");
            Ok(Throws(() => OpenType.Read(junk)), "a text file named .ttf is refused");
            var cut = Path.Combine(Dir, "cut.ttf"); var bytes = File.ReadAllBytes(In("arial.ttf")); File.WriteAllBytes(cut, bytes.Take(300).ToArray());
            bool ok; try { OpenType.Read(cut); ok = true; } catch (InvalidDataException) { ok = true; } catch { ok = false; }
            Ok(ok, "a truncated font either reads partly or throws InvalidDataException (never crashes)");
            Ok(OpenType.IsFontExt("a.TTF") && OpenType.IsFontExt("b.otf") && OpenType.IsFontExt("c.ttc") && !OpenType.IsFontExt("d.fon") && !OpenType.IsFontExt("e.txt"), "font extensions: .ttf .otf .ttc (.otc), not .fon / .txt");
            Ok(Planner.RegName(a, In("arial.ttf")) == "Arial (TrueType)" && Planner.RegName(c, In("cambria.ttc")) == "Cambria & Cambria Math (TrueType)", "registry names: \"Arial (TrueType)\", \"Cambria & Cambria Math (TrueType)\"");
        }
        static void Versions()
        {
            Ok(Catalog.ParseVersion("Version 7.00", 0) == 7.0 && Catalog.ParseVersion("Version 1.300;PS 1.0;hotconv", 0) == 1.3 && Catalog.ParseVersion(null, 2.5) == 2.5 && Catalog.ParseVersion("6.96", 0) == 6.96, "versions: 'Version 7.00', 'Version 1.300;PS...', head revision fallback");
            var f = new FontFace { VersionText = "Version 2.07;210929233650", Version = 2.07 };
            Ok(Fmt.Version(f) == "Version 2.07", "version text shown without the build stamp");
        }

        // ================================================================ families and styles
        static FontFace Face(string fam16, string sub17, string fam1, string sub2, int weight, bool italic)
        {
            var fi = new FaceInfo { Weight = weight, HasOs2 = true, FsSelection = italic ? 1 : 0 };
            if (fam16 != null) fi.Names[16] = fam16; if (sub17 != null) fi.Names[17] = sub17; fi.Names[1] = fam1; fi.Names[2] = sub2;
            return Catalog.FromInfo(fi, @"C:\x\" + fam1 + sub2 + ".ttf");
        }
        static void Grouping()
        {
            var faces = new[] { "arial.ttf", "arialbd.ttf", "ariali.ttf", "georgia.ttf", "georgiab.ttf", "cambria.ttc" }.SelectMany(f => OpenType.Read(In(f)).Select(x => Catalog.FromInfo(x, In(f)))).ToList();
            var g = Catalog.Group(faces);
            var arial = g.First(x => x.Name == "Arial");
            Ok(g.Select(x => x.Name).SequenceEqual(new[] { "Arial", "Cambria", "Cambria Math", "Georgia" }), "grouped into families, sorted by name: Arial, Cambria, Cambria Math, Georgia");
            Ok(arial.Faces.Select(x => x.Style).SequenceEqual(new[] { "Regular", "Italic", "Bold" }) && arial.Main.Style == "Regular" && arial.Bold.Style == "Bold" && arial.ItalicFace.Style == "Italic", "styles ordered by weight then upright before italic; Main / Bold / Italic picked");
            var syn = new[] { Face("Segoe UI", "Semibold", "Segoe UI Semibold", "Regular", 600, false), Face(null, null, "Segoe UI", "Regular", 400, false), Face(null, null, "Segoe UI", "Bold Italic", 700, true), Face("Segoe UI", "Light", "Segoe UI Light", "Regular", 300, false) };
            var sg = Catalog.Group(syn);
            Ok(sg.Count == 1 && sg[0].Faces.Select(x => x.Style).SequenceEqual(new[] { "Light", "Regular", "Semibold", "Bold Italic" }), "typographic family (name 16/17) groups 'Segoe UI Semibold' / 'Segoe UI Light' under Segoe UI");
            Ok(sg[0].StyleCount == 4 && Catalog.Norm(" Segoe-UI  ") == "segoe ui", "style count; names compared without case / dashes / extra spaces");
        }

        // ================================================================ classification
        static FontFace P(string fam, byte kind, byte serif, byte prop, int cls, bool fixedPitch)
        {
            var f = new FontFace { Family = fam, LegacyFamily = fam, FixedPitch = fixedPitch, FamilyClass = cls << 8 };
            f.Panose[0] = kind; f.Panose[1] = serif; f.Panose[3] = prop; return f;
        }
        static void Classification()
        {
            Func<string, FontClass> real = f => Catalog.FromInfo(OpenType.Read(In(f))[0], In(f)).Class;
            Ok(real("georgia.ttf") == FontClass.Serif && real("times.ttf") == FontClass.Serif && real("pala.ttf") == FontClass.Serif, "real files: Georgia, Times New Roman, Palatino = serif");
            Ok(real("arial.ttf") == FontClass.Sans && real("bahnschrift.ttf") == FontClass.Sans, "real files: Arial, Bahnschrift = sans serif");
            Ok(real("consola.ttf") == FontClass.Mono && real("lucon.ttf") == FontClass.Mono, "real files: Consolas, Lucida Console = monospaced");
            Ok(real("segoesc.ttf") == FontClass.Script && real("Gabriola.ttf") == FontClass.Script && real("Inkfree.ttf") == FontClass.Script, "real files: Segoe Script, Gabriola, Ink Free = script");
            Ok(real("impact.ttf") == FontClass.Display, "real files: Impact = display");
            Ok(real("webdings.ttf") == FontClass.Symbol, "real files: Webdings = symbols");
            Ok(Catalog.Classify(P("Zork", 2, 11, 3, 0, false)) == FontClass.Sans && Catalog.Classify(P("Zork", 2, 2, 3, 0, false)) == FontClass.Serif && Catalog.Classify(P("Zork", 2, 15, 3, 0, false)) == FontClass.Sans, "PANOSE serif style: 11 = sans, 2 = serif (cove), 15 = rounded sans");
            Ok(Catalog.Classify(P("Zork", 3, 0, 0, 0, false)) == FontClass.Script && Catalog.Classify(P("Zork", 4, 0, 0, 0, false)) == FontClass.Display && Catalog.Classify(P("Zork", 5, 0, 0, 0, false)) == FontClass.Symbol, "PANOSE family kind: 3 = script, 4 = display, 5 = symbol");
            Ok(Catalog.Classify(P("Zork", 2, 11, 9, 0, false)) == FontClass.Mono && Catalog.Classify(P("Zork", 0, 0, 0, 0, true)) == FontClass.Mono, "monospaced from PANOSE proportion 9 or post.isFixedPitch");
            Ok(Catalog.Classify(P("Zork", 0, 0, 0, 8, false)) == FontClass.Sans && Catalog.Classify(P("Zork", 0, 0, 0, 1, false)) == FontClass.Serif && Catalog.Classify(P("Zork", 0, 0, 0, 10, false)) == FontClass.Script && Catalog.Classify(P("Zork", 0, 0, 0, 0, false)) == FontClass.Other, "OS/2 family class: 8 sans, 1 serif, 10 script; nothing known = other");
            Ok(Catalog.Classify(P("Fira Code", 0, 0, 0, 0, false)) == FontClass.Mono && Catalog.Classify(P("Great Vibes Script", 0, 0, 0, 0, false)) == FontClass.Script && Catalog.Classify(P("Noto Serif", 2, 11, 0, 0, false)) == FontClass.Serif && Catalog.Classify(P("Open Sans", 2, 2, 0, 0, false)) == FontClass.Sans, "name heuristics: 'Code' mono, 'Script' script, 'Serif' / 'Sans' beat PANOSE");
            Ok(Catalog.Classify(P("Material Icons", 2, 11, 0, 0, false)) == FontClass.Symbol, "icon fonts are symbols");
        }
        static void Scripts()
        {
            var latin = Enumerable.Range(0x41, 26).Concat(Enumerable.Range(0x61, 26)).ToList();
            Ok(Catalog.Scripts(latin).SequenceEqual(new[] { "Latin" }), "scripts: A-Z a-z = Latin");
            var mix = latin.Concat(Enumerable.Range(0x0391, 60)).Concat(Enumerable.Range(0x05D0, 27)).OrderBy(x => x).ToList();
            Ok(Catalog.Scripts(mix).SequenceEqual(new[] { "Latin", "Greek", "Hebrew" }), "scripts: Latin + Greek + Hebrew");
            Ok(Catalog.Scripts(new List<int> { 0x41, 0x42 }).Count == 0 && Catalog.Scripts(null).Count == 0, "scripts: a few letters aren't a script");
            var arial = Catalog.Scripts(OpenType.Characters(In("arial.ttf"), 0));
            Ok(arial.Contains("Latin") && arial.Contains("Greek") && arial.Contains("Cyrillic") && arial.Contains("Hebrew") && arial.Contains("Arabic"), "scripts of the real Arial: Latin, Greek, Cyrillic, Hebrew, Arabic");
        }
        static void Metadata()
        {
            var g = Catalog.FromInfo(OpenType.Read(In("georgia.ttf"))[0], In("georgia.ttf"));
            Ok(!string.IsNullOrEmpty(g.Designer) && !string.IsNullOrEmpty(g.Manufacturer) && !string.IsNullOrEmpty(g.Copyright), "metadata from the name table: designer, manufacturer, copyright");
            Ok((g.VersionText ?? "").StartsWith("Version") && g.Version > 1 && !string.IsNullOrEmpty(g.License), "metadata: version text + number, licence");
            Ok(g.FullName == "Georgia" && g.PostScript == "Georgia" && !string.IsNullOrEmpty(g.Vendor), "metadata: full name, PostScript name, vendor ID");
            Ok(Catalog.Embedding(0).StartsWith("Installable") && Catalog.Embedding(2).StartsWith("Restricted") && Catalog.Embedding(4).StartsWith("Preview") && Catalog.Embedding(8).StartsWith("Editable") && Catalog.Embedding(0x108).Contains("no subsetting"), "embedding flags (fsType): installable / restricted / preview & print / editable / no subsetting");
            Ok(Catalog.Embedding(g.FsType).Length > 0 && g.Format == "TrueType", "embedding + format of a real font");
            var c = Catalog.FromInfo(OpenType.Read(In("cambria.ttc"))[1], In("cambria.ttc"));
            Ok(c.Index == 1 && c.Family == "Cambria Math", "a face inside a collection keeps its index");
        }

        // ================================================================ the catalogue through a fake store
        static FakeFontStore world;
        static void CatalogOnFakeStore()
        {
            world = NewStore("world");
            foreach (var f in new[] { "arial.ttf", "arialbd.ttf", "georgia.ttf", "consola.ttf", "cambria.ttc", "webdings.ttf", "impact.ttf" }) PutSystem(world, f, null);
            var t = Path.Combine(world.SystemDir, "times.ttf"); File.Copy(In("times.ttf"), t); File.SetAttributes(t, FileAttributes.Normal);   // in the folder, not registered
            world.Reg["HKLM"]["Gone Sans (TrueType)"] = "gone.ttf";                                                                        // registered, file missing
            File.WriteAllText(Path.Combine(world.SystemDir, "vgasys.fon"), "MZ legacy"); world.Reg["HKLM"]["Fixedsys 8,10 (VGA res)"] = "vgasys.fon";
            PutUser(world, In("Gabriola.ttf"), null);
            var bn = Path.Combine(world.UserDir, "bahnschrift.ttf"); File.Copy(In("bahnschrift.ttf"), bn); File.SetAttributes(bn, FileAttributes.Normal);   // per-user, unregistered
            world.SaveReg();
            var r = Catalog.Load(world);
            Ok(r.Files == 11 && r.SystemFiles == 9 && r.UserFiles == 2 && r.BitmapFiles == 1 && r.Missing == 1, "files: 9 system (1 unregistered, 1 bitmap), 2 per-user, 1 registered-but-missing");
            var fams = r.Families.Select(g => g.Name).ToList();
            Ok(new[] { "Arial", "Georgia", "Consolas", "Cambria", "Cambria Math", "Webdings", "Impact", "Times New Roman", "Gabriola", "Bahnschrift", "Fixedsys" }.All(fams.Contains), "every font listed as a family (bitmap: name from the registry)");
            var gab = r.Faces.First(f => f.Family == "Gabriola"); var times = r.Faces.First(f => f.Family == "Times New Roman"); var bah = r.Faces.First(f => f.Family == "Bahnschrift");
            Ok(gab.Source == FontSource.User && gab.Registered && gab.RegName == "Gabriola (TrueType)" && times.Source == FontSource.System && !times.Registered && bah.Source == FontSource.User && !bah.Registered, "per-user vs system, registered vs not");
            Ok(r.Families.First(g => g.Name == "Arial").Faces.Count == 2 && r.Faces.Count(f => f.File.EndsWith("cambria.ttc")) == 2, "Arial: 2 styles; the collection gives 2 faces");
            Ok(r.Faces.First(f => f.Family == "Fixedsys").Bitmap && Protected.IsCore(r.Faces.First(f => f.Family == "Fixedsys")), "a .fon is listed as a bitmap font (and is Windows' own)");
            // a per-user key pointing INTO Windows' folder is still a system file
            var st2 = NewStore("sourcecheck"); PutSystem(st2, "arial.ttf", null); st2.Reg["HKCU"]["Arial (TrueType)"] = Path.Combine(st2.SystemDir, "arial.ttf"); st2.SaveReg();
            var r2 = Catalog.Load(st2);
            Ok(r2.Files == 1 && r2.Faces[0].Source == FontSource.System, "a file listed under both keys counts once; where it lives decides system / per-user");
        }

        // ================================================================ install plans (per user, no admin)
        static void InstallPlans()
        {
            var cat = Catalog.Load(world);
            var notFont = Path.Combine(Dir, "readme.txt"); File.WriteAllText(notFont, "x");
            var junk = Path.Combine(Dir, "junk.ttf");
            var dupe = Path.Combine(Dir, "dupe"); Directory.CreateDirectory(dupe); var seg2 = Path.Combine(dupe, "segoesc-copy.ttf"); File.Copy(In("segoesc.ttf"), seg2);
            var plan = Planner.Install(world, cat, new[] { In("segoesc.ttf"), In("georgia.ttf"), notFont, junk, seg2 });
            var st = plan.Files.ToDictionary(v => Path.GetFileName(v.Source), v => v.Status);
            Ok(st["segoesc.ttf"] == "new" && st["georgia.ttf"] == "installed" && st["readme.txt"] == "notfont" && st["junk.ttf"] == "notfont" && st["segoesc-copy.ttf"] == "duplicate", "verdicts: new / already installed (same version) / not a font (extension, content) / same font twice in the list");
            var dest = Path.Combine(world.UserDir, "segoesc.ttf");
            Ok(plan.Steps.Count == 4 && plan.Steps[0].Kind == StepKind.Copy && plan.Steps[0].From == In("segoesc.ttf") && plan.Steps[0].Path == dest, "step 1: copy to %LOCALAPPDATA%\\Microsoft\\Windows\\Fonts\\segoesc.ttf (the fake one)");
            Ok(plan.Steps[1].Kind == StepKind.SetValue && plan.Steps[1].Scope == FontSource.User && plan.Steps[1].Name == "Segoe Script (TrueType)" && plan.Steps[1].Data == dest, "step 2: HKCU ...\\Fonts \"Segoe Script (TrueType)\" = the full path");
            Ok(plan.Steps[2].Kind == StepKind.AddResource && plan.Steps[2].Path == dest && plan.Steps[3].Kind == StepKind.Broadcast, "step 3: AddFontResource; then one WM_FONTCHANGE at the end");
            Ok(!plan.NeedsAdmin && plan.Steps.All(s => s.Scope == FontSource.User), "an install never needs admin and never touches HKLM / Windows\\Fonts");
            // a name that's taken in the per-user folder (a different file)
            File.WriteAllText(Path.Combine(world.UserDir, "lucon.ttf"), "someone else's file");
            var p2 = Planner.Install(world, Catalog.Load(world), new[] { In("lucon.ttf") });
            Ok(p2.Files[0].Dest == Path.Combine(world.UserDir, "lucon_2.ttf") && p2.Steps[1].Data == p2.Files[0].Dest, "a taken file name gets _2 (the other file isn't overwritten)");
            File.Delete(Path.Combine(world.UserDir, "lucon.ttf"));
            var p3 = Planner.Install(world, cat, new string[0]);
            Ok(p3.Empty && p3.Steps.Count == 0, "nothing to install = no steps (not even WM_FONTCHANGE)");
        }
        static void InstallRun()
        {
            var c = new Controller(world, new FontsSettings(), false) { Headless = true };
            c.LoadNow();
            var before = File.Exists(world.LogFile) ? File.ReadAllLines(world.LogFile).Length : 0;
            var plan = c.PlanInstall(new[] { In("segoesc.ttf"), In("comic.ttf") });
            var problem = c.RunNow(plan, false);
            var log = File.ReadAllLines(world.LogFile).Skip(before).ToList();
            Ok(problem == null && File.Exists(Path.Combine(world.UserDir, "segoesc.ttf")) && File.Exists(Path.Combine(world.UserDir, "comic.ttf")), "installed: both files copied into the (fake) per-user folder");
            world.LoadReg();
            Ok(world.Reg["HKCU"].ContainsKey("Segoe Script (TrueType)") && world.Reg["HKCU"]["Comic Sans MS (TrueType)"] == Path.Combine(world.UserDir, "comic.ttf"), "registered in the fake HKCU Fonts key with full paths");
            Ok(log.Count(l => l.StartsWith("AddFontResource")) == 2 && log.Count(l => l == "WM_FONTCHANGE") == 1 && log.Last() == "WM_FONTCHANGE", "AddFontResource for each, then exactly one WM_FONTCHANGE (fake log)");
            Ok(c.Cat.Faces.Any(f => f.Family == "Segoe Script" && f.Source == FontSource.User) && c.Installs == 2, "after the reload: Segoe Script is a per-user font; status counts 2 installs");
            Ok((File.GetAttributes(Path.Combine(world.UserDir, "segoesc.ttf")) & FileAttributes.ReadOnly) == 0, "the installed copy isn't read only (the input was)");
            // an update: an older per-user copy is replaced
            var old = Patched("Gabriola.ttf", "Version 5", "Version 1", "Gabriola.ttf");
            var upd = NewStore("update"); PutUser(upd, old, null);
            var cat = Catalog.Load(upd);
            Ok(cat.Faces[0].Version < 2, "a patched copy reads as an older version");
            var up = Planner.Install(upd, cat, new[] { In("Gabriola.ttf") });
            Ok(up.Files[0].Status == "update" && up.Steps.Select(s => s.Kind).SequenceEqual(new[] { StepKind.RemoveResource, StepKind.DeleteValue, StepKind.DeleteFile, StepKind.Copy, StepKind.SetValue, StepKind.AddResource, StepKind.Broadcast }), "update: unload + unregister + remove the older copy, then install the new one");
            Ok(PlanRunner.Run(up, upd, false, null) == null && Catalog.Load(upd).Faces.Single().Version > 5, "after the update only the new version is installed");
        }

        // ================================================================ uninstall plans
        static void UninstallPlans()
        {
            var cat = Catalog.Load(world);
            var gab = cat.Families.First(g => g.Name == "Gabriola");
            var p = Planner.Uninstall(world, cat, gab.Faces, null);
            Ok(p.Steps.Select(s => s.Kind).SequenceEqual(new[] { StepKind.RemoveResource, StepKind.DeleteValue, StepKind.DeleteFile, StepKind.Broadcast }) && !p.NeedsAdmin, "per-user uninstall: RemoveFontResource, delete the HKCU value, the file to the bin, WM_FONTCHANGE - no admin");
            Ok(p.Steps[1].Name == "Gabriola (TrueType)" && p.Steps[1].Scope == FontSource.User && p.Steps[2].Path == Path.Combine(world.UserDir, "Gabriola.ttf"), "the right value name and path");
            var arial = cat.Families.First(g => g.Name == "Arial");
            var pa = Planner.Uninstall(world, cat, arial.Faces, null);
            Ok(pa.Empty && pa.Refused.Count == 2 && pa.Refused[0].Contains("Windows' own"), "Windows' core fonts (Arial) are refused - no steps at all");
            foreach (var fam in new[] { "Georgia", "Consolas", "Cambria", "Webdings", "Impact", "Fixedsys" })
                if (Planner.Uninstall(world, cat, cat.Families.First(g => g.Name == fam).Faces, null).Steps.Count > 0) { Ok(false, fam + " should be protected"); }
            Ok(true, "Georgia, Consolas, Cambria, Webdings, Impact and bitmap fonts: protected too");
            Ok(Protected.IsCore(new FontFace { Family = "Segoe UI Variable Display", Source = FontSource.System }) && !Protected.IsCore(new FontFace { Family = "Segoe UI", Source = FontSource.User }) && !Protected.IsCore(new FontFace { Family = "Fira Code", Source = FontSource.System }), "protection: any Segoe system font; never a per-user copy; not other system fonts");
            // a per-user registration pointing elsewhere: unregistered, the file stays
            var ext = Path.Combine(Dir, "elsewhere"); Directory.CreateDirectory(ext); var ef = Path.Combine(ext, "pala.ttf"); File.Copy(In("pala.ttf"), ef); File.SetAttributes(ef, FileAttributes.Normal);
            var st = NewStore("elsewhere-store"); st.Reg["HKCU"]["Palatino Linotype (TrueType)"] = ef; st.SaveReg();
            var cat2 = Catalog.Load(st);
            var pe = Planner.Uninstall(st, cat2, cat2.Faces, null);
            Ok(!pe.Steps.Any(s => s.Kind == StepKind.DeleteFile) && pe.Steps.Any(s => s.Kind == StepKind.DeleteValue) && pe.Notes.Count == 1, "a font outside the Fonts folders is only unregistered - its file is left alone");
            // run the per-user one on the fake store
            var c = new Controller(world, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            var before = File.ReadAllLines(world.LogFile).Length;
            var prob = c.RunNow(Planner.Uninstall(world, c.Cat, c.Find("Gabriola").Faces, null), false);
            world.LoadReg();
            Ok(prob == null && !File.Exists(Path.Combine(world.UserDir, "Gabriola.ttf")) && !world.Reg["HKCU"].ContainsKey("Gabriola (TrueType)") && c.Find("Gabriola") == null, "per-user uninstall ran: file and value gone, family gone from the list");
            var log = File.ReadAllLines(world.LogFile).Skip(before).ToList();
            Ok(log.First().StartsWith("RemoveFontResource") && log.Last() == "WM_FONTCHANGE" && c.Uninstalls == 1, "RemoveFontResource first, WM_FONTCHANGE last");
        }

        // ================================================================ the admin step (system fonts)
        static void AdminStep()
        {
            var st = NewStore("admin");
            var omp = Patched("impact.ttf", "Impact", "Ompact", "ompact.ttf");   // a system font that isn't Windows' own
            var dst = Path.Combine(st.SystemDir, "ompact.ttf"); File.Copy(omp, dst); st.Reg["HKLM"][Planner.RegName(OpenType.Read(dst), dst)] = "ompact.ttf";
            PutSystem(st, "arial.ttf", null); st.SaveReg();
            var cat = Catalog.Load(st);
            var fam = cat.Families.First(g => g.Name == "Ompact");
            var plan = Planner.Uninstall(st, cat, fam.Faces, null);
            Ok(plan.NeedsAdmin && plan.Steps.Where(s => s.Kind != StepKind.Broadcast).All(s => s.Scope == FontSource.System) && plan.Steps.Any(s => s.Kind == StepKind.DeleteValue && s.Name == "Ompact (TrueType)"), "system font (not Windows' own): a plan of admin steps (HKLM value, Windows\\Fonts file)");
            var launcher = new TestLauncher(() => new FakeFontStore(st.Root) { Elevated = true });
            var p1 = PlanRunner.Run(plan, st, false, launcher);
            st.LoadReg();
            Ok(p1 != null && File.Exists(dst) && st.Reg["HKLM"].ContainsKey("Ompact (TrueType)") && launcher.Runs == 0, "without the user's click on \"Remove with admin...\" nothing system-wide happens");
            launcher.Cancel = true;
            plan = Planner.Uninstall(st, cat, fam.Faces, null);
            var p2 = PlanRunner.Run(plan, st, true, launcher);
            Ok(p2 != null && p2.Contains("cancelled") && File.Exists(dst), "admin prompt cancelled: nothing removed");
            launcher.Cancel = false;
            plan = Planner.Uninstall(st, cat, fam.Faces, null);
            var p3 = PlanRunner.Run(plan, st, true, launcher);
            st.LoadReg();
            Ok(p3 == null && !File.Exists(dst) && !st.Reg["HKLM"].ContainsKey("Ompact (TrueType)") && launcher.Runs == 2 && plan.Steps.All(s => s.Ok), "confirmed: the helper (as admin, on the fake store) removed the HKLM value and the file");
            Ok(!Directory.Exists(Paths.Plans) || Directory.GetFiles(Paths.Plans).Length == 0, "the plan file and its result are removed after the helper ran");
            // the helper re-checks everything itself
            var arial = Path.Combine(st.SystemDir, "arial.ttf");
            var fakeSt = new FakeFontStore(st.Root) { Elevated = true };
            Ok(AdminHelper.Check(new PlanStep { Kind = StepKind.DeleteFile, Scope = FontSource.System, Path = arial }, fakeSt).Contains("Windows' own"), "helper: refuses Windows' own fonts even if a plan lists them");
            Ok(AdminHelper.Check(new PlanStep { Kind = StepKind.DeleteFile, Scope = FontSource.System, Path = Path.Combine(Dir, "inputs", "x.ttf") }, fakeSt) != null, "helper: refuses a file outside Windows\\Fonts");
            Ok(AdminHelper.Check(new PlanStep { Kind = StepKind.Copy, Scope = FontSource.System, Path = Path.Combine(st.SystemDir, "y.ttf") }, fakeSt) != null && AdminHelper.Check(new PlanStep { Kind = StepKind.DeleteFile, Scope = FontSource.User, Path = Path.Combine(st.SystemDir, "y.ttf") }, fakeSt) != null, "helper: only remove-steps, only system scope");
            string sha; var pf = AdminHelper.WritePlan(new List<PlanStep> { new PlanStep { Kind = StepKind.DeleteFile, Scope = FontSource.System, Path = arial } }, out sha);
            Ok(AdminHelper.Main(pf, "0000", () => fakeSt) == 2 && File.Exists(arial), "helper: a wrong SHA-256 = refused, nothing done");
            Ok(AdminHelper.Main(pf, sha, () => fakeSt) == 0 && File.Exists(arial) && AdminHelper.ReadResult(pf, 1).Steps[0].Ok == false, "helper: a valid list that names a core font runs - and refuses that step");
            var outside = Path.Combine(Dir, "plan.json"); File.WriteAllText(outside, "[]");
            Ok(AdminHelper.Main(outside, AdminHelper.Sha(outside), () => fakeSt) == 2, "helper: a plan file outside its own plans folder = refused");
        }

        // ================================================================ duplicates
        static void DuplicatesAndKeepNewest()
        {
            var st = NewStore("dups");
            PutSystem(st, "georgia.ttf", null);
            PutUser(st, In("georgia.ttf"), "georgia-copy.ttf");                       // same version, per-user copy
            PutUser(st, Patched("Gabriola.ttf", "Version 5", "Version 1", "gab-old.ttf"), null);
            PutUser(st, In("Gabriola.ttf"), "gab-new.ttf");                           // newer version, other file
            PutSystem(st, "arial.ttf", null); PutUser(st, In("arial.ttf"), null);     // a per-user copy of a core font
            PutSystem(st, "cambria.ttc", null);
            var cat = Catalog.Load(st);
            var d = Duplicates.Find(cat.Faces);
            Ok(d.Count == 3 && d.Select(x => x.Family).SequenceEqual(new[] { "Arial", "Gabriola", "Georgia" }), "3 duplicate groups (same family + style in different files); the collection isn't its own duplicate");
            var gab = d.First(x => x.Family == "Gabriola"); var geo = d.First(x => x.Family == "Georgia");
            Ok(Path.GetFileName(gab.Keep.File) == "gab-new.ttf" && gab.Older.Single().Version < 2, "keep-newest: the newer version is kept");
            Ok(geo.Keep.Source == FontSource.System && geo.Older.Single().Source == FontSource.User, "same version: the system copy is kept, the per-user copy is the extra one");
            var plan = Planner.KeepNewest(st, cat, d);
            var files = plan.Steps.Where(s => s.Kind == StepKind.DeleteFile).Select(s => Path.GetFileName(s.Path)).OrderBy(x => x).ToList();
            Ok(files.SequenceEqual(new[] { "arial.ttf", "gab-old.ttf", "georgia-copy.ttf" }) && plan.Steps.Where(s => s.Kind == StepKind.DeleteFile).All(s => s.Scope == FontSource.User) && !plan.NeedsAdmin, "keep-newest plan: removes only the older per-user copies (no admin)");
            var syn = new List<FontFace> { new FontFace { File = "a", Version = 2.0, Source = FontSource.User, Added = new DateTime(2020, 1, 1) }, new FontFace { File = "b", Version = 2.0, Source = FontSource.System, Added = new DateTime(2019, 1, 1) }, new FontFace { File = "c", Version = 3.1, Source = FontSource.User, Added = new DateTime(2018, 1, 1) } };
            Ok(Duplicates.Newest(syn).Select(f => f.File).SequenceEqual(new[] { "c", "b", "a" }), "ordering: version first, then system over per-user, then the newer file");
            PlanRunner.Run(plan, st, false, null);
            Ok(Duplicates.Find(Catalog.Load(st).Faces).Count == 0, "after keep-newest: no duplicates left");
        }

        // ================================================================ collections / favourites
        static void Collections()
        {
            var file = Path.Combine(Dir, "coll", "collections.json");
            var c = CollectionStore.Load(file);
            Ok(c.Favourites.Count == 0 && c.Collections.Count == 0, "no file = empty");
            Ok(c.ToggleFavourite("Georgia") && c.IsFavourite("georgia") && !c.ToggleFavourite("GEORGIA") && !c.IsFavourite("Georgia"), "favourite toggles (names compared without case)");
            c.ToggleFavourite("Bahnschrift");
            c.Create("Logos"); c.Add("Logos", "Impact"); c.Add("Logos", "Impact"); c.Add("Logos", "Bahnschrift"); c.Add("Client X", "Georgia");
            Ok(c.Get("logos").Families.Count == 2 && c.Get("Client X") != null && c.In("Bahnschrift").SequenceEqual(new[] { "Logos" }), "collections: create, add (no doubles), add to a new one, which ones hold a family");
            Ok(c.Rename("Logos", "Brand") && !c.Rename("Brand", "Client X") && c.Get("Brand") != null, "rename (not onto another collection's name)");
            c.Remove("Brand", "Impact");
            var again = CollectionStore.Load(file);
            Ok(again.IsFavourite("Bahnschrift") && again.Get("Brand").Families.SequenceEqual(new[] { "Bahnschrift" }) && again.Get("Client X").Families.Single() == "Georgia", "saved to collections.json and read back");
            again.Delete("Client X");
            Ok(CollectionStore.Load(file).Collections.Count == 1, "delete persists");
            File.WriteAllText(file, "{ broken json");
            Ok(CollectionStore.Load(file).Collections.Count == 0, "a broken file = empty (never a crash)");
            Ok(!File.Exists(file + ".tmp"), "saved through a temp file that's gone afterwards");
        }
        static void Export()
        {
            var cat = Catalog.Load(world);
            var arial = cat.Families.First(g => g.Name == "Arial");
            var to = Path.Combine(Dir, "export"); string dest;
            int n = Exporter.Export(arial, to, out dest);
            Ok(n == 2 && dest == Path.Combine(to, "Arial") && File.Exists(Path.Combine(dest, "arialbd.ttf")), "export: the family's files copied to <folder>\\Arial");
            Exporter.Export(arial, to, out dest);
            Ok(File.Exists(Path.Combine(dest, "arial_2.ttf")) && File.Exists(Path.Combine(world.SystemDir, "arial.ttf")), "export again: _2 names, the originals untouched");
            Ok(Exporter.Safe("A/B: C?") == "A_B_ C_", "folder names made safe");
        }

        // ================================================================ the window (built, never shown) and its filters
        static void UiAndFilters()
        {
            var c = new Controller(world, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            var w = new MainWindow(c) { ForceWidth = 1240 }; c.Win = w;
            Ok(w.Filtered().Count == c.Visible.Count && !c.Visible.Any(g => g.Bitmap), "All fonts: every family, bitmap fonts hidden by default");
            w.Search = "geor"; Ok(w.Filtered().Select(g => g.Name).SequenceEqual(new[] { "Georgia" }), "search by name");
            w.Search = "carter"; Ok(w.Filtered().Any(g => g.Name == "Georgia"), "search by designer");
            w.Search = ""; w.ClassFilter = "mono"; Ok(w.Filtered().Select(g => g.Name).SequenceEqual(new[] { "Consolas" }), "filter: monospaced");
            w.ClassFilter = "all"; w.VariableOnly = true; Ok(w.Filtered().Select(g => g.Name).SequenceEqual(new[] { "Bahnschrift" }), "filter: variable");
            w.VariableOnly = false; w.SourceFilter = "user"; Ok(w.Filtered().All(g => g.HasUser) && w.Filtered().Count >= 2, "filter: per-user");
            w.SourceFilter = "all";
            Fmt.Now = DateTime.Now;
            w.Page = "recent"; Ok(w.Filtered().All(g => g.HasUser || !g.Faces.All(Protected.IsCore)) && w.Filtered().Any(g => g.Name == "Segoe Script"), "recently installed: just-installed fonts, not Windows' own");
            c.Coll.Favourites.Add("Consolas"); w.Page = "favourites"; Ok(w.Filtered().Select(g => g.Name).SequenceEqual(new[] { "Consolas" }), "favourites page");
            Ok(c.ToggleCompare("Arial") == null && c.ToggleCompare("Georgia") == null && c.ToggleCompare("Consolas") == null && c.ToggleCompare("Impact") == null && c.ToggleCompare("Cambria") != null && c.Compare.Count == 4, "compare holds 2-4 families (a 5th is refused)");
            bool built = true;
            foreach (var p in new[] { "fonts", "favourites", "recent", "duplicates", "compare", "settings" }) { try { w.Go(p); } catch (Exception e) { built = false; Console.WriteLine("  page " + p + ": " + e.Message); } }
            try { w.OpenDetail(c.Find("Georgia")); w.OpenDetail(c.Find("Bahnschrift")); } catch (Exception e) { built = false; Console.WriteLine("  detail: " + e.Message); }
            try { var d = new InstallDialog(c, c.PlanInstall(new[] { In("lucon.ttf"), In("georgia.ttf") })); d.ShowSteps = true; d.Build(); d.Close(); } catch (Exception e) { built = false; Console.WriteLine("  install dialog: " + e.Message); }
            Ok(built, "every page, the detail page and the install dialog build without errors (never shown)");
            Ok(FaceFonts.For(c.Find("Georgia").Main).Ok && FaceFonts.For(c.Find("Cambria Math").Main).Ok, "previews: WPF resolves each face from its file (incl. face 2 of a collection)");
            w.ClosingForQuit = true; w.Close();
        }

        // ================================================================ pipe and status: counts only
        static void PipeAndStatus()
        {
            var c = new Controller(world, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            c.Win = new MainWindow(c);
            Family.Serve("Fonts", c.Command);
            Ok(Family.PipeName("Fonts").Contains(".test"), "test mode: a pipe of its own (" + "HallowFamily.Fonts.<user>.test...)");
            Func<string, string> send = line => { string r = null; var t = new Thread(() => r = Family.Send("Fonts", line, 8000)); t.Start(); Pump(() => !t.IsAlive, 10000); return r; };
            var ping = send("ping");
            Ok(ping != null && ping.StartsWith("ok ") && ping.Contains("\"app\":\"Fonts\"") && ping.Contains("\"version\":\"" + Program.Version + "\""), "ping over the pipe");
            var status = send("status");
            Ok(status != null && status.StartsWith("ok ") && status.Contains("\"families\":") && status.Contains("\"duplicateGroups\":") && status.Contains("\"userFiles\":"), "status: counts");
            Ok(!status.Contains(":\\\\") && !status.Contains("Georgia") && !status.Contains("Arial") && !status.Contains(".ttf"), "status: no paths, no font names, no file names");
            c.WriteStatusNow();
            var json = File.ReadAllText(Path.Combine(Dir, "status.json"));
            Ok(json.Contains("\"app\":\"Fonts\"") && !json.Contains(":\\\\") && !json.Contains(".ttf") && !json.Contains("Georgia"), "status.json in the test folder: counts only");
            var menu = send("menu");
            Ok(menu != null && menu.StartsWith("ok ") && menu.Contains("\"duplicates\"") && !menu.Contains(":\\\\"), "menu for Hallow Hub");
            Ok(send("open nowhere.txt").StartsWith("error not a font") && send("open " + Path.Combine(Dir, "missing.ttf")).StartsWith("error no such file"), "open: refuses non-fonts and missing files");
            var opened = send("open " + In("lucon.ttf"));
            Pump(() => c.LastInstallPlan != null, 5000);
            Ok(opened == "ok" && c.LastInstallPlan != null && c.LastInstallPlan.Files.Count == 1 && c.LastInstallPlan.Files[0].Status == "new", "open <font file> (Hallow Files' \"Install font\"): the install dialog, nothing installed yet");
            Ok(!File.Exists(Path.Combine(world.UserDir, "lucon.ttf")), "opening the dialog installs nothing");
            Ok(send("open duplicates") == "ok" && c.Win.Page == "duplicates" && send("invoke rescan") == "ok" && send("invoke nope").StartsWith("error"), "open <page>, invoke");
            c.Busy = true; Ok(send("quit") == "error busy", "quit refused while a change runs"); c.Busy = false;
            Ok(send("bogus").StartsWith("error unknown"), "unknown command");
            Family.Stopping = true;
        }
    }
}
