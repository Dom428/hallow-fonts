// Hallow Fonts 1.4 - the window's new parts: activation sets (Sets), history with Undo, the size waterfall on a family's page,
// compare with its rows lined up (or one line per font) and a style per font, counts on the category chips, Ctrl+1...8 and Ctrl+Z.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowFonts
{
    public partial class MainWindow
    {
        // ================================================================ category chips (counts) and shortcuts
        public static readonly string[] ClassKeys = { "all", "serif", "sans", "mono", "script", "display", "symbol", "other" };
        readonly Dictionary<string, ToggleButton> classChips = new Dictionary<string, ToggleButton>();
        void UpdateClassChips()
        {
            foreach (var kv in classChips)
            {
                int n;
                if (kv.Key == "all") n = ClassCounts.Values.Sum();
                else { var fc = (FontClass)Enum.Parse(typeof(FontClass), kv.Key, true); if (!ClassCounts.TryGetValue(fc, out n)) n = 0; }
                var label = kv.Key == "all" ? "All" : Catalog.ClassLabel((FontClass)Enum.Parse(typeof(FontClass), kv.Key, true));
                kv.Value.Content = label + "  " + n.ToString("N0", CultureInfo.InvariantCulture);
                kv.Value.Visibility = kv.Key == "other" && n == 0 && ClassFilter != "other" ? Visibility.Collapsed : Visibility.Visible;
            }
        }
        static readonly string[] TabOrder = { "fonts", "favourites", "recent", "duplicates", "compare", "preview", "sets", "history" };
        public static string TabFor(Key k)
        {
            int i = k >= Key.D1 && k <= Key.D8 ? k - Key.D1 : k >= Key.NumPad1 && k <= Key.NumPad8 ? k - Key.NumPad1 : -1;
            return i >= 0 && i < TabOrder.Length ? TabOrder[i] : null;
        }

        // ================================================================ the size waterfall (family page)
        public static readonly int[] WaterfallSizes = { 8, 9, 10, 11, 12, 14, 16, 18, 21, 24, 28, 32, 36, 42, 48, 60, 72, 96 };
        public int WaterfallRows;   // tests: how many sizes were drawn
        Border Waterfall(FontFace f, FontGroup g, double wAll)
        {
            var sp = new StackPanel();
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var range = Bits.Muted("8 to 96 pt"); DockPanel.SetDock(range, Dock.Right); hdr.Children.Add(range);
            var lab = Ui.Label("Sizes - " + (f.Style ?? "")); lab.Margin = new Thickness(0); hdr.Children.Add(lab);
            sp.Children.Add(hdr);
            var text = string.IsNullOrEmpty(C.S.SampleText) ? g.Name : C.S.SampleText;
            WaterfallRows = 0;
            foreach (var pt in WaterfallSizes)
            {
                double px = pt * 96.0 / 72.0;   // WPF sizes are 1/96 inch; a point is 1/72
                var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var l = Bits.T(pt + " pt", 11, "Muted", FontWeights.Normal); l.Width = 52; l.TextAlignment = TextAlignment.Right; l.Margin = new Thickness(0, 0, 14, 0);
                l.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(l, Dock.Left); row.Children.Add(l);
                var pv = FaceFonts.Preview(f, text, px, false); pv.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(new Border { Child = pv, Height = Math.Ceiling(px * 1.42) + 2, ClipToBounds = true });
                sp.Children.Add(row); WaterfallRows++;
            }
            return Bits.Card(sp, new Thickness(16, 12, 16, 12));
        }

        // ================================================================ compare (2-4 families)
        public FontFace CompareFace(FontGroup g)
        {
            string st; if (g == null) return null;
            if (C.CompareStyle.TryGetValue(Catalog.Norm(g.Name), out st)) { var f = g.Faces.FirstOrDefault(x => Catalog.Norm(x.Style) == Catalog.Norm(st)); if (f != null) return f; }
            return g.Main;
        }
        public WrapPanel CompareSuggestions;   // tests / snaps
        UIElement ComparePage()
        {
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            var fams = C.Compare.Select(n => C.Find(n)).Where(g => g != null).ToList();
            bool lines = C.S.CompareView == "lines";
            var views = new StackPanel { Orientation = Orientation.Horizontal };
            var vc = Bits.ChipBtn("Side by side", !lines, () => { C.S.CompareView = "columns"; C.S.Save(); Rebuild(); }); vc.Margin = new Thickness(0, 0, 4, 0); vc.ToolTip = "A column per font, with the same styles lined up";
            var vl = Bits.ChipBtn("Lines", lines, () => { C.S.CompareView = "lines"; C.S.Save(); Rebuild(); }); vl.Margin = new Thickness(0); vl.ToolTip = "One line per font, one under the other - the easiest way to see the differences";
            views.Children.Add(vc); views.Children.Add(vl);
            var clear = C.Compare.Count > 0 ? Ui.Ghost("Clear", "Take all fonts out of compare", () => { C.Compare.Clear(); C.CompareStyle.Clear(); C.Fire(); Rebuild(); }) : null;
            var head = Bits.Header("Compare", "Up to 4 families in your own text. Type it below; pick the style each font shows.", fams.Count >= 2 ? views : null, clear);
            DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            var bar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sample = SampleBox(); focusSample = sample; bar.Children.Add(sample);
            var size = SizeSlider(); size.Margin = new Thickness(14, 0, 0, 0); Grid.SetColumn(size, 1); bar.Children.Add(size);
            DockPanel.SetDock(bar, Dock.Top); dock.Children.Add(bar);
            CompareSuggestions = null; CompareGrid = null;
            if (fams.Count < 4) { var add = CompareAdd(); DockPanel.SetDock(add, Dock.Top); dock.Children.Add(add); }
            if (fams.Count < 2)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 26, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                var ic = Bits.Ic("right-left", 34, Ui.Res("Muted")); ic.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(ic);
                var t = Bits.T(fams.Count == 0 ? "Nothing to compare yet" : "Add one more font", 15, "Text", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 12, 0, 4); sp.Children.Add(t);
                var m = Bits.Muted("Type a font's name above, or tick the compare box on 2 to 4 font cards in All fonts."); m.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(m);
                if (fams.Count == 1) { var one = Bits.Muted("In compare: " + fams[0].Name); one.HorizontalAlignment = HorizontalAlignment.Center; one.Margin = new Thickness(0, 8, 0, 0); sp.Children.Add(one); }
                dock.Children.Add(sp);
                return dock;
            }
            var body = lines ? CompareLines(fams) : CompareColumns(fams);
            dock.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -14, 0) });
            return dock;
        }
        // "Add a font": type part of a name, click one of the matches (favourites are offered while the box is empty)
        FrameworkElement CompareAdd()
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var fg = new Grid { Width = 250, VerticalAlignment = VerticalAlignment.Top };
            var box = new TextBox { Style = Ui.St("Search"), Text = compareQuery, ToolTip = "Type part of a font's name to add it to compare" };
            fg.Children.Add(box);
            var mag = Bits.Ic("plus", 12, Ui.Res("Muted")); mag.HorizontalAlignment = HorizontalAlignment.Left; mag.Margin = new Thickness(13, 0, 0, 0); mag.IsHitTestVisible = false; fg.Children.Add(mag);
            var ph = Bits.Muted("Add a font to compare"); ph.Margin = new Thickness(36, 0, 0, 0); ph.IsHitTestVisible = false; ph.FontSize = 13; ph.Visibility = compareQuery.Length == 0 ? Visibility.Visible : Visibility.Collapsed; fg.Children.Add(ph);
            DockPanel.SetDock(fg, Dock.Left); row.Children.Add(fg);
            var sugg = new WrapPanel { Margin = new Thickness(12, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center }; CompareSuggestions = sugg;
            row.Children.Add(sugg);
            Action fill = () =>
            {
                sugg.Children.Clear();
                var q = compareQuery.Trim();
                var pool = C.Visible.Where(g => !g.Bitmap && !C.InCompare(g.Name));
                var list = q.Length == 0 ? pool.Where(g => C.Coll.IsFavourite(g.Name)).Take(5).ToList() : pool.Where(g => Catalog.Matches(g, q)).OrderBy(g => g.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1).Take(6).ToList();
                if (list.Count == 0) { if (q.Length > 0) sugg.Children.Add(Bits.Muted("No font matches \"" + q + "\".")); return; }
                if (q.Length == 0) { var fl = Bits.Muted("Favourites:"); fl.Margin = new Thickness(0, 0, 8, 6); sugg.Children.Add(fl); }
                foreach (var g in list)
                {
                    var name = g.Name;
                    var b = Bits.ChipBtn("+ " + name, false, () => { var err = C.ToggleCompare(name); compareQuery = ""; if (err != null) C.Say(err); Rebuild(); });
                    b.Padding = new Thickness(10, 3, 10, 3); b.ToolTip = "Add " + name + " to compare"; sugg.Children.Add(b);
                }
            };
            box.TextChanged += (s, e) => { compareQuery = box.Text; ph.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; fill(); };
            box.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter) return;
                var first = sugg.Children.OfType<ToggleButton>().FirstOrDefault();
                if (first != null) { first.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); e.Handled = true; }
            };
            fill();
            return row;
        }
        public string compareQuery = "";
        ComboBox StylePicker(FontGroup g)
        {
            var cb = new ComboBox { Style = Ui.St("Combo"), MinWidth = 120, MaxWidth = 220, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "The style this font shows", Margin = new Thickness(0, 6, 0, 0) };
            var cur = CompareFace(g);
            foreach (var f in g.Faces) { cb.Items.Add(f.Style); if (f == cur) cb.SelectedIndex = cb.Items.Count - 1; }
            cb.SelectionChanged += (s, e) => { if (cb.SelectedItem == null) return; C.CompareStyle[Catalog.Norm(g.Name)] = (string)cb.SelectedItem; Rebuild(); };
            return cb;
        }
        // side by side: a column per font, every section on the same row so they line up
        public Grid CompareGrid;   // tests
        UIElement CompareColumns(List<FontGroup> fams)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 14, 20) }; CompareGrid = grid;
            for (int i = 0; i < fams.Count; i++)
            {
                if (i > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            const int rows = 7;
            for (int r = 0; r < rows; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var text = string.IsNullOrEmpty(C.S.SampleText) ? "The quick brown fox" : C.S.SampleText; double size = C.S.PreviewSize;
            for (int i = 0; i < fams.Count; i++)
            {
                var g = fams[i]; int col = i * 2;
                var bg = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10) }; Grid.SetColumn(bg, col); Grid.SetRowSpan(bg, rows); grid.Children.Add(bg);
                Action<int, UIElement> put = (r, el) => { var fe = el as FrameworkElement; if (fe != null) fe.Margin = new Thickness(16, r == 0 ? 10 : 4, 12, r == rows - 1 ? 14 : 4); Grid.SetColumn(el, col); Grid.SetRow(el, r); grid.Children.Add(el); };
                // name, what it is, the style it shows
                var top = new StackPanel();
                var nameRow = new DockPanel();
                var x = Ui.IconBtn("x", "Take out of compare", () => { C.ToggleCompare(g.Name); Rebuild(); }); x.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(x, Dock.Right); nameRow.Children.Add(x);
                var nm = Bits.T(g.Name, 14, "Text", FontWeights.SemiBold); nm.Cursor = Cursors.Hand; nm.ToolTip = "Open " + g.Name; nm.MouseLeftButtonUp += (s, e) => OpenDetail(g); nameRow.Children.Add(nm);
                top.Children.Add(nameRow);
                top.Children.Add(Bits.Muted(Catalog.ClassLabel(g.Class) + " - " + Fmt.Count(g.StyleCount, "style") + (g.Variable ? " - variable" : "")));
                if (g.Faces.Count > 1) top.Children.Add(StylePicker(g));
                put(0, top);
                var face = CompareFace(g);
                put(1, Section(face == g.Main ? "Regular" : face.Style, face, text, size, 3));
                put(2, g.Bold != null && g.Bold != face ? Section("Bold", g.Bold, text, size, 3) : Missing(g.Bold == null ? "No bold style" : "Bold - shown above"));
                put(3, g.ItalicFace != null && g.ItalicFace != face ? Section("Italic", g.ItalicFace, text, size, 3) : Missing(g.ItalicFace == null ? "No italic style" : "Italic - shown above"));
                put(4, Section("Alphabet", face, "ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz", 18, 4));
                put(5, Section("Figures & punctuation", face, "0123456789 !?&@#%()[]{}\"'.,;:", 18, 3));
                var meta = Bits.Wrap(Fmt.Version(face) + "\n" + (face.Designer ?? face.Manufacturer ?? "-") + "\n" + face.Glyphs.ToString("N0", CultureInfo.InvariantCulture) + " glyphs - " + Catalog.Embedding(face.FsType), "Muted");
                meta.FontSize = 11.5; meta.LineHeight = 17; put(6, meta);
            }
            return grid;
        }
        StackPanel Section(string label, FontFace face, string text, double size, int maxLines)
        {
            var sp = new StackPanel();
            var l = Ui.Label(label); l.Margin = new Thickness(0, 6, 0, 2); sp.Children.Add(l);
            var p = FaceFonts.Preview(face, text, size, true); p.MaxHeight = size * 1.5 * maxLines; sp.Children.Add(p);
            return sp;
        }
        static StackPanel Missing(string text)
        {
            var sp = new StackPanel();
            var l = Ui.Label(text); l.Margin = new Thickness(0, 6, 0, 2); l.FontWeight = FontWeights.Normal; l.Opacity = 0.75; sp.Children.Add(l);
            return sp;
        }
        // lines: each section is one card, a line per font in it
        UIElement CompareLines(List<FontGroup> fams)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 14, 20) };
            var text = string.IsNullOrEmpty(C.S.SampleText) ? "The quick brown fox" : C.S.SampleText; double size = C.S.PreviewSize;
            Action<string, Func<FontGroup, FontFace>, string, double> section = (label, pick, txt, sz) =>
            {
                var card = new StackPanel();
                card.Children.Add(Ui.Label(label));
                foreach (var g in fams)
                {
                    var face = pick(g);
                    var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                    var who = new StackPanel { Width = 170, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
                    var nm = Bits.T(g.Name, 12, "Text", FontWeights.SemiBold); nm.Cursor = Cursors.Hand; nm.ToolTip = "Open " + g.Name; var gg = g; nm.MouseLeftButtonUp += (s, e) => OpenDetail(gg); who.Children.Add(nm);
                    if (face != null) who.Children.Add(Bits.Muted(face.Style));
                    DockPanel.SetDock(who, Dock.Left); row.Children.Add(who);
                    if (face == null) { var m = Bits.Muted(label == "Bold" ? "No bold style" : "No italic style"); m.FontStyle = FontStyles.Italic; row.Children.Add(m); }
                    else { var pv = FaceFonts.Preview(face, txt, sz, false); pv.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(new Border { Child = pv, Height = Math.Ceiling(sz * 1.5) + 6, ClipToBounds = true }); }
                    card.Children.Add(row);
                }
                var b = Bits.Card(card, new Thickness(16, 12, 16, 12)); b.Margin = new Thickness(0, 0, 0, 12); sp.Children.Add(b);
            };
            section("Sample", CompareFace, text, size);
            if (fams.Any(g => g.Bold != null)) section("Bold", g => g.Bold, text, size);
            if (fams.Any(g => g.ItalicFace != null)) section("Italic", g => g.ItalicFace, text, size);
            section("Alphabet", CompareFace, "ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz", 20);
            section("Figures & punctuation", CompareFace, "0123456789 !?&@#%()[]{}\"'.,;:", 20);
            return sp;
        }

        // ================================================================ activation sets
        readonly HashSet<string> openSets = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        public const int SetRowsShown = 6;
        UIElement SetsPage()
        {
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            var off = C.Sets.OnCount > 0 ? Ui.Ghost("Switch all off", "Unload every set that's on", () => { if (C.SwitchingSet) return; Activation.AllOff(C.Store, C.Sets); C.Say("Every set is off - their fonts are unloaded."); Rebuild(); }) : null;
            var add = Bits.Accent("New set...", "A set of font files you can switch on and off", () => NewSet(null));
            var head = Bits.Header("Activation sets", "Switch a set of font files on for this Windows session - every app can use them - without installing anything. Nothing is copied or registered; Windows forgets them when you sign out or restart.", off, add);
            DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            if (C.Sets.Sets.Count == 0)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 40, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 540 };
                var ic = Bits.Ic("layer-group", 34, Ui.Res("Muted")); ic.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(ic);
                var t = Bits.T("No activation sets yet", 15, "Text", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 12, 0, 4); sp.Children.Add(t);
                var m = Bits.Wrap("A set is a list of font files - a client's brand kit, the fonts for one project. Make one with New set (then add files or a folder), or from Preview with \"Save as set\". Switch it on while you work, off when you're done.", "Muted");
                m.TextAlignment = TextAlignment.Center; sp.Children.Add(m);
                var pv = Ui.Ghost("Preview a folder...", "Pick a folder of fonts to look at first (nothing is installed)", () => { Go("preview"); PickPreviewFolder(); }); pv.HorizontalAlignment = HorizontalAlignment.Center; pv.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(pv);
                dock.Children.Add(sp);
                return dock;
            }
            var list = new StackPanel { Margin = new Thickness(0, 0, 14, 20) };
            foreach (var s in C.Sets.Sets) list.Children.Add(SetCard(s));
            dock.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -14, 0) });
            return dock;
        }
        public Dictionary<string, CheckBox> SetSwitches = new Dictionary<string, CheckBox>();   // tests / snaps
        Border SetCard(ActivationSet s)
        {
            var checks = C.ChecksFor(s);
            var sp = new StackPanel();
            var top = new DockPanel();
            var more = Ui.IconBtn("More", "Rename, tidy up or delete this set", null); more.VerticalAlignment = VerticalAlignment.Top; more.Click += (o, e) => SetMenu(more, s);
            DockPanel.SetDock(more, Dock.Right); top.Children.Add(more);
            var sw = new SwitchBox { Style = Ui.St("Switch"), IsChecked = s.On, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 4, 8, 0), IsEnabled = !C.SwitchingSet && s.Files.Count > 0,
                Content = new TextBlock { Text = s.On ? "On" : "Off", FontWeight = FontWeights.SemiBold }, ToolTip = s.On ? "Switch off: unload these fonts" : "Switch on for this session (nothing is installed)" };
            sw.Click += (o, e) => ToggleSet(s, sw.IsChecked == true);
            SetSwitches[s.Name] = sw;
            DockPanel.SetDock(sw, Dock.Right); top.Children.Add(sw);
            var names = new StackPanel();
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(Bits.T(s.Name, 15, "Text", FontWeights.SemiBold));
            if (s.On) { var on = Bits.AccentChip(Fmt.Count(s.Loaded.Count, "font") + " on"); on.Margin = new Thickness(10, 0, 0, 0); title.Children.Add(on); }
            names.Children.Add(title);
            var sum = Bits.Muted(checks == null ? "Reading " + Fmt.Count(s.Files.Count, "file") + "..." : s.On && s.Note != null ? s.Note : Activation.Summary(checks));
            sum.TextWrapping = TextWrapping.Wrap; sum.Margin = new Thickness(0, 3, 0, 0); names.Children.Add(sum);
            top.Children.Add(names);
            sp.Children.Add(top);
            var acts = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
            var af = Ui.Ghost("Add files...", "Add font files to this set", () => AddSetFiles(s)); af.Margin = new Thickness(0, 0, 6, 0); acts.Children.Add(af);
            var ad = Ui.Ghost("Add folder...", "Add every font in a folder (and its sub-folders)", () => AddSetFolder(s)); ad.Margin = new Thickness(0, 0, 6, 0); acts.Children.Add(ad);
            sp.Children.Add(acts);
            if (checks != null && checks.Count > 0)
            {
                bool open = openSets.Contains(s.Name);
                var shown = open ? checks : checks.Take(SetRowsShown).ToList();
                var text = string.IsNullOrEmpty(C.S.SampleText) ? "The quick brown fox" : C.S.SampleText;
                var loaded = new HashSet<string>(s.Loaded, StringComparer.OrdinalIgnoreCase);
                if (shown.Count > 40)
                {
                    var rows = shown.Select(c => (IRow)new LambdaRow(() => SetRow(c, loaded, text))).ToList();
                    var vl = Virtual.List(rows); vl.Height = 420; sp.Children.Add(vl);
                }
                else foreach (var c in shown) sp.Children.Add(SetRow(c, loaded, text));
                if (checks.Count > SetRowsShown)
                {
                    var tog = Ui.Ghost(open ? "Show fewer" : "Show all", null, () => { if (open) openSets.Remove(s.Name); else openSets.Add(s.Name); Rebuild(); });
                    tog.Content = open ? "Show fewer" : "Show all " + checks.Count.ToString("N0", CultureInfo.InvariantCulture); tog.HorizontalAlignment = HorizontalAlignment.Left; tog.Margin = new Thickness(0, 4, 0, 0);
                    sp.Children.Add(tog);
                }
            }
            else if (checks != null) { var e0 = Bits.Muted("Empty - add font files or a folder."); e0.Margin = new Thickness(0, 4, 0, 0); sp.Children.Add(e0); }
            var card = Bits.Card(sp, new Thickness(18, 14, 14, 14)); card.Margin = new Thickness(0, 0, 0, 12);
            return card;
        }
        UIElement SetRow(SetCheck c, HashSet<string> loaded, string text)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            Border chip;
            if (loaded.Contains(c.File)) chip = Bits.AccentChip("On");
            else if (c.CanLoad) chip = Bits.Chip("Ready", "#6ED28C", "#6ED28C", 0x26);
            else if (c.Status == "installed") chip = Bits.Chip("Installed", "#8F88A0", "#8F88A0", 0x26);
            else if (c.Status == "woff") chip = Bits.Chip("WOFF", "#FFB060", "#E0A030", 0x26);
            else if (c.Status == "missing") chip = Bits.Chip("Missing", "#E05A64", "#E05A64", 0x30);
            else chip = Bits.Chip(c.Status == "duplicate" ? "Repeated" : "Can't read", "#E05A64", "#E05A64", 0x30);
            if (c.Note != null) chip.ToolTip = c.Note;
            chip.VerticalAlignment = VerticalAlignment.Center; chip.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(chip, Dock.Right); row.Children.Add(chip);
            var face = c.Faces.FirstOrDefault();
            var who = new StackPanel { Width = 200, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var nm = Bits.T(face != null ? face.Family + " " + face.Style + (c.Faces.Count > 1 ? " +" + (c.Faces.Count - 1) : "") : Path.GetFileName(c.File), 12, "Text", FontWeights.SemiBold); nm.ToolTip = c.File; who.Children.Add(nm);
            who.Children.Add(Bits.Muted(Path.GetFileName(c.File)));
            DockPanel.SetDock(who, Dock.Left); row.Children.Add(who);
            if (face != null) { var pv = FaceFonts.Preview(face, text, 22, false); pv.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(new Border { Child = pv, Height = 36, ClipToBounds = true }); }
            else { var m = Bits.Muted(c.Note ?? ""); m.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(m); }
            if (!c.CanLoad && !loaded.Contains(c.File)) row.Opacity = 0.8;
            return row;
        }
        void ToggleSet(ActivationSet s, bool on)
        {
            C.SwitchSet(s, on, problem =>
            {
                if (problem != null) C.Say(problem);
                else C.Say(on ? "\"" + s.Name + "\" is on: " + (s.Note ?? "") + " Apps that were already open may need a restart to show the fonts." : "\"" + s.Name + "\" is off - its fonts are unloaded.");
                if (Page == "sets") Rebuild();
            });
        }
        void SetMenu(FrameworkElement anchor, ActivationSet s)
        {
            var cm = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            var ren = new MenuItem { Header = "Rename..." }; ren.Click += (o, e) => RenameSet(s); cm.Items.Add(ren);
            var miss = new MenuItem { Header = "Remove missing files" };
            miss.Click += (o, e) => { int n = C.Sets.RemoveMissing(s.Name, f => C.Store.Exists(f)); C.Say(n == 0 ? "Every file in \"" + s.Name + "\" is still there." : "Took " + Fmt.Count(n, "missing file") + " out of \"" + s.Name + "\"."); C.Fire(); Rebuild(); };
            cm.Items.Add(miss);
            cm.Items.Add(new Separator());
            var del = new MenuItem { Header = "Delete set..." };
            del.Click += (o, e) =>
            {
                var d = new ConfirmDialog("Delete \"" + s.Name + "\"?", "The set is removed from Hallow Fonts" + (s.On ? " and its fonts are switched off" : "") + ". The font files themselves stay where they are.", null, "Delete set", null, false) { Owner = this };
                if (C.SnapMode) return;
                d.ShowDialog(); if (!d.Result) return;
                C.DeleteSet(s); C.Say("Deleted the set \"" + s.Name + "\" (its font files weren't touched)."); Rebuild();
            };
            cm.Items.Add(del);
            cm.IsOpen = true;
        }
        void NewSet(List<string> files)
        {
            if (C.SnapMode) return;
            var d = new InputDialog("New activation set", "A name for the set (for example \"Client X brand\" or \"Poster project\").", "") { Owner = this };
            d.ShowDialog();
            if (string.IsNullOrWhiteSpace(d.Value)) return;
            var s = C.Sets.Create(d.Value); if (s == null) return;
            if (files != null) C.Sets.AddFiles(s.Name, files);
            C.Fire(); Go("sets");
        }
        void RenameSet(ActivationSet s)
        {
            var d = new InputDialog("Rename set", "A new name for \"" + s.Name + "\".", s.Name) { Owner = this };
            d.ShowDialog();
            if (string.IsNullOrWhiteSpace(d.Value)) return;
            var old = s.Name;
            if (!C.Sets.Rename(old, d.Value)) { MessageBox.Show(this, "There's already a set with that name.", "Hallow Fonts"); return; }
            if (openSets.Remove(old)) openSets.Add(s.Name);
            C.Fire(); Rebuild();
        }
        void AddSetFiles(ActivationSet s)
        {
            if (C.SnapMode) return;
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Add fonts to \"" + s.Name + "\" (nothing is installed)", Filter = "Fonts (*.ttf;*.otf;*.ttc;*.otc;*.woff)|*.ttf;*.otf;*.ttc;*.otc;*.woff", Multiselect = true };
            if (d.ShowDialog(this) != true) return;
            AddedToSet(s, C.Sets.AddFiles(s.Name, d.FileNames));
        }
        void AddSetFolder(ActivationSet s)
        {
            if (C.SnapMode) return;
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Add the fonts in a folder (and its sub-folders) to \"" + s.Name + "\". Nothing is installed.", ShowNewFolderButton = false })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                int skipped; var files = LooseFonts.Scan(d.SelectedPath, out skipped);
                AddedToSet(s, C.Sets.AddFiles(s.Name, files));
            }
        }
        void AddedToSet(ActivationSet s, int n)
        {
            C.Say(n == 0 ? "Nothing new to add to \"" + s.Name + "\"." : "Added " + Fmt.Count(n, "file") + " to \"" + s.Name + "\"." + (s.On ? " Switch it off and on again to load them." : ""));
            Rebuild();
        }
        // Preview > "Save as set...": the ticked files, or every readable file when nothing is ticked
        public List<string> LooseForSet()
        {
            var ticked = C.Loose.Verdicts.Where(v => C.Loose.Ticked.Contains(v.Source)).Select(v => v.Source).ToList();
            if (ticked.Count > 0) return ticked;
            return C.Loose.Verdicts.Where(v => v.Status != "notfont").Select(v => v.Source).ToList();
        }
        void SaveLooseAsSet()
        {
            var files = LooseForSet();
            if (files.Count == 0) { C.Say("There's no readable font here to keep as a set."); return; }
            if (C.SnapMode) return;
            var name = C.Loose.Folder != null ? Path.GetFileName(C.Loose.Folder.TrimEnd('\\')) : "";
            var d = new InputDialog("Save as an activation set", "A name for the set. It keeps " + Fmt.Count(files.Count, "font file") + (C.Loose.Ticked.Count > 0 ? " (the ticked ones)" : "") + " - nothing is installed; switch it on in Sets.", name) { Owner = this };
            d.ShowDialog();
            if (string.IsNullOrWhiteSpace(d.Value)) return;
            int n = C.Sets.AddFiles(d.Value, files);
            C.Say("Saved " + Fmt.Count(n, "font") + " in the set \"" + d.Value.Trim() + "\". Switch it on in Sets.");
            C.Fire(); Rebuild();
        }

        // ================================================================ history + undo
        UIElement HistoryPage()
        {
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            var clear = C.Hist.Entries.Count > 0 ? Ui.Ghost("Clear history...", "Empty the list (removed fonts stay in the Recycle Bin)", ClearHistory) : null;
            var head = Bits.Header("History", "What Hallow Fonts installed and removed, newest first. Undo puts it back: an install is removed again (to the Recycle Bin), a removed font comes back from the copy Hallow Fonts kept. Ctrl+Z undoes the last change.", clear);
            DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            if (C.Hist.Entries.Count == 0)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 40, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 520 };
                var ic = Bits.Ic("clock-rotate-left", 34, Ui.Res("Muted")); ic.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(ic);
                var t = Bits.T("Nothing installed or removed yet", 15, "Text", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 12, 0, 4); sp.Children.Add(t);
                var m = Bits.Wrap("Fonts you install or remove with Hallow Fonts show up here, each with Undo.", "Muted"); m.TextAlignment = TextAlignment.Center; sp.Children.Add(m);
                dock.Children.Add(sp);
                return dock;
            }
            var rows = C.Hist.Entries.Select(e => (IRow)new LambdaRow(() => HistoryRow(e))).ToList();
            var list = Virtual.List(rows); list.Margin = new Thickness(0, 0, -14, 0); list.Padding = new Thickness(0, 0, 14, 16);
            dock.Children.Add(list);
            return dock;
        }
        public static string When(HistoryEntry e)
        {
            var t = e.Time; if (t == DateTime.MinValue) return "-";
            return Fmt.Ago(t) + ", " + t.ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture);
        }
        UIElement HistoryRow(HistoryEntry e)
        {
            var dp = new DockPanel();
            var kind = e.Kind;
            var ic = Bits.Ic(kind == "install" ? "download" : kind == "update" ? "arrows-rotate" : "trash-can", 15, e.Undone ? Ui.Res("Muted") : Ui.Res("Text"));
            ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = new Thickness(2, 3, 14, 0); DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
            var u = e.Undone ? null : C.UndoFor(e);
            FrameworkElement right;
            if (e.Undone) right = Bits.Chip("Undone", "#8F88A0", "#8F88A0", 0x26);
            else
            {
                var b = Ui.Ghost("Undo", u.Why ?? UndoTip(e, u), () => UndoEntry(e)); b.IsEnabled = u.Why == null && !C.Busy;
                ToolTipService.SetShowOnDisabled(b, true); right = b;
            }
            right.VerticalAlignment = VerticalAlignment.Top; right.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(right, Dock.Right); dp.Children.Add(right);
            var sp = new StackPanel();
            sp.Children.Add(Bits.T(e.Title, 13, e.Undone ? "Muted" : "Text", FontWeights.SemiBold));
            var parts = new List<string> { When(e) };
            if (e.Installed.Count > 0) parts.Add(Fmt.Count(e.Installed.Count, "file") + " installed");
            if (e.Removed.Count > 0) parts.Add(Fmt.Count(e.Removed.Count, "file") + " removed");
            if (e.Undone && e.UndoneWhen != null) { DateTime t; if (DateTime.TryParse(e.UndoneWhen, CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) parts.Add("undone " + Fmt.Ago(t)); }
            var meta = Bits.Muted(string.Join("  -  ", parts)); meta.Margin = new Thickness(0, 2, 0, 4); sp.Children.Add(meta);
            var items = e.Installed.Select(i => "+  " + i.Label + "   " + Path.GetFileName(i.File ?? "")).Concat(e.Removed.Select(i => "-  " + i.Label + "   " + Path.GetFileName(i.File ?? "") + (i.Scope == FontSource.System ? " (system)" : ""))).ToList();
            foreach (var line in items.Take(4)) { var t = Bits.Muted(line); t.FontSize = 11.5; sp.Children.Add(t); }
            if (items.Count > 4) { var t = Bits.Muted("... and " + (items.Count - 4) + " more"); t.FontSize = 11.5; sp.Children.Add(t); }
            if (!e.Undone && u != null && u.Why != null) { var w = Bits.Muted("Can't undo: " + u.Why); w.TextWrapping = TextWrapping.Wrap; w.Margin = new Thickness(0, 4, 0, 0); w.FontStyle = FontStyles.Italic; sp.Children.Add(w); }
            dp.Children.Add(sp);
            var card = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 12, 12), Margin = new Thickness(0, 0, 0, 8), Child = dp };
            if (e.Undone) card.Opacity = 0.8;
            return card;
        }
        static string UndoTip(HistoryEntry e, History.UndoPlan u)
        {
            var bits = new List<string>();
            if (u.ToRemove.Count > 0) bits.Add("remove what it installed (to the Recycle Bin)");
            if (u.ToRestore.Count > 0) bits.Add("put back " + Fmt.Count(u.ToRestore.Count, "removed font file") + " from the copy Hallow Fonts kept");
            return "Undo: " + string.Join(", then ", bits);
        }
        public void UndoLast()
        {
            var e = C.LastUndoable();
            if (e == null) { C.Say("Nothing to undo."); return; }
            UndoEntry(e);
        }
        public void UndoEntry(HistoryEntry e)
        {
            if (C.Busy) { C.Say("Hallow Fonts is still busy with the last change."); return; }
            var u = C.UndoFor(e);
            if (u.Why != null) { C.Say("Can't undo \"" + e.Title + "\": " + u.Why); return; }
            if (u.ToRemove.Count == 0) { if (u.Notes.Count > 0) C.Say(string.Join(". ", u.Notes) + "."); C.UndoRestore(e, u); return; }
            var plan = C.UndoRemovePlan(e, u);
            var lines = plan.Steps.Where(s => s.Kind == StepKind.DeleteFile).Select(s => Path.GetFileName(s.Path)).Concat(u.Notes).ToList();
            var d = new ConfirmDialog("Undo \"" + e.Title + "\"?", "What it installed is removed for your account (the files go to the Recycle Bin)" + (u.ToRestore.Count > 0 ? ", then the install dialog puts back the fonts it replaced." : "."), lines, "Undo", null, false) { Owner = this };
            if (C.SnapMode) return;
            d.ShowDialog();
            if (!d.Result) return;
            var restore = u.ToRestore.ToList();
            C.Run(plan, false, problem =>
            {
                var removed = plan.Steps.Count(s => s.Ok && s.Kind == StepKind.DeleteFile);
                C.Say(problem == null ? "Undone: removed " + Fmt.Count(removed, "file") + " (in the Recycle Bin)." : "Undo didn't finish: " + problem.Replace("\n", " "));
                if (problem == null && restore.Count > 0) C.Reload(() => C.OpenInstall(restore, e.Id));
            });
        }
        void ClearHistory()
        {
            if (C.SnapMode) return;
            var d = new ConfirmDialog("Clear history?", "The list is emptied and the copies Hallow Fonts kept of removed fonts are deleted, so those removals can't be undone from here any more. Fonts already in the Recycle Bin stay there. No installed font is touched.", null, "Clear history", null, false) { Owner = this };
            d.ShowDialog();
            if (!d.Result) return;
            int n = C.Hist.Clear(); C.Say("History cleared (" + Fmt.Count(n, "change") + ")."); Rebuild();
        }
    }
}
