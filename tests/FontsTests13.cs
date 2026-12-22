// Hallow Fonts 1.3 tests: Preview (fonts that aren't installed) and the specimen PDF. Every font file here is a COPY of a font from
// C:\Windows\Fonts in the test folder; every store is a FAKE store in the test folder. Previewing is checked to install and register
// NOTHING (the fake store's log, registry file and per-user folder are compared before and after) and to leave the previewed files
// free (opened exclusively, renamed and renamed back while their previews are alive). The specimen is written as a PDF file in the
// test folder and read back; nothing is printed - Hallow Fonts has no printing code at all.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowFonts.Tests
{
    public static class Tests13
    {
        static Action<bool, string> Ok;
        static string Inputs, Root;

        public static void All(Action<bool, string> ok, string inputs, Func<string, FakeFontStore> newStore)
        {
            Ok = ok; Inputs = inputs; Root = Path.GetDirectoryName(inputs);
            LooseFonts.CacheDir = Path.Combine(Root, "preview-cache"); Woff.CacheDir = Path.Combine(Root, "woff-cache13");
            ScanAndExpand();
            Preview(newStore);
            Paging();
            PdfFile();
            SpecimenSheet(newStore);
            LooseFonts.CacheDir = null; Woff.CacheDir = null;
        }
        static string In(string f) { return Path.Combine(Inputs, f); }
        static string Put(string from, string to) { Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(from, to, true); File.SetAttributes(to, FileAttributes.Normal); return to; }

        // ---------------- a "downloads" folder: what Scan / Expand find
        static string Folder, Sub;
        static void ScanAndExpand()
        {
            Folder = Path.Combine(Root, "loose", "Downloads"); Sub = Path.Combine(Folder, "kit");
            Put(In("lucon.ttf"), Path.Combine(Folder, "lucon.ttf"));
            Put(In("cambria.ttc"), Path.Combine(Folder, "cambria.ttc"));
            Put(In("comic.ttf"), Path.Combine(Sub, "comic.ttf"));
            File.WriteAllBytes(Path.Combine(Sub, "Arial Web.woff"), Woff.FromSfnt(File.ReadAllBytes(In("arial.ttf"))));
            File.WriteAllBytes(Path.Combine(Sub, "brand.woff2"), new byte[] { (byte)'w', (byte)'O', (byte)'F', (byte)'2', 0, 1, 0, 0 });
            File.WriteAllText(Path.Combine(Folder, "junk.ttf"), "this is not a font");
            File.WriteAllText(Path.Combine(Folder, "notes.txt"), "not a font file name");
            var hidden = Path.Combine(Folder, ".hidden"); Put(In("impact.ttf"), Path.Combine(hidden, "impact.ttf"));
            File.SetAttributes(hidden, FileAttributes.Directory | FileAttributes.Hidden);
            int skipped;
            var found = LooseFonts.Scan(Folder, out skipped).Select(Path.GetFileName).ToList();
            Ok(found.SequenceEqual(new[] { "cambria.ttc", "junk.ttf", "lucon.ttf", "Arial Web.woff", "brand.woff2", "comic.ttf" }) && skipped == 0,
                "preview a folder: the font files in it and its sub-folders, sorted (.txt left out, a hidden folder skipped): " + string.Join(", ", found));
            Ok(LooseFonts.Scan(Path.Combine(Root, "no-such-folder"), out skipped).Count == 0, "preview a folder that doesn't exist: nothing, no error");
            var ex = LooseFonts.Expand(new[] { Sub, Path.Combine(Folder, "lucon.ttf"), Path.Combine(Folder, "lucon.ttf"), Path.Combine(Folder, "notes.txt"), Path.Combine(Folder, "gone.ttf") }, out skipped);
            Ok(ex.Count == 4 && ex.Count(f => f.EndsWith("lucon.ttf")) == 1 && !ex.Any(f => f.EndsWith(".txt") || f.EndsWith("gone.ttf")), "dropped things: folders scanned, font files kept once, other files and missing files left out");
        }

        // ---------------- the Preview page on a FAKE store: verdicts, previews, ticks, install through the usual dialog
        static void Preview(Func<string, FakeFontStore> newStore)
        {
            var st = newStore("v13-preview");
            var arial = Put(In("arial.ttf"), Path.Combine(st.UserDir, "arial.ttf")); st.Reg["HKCU"]["Arial (TrueType)"] = arial; st.SaveReg();
            var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            var w = new MainWindow(c) { ForceWidth = 1240 }; c.Win = w;
            Func<string> userFiles = () => string.Join("|", Directory.GetFiles(st.UserDir).Select(Path.GetFileName).OrderBy(x => x));
            int logBefore = st.Log.Count; var regBefore = File.ReadAllText(st.RegFile); var filesBefore = userFiles();

            c.PreviewFolder(Folder);
            var vs = c.Loose.Verdicts;
            Func<string, FileVerdict> V = name => vs.FirstOrDefault(v => Path.GetFileName(v.Source) == name);
            Ok(w.Page == "preview" && c.Loose.Folder == Folder && vs.Count == 6, "Preview a folder: the Preview page lists every file (" + vs.Count + ")");
            Ok(V("lucon.ttf").Status == "new" && V("cambria.ttc").Status == "new" && V("cambria.ttc").Faces.Count >= 2 && V("Arial Web.woff").Status == "installed",
                "what each file is: not installed / a collection with its styles / the .woff of a font that's already installed");
            Ok(V("junk.ttf").Status == "notfont" && V("brand.woff2").Status == "notfont" && V("brand.woff2").Note.Contains("Brotli"), "files that can't be read are listed with the reason (a damaged .ttf, a .woff2)");
            Ok(LooseFonts.Summary(c.Loose) == "6 files: 3 not installed, 1 already installed, 2 can't be read.", "the summary line: " + LooseFonts.Summary(c.Loose));

            // previews: drawn from private copies, the originals are free
            var lucon = V("lucon.ttf"); var face = lucon.Faces[0];
            var r = FaceFonts.For(face); var cam = FaceFonts.For(V("cambria.ttc").Faces[1]);
            var drawn = LooseFonts.DrawPath(lucon.Source);
            Ok(r.Ok && cam.Ok, "previews: a loose .ttf and face 2 of a loose .ttc are drawn by WPF");
            Ok(drawn != null && drawn != lucon.Source && drawn.StartsWith(LooseFonts.Cache) && File.Exists(drawn) && LooseFonts.DrawPath(lucon.Source) == drawn, "... from one private copy in the preview cache, not from the file itself");
            Ok(LooseFonts.DrawPath(arial) == arial, "installed fonts are still drawn from their own file");
            w.Go("preview"); var row = new TextBlock(); FaceFonts.Apply(row, face);   // the page with its rows, and one more preview
            bool free = true; string why = "";
            foreach (var v in vs.Where(x => x.Faces.Count > 0))
            {
                try { using (new FileStream(v.Source, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
                catch (Exception e) { free = false; why = Path.GetFileName(v.Source) + ": " + e.Message; }
            }
            Ok(free, "previewed files aren't held open: each opens exclusively while its preview is alive" + (free ? "" : " - " + why));
            var moved = lucon.Source + ".moved";
            try { File.Move(lucon.Source, moved); File.Move(moved, lucon.Source); } catch (Exception e) { why = e.Message; }
            Ok(File.Exists(lucon.Source) && !File.Exists(moved), "... and can be renamed (and back) while it's previewed" + (File.Exists(moved) ? " - " + why : ""));
            Ok(st.Log.Count == logBefore && File.ReadAllText(st.RegFile) == regBefore && userFiles() == filesBefore,
                "previewing installs and registers NOTHING: no copy, no registry value, no AddFontResource, no WM_FONTCHANGE (the fake store's log is unchanged)");

            // ticks
            c.Loose.Ticked.Add(lucon.Source); c.Loose.Ticked.Add(V("junk.ttf").Source); c.Loose.Ticked.Add(V("Arial Web.woff").Source);
            Ok(LooseFonts.ToInstall(c.Loose).SequenceEqual(new[] { lucon.Source }), "Install takes only the ticked files that can be installed");
            LooseFonts.Prune(c.Loose); Ok(c.Loose.Ticked.Count == 1, "ticks on files that can't be installed are dropped");
            w.Go("preview");
            Ok(w.PreviewInstallButton != null && (string)w.PreviewInstallButton.Content == "Install 1 ticked..." && w.PreviewInstallButton.IsEnabled, "the page's Install button counts the ticks (\"Install 1 ticked...\")");
            Ok(st.Log.Count == logBefore, "ticking installs nothing either");

            // drop-to-preview
            w.Go("fonts"); Ok(!w.DropPreviews, "drop on All fonts: the install dialog, as before (drop-to-preview off)");
            c.S.DropToPreview = true; Ok(w.DropPreviews, "drop-to-preview on: drops on any page preview"); c.S.DropToPreview = false;
            w.Go("preview"); Ok(w.DropPreviews, "drops on the Preview page always preview");
            var data = new DataObject(DataFormats.FileDrop, new[] { Sub, Path.Combine(Folder, "notes.txt"), Path.Combine(Folder, "lucon.ttf") });
            var dropped = MainWindow.DroppedPaths(data);
            Ok(dropped.Count == 2 && dropped.Contains(Sub), "what a drop gives: the folder and the font file (not the .txt)");
            c.PreviewFiles(dropped, false);
            Ok(c.Loose.Folder == null && c.Loose.Files.Count == 4 && w.Page == "preview" && c.Loose.Ticked.Contains(lucon.Source), "dropped files: previewed (a folder's fonts and the file), ticks kept");
            c.PreviewFiles(new[] { Path.Combine(Folder, "cambria.ttc") }, true);
            Ok(c.Loose.Files.Count == 5, "Add files: added to what's shown");
            Ok(st.Log.Count == logBefore && File.ReadAllText(st.RegFile) == regBefore && userFiles() == filesBefore, "dropping to preview installs and registers nothing");

            // pipe / status
            Ok(c.Open("preview") == null && w.Page == "preview", "pipe: open preview");
            var status = c.StatusJson();
            Ok(status.Contains("\"previewing\":5") && !status.Contains(":\\\\") && !status.Contains("lucon"), "status.json: how many files are previewed, no names or paths");

            // install the ticked one: the usual install dialog and plan (nothing until "Install for me"), then the fake store's steps
            c.LastInstallPlan = null; c.InstallTicked();
            var plan = c.LastInstallPlan;
            Ok(plan != null && plan.Files.Count == 1 && plan.Files[0].Source == lucon.Source && plan.Files[0].Status == "new" && st.Log.Count == logBefore, "Install ticked: the install dialog's plan for just that file - still nothing installed");
            Ok(c.RunNow(plan, false) == null && File.Exists(Path.Combine(st.UserDir, "lucon.ttf")) && st.Log.Any(l => l.StartsWith("AddFontResource")) && st.Reg["HKCU"].Keys.Any(k => k.StartsWith("Lucida Console")),
                "... and after the click: the same per-user steps as any install (copy, register for you, load) - on the fake store");
            var after = c.Loose.Verdicts.First(v => v.Source == lucon.Source);
            Ok(after.Status == "installed" && !c.Loose.Ticked.Contains(lucon.Source), "the preview list updates: it's installed now, and no longer ticked");
            c.ClearLoose(); Ok(c.Loose.Files.Count == 0, "Clear");

            // the cache: emptied at start (but not the copies this session is still drawing)
            var old = Path.Combine(LooseFonts.Cache, "old-session.ttf"); File.WriteAllText(old, "x"); File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-2));
            LooseFonts.CleanCache();
            Ok(!File.Exists(old) && File.Exists(drawn), "the preview cache: last session's copies removed, this session's kept");
            w.ClosingForQuit = true; w.Close();
        }

        // ---------------- which block goes on which page
        static void Paging()
        {
            var p = Specimen.Paginate(new double[] { 100, 100, 100 }, null, 250);
            Ok(p.Count == 2 && p[0].SequenceEqual(new[] { 0, 1 }) && p[1].SequenceEqual(new[] { 2 }), "specimen pages: blocks fill a page, the next one starts a new page");
            p = Specimen.Paginate(new double[] { 200, 20, 100 }, new[] { false, true, false }, 250);
            Ok(p.Count == 2 && p[0].SequenceEqual(new[] { 0 }) && p[1].SequenceEqual(new[] { 1, 2 }), "a heading never ends a page (it moves on with its first line)");
            p = Specimen.Paginate(new double[] { 50, 400, 50 }, null, 250);
            Ok(p.Count == 3 && p[1].SequenceEqual(new[] { 1 }), "a block taller than a page gets a page of its own");
            Ok(Specimen.Paginate(new double[0], null, 250).Count == 0, "no blocks, no pages");
            Ok(Specimen.PaperFor(new RegionInfo("US")) == Specimen.Letter && Specimen.PaperFor(new RegionInfo("GB")) == Specimen.A4 && Specimen.PaperFor(new RegionInfo("DE")) == Specimen.A4, "paper: US Letter in the US, A4 elsewhere");
        }

        // ---------------- the PDF writer, read back
        class PdfRead { public string Error; public int Pages, Objects; public List<byte[]> Images = new List<byte[]>(); public string Text; }
        static PdfRead ReadPdf(byte[] b)
        {
            var r = new PdfRead(); var s = Encoding.GetEncoding(28591).GetString(b); r.Text = s;
            if (!s.StartsWith("%PDF-1.4\n")) { r.Error = "no header"; return r; }
            if (!s.EndsWith("%%EOF\n")) { r.Error = "no %%EOF"; return r; }
            var m = Regex.Match(s, @"startxref\n(\d+)\n%%EOF\n$"); if (!m.Success) { r.Error = "no startxref"; return r; }
            int x = int.Parse(m.Groups[1].Value);
            if (string.CompareOrdinal(s, x, "xref\n0 ", 0, 7) != 0) { r.Error = "startxref doesn't point at the xref table"; return r; }
            var head = Regex.Match(s.Substring(x), @"^xref\n0 (\d+)\n"); int n = int.Parse(head.Groups[1].Value); r.Objects = n - 1;
            int at = x + head.Length;
            if (s.Substring(at, 20) != "0000000000 65535 f \n") { r.Error = "bad free entry"; return r; }
            for (int i = 1; i < n; i++)
            {
                var e = s.Substring(at + 20 * i, 20);
                if (!Regex.IsMatch(e, @"^\d{10} 00000 n \n$")) { r.Error = "bad xref entry " + i; return r; }
                int off = int.Parse(e.Substring(0, 10));
                if (string.CompareOrdinal(s, off, i + " 0 obj\n", 0, (i + " 0 obj\n").Length) != 0) { r.Error = "object " + i + " isn't where the xref says"; return r; }
            }
            var cnt = Regex.Match(s, @"/Type /Pages /Count (\d+)"); r.Pages = cnt.Success ? int.Parse(cnt.Groups[1].Value) : 0;
            foreach (Match im in Regex.Matches(s, @"/Subtype /Image /Width (\d+) /Height (\d+) /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length (\d+) >>\nstream\n"))
            {
                int len = int.Parse(im.Groups[3].Value), start = im.Index + im.Length;
                if (s.Substring(start + len, 10) != "\nendstream") { r.Error = "an image's /Length is wrong"; return r; }
                var z = new byte[len]; Array.Copy(b, start, z, 0, len);
                using (var ds = new DeflateStream(new MemoryStream(z, 2, len - 6), CompressionMode.Decompress)) using (var o = new MemoryStream()) { ds.CopyTo(o); r.Images.Add(o.ToArray()); }
                if (r.Images.Last().Length != int.Parse(im.Groups[1].Value) * int.Parse(im.Groups[2].Value) * 3) { r.Error = "an image doesn't unpack to width x height x 3"; return r; }
            }
            return r;
        }
        static void PdfFile()
        {
            var red = new byte[3 * 2 * 3]; for (int i = 0; i < red.Length; i += 3) { red[i] = 255; red[i + 1] = 0; red[i + 2] = 0; }
            var blue = new byte[2 * 4 * 3]; for (int i = 0; i < blue.Length; i += 3) blue[i + 2] = 200;
            var bytes = Pdf.Write(new List<PdfPage> { new PdfPage { PixelWidth = 3, PixelHeight = 2, Rgb = red, WidthPt = 595.276, HeightPt = 841.89 }, new PdfPage { PixelWidth = 2, PixelHeight = 4, Rgb = blue, WidthPt = 612, HeightPt = 792 } }, "Café (test)", new DateTime(2026, 12, 1, 9, 30, 0));
            var r = ReadPdf(bytes);
            Ok(r.Error == null && r.Pages == 2 && r.Objects == 3 + 2 * 3, "PDF: header, objects where the xref table says, startxref, %%EOF, 2 pages" + (r.Error != null ? " - " + r.Error : ""));
            Ok(r.Images.Count == 2 && r.Images[0].SequenceEqual(red) && r.Images[1].SequenceEqual(blue), "PDF: each page's image unpacks (Flate) to exactly the pixels written");
            Ok(r.Text.Contains("/MediaBox [0 0 595.276 841.89]") && r.Text.Contains("/MediaBox [0 0 612 792]") && r.Text.Contains("595.276 0 0 841.89 0 0 cm"), "PDF: page sizes in points, the image drawn over the whole page");
            Ok(r.Text.Contains("/Title <FEFF00430061006600E90020002800740065007300740029>") && r.Text.Contains("(D:20261201093000)"), "PDF: the title as UTF-16 (any name works), the date");
            string err = null; try { Pdf.Write(new List<PdfPage> { new PdfPage { PixelWidth = 3, PixelHeight = 3, Rgb = red } }, "x", DateTime.Now); } catch (ArgumentException e) { err = e.Message; }
            Ok(err != null, "PDF: an image that doesn't match its size is refused");
            err = null; try { Pdf.Write(new List<PdfPage>(), "x", DateTime.Now); } catch (ArgumentException e) { err = e.Message; }
            Ok(err != null, "PDF: no pages is refused");
        }

        // ---------------- a family's specimen, saved as a PDF in the test folder
        static void SpecimenSheet(Func<string, FakeFontStore> newStore)
        {
            var st = newStore("v13-specimen");
            foreach (var f in new[] { "georgia.ttf", "georgiab.ttf", "bahnschrift.ttf" }) Put(In(f), Path.Combine(st.UserDir, f));
            var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow();
            var w = new MainWindow(c) { ForceWidth = 1240 }; c.Win = w;
            var geo = c.Find("Georgia"); var bahn = c.Find("Bahnschrift");
            Ok(geo != null && bahn != null, "specimen fonts on a fake store (Georgia, Bahnschrift copies)");
            w.OpenDetail(geo);
            Ok(Find<Button>(w.Content as DependencyObject, b => (b.Content as string) == "Specimen PDF...") != null, "the family page has \"Specimen PDF...\"");
            var made = new DateTime(2026, 12, 22);
            var pages = Specimen.Pages(geo, c.S.SampleText, c.Characters, made, Specimen.A4);
            Ok(pages.Count >= 2 && pages.All(p => Math.Abs(p.Width - Specimen.Dip(595.276)) < 0.01 && Math.Abs(p.Height - Specimen.Dip(841.89)) < 0.01), "specimen: " + pages.Count + " A4 pages");
            var blocks = Specimen.Blocks(geo, c.S.SampleText, c.Characters, made, 600);
            Func<List<SpecimenBlock>, string, bool> has = (bl, h) => bl.Any(b => b.Element is TextBlock && ((TextBlock)b.Element).Text.StartsWith(h));
            Ok(has(blocks, "LETTERS AND FIGURES") && has(blocks, "SIZES") && has(blocks, "TEXT") && has(blocks, "STYLES - 2") && has(blocks, "CHARACTERS - ") && blocks.Where(b => b.Element is TextBlock && new[] { "LETTERS AND FIGURES", "SIZES", "TEXT", "STYLES - 2" }.Contains(((TextBlock)b.Element).Text)).Count(b => b.KeepWithNext) == 4,
                "specimen: letters and figures, a size waterfall, running text, every style, the characters - headings kept with what follows");
            var vb = Specimen.Blocks(bahn, c.S.SampleText, c.Characters, made, 600);
            Ok(has(vb, "NAMED STYLES - "), "specimen of a variable font: its named styles, drawn from the outlines");
            var bmp = Specimen.Render(pages[0], 96); var rgb = Specimen.Rgb(bmp);
            int dark = 0; for (int i = 0; i < rgb.Length; i += 3) if (rgb[i] < 100 && rgb[i + 1] < 100 && rgb[i + 2] < 100) dark++;
            Ok(rgb[0] == 255 && rgb[1] == 255 && rgb[2] == 255 && dark > 2000, "specimen page: white paper with dark text on it (" + dark + " dark pixels)");
            var pdf = Path.Combine(Root, "specimens", Specimen.FileName(geo)); Directory.CreateDirectory(Path.GetDirectoryName(pdf));
            int n = Specimen.SavePdf(geo, c.S.SampleText, c.Characters, pdf, made, Specimen.A4);
            var r = ReadPdf(File.ReadAllBytes(pdf));
            Ok(r.Error == null && r.Pages == n && n == pages.Count && r.Images.Count == n && r.Images[0].Length == 1240 * 1754 * 3, "Specimen PDF: a valid " + n + "-page PDF, one 150 dpi image a page (" + Path.GetFileName(pdf) + ")" + (r.Error != null ? " - " + r.Error : ""));
            n = Specimen.SavePdf(geo, c.S.SampleText, c.Characters, pdf, made, Specimen.Letter);
            r = ReadPdf(File.ReadAllBytes(pdf));
            Ok(r.Error == null && r.Text.Contains("/MediaBox [0 0 612 792]") && !File.Exists(pdf + ".tmp"), "saving again replaces the file (US Letter this time), no temp file left");
            Ok(st.Log.Count == 0, "making a specimen changes nothing in the font store");
            w.ClosingForQuit = true; w.Close();
        }
        static T Find<T>(DependencyObject d, Func<T, bool> ok) where T : class
        {
            if (d == null) return null;
            var t = d as T; if (t != null && ok(t)) return t;
            foreach (var ch in LogicalTreeHelper.GetChildren(d)) { var dd = ch as DependencyObject; var f = Find(dd, ok); if (f != null) return f; }
            return null;
        }
    }
}
