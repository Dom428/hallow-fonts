// Hallow Fonts 1.3 - a specimen sheet for a family, saved as a PDF. .NET Framework 4.8 has no PDF writer and Hallow Fonts adds no
// libraries, so the sheet is laid out with WPF on paper-sized pages (A4, or US Letter where the region isn't metric), each page is
// rendered to an image at 150 dpi, and Pdf below writes a minimal PDF 1.4 around those images (one Flate-compressed RGB image per
// page; no fonts are embedded, so the text isn't selectable - but the file opens and prints anywhere, and no font licence is touched).
// Nothing is sent to a printer: print the PDF from any viewer if you want paper.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowFonts
{
    // ---- one page of the PDF: an RGB image (top row first) shown over the whole page
    public class PdfPage { public int PixelWidth, PixelHeight; public byte[] Rgb; public double WidthPt, HeightPt; }

    public static class Pdf
    {
        static string N(double d) { return d.ToString("0.###", CultureInfo.InvariantCulture); }
        // zlib (what /FlateDecode wants): a 2-byte header, raw deflate, the Adler-32 of the data
        public static byte[] Zlib(byte[] data)
        {
            var z = new MemoryStream(); z.WriteByte(0x78); z.WriteByte(0x9C);
            using (var ds = new DeflateStream(z, CompressionLevel.Optimal, true)) ds.Write(data, 0, data.Length);
            uint a = 1, b = 0; foreach (var x in data) { a = (a + x) % 65521; b = (b + a) % 65521; }
            uint ad = (b << 16) | a; z.WriteByte((byte)(ad >> 24)); z.WriteByte((byte)(ad >> 16)); z.WriteByte((byte)(ad >> 8)); z.WriteByte((byte)ad);
            return z.ToArray();
        }
        // a PDF text string: UTF-16BE with the byte order mark, as hex (any title, no escaping problems)
        public static string Text(string s)
        {
            var sb = new StringBuilder("<FEFF");
            foreach (var ch in s ?? "") sb.Append(((int)ch).ToString("X4"));
            return sb.Append(">").ToString();
        }
        // objects: 1 catalog, 2 page tree, 3 info, then per page: page, its content stream, its image
        public static byte[] Write(IList<PdfPage> pages, string title, DateTime made)
        {
            if (pages == null || pages.Count == 0) throw new ArgumentException("no pages");
            var ms = new MemoryStream();
            var offsets = new List<long>();
            Action<string> put = s => { var b = Encoding.ASCII.GetBytes(s); ms.Write(b, 0, b.Length); };
            Action<int> obj = n => { while (offsets.Count < n) offsets.Add(0); offsets[n - 1] = ms.Position; put(n + " 0 obj\n"); };
            put("%PDF-1.4\n"); ms.Write(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' }, 0, 6);
            obj(1); put("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            obj(2); put("<< /Type /Pages /Count " + pages.Count + " /Kids [" + string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => (4 + 3 * i) + " 0 R")) + "] >>\nendobj\n");
            obj(3); put("<< /Title " + Text(title) + " /Producer " + Text("Hallow Fonts " + Program.Version) + " /CreationDate (D:" + made.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ") >>\nendobj\n");
            for (int i = 0; i < pages.Count; i++)
            {
                var p = pages[i]; int po = 4 + 3 * i;
                if (p.Rgb == null || p.Rgb.Length != p.PixelWidth * p.PixelHeight * 3) throw new ArgumentException("page " + (i + 1) + ": the image doesn't match its size");
                obj(po); put("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + N(p.WidthPt) + " " + N(p.HeightPt) + "] /Resources << /XObject << /Im0 " + (po + 2) + " 0 R >> >> /Contents " + (po + 1) + " 0 R >>\nendobj\n");
                var content = Encoding.ASCII.GetBytes("q\n" + N(p.WidthPt) + " 0 0 " + N(p.HeightPt) + " 0 0 cm\n/Im0 Do\nQ\n");
                obj(po + 1); put("<< /Length " + content.Length + " >>\nstream\n"); ms.Write(content, 0, content.Length); put("\nendstream\nendobj\n");
                var img = Zlib(p.Rgb);
                obj(po + 2); put("<< /Type /XObject /Subtype /Image /Width " + p.PixelWidth + " /Height " + p.PixelHeight + " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length " + img.Length + " >>\nstream\n");
                ms.Write(img, 0, img.Length); put("\nendstream\nendobj\n");
            }
            long xref = ms.Position;
            put("xref\n0 " + (offsets.Count + 1) + "\n0000000000 65535 f \n");
            foreach (var o in offsets) put(o.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
            put("trailer\n<< /Size " + (offsets.Count + 1) + " /Root 1 0 R /Info 3 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            return ms.ToArray();
        }
    }

    // ---- the sheet
    public class Paper { public string Name; public double WidthPt, HeightPt; }
    public class SpecimenBlock { public FrameworkElement Element; public double Height; public bool KeepWithNext; }

    public static class Specimen
    {
        public static readonly Paper A4 = new Paper { Name = "A4", WidthPt = 595.276, HeightPt = 841.89 };
        public static readonly Paper Letter = new Paper { Name = "Letter", WidthPt = 612, HeightPt = 792 };
        public const double Dpi = 150, MarginPt = 50, FooterDip = 26;
        public const int MaxChars = 1200;
        public static readonly double[] Waterfall = { 8, 9, 10, 11, 12, 14, 18, 24, 30, 36, 48, 60, 72 };
        // A4, or US Letter where the region doesn't use metric (the US and a few others)
        public static Paper PaperFor(RegionInfo region) { return region != null && !region.IsMetric ? Letter : A4; }
        public static double Dip(double pt) { return pt * 96.0 / 72.0; }

        // which blocks go on which page: in order, a block that doesn't fit starts a new page, a block marked KeepWithNext moves on with
        // the one after it (a heading never ends a page), and a block taller than a page gets a page of its own (clipped)
        public static List<List<int>> Paginate(IList<double> heights, IList<bool> keepWithNext, double pageHeight)
        {
            var pages = new List<List<int>>(); var cur = new List<int>(); double used = 0;
            for (int i = 0; i < heights.Count; i++)
            {
                double need = heights[i];
                if (keepWithNext != null && i < keepWithNext.Count && keepWithNext[i] && i + 1 < heights.Count) need += heights[i + 1];
                if (cur.Count > 0 && used + need > pageHeight + 0.5) { pages.Add(cur); cur = new List<int>(); used = 0; }
                cur.Add(i); used += heights[i];
            }
            if (cur.Count > 0) pages.Add(cur);
            return pages;
        }

        static readonly Brush Ink = Frozen(Color.FromRgb(0x14, 0x12, 0x18)), Grey = Frozen(Color.FromRgb(0x6A, 0x66, 0x72)), Rule = Frozen(Color.FromRgb(0xD8, 0xD5, 0xDE));
        static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static TextBlock Plain(string text, double pt, Brush fg, FontWeight w)
        {
            var t = new TextBlock { Text = text, FontFamily = new FontFamily("Segoe UI"), FontSize = Dip(pt), Foreground = fg, FontWeight = w, TextWrapping = TextWrapping.Wrap };
            TextOptions.SetTextFormattingMode(t, TextFormattingMode.Ideal);
            return t;
        }
        static FrameworkElement InFace(FontFace f, string text, double pt, bool wrap)
        {
            var t = new TextBlock { Text = text, FontSize = Dip(pt), Foreground = Ink, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.None };   // a line that is too long is cut at the margin, like a printed specimen
            TextOptions.SetTextFormattingMode(t, TextFormattingMode.Ideal);
            if (!FaceFonts.Apply(t, f)) { t.Text = "(no preview for this style)"; t.FontFamily = new FontFamily("Segoe UI"); t.FontSize = Dip(9); t.Foreground = Grey; t.FontStyle = FontStyles.Italic; }
            return t;
        }
        static FrameworkElement Heading(string text) { var t = Plain(text.ToUpperInvariant(), 8, Grey, FontWeights.SemiBold); t.Margin = new Thickness(0, Dip(14), 0, Dip(5)); return t; }

        // the blocks of a family's sheet, top to bottom
        public static List<SpecimenBlock> Blocks(FontGroup g, string sample, Func<FontFace, List<int>> characters, DateTime made, double width)
        {
            var list = new List<SpecimenBlock>();
            Action<FrameworkElement, bool> add = (e, keep) => list.Add(new SpecimenBlock { Element = e, KeepWithNext = keep });
            var f = g.Main;
            if (string.IsNullOrWhiteSpace(sample)) sample = "The quick brown fox jumps over the lazy dog";
            // title, what it is, licence
            var head = new StackPanel();
            var title = InFace(f, g.Name, 30, true); head.Children.Add(title);
            var what = new List<string> { Catalog.ClassLabel(g.Class), Fmt.Count(g.StyleCount, "style") };
            if (g.Variable) what.Add("variable");
            what.Add(Fmt.Version(f));
            var by = f.Designer ?? f.Manufacturer; if (!string.IsNullOrWhiteSpace(by)) what.Add(by.Length > 60 ? by.Substring(0, 60) + "..." : by);
            var m = Plain(string.Join("  ·  ", what), 9, Grey, FontWeights.Normal); m.Margin = new Thickness(0, Dip(4), 0, 0); head.Children.Add(m);
            var lic = f.License; if (!string.IsNullOrWhiteSpace(lic)) { if (lic.Length > 220) lic = lic.Substring(0, 217).TrimEnd() + "..."; var l = Plain("Licence: " + lic, 7.5, Grey, FontWeights.Normal); l.Margin = new Thickness(0, Dip(3), 0, 0); head.Children.Add(l); }
            head.Children.Add(new Border { Height = 1, Background = Rule, Margin = new Thickness(0, Dip(10), 0, 0) });
            add(head, false);
            // the sample, big
            var big = InFace(f, sample, 34, true); big.Margin = new Thickness(0, Dip(12), 0, 0); ((TextBlock)big).MaxHeight = Dip(34) * 1.4 * 3;
            add(big, false);
            // letters and figures
            add(Heading("Letters and figures"), true);
            foreach (var line in new[] { "ABCDEFGHIJKLMNOPQRSTUVWXYZ", "abcdefghijklmnopqrstuvwxyz", "0123456789  !?&@#%*()[]{}\"'.,;:-–—/€$£¥" })
            { var t = InFace(f, line, 20, true); t.Margin = new Thickness(0, 0, 0, Dip(2)); add(t, false); }
            // sizes
            add(Heading("Sizes"), true);
            foreach (var pt in Waterfall)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, Dip(2)), ClipToBounds = true };
                var lab = Plain(Fmt.Num(pt) + " pt", 7.5, Grey, FontWeights.Normal); lab.Width = Dip(34); lab.VerticalAlignment = VerticalAlignment.Center; lab.TextWrapping = TextWrapping.NoWrap;
                DockPanel.SetDock(lab, Dock.Left); row.Children.Add(lab);
                row.Children.Add(InFace(f, sample, pt, false));
                add(row, false);
            }
            // running text
            add(Heading("Text"), true);
            foreach (var pt in new double[] { 9, 11, 14 })
            {
                var sp = new StackPanel { Margin = new Thickness(0, 0, 0, Dip(8)) };
                var lab = Plain(Fmt.Num(pt) + " pt", 7.5, Grey, FontWeights.Normal); lab.Margin = new Thickness(0, 0, 0, Dip(2)); sp.Children.Add(lab);
                var t = InFace(f, Paragraph, pt, true); ((TextBlock)t).LineHeight = Dip(pt) * 1.4; sp.Children.Add(t);
                add(sp, false);
            }
            // every style (one line per style: a second copy of the same style - say a per-user duplicate - isn't repeated)
            var faces = g.Faces.GroupBy(x => Catalog.Norm(x.Style)).Select(x => x.First()).ToList();
            add(Heading("Styles - " + faces.Count), true);
            foreach (var face in faces)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 0, 0, Dip(6)), ClipToBounds = true };
                var lab = Plain(face.Style + (face.Weight > 0 ? "  ·  " + face.Weight : "") + (face.Italic ? "  ·  italic" : ""), 7.5, Grey, FontWeights.Normal); sp.Children.Add(lab);
                sp.Children.Add(InFace(face, sample, 18, false));
                add(sp, false);
            }
            // a variable font's named styles, drawn from its outlines (VarFont.cs - WPF only draws the default)
            var vf = f.Variable ? VarFont.Load(f.File, f.Index) : null;
            if (vf != null && vf.CanDraw && vf.Instances.Count > 0)
            {
                add(Heading("Named styles - " + vf.Instances.Count), true);
                foreach (var inst in vf.Instances.Take(40))
                {
                    var sp = new StackPanel { Margin = new Thickness(0, 0, 0, Dip(6)) };
                    sp.Children.Add(Plain(inst.Name + "  ·  " + string.Join("  ", vf.Axes.Select((a, i) => a.Tag + " " + VarFont.Num(inst.Coords[i]))), 7.5, Grey, FontWeights.Normal));
                    Size ext; Geometry geo = null;
                    try { geo = vf.Draw(sample, inst.Coords, Dip(18), 0, out ext); } catch { ext = new Size(0, Dip(18) * 1.3); }
                    var path = new System.Windows.Shapes.Path { Data = geo, Fill = Ink, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                    sp.Children.Add(new Border { Child = path, Height = Math.Ceiling(ext.Height), ClipToBounds = true });
                    add(sp, false);
                }
            }
            // the characters it has
            var chars = (characters == null ? new List<int>() : characters(f) ?? new List<int>()).Where(cp => cp > 0x20 && (cp < 0x7F || cp > 0xA0) && cp != 0xAD && !(cp >= 0xD800 && cp <= 0xDFFF)).ToList();
            if (chars.Count > 0)
            {
                add(Heading("Characters - " + (chars.Count > MaxChars ? "the first " + MaxChars.ToString("N0", CultureInfo.InvariantCulture) + " of " : "") + chars.Count.ToString("N0", CultureInfo.InvariantCulture)), true);
                double cell = Dip(21); int cols = Math.Max(8, (int)(width / cell));
                var shown = chars.Take(MaxChars).ToList();
                for (int i = 0; i < shown.Count; i += cols)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal };
                    foreach (var cp in shown.Skip(i).Take(cols))
                    {
                        var t = (TextBlock)InFace(f, Bits.CharText(cp), 12, false); t.TextTrimming = TextTrimming.None; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
                        row.Children.Add(new Border { Width = cell, Height = cell, Child = t, ClipToBounds = true });
                    }
                    add(row, false);
                }
            }
            foreach (var b in list) { b.Element.Measure(new Size(width, double.PositiveInfinity)); b.Height = b.Element.DesiredSize.Height; }
            return list;
        }
        // made up for the sheet (not a quotation)
        public const string Paragraph = "A typeface is easiest to judge in running text. Read a few lines at the size you will use it: watch how the letters sit together, whether the spacing feels even, how the figures 0123456789 line up, and how bold, italic and punctuation (\"quotes\", commas, the dash - and so on) hold up. Good text faces disappear and let the words through; display faces are meant to be looked at.";

        // the pages, as WPF elements of the paper's size (white, a footer on each)
        public static List<FrameworkElement> Pages(FontGroup g, string sample, Func<FontFace, List<int>> characters, DateTime made, Paper paper)
        {
            double pw = Dip(paper.WidthPt), ph = Dip(paper.HeightPt), m = Dip(MarginPt), cw = pw - 2 * m, ch = ph - 2 * m - FooterDip;
            var blocks = Blocks(g, sample, characters, made, cw);
            var groups = Paginate(blocks.Select(b => b.Height).ToList(), blocks.Select(b => b.KeepWithNext).ToList(), ch);
            var pages = new List<FrameworkElement>();
            for (int i = 0; i < groups.Count; i++)
            {
                var grid = new Grid { Width = pw, Height = ph, Background = Brushes.White };
                var body = new StackPanel { Margin = new Thickness(m, m, m, 0), Height = ch, VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true };
                foreach (var k in groups[i]) body.Children.Add(blocks[k].Element);
                grid.Children.Add(body);
                var foot = new DockPanel { Margin = new Thickness(m, 0, m, m * 0.6), VerticalAlignment = VerticalAlignment.Bottom };
                var pn = Plain("Page " + (i + 1) + " of " + groups.Count, 7, Grey, FontWeights.Normal); pn.TextWrapping = TextWrapping.NoWrap; DockPanel.SetDock(pn, Dock.Right); foot.Children.Add(pn);
                var fl = Plain(g.Name + "  ·  specimen made with Hallow Fonts  ·  " + made.ToString("d MMM yyyy", CultureInfo.InvariantCulture), 7, Grey, FontWeights.Normal); fl.TextWrapping = TextWrapping.NoWrap; fl.TextTrimming = TextTrimming.CharacterEllipsis; foot.Children.Add(fl);
                grid.Children.Add(foot);
                grid.Measure(new Size(pw, ph)); grid.Arrange(new Rect(0, 0, pw, ph)); grid.UpdateLayout();
                pages.Add(grid);
            }
            return pages;
        }
        public static BitmapSource Render(FrameworkElement page, double dpi)
        {
            int w = (int)Math.Round(page.Width * dpi / 96), h = (int)Math.Round(page.Height * dpi / 96);
            var bmp = new RenderTargetBitmap(w, h, dpi, dpi, PixelFormats.Pbgra32);
            bmp.Render(page); bmp.Freeze();
            return bmp;
        }
        // Pbgra32 on white -> RGB, top row first
        public static byte[] Rgb(BitmapSource bmp)
        {
            int w = bmp.PixelWidth, h = bmp.PixelHeight;
            var px = new byte[w * h * 4]; bmp.CopyPixels(px, w * 4, 0);
            var rgb = new byte[w * h * 3];
            for (int i = 0, j = 0; i < px.Length; i += 4, j += 3)
            {
                int a = px[i + 3], inv = 255 - a;   // premultiplied: colour + white * (1 - alpha)
                rgb[j] = (byte)Math.Min(255, px[i + 2] + inv); rgb[j + 1] = (byte)Math.Min(255, px[i + 1] + inv); rgb[j + 2] = (byte)Math.Min(255, px[i] + inv);
            }
            return rgb;
        }
        // the whole thing: lay out, render, write the PDF (to a temp name first, then into place). Returns the page count.
        public static int SavePdf(FontGroup g, string sample, Func<FontFace, List<int>> characters, string path, DateTime made, Paper paper)
        {
            var pages = Pages(g, sample, characters, made, paper);
            var pdfPages = pages.Select(p => { var bmp = Render(p, Dpi); return new PdfPage { PixelWidth = bmp.PixelWidth, PixelHeight = bmp.PixelHeight, Rgb = Rgb(bmp), WidthPt = paper.WidthPt, HeightPt = paper.HeightPt }; }).ToList();
            var bytes = Pdf.Write(pdfPages, g.Name + " - specimen", made);
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return pdfPages.Count;
        }
        public static string FileName(FontGroup g) { return Exporter.Safe(g.Name) + " specimen.pdf"; }
    }
}
