// Hallow Fonts 1.6 - on a family's page: the OpenType features of the chosen style with switches and a live preview, the code pages and
// scripts the font says it was made for, and the glyph name under the selected character.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace HallowFonts
{
    public partial class MainWindow
    {
        public const string FeatureLine = "Office Quartz flight 0123456789 1/2 H2O 1st (A-B)";   // has something for most features
        public Dictionary<string, ToggleButton> FeatureSwitches = new Dictionary<string, ToggleButton>(StringComparer.Ordinal);   // tests / snaps look at these
        public List<TextBlock> FeaturePreviews = new List<TextBlock>(); public TextBlock FeatureNotes, GlyphText, LicenceShort;

        Border FeatureCard(FontFace f, FontGroup g, double wAll)
        {
            var all = C.Details(f).Features;
            FeatureSwitches.Clear(); FeaturePreviews.Clear(); FeatureNotes = null;
            var sp = new StackPanel();
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var lab = Ui.Label("OpenType features - " + (f.Style ?? "")); lab.VerticalAlignment = VerticalAlignment.Center; lab.Margin = new Thickness(0);
            if (all.Count == 0) { lab.Margin = new Thickness(0, 0, 0, 8); sp.Children.Add(lab); sp.Children.Add(Bits.Wrap("This style lists no OpenType features.", "Muted")); return Bits.Card(sp, new Thickness(16, 12, 16, 14)); }
            var shown = all.Where(x => x.Use == FeatureUse.Switch).ToList();
            if (shown.Count > 0)
            {
                var reset = Ui.Ghost("Reset", "Every feature back to the font's default", null); DockPanel.SetDock(reset, Dock.Right); hdr.Children.Add(reset);
                hdr.Children.Add(lab); sp.Children.Add(hdr);
                Action update = () =>
                {
                    foreach (var x in shown) FeatureSwitches[x.Tag].IsChecked = Features.IsOn(x, FeatureSet);
                    foreach (var t in FeaturePreviews) Features.Apply(t, shown, FeatureSet);
                    reset.Visibility = shown.Any(x => FeatureSet.ContainsKey(x.Tag)) ? Visibility.Visible : Visibility.Hidden;
                };
                reset.Click += (s, e) => { FeatureSet.Clear(); update(); };
                var pills = new StackPanel();
                foreach (var grp in shown.GroupBy(x => x.Group))
                {
                    var gl = Bits.Muted(grp.Key); gl.Margin = new Thickness(0, pills.Children.Count == 0 ? 0 : 6, 0, 5); pills.Children.Add(gl);
                    var wp = new WrapPanel();
                    foreach (var x in grp)
                    {
                        var it = x; ToggleButton pb = null;
                        pb = Bits.ChipBtn(x.Name, false, () => { Features.Set(it, pb.IsChecked == true, shown, FeatureSet); update(); });
                        pb.Padding = new Thickness(10, 3, 10, 3); pb.ToolTip = x.Tip + " (" + x.Tag + ")" + (x.DefaultOn ? ". On unless an app switches it off." : "");
                        FeatureSwitches[x.Tag] = pb; wp.Children.Add(pb);
                    }
                    pills.Children.Add(wp);
                }
                double size = Math.Max(28, Math.Min(52, C.S.PreviewSize * 1.2));
                var pv = new StackPanel();
                var line1 = FaceFonts.Preview(f, string.IsNullOrEmpty(C.S.SampleText) ? g.Name : C.S.SampleText, size, true); line1.MaxHeight = size * 4.2; pv.Children.Add(line1); FeaturePreviews.Add(line1);
                var chars = C.Characters(f);
                if (chars.BinarySearch('a') >= 0 && chars.BinarySearch('1') >= 0)
                {
                    var line2 = FaceFonts.Preview(f, FeatureLine, Math.Round(size * 0.6), true); line2.Margin = new Thickness(0, 10, 0, 0); pv.Children.Add(line2); FeaturePreviews.Add(line2);
                }
                var box = new Border { Background = Ui.Res("Bg"), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12), ClipToBounds = true, Child = pv, VerticalAlignment = VerticalAlignment.Top };
                if (wAll < 980) { box.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(pills); sp.Children.Add(box); }
                else
                {
                    var two = new Grid();
                    two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) }); two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    two.Children.Add(pills); Grid.SetColumn(box, 2); two.Children.Add(box); sp.Children.Add(two);
                }
                var say = Bits.Wrap("A switch only changes characters the font has another form for, so some may change nothing in this text.", "Muted"); say.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(say);
                update();
            }
            else { lab.Margin = new Thickness(0, 0, 0, 8); sp.Children.Add(lab); }
            var auto = all.Where(x => x.Use == FeatureUse.Automatic).ToList(); var listed = all.Where(x => x.Use == FeatureUse.Listed).ToList();
            var notes = new List<string>();
            var known = listed.Where(x => x.Name != Features.Private).ToList(); var own = listed.Where(x => x.Name == Features.Private).Select(x => x.Tag.Trim()).ToList();
            if (known.Count > 0) notes.Add("Also in the font, but Hallow Fonts can't show " + (known.Count == 1 ? "it" : "them") + ": " + FontFacts.Some(known.Select(x => x.Name + " (" + x.Tag.Trim() + ")").ToList(), 30) + ".");
            if (own.Count > 0) notes.Add("Features only this font's maker can explain, listed but not shown: " + FontFacts.Some(own, 12) + ".");
            if (auto.Count > 0) notes.Add("Used automatically where the text needs " + (auto.Count == 1 ? "it" : "them") + ": " + FontFacts.Some(auto.Select(x => x.Name + " (" + x.Tag.Trim() + ")").ToList(), 30) + ".");
            if (notes.Count > 0) { FeatureNotes = Bits.Wrap(string.Join("\n", notes), "Muted"); if (shown.Count > 0) FeatureNotes.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(FeatureNotes); }
            return Bits.Card(sp, new Thickness(16, 12, 16, 14));
        }

        // ---- what the font's OS/2 table says it was made for ("Scripts" above counts the characters that are really there)
        void DeclaredRows(StackPanel sp, FontFace f)
        {
            var pages = FontFacts.CodePages(C.Details(f).CodePages); var scripts = FontFacts.DeclaredScripts(f.UnicodeRange);
            var a = Bits.Value(FontFacts.Some(scripts, 8)); a.ToolTip = Tip("The scripts the font says it was made for", scripts); sp.Children.Add(Bits.Row2("Made for", a));
            var b = Bits.Value(FontFacts.Some(pages, 5)); b.ToolTip = Tip("The Windows and DOS code pages the font says it covers", pages); sp.Children.Add(Bits.Row2("Code pages", b));
        }
        static TextBlock Tip(string head, List<string> items) { return new TextBlock { Text = head + (items.Count == 0 ? ": it doesn't say." : ": " + string.Join(", ", items) + "."), TextWrapping = TextWrapping.Wrap, MaxWidth = 380 }; }

        // ---- the selected character's glyph: its name in the font, and its number
        void GlyphLine(StackPanel sp, FontFace f, int cp)
        {
            var g = C.Details(f).Glyphs; int n = g.GlyphOf(cp); GlyphText = null; if (n < 0) return;
            var name = g.Name(n);
            var t = GlyphText = Bits.Muted((name == null ? "Glyph " : "Glyph name " + name + "  -  no. ") + n.ToString(CultureInfo.InvariantCulture));
            t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 2, 0, 0);
            t.ToolTip = name != null ? "The font's own name for this glyph" : g.Any ? "The font gives this glyph no name" : g.Cid ? "This font numbers its glyphs instead of naming them" : "This font has no glyph names";
            sp.Children.Add(t);
        }
    }
}
