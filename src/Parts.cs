// Hallow Fonts - shared UI parts: drawing a face (WPF FontFamily from the font FILE, so per-user fonts, test fonts and fonts that
// aren't installed at all preview the same way), the virtualized rows the grid and the character map use, chips, small dialogs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace HallowFonts
{
    public static class FaceFonts
    {
        public class Resolved { public FontFamily Family; public FontWeight Weight; public FontStyle Style; public FontStretch Stretch; public bool Ok; }
        static readonly Dictionary<string, Resolved> cache = new Dictionary<string, Resolved>(StringComparer.OrdinalIgnoreCase);
        public static Resolved For(FontFace f)
        {
            if (f == null || f.Bitmap) return new Resolved();
            var key = f.File + "#" + f.Index + "#" + f.LegacyFamily + "#" + f.LegacyStyle;
            Resolved r;
            if (cache.TryGetValue(key, out r)) return r;
            r = new Resolved();
            try
            {
                // the names to try: the legacy family, the typographic one, then what WPF itself calls the face (a variable font
                // like Segoe UI Variable is only known by its named-instance family, e.g. "Segoe UI Variable Text")
                var names = new List<string> { f.LegacyFamily, f.Family };
                try
                {
                    var drawn = LooseFonts.DrawPath(f.File); if (drawn == null) { cache[key] = r; return r; }   // 1.3: a loose file is drawn from its private copy
                    var gt = new GlyphTypeface(new Uri(drawn + (f.Index > 0 ? "#" + f.Index : "")));
                    names.AddRange(gt.Win32FamilyNames.Values); names.AddRange(gt.FamilyNames.Values);
                }
                catch { }
                foreach (var n in names.Where(x => !string.IsNullOrEmpty(x)).Distinct())
                {
                    if (Resolve(f, n, r)) break;
                }
            }
            catch { }
            cache[key] = r;
            return r;
        }
        static bool Resolve(FontFace f, string name, Resolved r)
        {
            var file = LooseFonts.DrawPath(f.File);   // 1.2: a .woff is drawn from its unpacked copy; 1.3: a font that isn't installed, from a private copy
            if (file == null) return false;
            var dir = Path.GetDirectoryName(file).TrimEnd('\\') + "\\";
            var fam = new FontFamily(new Uri(dir), "./" + Path.GetFileName(file) + "#" + name);
            // the typeface of THIS face: same file (and face index for a collection), closest weight, same slant
            Typeface best = null; int bestScore = int.MaxValue;
            foreach (var tf in fam.GetTypefaces())
            {
                GlyphTypeface g; if (!tf.TryGetGlyphTypeface(out g)) continue;
                if (!string.Equals(Path.GetFileName(g.FontUri.LocalPath), Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)) continue;
                int idx = 0; var frag = g.FontUri.Fragment.TrimStart('#'); int.TryParse(frag, out idx);
                if (idx != f.Index) continue;
                if ((g.StyleSimulations & StyleSimulations.BoldItalicSimulation) != 0) continue;
                bool it = tf.Style != FontStyles.Normal;
                int score = Math.Abs(tf.Weight.ToOpenTypeWeight() - f.Weight) + (it == f.Italic ? 0 : 1000) + Math.Abs(tf.Stretch.ToOpenTypeStretch() - (f.Width <= 0 ? 5 : f.Width)) * 50;
                if (score < bestScore) { bestScore = score; best = tf; }
            }
            if (best == null) return false;
            r.Family = fam; r.Weight = best.Weight; r.Style = best.Style; r.Stretch = best.Stretch; r.Ok = true;
            return true;
        }
        public static bool Apply(TextBlock t, FontFace f)
        {
            var r = For(f); if (!r.Ok) return false;
            t.FontFamily = r.Family; t.FontWeight = r.Weight; t.FontStyle = r.Style; t.FontStretch = r.Stretch;
            return true;
        }
        // a preview line in the face; a muted note when it can't be drawn
        public static TextBlock Preview(FontFace f, string text, double size, bool wrap)
        {
            var t = new TextBlock { Text = text, FontSize = size, Foreground = Ui.Res("Text"), TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
            if (!Apply(t, f))
            {
                t.Text = f != null && f.Bitmap ? "Bitmap font - no preview" : "No preview for this font";
                t.FontSize = 12.5; t.Foreground = Ui.Res("Muted"); t.FontStyle = FontStyles.Italic;
            }
            TextOptions.SetTextFormattingMode(t, size >= 18 ? TextFormattingMode.Ideal : TextFormattingMode.Display);
            return t;
        }
    }

    // ---- a virtualized list of rows (ItemsControl + VirtualizingStackPanel + recycling); each row is built when it's shown
    public class RowHost : Border
    {
        public RowHost()
        {
            DataContextChanged += (s, e) =>
            {
                var b = e.NewValue as IRow; Child = b == null ? null : b.Make();
            };
        }
    }
    public interface IRow { UIElement Make(); }
    public class LambdaRow : IRow
    {
        readonly Func<UIElement> make; public LambdaRow(Func<UIElement> make) { this.make = make; }
        public UIElement Make() { return make(); }
    }
    public static class Virtual
    {
        static ControlTemplate template; static ItemsPanelTemplate panel; static DataTemplate item;
        public static ItemsControl List(IEnumerable<IRow> rows)
        {
            if (template == null)
            {
                const string ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"";
                template = (ControlTemplate)XamlReader.Parse("<ControlTemplate " + ns + " TargetType=\"ItemsControl\"><ScrollViewer CanContentScroll=\"True\" Focusable=\"False\" HorizontalScrollBarVisibility=\"Disabled\" VerticalScrollBarVisibility=\"Auto\" Padding=\"{TemplateBinding Padding}\"><ItemsPresenter/></ScrollViewer></ControlTemplate>");
                panel = (ItemsPanelTemplate)XamlReader.Parse("<ItemsPanelTemplate " + ns + "><VirtualizingStackPanel/></ItemsPanelTemplate>");
                item = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(RowHost)) };
            }
            var ic = new ItemsControl { Template = template, ItemsPanel = panel, ItemTemplate = item, Focusable = false };
            VirtualizingPanel.SetIsVirtualizing(ic, true);
            VirtualizingPanel.SetVirtualizationMode(ic, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(ic, ScrollUnit.Pixel);
            ScrollViewer.SetCanContentScroll(ic, true);
            ic.ItemsSource = rows.ToList();
            return ic;
        }
    }

    public static class Bits
    {
        public static TextBlock T(string text, double size, string brushKey, FontWeight w) { return new TextBlock { Text = text, FontSize = size, Foreground = Ui.Res(brushKey), FontWeight = w, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }; }
        public static TextBlock Muted(string text) { return T(text, 11.5, "Muted", FontWeights.Normal); }
        public static TextBlock Wrap(string text, string brushKey) { return new TextBlock { Text = text, FontSize = 12, Foreground = Ui.Res(brushKey), TextWrapping = TextWrapping.Wrap }; }
        public static FrameworkElement Ic(string name, double size, Brush b) { var i = Icons.Make(name, size, b); i.VerticalAlignment = VerticalAlignment.Center; return i; }
        public static Border Chip(string text, string fg, string bgHex, byte alpha)
        {
            var c = Pal.C(bgHex);
            return new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(8, 2, 8, 3), Background = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Pal.B(fg) } };
        }
        public static Border AccentChip(string text)
        {
            var c = Look.C(HallowFonts.Accent.FillHex);
            return new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(8, 2, 8, 3), Background = new SolidColorBrush(Color.FromArgb(0x30, c.R, c.G, c.B)), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = HallowFonts.Accent.Brush } };
        }
        public static Border StatusChip(string status)
        {
            switch (status)
            {
                case "new": return Chip("New", "#6ED28C", "#6ED28C", 0x26);
                case "update": return AccentChip("Update");
                case "installed": return Chip("Already installed", "#8F959F", "#8F959F", 0x26);
                case "duplicate": return Chip("Duplicate in list", "#FFB060", "#E0A030", 0x26);
                default: return Chip("Not a font", "#E05A64", "#E05A64", 0x30);
            }
        }
        public static UIElement Header(string title, string sub, params UIElement[] right)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            foreach (var r in right) { if (r == null) continue; var fe = r as FrameworkElement; if (fe != null) fe.Margin = new Thickness(8, 0, 0, 0); sp.Children.Add(r); }
            DockPanel.SetDock(sp, Dock.Right); dp.Children.Add(sp);
            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Text"), TextTrimming = TextTrimming.CharacterEllipsis });
            if (sub != null) { var s = Wrap(sub, "Muted"); s.Margin = new Thickness(0, 3, 12, 0); left.Children.Add(s); }
            dp.Children.Add(left);
            return dp;
        }
        public static Border Card(UIElement child, Thickness pad)
        {
            return new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(16), Padding = pad, Child = child };   // v1.1: no outline
        }
        public static Button Accent(string label, string tip, Action click) { var b = Ui.Btn(label, tip, click); b.Style = Ui.St("Accent"); return b; }
        public static ToggleButton ChipBtn(string label, bool on, Action click)
        {
            var b = new SwitchToggle { Content = label, Style = Ui.St("Pill"), IsChecked = on, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(12, 5, 12, 5) };
            b.Click += (s, e) => click();
            return b;
        }
        public static Grid Row2(string label, UIElement value)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var l = Muted(label); l.VerticalAlignment = VerticalAlignment.Top; l.Margin = new Thickness(0, 1, 8, 0); g.Children.Add(l);
            var fe = value as FrameworkElement; if (fe != null) { fe.VerticalAlignment = VerticalAlignment.Top; }
            Grid.SetColumn(value, 1); g.Children.Add(value);
            return g;
        }
        public static TextBlock Value(string text) { return new TextBlock { Text = string.IsNullOrWhiteSpace(text) ? "-" : text, FontSize = 12, Foreground = Ui.Res("Text"), TextWrapping = TextWrapping.Wrap }; }
        public static string CharName(int cp) { return "U+" + cp.ToString(cp > 0xFFFF ? "X5" : "X4"); }
        public static string CharText(int cp) { try { return char.ConvertFromUtf32(cp); } catch { return "?"; } }
    }

    // ---- a confirm box in the Hallow look (uninstall, the admin step); Result = the primary button was clicked
    public class ConfirmDialog : Window
    {
        public bool Result;
        public ConfirmDialog(string title, string text, IEnumerable<string> lines, string primary, string primaryTip, bool admin)
        {
            Title = title; Width = 520; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
            Ui.Prepare(this);
            var sp = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var ic = Bits.Ic(admin ? "shield-halved" : "trash-can", 18, Ui.Res("Muted")); ic.Margin = new Thickness(0, 0, 10, 0); head.Children.Add(ic);
            head.Children.Add(Bits.T(title, 16, "Text", FontWeights.SemiBold)); sp.Children.Add(head);
            sp.Children.Add(Bits.Wrap(text, "Text"));
            var list = (lines ?? new string[0]).ToList();
            if (list.Count > 0)
            {
                var ls = new StackPanel();
                foreach (var l in list.Take(12)) { var t = Bits.Wrap("•  " + l, "Muted"); t.Margin = new Thickness(0, 2, 0, 0); ls.Children.Add(t); }
                if (list.Count > 12) ls.Children.Add(Bits.Muted("... and " + (list.Count - 12) + " more"));
                var b = Bits.Card(ls, new Thickness(14, 10, 14, 10)); b.Margin = new Thickness(0, 12, 0, 0); sp.Children.Add(b);
            }
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            var cancel = Ui.Btn("Cancel", null, () => { Result = false; Close(); }); cancel.IsCancel = true;
            var ok = Bits.Accent(primary, primaryTip, () => { Result = true; Close(); }); ok.Margin = new Thickness(8, 0, 0, 0);
            btns.Children.Add(cancel); btns.Children.Add(ok); sp.Children.Add(btns);
            Content = sp;
        }
    }

    // ---- one line of text (new collection, rename)
    public class InputDialog : Window
    {
        public string Value;
        public InputDialog(string title, string prompt, string initial)
        {
            Title = title; Width = 420; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
            Ui.Prepare(this);
            var sp = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
            sp.Children.Add(Bits.T(title, 16, "Text", FontWeights.SemiBold));
            var p = Bits.Wrap(prompt, "Muted"); p.Margin = new Thickness(0, 6, 0, 10); sp.Children.Add(p);
            var box = new TextBox { Style = Ui.St("Field"), Text = initial ?? "" }; sp.Children.Add(box);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var cancel = Ui.Btn("Cancel", null, () => Close()); cancel.IsCancel = true;
            var ok = Bits.Accent("OK", null, () => { Value = box.Text.Trim(); Close(); }); ok.IsDefault = true; ok.Margin = new Thickness(8, 0, 0, 0);
            btns.Children.Add(cancel); btns.Children.Add(ok); sp.Children.Add(btns);
            Content = sp;
            Loaded += (s, e) => { box.Focus(); box.SelectAll(); };
        }
    }
}
