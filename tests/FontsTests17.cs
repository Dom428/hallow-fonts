// Hallow Fonts 1.7 tests: the icon bar on the left (Graphite) - every page has an icon, a name and a tooltip, all fit at the smallest
// window, only the open page is marked - and "Copy the code" is one label. A made-up font store; the window is drawn to a picture in the
// test folder and never shown, and nothing is copied.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowFonts.Tests
{
    public static class Tests17
    {
        public static void All(Action<bool, string> Ok, string inputs, Func<string, FakeFontStore> newStore)
        {
            var was = Look.IsLight;
            foreach (var light in new[] { false, true })
            {
                Look.IsLight = light; Program.LoadTheme(Application.Current); var look = light ? "light" : "dark";
                var st = newStore("v17-" + look); { var p = Path.Combine(st.UserDir, "georgia.ttf"); File.Copy(Path.Combine(inputs, "georgia.ttf"), p); File.SetAttributes(p, FileAttributes.Normal); st.Reg["HKCU"]["Georgia (TrueType)"] = p; st.SaveReg(); }
                var c = new Controller(st, new FontsSettings(), false) { Headless = true }; c.LoadNow();
                var w = new MainWindow(c) { ForceWidth = 900 }; c.Win = w;
                int pages = 0, icons = 0, named = 0; double last = 0, room = 0, bottom = 0, height = 0; var file = Path.Combine(st.Root, "rail17.png");
                Snap.Save(w, file, w.MinWidth, w.MinHeight - 40, v =>
                {
                    var rail = Tree(v).OfType<Rail>().First(); rail.Fit(); rail.UpdateLayout(); height = rail.ActualHeight; room = height - rail.End.ActualHeight;
                    var bs = rail.Pages.Children.OfType<RailButton>().ToList(); var end = rail.End.Children.OfType<RailButton>().ToList(); var all = bs.Concat(end).ToList();
                    pages = bs.Count; icons = all.Count(b => b.Icon != null); named = all.Count(b => !string.IsNullOrEmpty(AutomationProperties.GetName(b)) && b.ToolTip != null);
                    last = bs.Last().TranslatePoint(new Point(0, bs.Last().ActualHeight), rail).Y; bottom = end.Last().TranslatePoint(new Point(0, end.Last().ActualHeight), rail).Y;
                });
                try { File.Delete(file); } catch { }
                Ok(pages == 8 && icons == 10 && named == 10, "1.7 icon bar (" + look + "): 8 pages, History and Settings have an icon, a name and a tooltip");
                Ok(last > 100 && last <= room && bottom <= height, "1.7 icon bar (" + look + "): all fit at the smallest window (" + Math.Round(last) + " of " + Math.Round(room) + ")");
                var want = new Dictionary<string, string> { { "fonts", "All fonts" }, { "favourites", "Favourites" }, { "recent", "Recent" }, { "duplicates", "Duplicates" }, { "compare", "Compare" }, { "preview", "Preview" }, { "sets", "Sets" }, { "collection", "Collections" }, { "history", "History" }, { "settings", "Settings" } };
                Ok(want.All(x => { w.Go(x.Key); return On(w) == x.Value; }), "1.7 icon bar (" + look + "): only the open page is marked");
                w.Go("favourites"); w.OpenDetail(c.Find("Georgia")); Ok(On(w) == "Favourites", "1.7 icon bar (" + look + "): a font's page keeps the page it was opened from marked");
                w.SelectedChar = 0x41; w.Rebuild(); bool one = false;
                Snap.Save(w, file, 900, 0, v => { var b = Tree(v).OfType<Button>().FirstOrDefault(x => (x.Content as string) == "Copy the code"); one = b != null && (b.ToolTip as string) == "Copy \"U+0041\"" && Tree(b).OfType<TextBlock>().Count(t => t.Text.Length > 0) == 1 && !Tree(v).OfType<TextBlock>().Any(t => t.Text.Trim() == "the code"); });
                try { File.Delete(file); } catch { }
                Ok(one, "1.7 (" + look + "): \"Copy the code\" is one button with one label");
                w.ClosingForQuit = true; w.Close();
            }
            Look.IsLight = was; Program.LoadTheme(Application.Current);
        }
        // the marked buttons' names, joined - one page is one name
        static string On(MainWindow w)
        {
            var rail = ((DockPanel)w.Content).Children.OfType<Rail>().First();
            return string.Join("+", rail.Pages.Children.OfType<RailButton>().Concat(rail.End.Children.OfType<RailButton>()).Where(b => b.IsChecked == true).Select(b => (string)b.Content));
        }
        static IEnumerable<DependencyObject> Tree(DependencyObject d)
        {
            yield return d;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) foreach (var x in Tree(VisualTreeHelper.GetChild(d, i))) yield return x;
        }
    }
}
