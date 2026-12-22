// Hallow Fonts - the window: the font grid (live previews in each font, your own sample text, size slider, search, filters),
// favourites / recently installed / collections, a family's detail page (styles, metadata, every character with copy), compare
// (2-4 side by side), duplicates (keep the newest), settings. All built in code; colours come from Theme.xaml (light / dark + accent).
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
using System.Windows.Threading;

namespace HallowFonts
{
    public class MainWindow : Window
    {
        readonly Controller C; public bool ClosingForQuit;
        public string Page = "fonts";            // fonts | favourites | recent | collection | duplicates | compare | detail | settings
        public string CollectionName;
        public string Search = "", ClassFilter = "all", SourceFilter = "all"; public bool VariableOnly;
        public FontGroup Detail; public FontFace DetailFace; public int SelectedChar = -1; string detailBack = "fonts";
        public string CharQuery = "";            // 1.2: the character map's search
        public double[] AxisValues; FontFace axisFace;   // 1.2: where the axis sliders are (user units, in fvar's axis order)
        public double? ForceWidth;               // --snap: the width the page is drawn at
        ItemsControl grid; int gridCols; TextBlock gridCount; TextBox searchBox;
        readonly DispatcherTimer gridSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };

        public MainWindow(Controller c)
        {
            C = c; Title = "Hallow Fonts"; Width = 1240; Height = 800; MinWidth = 900; MinHeight = 580;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            AllowDrop = true;
            gridSoon.Tick += (s, e) => { gridSoon.Stop(); RefreshGrid(); };
            Rebuild();
            c.Changed += () => { if (!c.SnapMode) Dispatcher.BeginInvoke(new Action(Refresh)); };
            Closing += (s, e) =>
            {
                if (ClosingForQuit) return;
                if (C.Busy && MessageBox.Show(this, "A font install or removal is still running. Close anyway?", "Hallow Fonts", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { e.Cancel = true; return; }
                e.Cancel = true; Dispatcher.BeginInvoke(new Action(C.Quit));   // 1.2.1: after Closing is over - Quit closes this window itself, which WPF refuses while it is closing (the crash on quit)
            };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.F5) C.Reload(null);
                else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { if (searchBox == null) Go("fonts"); if (searchBox != null) searchBox.Focus(); }
                else if (e.Key == Key.Escape && Page == "detail") Go(detailBack);
            };
            DragOver += (s, e) => { e.Effects = (DropPreviews ? DroppedPaths(e.Data).Count : FontFiles(e.Data).Count) > 0 ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) =>
            {
                if (DropPreviews) { var p = DroppedPaths(e.Data); if (p.Count > 0) C.PreviewFiles(p, Page == "preview"); return; }   // 1.3: drop-to-preview installs nothing
                var f = FontFiles(e.Data); if (f.Count > 0) C.OpenInstall(f);
            };
            SizeChanged += (s, e) => { if (grid != null && Cols() != gridCols) RefreshGrid(); else if (Page == "detail" || Page == "compare") Rebuild(); };
        }
        public static List<string> FontFiles(IDataObject d)
        {
            try
            {
                var f = d.GetData(DataFormats.FileDrop) as string[];
                return f == null ? new List<string>() : f.Where(OpenType.IsInstallable).ToList();
            }
            catch { return new List<string>(); }
        }
        // 1.3: drops preview (install nothing) on the Preview page, and everywhere when "drop to preview" is on
        public bool DropPreviews { get { return Page == "preview" || C.S.DropToPreview; } }
        public static List<string> DroppedPaths(IDataObject d)
        {
            try
            {
                var f = d.GetData(DataFormats.FileDrop) as string[];
                return f == null ? new List<string>() : f.Where(p => Directory.Exists(p) || OpenType.IsInstallable(p)).ToList();
            }
            catch { return new List<string>(); }
        }
        public void Bring() { if (C.Headless || C.SnapMode) return; if (WindowState == System.Windows.WindowState.Minimized) WindowState = System.Windows.WindowState.Normal; Show(); Activate(); }
        public void Go(string page) { if (page != "detail") { searchBox = null; } Page = page; Rebuild(); }
        public void GoCollection(string name) { CollectionName = name; Go("collection"); }
        void Refresh() { if (Page == "fonts" || Page == "favourites" || Page == "recent" || Page == "collection") { RebuildKeepSearchFocus(); } else Rebuild(); }
        void RebuildKeepSearchFocus()
        {
            bool focus = searchBox != null && searchBox.IsKeyboardFocused; int caret = focus ? searchBox.CaretIndex : 0;
            Rebuild();
            if (focus && searchBox != null) { searchBox.Focus(); searchBox.CaretIndex = caret; }
        }
        double PageWidth { get { var w = ForceWidth ?? (ActualWidth > 0 ? ActualWidth - 16 : Width); return Math.Max(500, w - 48); } }   // v1.1: no sidebar any more

        public void Rebuild()
        {
            Ui.Prepare(this);
            grid = null; gridCount = null;
            // v1.1: text tabs along the top (collections in their own menu, settings behind the gear), a slim status bar at the bottom
            var right = new DockPanel { LastChildFill = true };
            var top = Nav(); DockPanel.SetDock(top, Dock.Top); right.Children.Add(top);
            var bar = StatusBar(); DockPanel.SetDock(bar, Dock.Bottom); right.Children.Add(bar);
            if (!string.IsNullOrEmpty(C.Message)) { var m = MessageBar(C.Message, () => C.Say(null)); DockPanel.SetDock(m, Dock.Top); right.Children.Add(m); }
            UIElement body;
            switch (Page)
            {
                case "detail": body = Detail != null ? DetailPage() : FontsPage(); break;
                case "compare": body = ComparePage(); break;
                case "duplicates": body = DuplicatesPage(); break;
                case "preview": body = PreviewPage(); break;
                case "settings": body = SettingsPage(); break;
                default: body = FontsPage(); break;
            }
            right.Children.Add(body);
            Content = right;
        }

        Border MessageBar(string text, Action close)
        {
            var g = new DockPanel();
            var x = Ui.IconBtn("x", "Dismiss", close); DockPanel.SetDock(x, Dock.Right); g.Children.Add(x);
            var ic = Bits.Ic("circle-info", 15, Accent.Brush); ic.Margin = new Thickness(0, 0, 10, 0); DockPanel.SetDock(ic, Dock.Left); g.Children.Add(ic);
            var tb = Bits.Wrap(text, "Text"); tb.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(tb);
            return new Border { Child = g, Background = Ui.Res("Panel"), Padding = new Thickness(24, 8, 16, 8) };
        }

        // ================================================================ navigation
        // v1.1: the top bar - the app's name, text tabs (accent underline on the open page), a Collections menu, the settings gear
        UIElement Nav()
        {
            var g = new Grid { Height = 52 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(new Image { Source = Program.AppIcon(), Width = 22, Height = 22, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center });
            brand.Children.Add(Bits.T("Hallow Fonts", 14, "Text", FontWeights.SemiBold));
            g.Children.Add(brand);
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, ClipToBounds = true };
            var vis = C.Visible;
            tabs.Children.Add(NavItem("fonts", "All fonts", vis.Count.ToString("N0", CultureInfo.InvariantCulture)));
            tabs.Children.Add(NavItem("favourites", "Favourites", vis.Count(f => C.Coll.IsFavourite(f.Name)).ToString()));
            tabs.Children.Add(NavItem("recent", "Recent", vis.Count(f => Catalog.Recent(f, Fmt.Now)).ToString()));
            tabs.Children.Add(NavItem("duplicates", "Duplicates", C.Dups.Count.ToString()));
            tabs.Children.Add(NavItem("compare", "Compare", C.Compare.Count + "/4"));
            tabs.Children.Add(NavItem("preview", "Preview", C.Loose.Files.Count > 0 ? C.Loose.Files.Count.ToString("N0", CultureInfo.InvariantCulture) : null));   // 1.3
            tabs.Children.Add(CollectionsTab());
            Grid.SetColumn(tabs, 1); g.Children.Add(tabs);
            var gear = new ToggleButton { Content = "Settings", Tag = "icon", Style = Ui.St("Ghost"), Padding = new Thickness(9, 8, 9, 8), ToolTip = "Settings", IsChecked = Page == "settings", Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            gear.Click += (s, e) => Go("settings");
            System.Windows.Automation.AutomationProperties.SetName(gear, "Settings");
            Grid.SetColumn(gear, 2); g.Children.Add(gear);
            return new Border { Background = Ui.Res("Bg"), Child = g };
        }
        ToggleButton Tab(string label, string count, bool on)
        {
            var tb = new TextBlock(); tb.Inlines.Add(new System.Windows.Documents.Run(label));
            if (count != null) tb.Inlines.Add(new System.Windows.Documents.Run("  " + count) { FontWeight = FontWeights.Normal, Foreground = Ui.Res("Muted") });
            var b = new ToggleButton { Content = tb, Style = Ui.St("Tab"), IsChecked = on };
            System.Windows.Automation.AutomationProperties.SetName(b, label);
            return b;
        }
        UIElement NavItem(string page, string label, string count)
        {
            bool on = Page == page || (Page == "detail" && detailBack == page);
            var b = Tab(label, count, on);
            b.Click += (s, e) => Go(page);
            return b;
        }
        // the collections (was a list in the sidebar): one tab with a menu - open one, new, and rename / delete the open one
        UIElement CollectionsTab()
        {
            bool on = Page == "collection" || (Page == "detail" && detailBack == "collection");
            var b = Tab(on && CollectionName != null ? CollectionName : "Collections", on && CollectionName != null ? C.Coll.Collections.Where(x => x.Name == CollectionName).Select(x => x.Families.Count(f => C.Find(f) != null).ToString()).FirstOrDefault() : C.Coll.Collections.Count.ToString(), on);
            ((TextBlock)b.Content).Inlines.Add(new System.Windows.Documents.Run("  ▾") { FontSize = 10, FontWeight = FontWeights.Normal, Foreground = Ui.Res("Muted") });
            b.ToolTip = "Collections";
            b.Click += (s, e) =>
            {
                b.IsChecked = on;
                var cm = new ContextMenu { PlacementTarget = b, Placement = PlacementMode.Bottom };
                foreach (var col in C.Coll.Collections)
                {
                    var name = col.Name;
                    var mi = new MenuItem { Header = name + "  (" + col.Families.Count(f => C.Find(f) != null) + ")", IsCheckable = true, IsChecked = Page == "collection" && CollectionName == name };
                    mi.Click += (s2, e2) => GoCollection(name); cm.Items.Add(mi);
                }
                if (C.Coll.Collections.Count > 0) cm.Items.Add(new Separator());
                var nb = new MenuItem { Header = "New collection..." }; nb.Click += (s2, e2) => NewCollection(null); cm.Items.Add(nb);
                if (Page == "collection" && CollectionName != null)
                {
                    var cur = CollectionName;
                    var ren = new MenuItem { Header = "Rename \"" + cur + "\"..." }; ren.Click += (s2, e2) => RenameCollection(cur); cm.Items.Add(ren);
                    var del = new MenuItem { Header = "Delete \"" + cur + "\"" }; del.Click += (s2, e2) => { C.Coll.Delete(cur); if (Page == "collection" && CollectionName == cur) Page = "fonts"; C.Fire(); Rebuild(); }; cm.Items.Add(del);
                }
                cm.IsOpen = true;
            };
            return b;
        }
        // v1.1: the slim status bar (was the sidebar's foot): how many styles and files, the version
        UIElement StatusBar()
        {
            var dp = new DockPanel { Margin = new Thickness(20, 0, 20, 0) };
            var v = Bits.Muted("v" + Program.Version + (C.Store.IsFake && !C.SnapMode ? " - test store" : "")); v.FontSize = 11; DockPanel.SetDock(v, Dock.Right); dp.Children.Add(v);
            var info = Bits.Muted(C.Loading ? "Reading fonts..." : Fmt.Count(C.Cat.Faces.Count(f => !f.Bitmap), "style") + " in " + Fmt.Count(C.Cat.Files, "file"));
            info.FontSize = 11; dp.Children.Add(info);
            return new Border { Background = Ui.Res("Panel"), Height = 28, Child = dp };
        }
        public void NewCollection(string addFamily)
        {
            if (C.SnapMode) return;
            var d = new InputDialog("New collection", "A name for the collection (for example \"Logos\" or \"Client X\").", "") { Owner = this };
            d.ShowDialog();
            if (string.IsNullOrWhiteSpace(d.Value)) return;
            C.Coll.Create(d.Value); if (addFamily != null) C.Coll.Add(d.Value, addFamily);
            C.Fire(); Rebuild();
        }
        void RenameCollection(string name)
        {
            var d = new InputDialog("Rename collection", "A new name for \"" + name + "\".", name) { Owner = this };
            d.ShowDialog();
            if (string.IsNullOrWhiteSpace(d.Value)) return;
            if (!C.Coll.Rename(name, d.Value)) { MessageBox.Show(this, "There's already a collection with that name.", "Hallow Fonts"); return; }
            if (CollectionName == name) CollectionName = d.Value;
            C.Fire(); Rebuild();
        }

        // ================================================================ the font grid
        public List<FontGroup> Filtered()
        {
            IEnumerable<FontGroup> l = C.Visible;
            switch (Page)
            {
                case "favourites": l = l.Where(g => C.Coll.IsFavourite(g.Name)); break;
                case "recent": l = l.Where(g => Catalog.Recent(g, Fmt.Now)).OrderByDescending(g => g.Added); break;
                case "collection": l = l.Where(g => C.Coll.Contains(CollectionName, g.Name)); break;
            }
            l = l.Where(g => Catalog.Matches(g, Search));
            if (ClassFilter != "all") l = l.Where(g => g.Class.ToString().ToLowerInvariant() == ClassFilter);
            if (VariableOnly) l = l.Where(g => g.Variable);
            if (SourceFilter == "user") l = l.Where(g => g.HasUser); else if (SourceFilter == "system") l = l.Where(g => g.HasSystem);
            return l.ToList();
        }
        const double CardMin = 290, Gap = 12;
        int Cols() { return Math.Max(1, (int)((PageWidth - 14 + Gap) / (CardMin + Gap))); }
        UIElement FontsPage()
        {
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            string title = "All fonts", sub;
            switch (Page)
            {
                case "favourites": title = "Favourites"; break;
                case "recent": title = "Recently installed"; break;
                case "collection": title = CollectionName ?? "Collection"; break;
            }
            var fams = C.Visible;
            if (Page == "fonts") sub = Fmt.Count(fams.Count, "family") + " - " + Fmt.Count(fams.Sum(g => g.Faces.Count), "style") + (C.S.DropToPreview ? ". Drop font files or a folder here to preview them (nothing is installed)." : ". Drop .ttf / .otf / .ttc files here to install them.");
            else if (Page == "favourites") sub = "Families you starred.";
            else if (Page == "recent") sub = "Installed in the last 30 days, newest first.";
            else sub = "Your collection. Add fonts from a font's page (Add to collection).";
            var install = Bits.Accent("Install fonts...", "Pick .ttf / .otf / .ttc files to install for you (no admin)", PickAndInstall);
            var head = Bits.Header(title, sub, install); DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);

            // search | sample text | size
            var bar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sg = new Grid();
            searchBox = new TextBox { Style = Ui.St("Search"), Text = Search, ToolTip = "Search by name, style, designer (Ctrl+F)" };
            searchBox.TextChanged += (s, e) => { Search = searchBox.Text; gridSoon.Stop(); gridSoon.Start(); };
            sg.Children.Add(searchBox);
            var mag = Bits.Ic("magnifying-glass", 13, Ui.Res("Muted")); mag.HorizontalAlignment = HorizontalAlignment.Left; mag.Margin = new Thickness(12, 0, 0, 0); mag.IsHitTestVisible = false; sg.Children.Add(mag);
            if (Search.Length == 0) { var ph = Bits.Muted("Search fonts"); ph.Margin = new Thickness(36, 0, 0, 0); ph.IsHitTestVisible = false; ph.FontSize = 13; sg.Children.Add(ph); searchBox.TextChanged += (s, e) => ph.Visibility = searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; }
            bar.Children.Add(sg);
            var sample = SampleBox(); sample.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(sample, 1); bar.Children.Add(sample);
            var size = SizeSlider(); size.Margin = new Thickness(14, 0, 0, 0); Grid.SetColumn(size, 2); bar.Children.Add(size);
            DockPanel.SetDock(bar, Dock.Top); dock.Children.Add(bar);

            // filters
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var cf in new[] { "all", "serif", "sans", "mono", "script", "display", "symbol" })
            {
                var k = cf; var label = cf == "all" ? "All" : Catalog.ClassLabel((FontClass)Enum.Parse(typeof(FontClass), cf, true));
                chips.Children.Add(Bits.ChipBtn(label, ClassFilter == cf, () => { ClassFilter = k; RebuildKeepSearchFocus(); }));
            }
            chips.Children.Add(new Border { Width = 1, Height = 22, Background = Ui.Res("Line"), Margin = new Thickness(6, 4, 12, 10) });
            chips.Children.Add(Bits.ChipBtn("Variable", VariableOnly, () => { VariableOnly = !VariableOnly; RebuildKeepSearchFocus(); }));
            chips.Children.Add(Bits.ChipBtn("Per-user", SourceFilter == "user", () => { SourceFilter = SourceFilter == "user" ? "all" : "user"; RebuildKeepSearchFocus(); }));
            chips.Children.Add(Bits.ChipBtn("System", SourceFilter == "system", () => { SourceFilter = SourceFilter == "system" ? "all" : "system"; RebuildKeepSearchFocus(); }));
            gridCount = Bits.Muted(""); gridCount.Margin = new Thickness(10, 6, 0, 0); gridCount.VerticalAlignment = VerticalAlignment.Top; chips.Children.Add(gridCount);
            DockPanel.SetDock(chips, Dock.Top); dock.Children.Add(chips);

            grid = Virtual.List(new IRow[0]);
            grid.Margin = new Thickness(0, 0, -14, 0); grid.Padding = new Thickness(0, 0, 14, 16);
            dock.Children.Add(grid);
            RefreshGrid();
            return dock;
        }
        TextBox SampleBox()
        {
            var t = new TextBox { Style = Ui.St("Field"), Text = C.S.SampleText, ToolTip = "Your sample text - every preview shows it", Height = 34 };
            t.TextChanged += (s, e) => { C.S.SampleText = t.Text; SaveSoon(); gridSoon.Stop(); gridSoon.Start(); if (Page == "compare" || Page == "detail" || Page == "preview") { compareSoon.Stop(); compareSoon.Start(); } };
            return t;
        }
        DispatcherTimer compareSoonT;
        DispatcherTimer compareSoon
        {
            get
            {
                if (compareSoonT == null)
                {
                    compareSoonT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                    compareSoonT.Tick += (s, e) => { compareSoonT.Stop(); var f = Keyboard.FocusedElement as TextBox; var caret = f != null ? f.CaretIndex : 0; Rebuild(); if (f != null && focusSample != null) { focusSample.Focus(); focusSample.CaretIndex = caret; } };
                }
                return compareSoonT;
            }
        }
        TextBox focusSample;
        FrameworkElement SizeSlider()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var ic = Bits.Ic("text-width", 13, Ui.Res("Muted")); ic.Margin = new Thickness(0, 0, 8, 0); sp.Children.Add(ic);
            var sl = new Slider { Style = Ui.St("HFader"), Minimum = 12, Maximum = 96, Value = C.S.PreviewSize, Width = 150, Foreground = Accent.FillBrush, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Preview size" };
            var lbl = Bits.T(Math.Round(C.S.PreviewSize) + " px", 12, "Muted", FontWeights.Normal); lbl.Width = 44; lbl.Margin = new Thickness(10, 0, 0, 0); lbl.TextAlignment = TextAlignment.Right;
            sl.ValueChanged += (s, e) =>
            {
                C.S.PreviewSize = Math.Round(sl.Value); lbl.Text = C.S.PreviewSize + " px"; SaveSoon();
                if (grid != null) { gridSoon.Stop(); gridSoon.Start(); }
                else if (Page == "compare" || Page == "preview") { compareSoon.Stop(); compareSoon.Start(); }
            };
            sp.Children.Add(sl); sp.Children.Add(lbl);
            return sp;
        }
        DispatcherTimer saveSoon;
        void SaveSoon()
        {
            if (C.SnapMode) return;
            if (saveSoon == null) { saveSoon = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) }; saveSoon.Tick += (s, e) => { saveSoon.Stop(); C.S.Save(); }; }
            saveSoon.Stop(); saveSoon.Start();
        }
        public void RefreshGrid()
        {
            if (grid == null) return;
            var list = Filtered();
            gridCols = Cols();
            double avail = PageWidth - 14;
            double cw = Math.Floor((avail - Gap * (gridCols - 1)) / gridCols);
            double size = C.S.PreviewSize; string sample = string.IsNullOrEmpty(C.S.SampleText) ? "The quick brown fox" : C.S.SampleText;
            var rows = new List<IRow>();
            for (int i = 0; i < list.Count; i += gridCols)
            {
                var part = list.Skip(i).Take(gridCols).ToList();
                rows.Add(new LambdaRow(() => CardRow(part, cw, size, sample)));
            }
            grid.ItemsSource = rows;
            if (gridCount != null) gridCount.Text = list.Count == fams() ? "" : Fmt.Count(list.Count, "family") + " shown";
            if (list.Count == 0)
            {
                var msg = Page == "favourites" && Search.Length == 0 ? "No favourites yet - star a font to keep it here." : Page == "collection" && Search.Length == 0 ? "This collection is empty." : Page == "recent" && Search.Length == 0 ? "No fonts were installed in the last 30 days." : "No fonts match.";
                grid.ItemsSource = new List<IRow> { new LambdaRow(() => { var t = Bits.Muted(msg); t.FontSize = 13; t.Margin = new Thickness(4, 20, 0, 0); return t; }) };
            }
        }
        int fams() { return Page == "fonts" ? C.Visible.Count : -1; }
        UIElement CardRow(List<FontGroup> part, double cw, double size, string sample)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, Gap) };
            for (int i = 0; i < part.Count; i++) { var c = Card(part[i], cw, size, sample); if (i > 0) c.Margin = new Thickness(Gap, 0, 0, 0); sp.Children.Add(c); }
            return sp;
        }
        FrameworkElement Card(FontGroup g, double w, double size, string sample)
        {
            var main = g.Main;
            var dp = new DockPanel();
            // name + star + compare
            var top = new DockPanel();
            var fav = C.Coll.IsFavourite(g.Name);
            var star = new Button { Content = "Favourite", Tag = "icon", Style = Ui.St("Flat"), Padding = new Thickness(6), ToolTip = fav ? "Remove from favourites" : "Add to favourites", Foreground = fav ? Accent.Brush : Ui.Res("Muted") };
            star.Click += (s, e) => { C.Coll.ToggleFavourite(g.Name); C.Fire(); if (C.SnapMode) return; RebuildKeepSearchFocus(); };
            var cmp = new CheckBox { Style = Ui.St("Tick"), IsChecked = C.InCompare(g.Name), ToolTip = "Compare (up to 4)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) };
            cmp.Click += (s, e) => { var err = C.ToggleCompare(g.Name); if (err != null) { cmp.IsChecked = false; C.Say(err); } };
            DockPanel.SetDock(cmp, Dock.Right); top.Children.Add(cmp);
            DockPanel.SetDock(star, Dock.Right); top.Children.Add(star);
            var name = Bits.T(g.Name, 13, "Text", FontWeights.SemiBold); top.Children.Add(name);
            DockPanel.SetDock(top, Dock.Top); dp.Children.Add(top);
            var meta = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            meta.Children.Add(Bits.Muted(Fmt.Count(g.StyleCount, "style") + " - " + Catalog.ClassLabel(g.Class)));
            if (g.Variable) { var c = Bits.AccentChip("Variable"); c.Margin = new Thickness(8, 0, 0, 0); meta.Children.Add(c); }
            if (g.HasUser) { var c = Bits.Chip("Per-user", "#A98BE0", "#A98BE0", 0x26); c.Margin = new Thickness(6, 0, 0, 0); meta.Children.Add(c); }
            DockPanel.SetDock(meta, Dock.Top); dp.Children.Add(meta);
            var prev = FaceFonts.Preview(main, sample, size, false);
            prev.VerticalAlignment = VerticalAlignment.Center;
            dp.Children.Add(new Border { Child = prev, Height = Math.Ceiling(size * 1.5) + 6, ClipToBounds = true });
            var card = new Border { Width = w, Background = Ui.Res("Panel"), BorderBrush = C.InCompare(g.Name) ? Ui.Res("SelLine") : Brushes.Transparent, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 8, 10, 10), Child = dp, Cursor = Cursors.Hand, ToolTip = g.Name };
            card.MouseLeftButtonUp += (s, e) =>
            {
                var src = e.OriginalSource as DependencyObject;
                for (var d = src; d != null && d != card; d = VisualTreeHelper.GetParent(d)) if (d is ButtonBase) return;
                OpenDetail(g);
            };
            card.MouseEnter += (s, e) => card.Background = Ui.Res("PanelHi");
            card.MouseLeave += (s, e) => card.Background = Ui.Res("Panel");
            return card;
        }
        void PickAndInstall()
        {
            if (C.SnapMode) return;
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Install fonts", Filter = "Fonts (*.ttf;*.otf;*.ttc;*.otc;*.woff)|*.ttf;*.otf;*.ttc;*.otc;*.woff;*.woff2", Multiselect = true };
            if (d.ShowDialog(this) == true) C.OpenInstall(d.FileNames.ToList());
        }

        // ================================================================ a family's page
        public void OpenDetail(FontGroup g)
        {
            if (Page != "detail") detailBack = Page;
            Detail = g; DetailFace = g.Main; SelectedChar = -1; CharQuery = ""; AxisValues = null; axisFace = null; Page = "detail"; searchBox = null; Rebuild();
        }
        // --snap / tests: put the axis sliders somewhere (user units, in the font's axis order)
        public void SetAxes(double[] values) { axisFace = DetailFace ?? (Detail == null ? null : Detail.Main); AxisValues = values; Rebuild(); }
        Border charPanel; Border lastCell;
        UIElement DetailPage()
        {
            var g = Detail; var f = DetailFace ?? g.Main;
            var outer = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            // header
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var back = Ui.IconBtn("Back", "Back (Esc)", () => Go(detailBack)); back.VerticalAlignment = VerticalAlignment.Top; back.Margin = new Thickness(0, 2, 12, 0);
            DockPanel.SetDock(back, Dock.Left); head.Children.Add(back);
            var acts = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var fav = C.Coll.IsFavourite(g.Name);
            var favB = Ui.Ghost("Favourite", fav ? "Remove from favourites" : "Add to favourites", () => { C.Coll.ToggleFavourite(g.Name); C.Fire(); Rebuild(); });
            favB.Content = fav ? "Favourite" : "Favourite"; if (fav) favB.Foreground = Accent.Brush;
            var colB = Ui.Ghost("Add to collection", "Put this family in a collection", null); colB.Click += (s, e) => CollectionMenu(colB, g);
            var cmpB = Ui.Ghost("Compare", C.InCompare(g.Name) ? "In compare - click to take it out" : "Add to compare (up to 4)", () => { var err = C.ToggleCompare(g.Name); if (err != null) C.Say(err); else Rebuild(); });
            if (C.InCompare(g.Name)) cmpB.Foreground = Accent.Brush;
            var expB = Ui.Ghost("Export family...", "Copy this family's font files to a folder", () => ExportFamily(g));
            var specB = Ui.Ghost("Specimen PDF...", "Save a specimen sheet of this family as a PDF (print it from any PDF viewer)", () => SaveSpecimen(g));   // 1.3
            specB.IsEnabled = !g.Bitmap;
            var core = g.Faces.All(Protected.IsCore);
            var unB = Ui.Ghost("Uninstall...", core ? "One of Windows' own fonts - Hallow Fonts never removes it" : g.HasSystem ? "System font: removing it needs the admin step" : "Remove this family (files go to the Recycle Bin)", () => UninstallFamily(g));
            unB.IsEnabled = !core && !g.Bitmap;
            foreach (var b in new[] { favB, colB, cmpB, expB, specB, unB }) { b.Margin = new Thickness(0, 0, 8, 6); acts.Children.Add(b); }
            var titles = new StackPanel();
            titles.Children.Add(new TextBlock { Text = g.Name, FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Text"), TextTrimming = TextTrimming.CharacterEllipsis });
            var chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            chips.Children.Add(Bits.Muted(Catalog.ClassLabel(g.Class) + " - " + Fmt.Count(g.StyleCount, "style") + " - " + Fmt.Count(g.Files.Count, "file") + "  "));
            if (g.Variable) chips.Children.Add(Bits.AccentChip("Variable"));
            chips.Children.Add(Space(Bits.Chip(g.HasUser && g.HasSystem ? "System + per-user" : g.HasUser ? "Per-user" : "System", "#A98BE0", "#A98BE0", 0x26)));
            if (core) chips.Children.Add(Space(Bits.Chip("Part of Windows", "#8F88A0", "#8F88A0", 0x26)));
            foreach (var cn in C.Coll.In(g.Name)) chips.Children.Add(Space(Bits.Chip(cn, "#8F88A0", "#8F88A0", 0x20)));
            titles.Children.Add(chips);
            titles.Children.Add(acts);
            head.Children.Add(titles);
            DockPanel.SetDock(head, Dock.Top); outer.Children.Add(head);

            var body = new StackPanel { Margin = new Thickness(0, 0, 14, 20) };
            // the big preview
            var big = FaceFonts.Preview(f, string.IsNullOrEmpty(C.S.SampleText) ? g.Name : C.S.SampleText, Math.Max(44, C.S.PreviewSize), true);
            big.MaxHeight = Math.Max(44, C.S.PreviewSize) * 2.8; big.Margin = new Thickness(2, 0, 0, 14);
            body.Children.Add(big);
            double wAll = PageWidth - 14;
            // 1.2: a variable face - axis sliders with a live preview, and its named styles
            if (f.Variable) { var vc = VariationCard(f, g, wAll); if (vc != null) { vc.Margin = new Thickness(0, 0, 0, 14); body.Children.Add(vc); } }
            // styles | about
            var two = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wAll < 900 ? 330 : 380) });
            var styles = new StackPanel();
            styles.Children.Add(Ui.Label("STYLES"));
            foreach (var face in g.Faces)
            {
                var ff = face; bool sel = ff == f;
                var row = new DockPanel();
                var nm = Bits.T(ff.Style + (ff.Source == FontSource.User && g.HasSystem ? "  (per-user)" : ""), 11.5, sel ? "Text" : "Muted", sel ? FontWeights.SemiBold : FontWeights.Normal); nm.Width = 150; nm.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(nm, Dock.Left); row.Children.Add(nm);
                var pv = FaceFonts.Preview(ff, string.IsNullOrEmpty(C.S.SampleText) ? g.Name : C.S.SampleText, 22, false); pv.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(new Border { Child = pv, Height = 38, ClipToBounds = true });
                var rb = new Border { Child = row, Padding = new Thickness(10, 3, 10, 3), CornerRadius = new CornerRadius(8), Background = sel ? Ui.Res("SelBg") : Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = ff.FullName };
                rb.MouseLeftButtonUp += (s, e) => { DetailFace = ff; SelectedChar = -1; Rebuild(); };
                styles.Children.Add(rb);
            }
            two.Children.Add(Bits.Card(styles, new Thickness(12, 12, 12, 10)));
            var about = About(f, g); Grid.SetColumn(about, 2); two.Children.Add(about);
            body.Children.Add(two);
            // characters
            body.Children.Add(CharMap(f, wAll));
            outer.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -14, 0) });
            return outer;
        }
        static FrameworkElement Space(FrameworkElement e) { e.Margin = new Thickness(6, 0, 0, 0); return e; }

        // ---- 1.2: variable axes. Sliders for every axis in the font's fvar table (weight, width, slant, optical size ...), a preview
        // drawn from the font's own outlines at those values (VarFont.cs - WPF can't draw in-between values), and the named styles
        public System.Windows.Shapes.Path AxisPreview; public TextBlock AxisState;   // tests / snaps look at these
        Border VariationCard(FontFace f, FontGroup g, double wAll)
        {
            var vf = VarFont.Load(f.File, f.Index); if (vf == null) return null;
            if (axisFace != f || AxisValues == null || AxisValues.Length != vf.Axes.Count) { AxisValues = vf.Defaults(); axisFace = f; }
            var values = AxisValues;
            var sp = new StackPanel();
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var reset = Ui.Ghost("Reset", "Back to the font's default (" + string.Join(", ", vf.Axes.Select(a => a.Tag + " " + VarFont.Num(a.Default))) + ")", null);
            DockPanel.SetDock(reset, Dock.Right); hdr.Children.Add(reset);
            hdr.Children.Add(Ui.Label("VARIABLE AXES"));
            sp.Children.Add(hdr);
            bool narrow = wAll < 980;
            var grid = new Grid();
            if (!narrow) { grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) }); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) }); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); }
            var sliders = new StackPanel();
            var sls = new Dictionary<int, Slider>(); var vals = new Dictionary<int, TextBlock>();
            var pills = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var state = Bits.Muted(""); AxisState = state; state.Margin = new Thickness(0, 8, 0, 0); state.TextWrapping = TextWrapping.Wrap;
            double size = Math.Max(36, Math.Min(72, C.S.PreviewSize * 1.6));
            double previewW = narrow ? wAll - 2 * 16 - 28 : wAll - 2 * 16 - 340 - 28;
            var path = new System.Windows.Shapes.Path { Fill = Ui.Res("Text"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, SnapsToDevicePixels = false };
            AxisPreview = path;
            var pv = new Border { Background = Ui.Res("Bg"), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12, 14, 12), ClipToBounds = true, Child = path, MinHeight = size * 1.6 };
            var text = string.IsNullOrEmpty(C.S.SampleText) ? g.Name : C.S.SampleText;
            bool busy = false;
            Action draw = () =>
            {
                if (vf.CanDraw) { Size ext; path.Data = vf.Draw(text, values, size, Math.Max(120, previewW), out ext); path.Height = ext.Height; path.Width = Math.Max(1, ext.Width); }
                var inst = vf.InstanceAt(values);
                state.Text = (inst != null ? inst.Name + "  -  " : "Between named styles  -  ") + string.Join("   ", vf.Axes.Select((a, i) => a.Tag + " " + VarFont.Num(values[i])));
                foreach (var pb in pills.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>()) pb.IsChecked = inst != null && (string)pb.Tag == inst.Name;
            };
            for (int i = 0; i < vf.Axes.Count; i++)
            {
                var a = vf.Axes[i]; int k = i;
                if (a.Hidden) continue;
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var nm = Bits.T(a.Name, 12, "Text", FontWeights.Normal); nm.Width = 96; nm.VerticalAlignment = VerticalAlignment.Center; nm.ToolTip = a.Tag + ": " + VarFont.Num(a.Min) + " to " + VarFont.Num(a.Max) + ", default " + VarFont.Num(a.Default);
                DockPanel.SetDock(nm, Dock.Left); row.Children.Add(nm);
                var vt = Bits.T(VarFont.Num(values[k]), 12, "Muted", FontWeights.Normal); vt.Width = 44; vt.TextAlignment = TextAlignment.Right; vt.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(vt, Dock.Right); row.Children.Add(vt); vals[k] = vt;
                var sl = new Slider { Style = Ui.St("HFader"), Minimum = a.Min, Maximum = a.Max, Value = values[k], Foreground = Accent.FillBrush, VerticalAlignment = VerticalAlignment.Center, ToolTip = a.Name + " (" + a.Tag + ")", IsEnabled = vf.CanDraw,
                    SmallChange = (a.Max - a.Min) / 100, LargeChange = (a.Max - a.Min) / 10 };
                sl.ValueChanged += (s, e) => { values[k] = Math.Round(e.NewValue, a.Max - a.Min > 20 ? 0 : 1); vt.Text = VarFont.Num(values[k]); if (!busy) draw(); };
                row.Children.Add(sl); sls[k] = sl;
                sliders.Children.Add(row);
            }
            Action<double[]> setAll = to =>
            {
                busy = true;
                for (int i = 0; i < to.Length && i < values.Length; i++) { values[i] = to[i]; Slider s; if (sls.TryGetValue(i, out s)) s.Value = to[i]; TextBlock tb; if (vals.TryGetValue(i, out tb)) tb.Text = VarFont.Num(to[i]); }
                busy = false; draw();
            };
            reset.Click += (s, e) => setAll(vf.Defaults());
            // the named styles (fvar's instances)
            if (vf.Instances.Count > 0)
            {
                var lab = Ui.Label("NAMED STYLES - " + vf.Instances.Count); lab.Margin = new Thickness(0, 14, 0, 0); sliders.Children.Add(lab);
                foreach (var inst in vf.Instances)
                {
                    var it = inst; var pb = Bits.ChipBtn(inst.Name, false, () => setAll(it.Coords)); pb.Tag = inst.Name; pb.Padding = new Thickness(10, 3, 10, 3);
                    pb.ToolTip = string.Join(", ", vf.Axes.Select((a, i) => a.Tag + " " + VarFont.Num(it.Coords[i])));
                    pills.Children.Add(pb);
                }
                pills.Margin = new Thickness(0, 6, 0, 0); sliders.Children.Add(pills);
            }
            if (narrow) { sp.Children.Add(sliders); if (vf.CanDraw) { pv.Margin = new Thickness(0, 12, 0, 0); sp.Children.Add(pv); } }
            else { grid.Children.Add(sliders); if (vf.CanDraw) { Grid.SetColumn(pv, 2); pv.VerticalAlignment = VerticalAlignment.Top; grid.Children.Add(pv); } sp.Children.Add(grid); }
            if (!vf.CanDraw) sp.Children.Add(Bits.Wrap("This font's outlines are CFF2 (PostScript): Hallow Fonts lists its axes and named styles but can only draw TrueType outlines between them. The styles above show its named styles.", "Muted"));
            sp.Children.Add(state);
            draw();
            return Bits.Card(sp, new Thickness(16, 12, 16, 14));
        }
        Border About(FontFace f, FontGroup g)
        {
            var sp = new StackPanel();
            sp.Children.Add(Ui.Label("ABOUT THIS STYLE"));
            sp.Children.Add(Bits.Row2("Full name", Bits.Value(f.FullName)));
            sp.Children.Add(Bits.Row2("Designer", Bits.Value(f.Designer)));
            sp.Children.Add(Bits.Row2("Made by", Bits.Value(f.Manufacturer ?? (string.IsNullOrEmpty(f.Vendor) ? null : "Vendor ID " + f.Vendor))));
            sp.Children.Add(Bits.Row2("Version", Bits.Value(Fmt.Version(f))));
            var lic = f.License; if (lic != null && lic.Length > 260) lic = lic.Substring(0, 257).TrimEnd() + "...";
            sp.Children.Add(Bits.Row2("Licence", Bits.Value(lic)));
            if (!string.IsNullOrEmpty(f.LicenseUrl)) sp.Children.Add(Bits.Row2("Licence link", Bits.Value(f.LicenseUrl)));
            sp.Children.Add(Bits.Row2("Embedding", Bits.Value(f.Bitmap ? "-" : Catalog.Embedding(f.FsType))));
            sp.Children.Add(Bits.Row2("Format", Bits.Value(f.Format + (f.Bitmap ? "" : ", " + f.Glyphs.ToString("N0", CultureInfo.InvariantCulture) + " glyphs"))));
            if (f.Variable) sp.Children.Add(Bits.Row2("Variable axes", Bits.Value(string.Join(", ", f.Axes.Select(a => a.ToString())) + (f.Instances > 0 ? " - " + f.Instances + " named styles" : ""))));
            var chars = C.Characters(f); var scripts = Catalog.Scripts(chars);
            sp.Children.Add(Bits.Row2("Scripts", Bits.Value(scripts.Count == 0 ? "-" : string.Join(", ", scripts))));
            sp.Children.Add(Bits.Row2("Installed", Bits.Value((f.Source == FontSource.User ? "Just for you" : "For everyone (system)") + (f.Registered ? "" : " - not registered") + ", " + Fmt.Date(f.Added))));
            var path = new TextBox { Text = f.File, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = Ui.Res("Text"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(0), CaretBrush = Accent.Brush };
            sp.Children.Add(Bits.Row2("File", path));
            sp.Children.Add(Bits.Row2("Size", Bits.Value(Fmt.Size(f.Size))));
            var show = Ui.Ghost("Show file", "Show the file in File Explorer", () => C.ShowFile(f.File)); show.HorizontalAlignment = HorizontalAlignment.Left; show.Margin = new Thickness(108, 4, 0, 0);
            sp.Children.Add(show);
            return Bits.Card(sp, new Thickness(16, 12, 16, 14));
        }
        UIElement CharMap(FontFace f, double wAll)
        {
            var all = C.Characters(f).Where(cp => cp > 0x20 && (cp < 0x7F || cp > 0xA0) && cp != 0xAD && !(cp >= 0xD800 && cp <= 0xDFFF)).ToList();   // no controls / spaces
            var sp = new StackPanel();
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var title = Ui.Label(""); title.VerticalAlignment = VerticalAlignment.Center; title.Margin = new Thickness(0);
            if (all.Count == 0) { title.Text = "CHARACTERS"; hdr.Children.Add(title); sp.Children.Add(hdr); sp.Children.Add(Bits.Muted(f.Bitmap ? "Bitmap fonts have no character map here." : "No characters could be read from this font.")); return Bits.Card(sp, new Thickness(16, 12, 16, 14)); }
            // 1.2: search the map - the character, its code (U+20AC, 20ac), or words of its name
            var find = new TextBox { Style = Ui.St("Search"), Text = CharQuery, Width = 240, ToolTip = "Find a character: type it, its code (U+20AC) or its name (euro)" + (CharSearch.NamesAvailable ? "" : " - names aren't available on this PC") };
            var fg = new Grid { Width = 240, Margin = new Thickness(12, 0, 0, 0) }; fg.Children.Add(find);
            var mag = Bits.Ic("magnifying-glass", 13, Ui.Res("Muted")); mag.HorizontalAlignment = HorizontalAlignment.Left; mag.Margin = new Thickness(12, 0, 0, 0); mag.IsHitTestVisible = false; fg.Children.Add(mag);
            var ph = Bits.Muted("Find a character"); ph.Margin = new Thickness(36, 0, 0, 0); ph.IsHitTestVisible = false; ph.FontSize = 13; ph.VerticalAlignment = VerticalAlignment.Center; ph.Visibility = CharQuery.Length == 0 ? Visibility.Visible : Visibility.Collapsed; fg.Children.Add(ph);
            find.TextChanged += (s, e) => ph.Visibility = find.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            DockPanel.SetDock(fg, Dock.Right); hdr.Children.Add(fg); hdr.Children.Add(title);
            sp.Children.Add(hdr);
            var host = new ContentControl(); sp.Children.Add(host);
            Action fill = () =>
            {
                var chars = CharSearch.Find(all, CharQuery);
                title.Text = "CHARACTERS - " + (CharQuery.Trim().Length > 0 ? chars.Count.ToString("N0", CultureInfo.InvariantCulture) + " OF " : "") + all.Count.ToString("N0", CultureInfo.InvariantCulture) + " IN " + (f.Style ?? "").ToUpperInvariant();
                LastCharMatches = chars;
                if (chars.Count == 0) { host.Content = Bits.Wrap("No character here matches \"" + CharQuery.Trim() + "\". Try the character itself, a code like U+20AC" + (CharSearch.NamesAvailable ? ", or a word of its name." : " (character names aren't available on this PC)."), "Muted"); return; }
                host.Content = CharGrid(f, chars, wAll);
            };
            find.TextChanged += (s, e) => { CharQuery = find.Text; fill(); };
            fill();
            return Bits.Card(sp, new Thickness(16, 12, 16, 14));
        }
        public List<int> LastCharMatches;   // tests: what the map shows now
        UIElement CharGrid(FontFace f, List<int> chars, double wAll)
        {
            const double cell = 46, panelW = 230;
            double gw = wAll - 2 * 16 - 2 - panelW - 16;
            int cols = Math.Max(4, (int)(gw / cell));
            if (SelectedChar < 0 || !chars.Contains(SelectedChar)) SelectedChar = chars.Contains('A') ? 'A' : chars[0];
            var rows = new List<IRow>();
            var res = FaceFonts.For(f);
            for (int i = 0; i < chars.Count; i += cols)
            {
                int start = i;
                rows.Add(new LambdaRow(() =>
                {
                    var r = new StackPanel { Orientation = Orientation.Horizontal };
                    for (int k = start; k < Math.Min(chars.Count, start + cols); k++)
                    {
                        int cp = chars[k];
                        var t = new TextBlock { Text = Bits.CharText(cp), FontSize = 20, Foreground = Ui.Res("Text"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                        if (res.Ok) { t.FontFamily = res.Family; t.FontWeight = res.Weight; t.FontStyle = res.Style; t.FontStretch = res.Stretch; }
                        var b = new Border { Width = cell - 2, Height = cell - 2, Margin = new Thickness(1), CornerRadius = new CornerRadius(6), Child = t, Cursor = Cursors.Hand, ToolTip = Bits.CharName(cp), ClipToBounds = true,
                            Background = cp == SelectedChar ? Ui.Res("SelBg") : Ui.Res("Bg") };
                        b.MouseLeftButtonUp += (s, e) =>
                        {
                            if (lastCell != null) lastCell.Background = Ui.Res("Bg");
                            SelectedChar = cp; b.Background = Ui.Res("SelBg"); lastCell = b;
                            if (charPanel != null) charPanel.Child = CharPanel(f, cp);
                        };
                        if (cp == SelectedChar) lastCell = b;
                        r.Children.Add(b);
                    }
                    return r;
                }));
            }
            var list = Virtual.List(rows); list.Height = Math.Min(Math.Ceiling(rows.Count * cell) + 4, 7 * cell + 4); list.VerticalAlignment = VerticalAlignment.Top;   // 1.2: a short (searched) map sits at the top
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(panelW) });
            g.Children.Add(list);
            charPanel = new Border { Background = Ui.Res("Bg"), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), VerticalAlignment = VerticalAlignment.Top, Child = CharPanel(f, SelectedChar) };
            Grid.SetColumn(charPanel, 2); g.Children.Add(charPanel);
            return g;
        }
        UIElement CharPanel(FontFace f, int cp)
        {
            var sp = new StackPanel();
            var big = new TextBlock { Text = Bits.CharText(cp), FontSize = 84, Foreground = Ui.Res("Text"), HorizontalAlignment = HorizontalAlignment.Center, Height = 120, TextAlignment = TextAlignment.Center };
            FaceFonts.Apply(big, f);
            sp.Children.Add(new Border { Child = big, Height = 124, ClipToBounds = true });
            var code = Bits.T(Bits.CharName(cp), 15, "Text", FontWeights.SemiBold); code.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(code);
            var cn = CharSearch.Name(cp);   // 1.2: Windows' name for it, when there is one
            if (cn != null) { var nt = Bits.Muted(cn); nt.HorizontalAlignment = HorizontalAlignment.Center; nt.TextAlignment = TextAlignment.Center; nt.TextWrapping = TextWrapping.Wrap; nt.Margin = new Thickness(0, 2, 0, 0); sp.Children.Add(nt); }
            var dec = Bits.Muted("Decimal " + cp + (cp < 0x10000 ? "  -  Alt+" + cp : "")); dec.HorizontalAlignment = HorizontalAlignment.Center; dec.Margin = new Thickness(0, 2, 0, 10); sp.Children.Add(dec);
            var copy = Bits.Accent("Copy character", "Copy it to the clipboard", () => { try { Clipboard.SetText(Bits.CharText(cp)); C.Say(Bits.CharName(cp) + " copied."); } catch { } });
            copy.HorizontalAlignment = HorizontalAlignment.Stretch; sp.Children.Add(copy);
            var copy2 = Ui.Ghost("Copy", "Copy the code (" + Bits.CharName(cp) + ")", () => { try { Clipboard.SetText(Bits.CharName(cp)); } catch { } });
            copy2.Content = "Copy"; copy2.ToolTip = "Copy \"" + Bits.CharName(cp) + "\""; copy2.Margin = new Thickness(0, 6, 0, 0);
            var c2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            c2.Children.Add(copy2); var lab = Bits.Muted("  the code"); c2.Children.Add(lab); c2.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(c2);
            return sp;
        }
        void CollectionMenu(FrameworkElement anchor, FontGroup g)
        {
            var cm = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            foreach (var col in C.Coll.Collections)
            {
                var name = col.Name; bool has = C.Coll.Contains(name, g.Name);
                var mi = new MenuItem { Header = (has ? "✓  " : "     ") + name };
                mi.Click += (s, e) => { if (has) C.Coll.Remove(name, g.Name); else C.Coll.Add(name, g.Name); C.Fire(); Rebuild(); };
                cm.Items.Add(mi);
            }
            var nw = new MenuItem { Header = "New collection..." }; nw.Click += (s, e) => NewCollection(g.Name); cm.Items.Add(nw);
            cm.IsOpen = true;
        }
        void ExportFamily(FontGroup g)
        {
            if (C.SnapMode) return;
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Export " + g.Name + " to a folder (a sub-folder with its name is made there)", ShowNewFolderButton = true })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                try { string dest; var n = Exporter.Export(g, d.SelectedPath, out dest); C.Say("Exported " + Fmt.Count(n, "file") + " of " + g.Name + "."); C.OpenFolder(dest); }
                catch (Exception e) { C.Say("Export didn't finish: " + Crash.NoPaths(e.Message)); }
            }
        }
        public void UninstallFamily(FontGroup g)
        {
            var plan = Planner.Uninstall(C.Store, C.Cat, g.Faces, "Uninstall " + g.Name);
            AskAndRun(plan, g.Name);
        }
        // asks (the admin version has its own button: "Remove with admin..."), then runs
        public void AskAndRun(FontPlan plan, string what)
        {
            if (plan.Empty) { MessageBox.Show(this, plan.Refused.Count > 0 ? string.Join("\n", plan.Refused) : "There's nothing to remove.", "Hallow Fonts", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var files = plan.Steps.Where(s => s.Kind == StepKind.DeleteFile).Select(s => Path.GetFileName(s.Path) + (s.Scope == FontSource.System ? " (system)" : "")).ToList();
            var lines = files.Concat(plan.Notes).Concat(plan.Refused).ToList();
            ConfirmDialog d;
            if (plan.NeedsAdmin)
                d = new ConfirmDialog("Remove a system font?", what + " is installed for everyone on this PC. Removing it needs admin rights: when you click \"Remove with admin...\", Windows asks for permission, then only the files below are removed (to the Recycle Bin). Windows' own fonts are never touched.", lines, "Remove with admin...", "Windows will ask for admin permission", true) { Owner = this };
            else
                d = new ConfirmDialog("Uninstall " + what + "?", "It's removed for your account and its files go to the Recycle Bin. Apps that are open may keep showing it until they restart.", lines, "Uninstall", null, false) { Owner = this };
            if (C.SnapMode) return;
            d.ShowDialog();
            if (!d.Result) return;
            C.Run(plan, plan.NeedsAdmin, problem =>
            {
                var removed = plan.Steps.Count(s => s.Ok && s.Kind == StepKind.DeleteFile);
                C.Say(problem == null ? "Removed " + Fmt.Count(removed, "file") + " (in the Recycle Bin)." : "Removed " + removed + ". " + problem.Replace("\n", " "));
                if (Page == "detail") { Detail = null; Go(detailBack); }
            });
        }

        // ================================================================ compare
        UIElement ComparePage()
        {
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            var clear = C.Compare.Count > 0 ? Ui.Ghost("Clear", "Take all fonts out of compare", () => { C.Compare.Clear(); C.Fire(); Rebuild(); }) : null;
            var head = Bits.Header("Compare", "Up to 4 families side by side. Tick the box on a font card (or Compare on its page) to add it.", clear);
            DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            var bar = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sample = SampleBox(); focusSample = sample; bar.Children.Add(sample);
            var size = SizeSlider(); size.Margin = new Thickness(14, 0, 0, 0); Grid.SetColumn(size, 1); bar.Children.Add(size);
            DockPanel.SetDock(bar, Dock.Top); dock.Children.Add(bar);
            var fams = C.Compare.Select(n => C.Find(n)).Where(g => g != null).ToList();
            if (fams.Count < 2)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 30, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                var ic = Bits.Ic("right-left", 34, Ui.Res("Muted")); ic.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(ic);
                var t = Bits.T(fams.Count == 0 ? "Nothing to compare yet" : "Add one more font", 15, "Text", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 12, 0, 4); sp.Children.Add(t);
                var m = Bits.Muted("Tick the compare box on 2 to 4 font cards in All fonts."); m.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(m);
                if (fams.Count == 1) { var one = Bits.Muted("In compare: " + fams[0].Name); one.HorizontalAlignment = HorizontalAlignment.Center; one.Margin = new Thickness(0, 8, 0, 0); sp.Children.Add(one); }
                var go = Ui.Ghost("Back", "All fonts", () => Go("fonts")); go.Content = "Back"; go.HorizontalAlignment = HorizontalAlignment.Center; go.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(go);
                dock.Children.Add(sp);
                return dock;
            }
            var cols = new Grid { Margin = new Thickness(0, 0, 14, 20) };
            for (int i = 0; i < fams.Count; i++)
            {
                if (i > 0) cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            double colW = (PageWidth - 14 - 12 * (fams.Count - 1)) / fams.Count;
            for (int i = 0; i < fams.Count; i++) { var c = CompareCol(fams[i], colW); Grid.SetColumn(c, i * 2); cols.Children.Add(c); }
            dock.Children.Add(new ScrollViewer { Content = cols, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -14, 0) });
            return dock;
        }
        UIElement CompareCol(FontGroup g, double w)
        {
            var sp = new StackPanel();
            var top = new DockPanel();
            var x = Ui.IconBtn("x", "Take out of compare", () => { C.ToggleCompare(g.Name); Rebuild(); }); x.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(x, Dock.Right); top.Children.Add(x);
            var nm = Bits.T(g.Name, 14, "Text", FontWeights.SemiBold); nm.Cursor = Cursors.Hand; nm.MouseLeftButtonUp += (s, e) => OpenDetail(g); top.Children.Add(nm);
            sp.Children.Add(top);
            var m = Bits.Muted(Catalog.ClassLabel(g.Class) + " - " + Fmt.Count(g.StyleCount, "style") + (g.Variable ? " - variable" : "")); m.Margin = new Thickness(0, 0, 0, 10); sp.Children.Add(m);
            var sample = string.IsNullOrEmpty(C.S.SampleText) ? g.Name : C.S.SampleText; double size = C.S.PreviewSize;
            Action<string, FontFace, string, double, bool> add = (label, face, text, sz, wrap) =>
            {
                if (face == null) return;
                var l = Ui.Label(label); l.Margin = new Thickness(0, 6, 0, 2); sp.Children.Add(l);
                var p = FaceFonts.Preview(face, text, sz, wrap); if (!wrap) { p.TextTrimming = TextTrimming.CharacterEllipsis; }
                p.MaxHeight = sz * 1.5 * 3; sp.Children.Add(p);
            };
            add("REGULAR", g.Main, sample, size, true);
            add("BOLD", g.Bold, sample, size, true);
            add("ITALIC", g.ItalicFace, sample, size, true);
            add("ALPHABET", g.Main, "ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz", 18, true);
            add("FIGURES & PUNCTUATION", g.Main, "0123456789 !?&@#%()[]{}\"'.,;:", 18, true);
            var f = g.Main;
            // a compact block (the columns can be narrow)
            var meta = Bits.Wrap(Fmt.Version(f) + "\n" + (f.Designer ?? f.Manufacturer ?? "-") + "\n" + f.Glyphs.ToString("N0", CultureInfo.InvariantCulture) + " glyphs - " + Catalog.Embedding(f.FsType), "Muted");
            meta.FontSize = 11.5; meta.Margin = new Thickness(0, 12, 0, 0); meta.LineHeight = 17;
            sp.Children.Add(meta);
            var card = Bits.Card(sp, new Thickness(16, 10, 10, 14));
            return card;
        }

        // ================================================================ 1.3: Preview - fonts that aren't installed
        // A folder (or dropped files) listed with a preview of each, read straight from the files; nothing is installed or registered.
        // Tick the ones you want and "Install ... ticked" opens the usual install dialog for them.
        public Button PreviewInstallButton;   // tests / snaps look at it
        UIElement PreviewPage()
        {
            var set = C.Loose;
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            var pick = Ui.Ghost("Preview a folder...", "Pick a folder of font files to preview (nothing is installed)", PickPreviewFolder);
            var addF = Ui.Ghost("Add files...", "Pick font files to preview (nothing is installed)", PickPreviewFiles);
            var clear = set.Files.Count > 0 ? Ui.Ghost("Clear", "Stop previewing these files", () => { C.ClearLoose(); Rebuild(); }) : null;
            var install = Bits.Accent("Install", null, () => C.InstallTicked());
            PreviewInstallButton = install; UpdatePreviewInstall();
            var sub = "Fonts that aren't installed, drawn straight from their files. Previewing installs nothing - tick the ones you want, then Install (just for you, no admin).";
            var head = Bits.Header("Preview fonts", sub, pick, addF, clear, install); DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            // sample text | size
            var bar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sample = SampleBox(); focusSample = sample; bar.Children.Add(sample);
            var size = SizeSlider(); size.Margin = new Thickness(14, 0, 0, 0); Grid.SetColumn(size, 1); bar.Children.Add(size);
            DockPanel.SetDock(bar, Dock.Top); dock.Children.Add(bar);
            // where, what, ticks, drop mode
            var info = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var dropPill = Bits.ChipBtn("Drop to preview", C.S.DropToPreview, () => { C.S.DropToPreview = !C.S.DropToPreview; C.S.Save(); Rebuild(); });
            dropPill.ToolTip = C.S.DropToPreview ? "On: fonts dropped anywhere in Hallow Fonts are previewed here, never installed" : "Off: fonts dropped here are previewed; dropped on other pages they open the install dialog";
            dropPill.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(dropPill, Dock.Right); info.Children.Add(dropPill);
            var installable = set.Verdicts.Where(v => v.WillInstall).ToList();
            if (installable.Count > 0)
            {
                bool all = installable.All(v => set.Ticked.Contains(v.Source));
                var tickAll = Ui.Ghost(all ? "Untick all" : "Tick all not installed", all ? "Untick every font" : "Tick every font that isn't installed yet (or is newer than yours)", () =>
                {
                    if (all) set.Ticked.Clear(); else foreach (var v in installable) set.Ticked.Add(v.Source);
                    Rebuild();
                });
                tickAll.Padding = new Thickness(10, 4, 10, 4); DockPanel.SetDock(tickAll, Dock.Right); info.Children.Add(tickAll);
            }
            var where = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (set.Folder != null) { var ft = Bits.T(set.Folder, 12, "Text", FontWeights.SemiBold); ft.ToolTip = set.Folder; where.Children.Add(ft); }
            else if (set.Files.Count > 0) where.Children.Add(Bits.T("Dropped and picked files", 12, "Text", FontWeights.SemiBold));
            if (set.Files.Count > 0) { var sm = Bits.Muted(set.Reading || set.Plan == null ? "Reading " + Fmt.Count(set.Files.Count, "file") + "..." : LooseFonts.Summary(set)); sm.TextWrapping = TextWrapping.Wrap; sm.Margin = new Thickness(0, 2, 10, 0); where.Children.Add(sm); }
            info.Children.Add(where);
            DockPanel.SetDock(info, Dock.Top); dock.Children.Add(info);

            if (set.Files.Count == 0)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 40, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 520 };
                var ic = Bits.Ic("folder-open", 34, Ui.Res("Muted")); ic.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(ic);
                var t = Bits.T("Nothing to preview yet", 15, "Text", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 12, 0, 4); sp.Children.Add(t);
                var m = Bits.Wrap("Pick a folder of fonts, or drop font files or a folder here. .ttf, .otf, .ttc and .woff files are shown in their own font; nothing is installed until you tick fonts and click Install.", "Muted");
                m.TextAlignment = TextAlignment.Center; sp.Children.Add(m);
                dock.Children.Add(sp);
                return dock;
            }
            double size2 = C.S.PreviewSize; string text = string.IsNullOrEmpty(C.S.SampleText) ? "The quick brown fox" : C.S.SampleText;
            var rows = set.Verdicts.Select(v => (IRow)new LambdaRow(() => LooseRow(set, v, size2, text))).ToList();
            var list = Virtual.List(rows); list.Margin = new Thickness(0, 0, -14, 0); list.Padding = new Thickness(0, 0, 14, 16);
            dock.Children.Add(list);
            return dock;
        }
        void UpdatePreviewInstall()
        {
            var b = PreviewInstallButton; if (b == null) return;
            int n = LooseFonts.ToInstall(C.Loose).Count;
            b.Content = n == 0 ? "Install" : "Install " + n + " ticked...";
            b.ToolTip = n == 0 ? "Tick the fonts you want to install" : "Opens the install dialog for " + Fmt.Count(n, "font") + " - it shows every step first";
            b.IsEnabled = n > 0 && !C.Busy;
        }
        FrameworkElement LooseRow(LooseSet set, FileVerdict v, double size, string sample)
        {
            var dp = new DockPanel();
            var tick = new CheckBox { Style = Ui.St("Tick"), IsChecked = v.WillInstall && set.Ticked.Contains(v.Source), IsEnabled = v.WillInstall, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0),
                ToolTip = v.WillInstall ? "Tick to install it" : "Nothing to install" };
            tick.Click += (s, e) => { if (tick.IsChecked == true) set.Ticked.Add(v.Source); else set.Ticked.Remove(v.Source); UpdatePreviewInstall(); };
            DockPanel.SetDock(tick, Dock.Left); dp.Children.Add(tick);
            var chip = LooseChip(v.Status); chip.VerticalAlignment = VerticalAlignment.Top; chip.Margin = new Thickness(10, 4, 0, 0);
            DockPanel.SetDock(chip, Dock.Right); dp.Children.Add(chip);
            var sp = new StackPanel();
            var face = v.Faces.FirstOrDefault();
            var line = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 2) };
            line.Inlines.Add(new System.Windows.Documents.Run(v.Title) { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("Text") });
            var fileName = LooseName(set, v.Source);
            if (!string.Equals(fileName, v.Title, StringComparison.OrdinalIgnoreCase)) line.Inlines.Add(new System.Windows.Documents.Run("   " + fileName) { FontSize = 11.5, Foreground = Ui.Res("Muted") });
            line.ToolTip = v.Source;
            sp.Children.Add(line);
            if (face != null)
            {
                var pv = FaceFonts.Preview(face, sample, size, false); pv.VerticalAlignment = VerticalAlignment.Center;
                sp.Children.Add(new Border { Child = pv, Height = Math.Ceiling(size * 1.5) + 6, ClipToBounds = true });
            }
            if (v.Status != "new" && v.Note != null) { var n = Bits.Muted(v.Note); n.TextWrapping = TextWrapping.Wrap; n.Margin = new Thickness(0, 2, 0, 0); sp.Children.Add(n); }
            dp.Children.Add(sp);
            var card = new Border { Background = Ui.Res("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 14, 10), Margin = new Thickness(0, 0, 0, 8), Child = dp };
            if (!v.WillInstall) card.Opacity = v.Status == "installed" ? 0.85 : 0.75;
            return card;
        }
        static string LooseName(LooseSet set, string file)
        {
            if (set.Folder != null && file.StartsWith(set.Folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return file.Substring(set.Folder.TrimEnd('\\').Length + 1);
            return Path.GetFileName(file);
        }
        static Border LooseChip(string status)
        {
            switch (status)
            {
                case "new": return Bits.Chip("Not installed", "#6ED28C", "#6ED28C", 0x26);
                case "update": return Bits.AccentChip("Newer than yours");
                case "installed": return Bits.Chip("Installed", "#8F88A0", "#8F88A0", 0x26);
                case "duplicate": return Bits.Chip("Repeated", "#FFB060", "#E0A030", 0x26);
                default: return Bits.Chip("Can't read", "#E05A64", "#E05A64", 0x30);
            }
        }
        void PickPreviewFolder()
        {
            if (C.SnapMode) return;
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Preview the fonts in a folder (and its sub-folders). Nothing is installed.", ShowNewFolderButton = false })
            {
                if (C.Loose.Folder != null) d.SelectedPath = C.Loose.Folder;
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                C.PreviewFolder(d.SelectedPath);
            }
        }
        void PickPreviewFiles()
        {
            if (C.SnapMode) return;
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Preview fonts (nothing is installed)", Filter = "Fonts (*.ttf;*.otf;*.ttc;*.otc;*.woff;*.woff2)|*.ttf;*.otf;*.ttc;*.otc;*.woff;*.woff2", Multiselect = true };
            if (d.ShowDialog(this) == true) C.PreviewFiles(d.FileNames, true);
        }

        // ================================================================ 1.3: a specimen sheet as a PDF (laid out here, no printer involved)
        void SaveSpecimen(FontGroup g)
        {
            if (C.SnapMode) return;
            var d = new Microsoft.Win32.SaveFileDialog { Title = "Save a specimen of " + g.Name, Filter = "PDF (*.pdf)|*.pdf", FileName = Specimen.FileName(g), DefaultExt = ".pdf", AddExtension = true, OverwritePrompt = true };
            if (d.ShowDialog(this) != true) return;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                var n = Specimen.SavePdf(g, C.S.SampleText, C.Characters, d.FileName, DateTime.Now, Specimen.PaperFor(RegionInfo.CurrentRegion));
                C.Say("Saved a " + n + "-page specimen of " + g.Name + " as " + Path.GetFileName(d.FileName) + ". Open it in a PDF viewer to print it.");
            }
            catch (Exception e) { C.Say("The specimen wasn't saved: " + Crash.NoPaths(e.Message)); }
            finally { Mouse.OverrideCursor = null; }
        }

        // ================================================================ duplicates
        UIElement DuplicatesPage()
        {
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            var dups = C.Dups;
            var olderUser = dups.SelectMany(d => d.Older).Where(f => f.Source == FontSource.User).ToList();
            var olderSys = dups.SelectMany(d => d.Older).Where(f => f.Source == FontSource.System).ToList();
            var sysRemovable = olderSys.Where(f => !Protected.IsCore(f)).ToList(); int sysCore = olderSys.Count - sysRemovable.Count;
            Button rmUser = null, rmAdmin = null;
            if (olderUser.Count > 0) rmUser = Bits.Accent("Remove older copies", "Your own older copies go to the Recycle Bin (no admin)", () =>
            {
                var plan = Planner.Uninstall(C.Store, C.Cat, olderUser.Where(f => !dups.Any(d => string.Equals(d.Keep.File, f.File, StringComparison.OrdinalIgnoreCase))), "Remove older copies");
                AskAndRun(plan, Fmt.Count(olderUser.Count, "older copy"));
            });
            if (sysRemovable.Count > 0) rmAdmin = Ui.Btn("Remove with admin...", "Older SYSTEM copies need admin rights - Windows will ask", () =>
            {
                var plan = Planner.Uninstall(C.Store, C.Cat, sysRemovable.Where(f => !dups.Any(d => string.Equals(d.Keep.File, f.File, StringComparison.OrdinalIgnoreCase))), "Remove older system copies");
                AskAndRun(plan, Fmt.Count(sysRemovable.Count, "older system copy"));
            });
            var sub = dups.Count == 0 ? "No font is installed twice." : Fmt.Count(dups.Count, "font") + " installed more than once (same family and style in different files). The newest version is kept; " +
                (olderUser.Count > 0 ? Fmt.Count(olderUser.Count, "older copy") + " of yours can go without admin" : "none of the older copies are yours") + (sysRemovable.Count > 0 ? ", " + sysRemovable.Count + " older system " + (sysRemovable.Count == 1 ? "copy needs" : "copies need") + " the admin step" : "") + (sysCore > 0 ? ", " + sysCore + " " + (sysCore == 1 ? "is one" : "are") + " of Windows' own fonts and stay" + (sysCore == 1 ? "s" : "") : "") + ".";
            var head = Bits.Header("Duplicates", sub, rmAdmin, rmUser); DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            var sp = new StackPanel { Margin = new Thickness(0, 0, 14, 20) };
            if (dups.Count == 0)
            {
                var ic = Bits.Ic("circle-check", 34, Pal.B("#6ED28C")); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.Margin = new Thickness(0, 30, 0, 10); sp.Children.Add(ic);
                var t = Bits.Muted("Every font is installed once."); t.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(t);
            }
            foreach (var d in dups)
            {
                var gsp = new StackPanel();
                var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var cnt = Bits.Muted(Fmt.Count(d.Copies.Count, "copy")); DockPanel.SetDock(cnt, Dock.Right); top.Children.Add(cnt);
                var nm = Bits.T(d.Family + " " + d.Style, 13.5, "Text", FontWeights.SemiBold); nm.Cursor = Cursors.Hand;
                var fam = C.Find(d.Family); if (fam != null) nm.MouseLeftButtonUp += (s, e) => OpenDetail(fam);
                top.Children.Add(nm);
                gsp.Children.Add(top);
                var hdrRow = DupRow(Bits.Muted("FILE"), Bits.Muted("VERSION"), Bits.Muted("WHERE"), Bits.Muted("ADDED"), Bits.Muted("SIZE"), Bits.Muted(""));
                gsp.Children.Add(hdrRow);
                for (int i = 0; i < d.Copies.Count; i++)
                {
                    var f = d.Copies[i];
                    UIElement state = i == 0 ? (UIElement)Bits.Chip(d.Copies.Skip(1).Any(x => x.Version < f.Version) ? "Keep - newest" : "Keep", "#6ED28C", "#6ED28C", 0x26)
                        : Protected.IsCore(f) ? Bits.Chip("Windows' own - kept", "#8F88A0", "#8F88A0", 0x26)
                        : f.Source == FontSource.System ? (UIElement)Bits.Chip("Older - needs admin", "#FFB060", "#E0A030", 0x26) : Bits.AccentChip("Older - can go");
                    var fileT = Bits.T(f.FileName, 12, "Text", FontWeights.Normal); fileT.ToolTip = f.File;
                    gsp.Children.Add(DupRow(fileT, Bits.T(Fmt.Num(f.Version), 12, "Text", FontWeights.Normal),
                        Bits.T(f.Source == FontSource.User ? "Per-user" : "System", 12, "Text", FontWeights.Normal), Bits.T(Fmt.Date(f.Added), 12, "Text", FontWeights.Normal),
                        Bits.T(Fmt.Size(f.Size), 12, "Text", FontWeights.Normal), state));
                }
                var card = Bits.Card(gsp, new Thickness(16, 12, 16, 12)); card.Margin = new Thickness(0, 0, 0, 10);
                sp.Children.Add(card);
            }
            dock.Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -14, 0) });
            return dock;
        }
        static Grid DupRow(params UIElement[] cells)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2), MinHeight = 24 };
            foreach (var w in new[] { 2.2, 0.8, 0.9, 1.0, 0.7 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            for (int i = 0; i < cells.Length; i++)
            {
                var fe = cells[i] as FrameworkElement; if (fe != null) { fe.VerticalAlignment = VerticalAlignment.Center; fe.Margin = new Thickness(0, 0, 10, 0); if (i == 5) fe.HorizontalAlignment = HorizontalAlignment.Left; }
                Grid.SetColumn(cells[i], i); g.Children.Add(cells[i]);
            }
            return g;
        }

        // ================================================================ settings
        UIElement SettingsPage()
        {
            var sp = new StackPanel { Margin = new Thickness(24, 18, 38, 24), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
            sp.Children.Add(Bits.Header("Settings", null));
            // look
            var look = new StackPanel();
            look.Children.Add(Ui.Heading("Look"));
            var chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            foreach (var k in new[] { new[] { "follow", "Follow Hallow" }, new[] { "dark", "Dark" }, new[] { "light", "Light" } })
            {
                var key = k[0];
                chips.Children.Add(Bits.ChipBtn(k[1], C.S.Look == key, () => { C.S.Look = key; C.S.Save(); C.ApplyLook(true); }));
            }
            look.Children.Add(chips);
            look.Children.Add(Ui.Small("Follow Hallow uses the family setting from Hallow Toolkit (light, dark or Windows')."));
            look.Children.Add(Ui.Switch("Use the Hallow accent colour", C.S.UseHallowAccent, on => { C.S.UseHallowAccent = on; C.S.Save(); C.ApplyLook(true); }));
            sp.Children.Add(Ui.Card(look));
            // previews
            var pv = new StackPanel();
            pv.Children.Add(Ui.Heading("Previews"));
            pv.Children.Add(Ui.Small("Sample text (also editable above the font grid):"));
            var st = SampleBox(); st.Margin = new Thickness(0, 6, 0, 6); pv.Children.Add(st);
            pv.Children.Add(Ui.Switch("Show legacy bitmap fonts (.fon) in the list", C.S.ShowBitmap, on => { C.S.ShowBitmap = on; C.S.Save(); C.Fire(); }));
            sp.Children.Add(Ui.Card(pv));
            // how installing works
            var inst = new StackPanel();
            inst.Children.Add(Ui.Heading("Installing and removing"));
            inst.Children.Add(Ui.Small("Fonts are installed just for you - no admin needed: the file is copied to your own fonts folder (%LOCALAPPDATA%\\Microsoft\\Windows\\Fonts), registered for your account, and made available to apps at once."));
            inst.Children.Add(Ui.Small("Your own fonts are removed to the Recycle Bin. A font installed for everyone (system) can only be removed with the admin step - Windows asks first - and Windows' own core fonts (Segoe UI, Arial, Calibri, Consolas ...) are never removed."));
            inst.Children.Add(Ui.Switch("Dropped fonts open in Preview - nothing is installed until you tick them and click Install", C.S.DropToPreview, on => { C.S.DropToPreview = on; C.S.Save(); }));   // 1.3
            sp.Children.Add(Ui.Card(inst));
            // about
            var ab = new StackPanel();
            ab.Children.Add(Ui.Heading("About"));
            ab.Children.Add(Ui.Small("Hallow Fonts v" + Program.Version + " - part of the Hallow family."));
            if (!string.IsNullOrEmpty(C.UpdateText)) ab.Children.Add(Ui.Small(C.UpdateText));
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var upd = C.HasUpdate ? Bits.Accent("Update now", null, () => C.InstallUpdate(this)) : Ui.Ghost("Check for updates", null, () => { C.CheckForUpdate(true); C.Fire(); });
            upd.Margin = new Thickness(0, 0, 8, 6); row.Children.Add(upd);
            var cr = Ui.Ghost("Crash reports", "Open the crash reports folder (they stay on this PC)", () => C.OpenFolder(Crash.Dir)); cr.Margin = new Thickness(0, 0, 8, 6); row.Children.Add(cr);
            var df = Ui.Ghost("Open the data folder", null, () => C.OpenFolder(Paths.Dir)); df.Margin = new Thickness(0, 0, 8, 6); row.Children.Add(df);
            ab.Children.Add(row);
            var last = Crash.Last();
            ab.Children.Add(Ui.Small(last.HasValue ? "Last crash report: " + last.Value.ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " (on this PC only)." : "No crash reports."));
            ab.Children.Add(Ui.Small("Icons: Font Awesome Free (CC BY 4.0)."));
            sp.Children.Add(Ui.Card(ab));
            return new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }
    }
}
