// Hallow Fonts 1.5 - the Duplicates page: identical files, the same family and style in different files, and the same PostScript name in
// different families - each group says why it's listed. The first two can be tidied up the usual way; the last is information only.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HallowFonts
{
    public partial class MainWindow
    {
        public DupReport Report; public Button RemoveExtraButton, RemoveAdminButton, StopCheckButton;   // tests / snaps look at these
        ScrollViewer dupScroll;
        UIElement DuplicatesPage()
        {
            var scan = C.SameFiles();   // starts the check the first time the page is opened after the fonts were read
            var rep = Report = DupReport.Make(C.Cat, C.Dups, scan.Groups);
            RemoveExtraButton = RemoveAdminButton = StopCheckButton = null;
            var dock = new DockPanel { Margin = new Thickness(24, 18, 24, 0) };
            var user = rep.Removable(FontSource.User); var sys = rep.Removable(FontSource.System); int sysCore = rep.CoreExtras;
            var identical = rep.Of(DupKind.Identical).ToList(); var styles = rep.Of(DupKind.SameStyle).ToList(); var ps = rep.Of(DupKind.SamePostScript).ToList();
            if (user.Count > 0) RemoveExtraButton = Bits.Accent("Remove extra copies", "Your own extra copies go to the Recycle Bin (no admin)", () => AskAndRun(Planner.Uninstall(C.Store, C.Cat, user, "Remove extra copies"), user.Count == 1 ? "1 extra copy" : user.Count + " extra copies"));
            if (sys.Count > 0) RemoveAdminButton = Ui.Btn("Remove with admin...", "Extra SYSTEM copies need admin rights - Windows will ask", () => AskAndRun(Planner.Uninstall(C.Store, C.Cat, sys, "Remove extra system copies"), sys.Count == 1 ? "1 extra system copy" : sys.Count + " extra system copies"));
            int n = identical.Count + styles.Count;
            var sub = n == 0 ? "No font is installed twice." : Fmt.Count(n, "font") + " installed more than once. The newest version is kept; " +
                (user.Count > 0 ? Fmt.Count(user.Count, "extra copy") + " of yours can go without admin" : "none of the extra copies are yours to remove") + (sys.Count > 0 ? ", " + sys.Count + " extra system " + (sys.Count == 1 ? "copy needs" : "copies need") + " the admin step" : "") + (sysCore > 0 ? ", " + sysCore + " " + (sysCore == 1 ? "is one" : "are") + " of Windows' own fonts and stay" + (sysCore == 1 ? "s" : "") : "") + ".";
            var head = Bits.Header("Duplicates", sub, RemoveAdminButton, RemoveExtraButton); DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            var check = CheckBar(scan); DockPanel.SetDock(check, Dock.Top); dock.Children.Add(check);

            var sp = new StackPanel { Margin = new Thickness(0, 0, 14, 20) };
            if (n == 0 && ps.Count == 0)
            {
                var ic = Bits.Ic("circle-check", 34, Pal.B("#6ED28C")); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.Margin = new Thickness(0, 30, 0, 10); sp.Children.Add(ic);
                var t = Bits.Muted("Every font is installed once."); t.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(t);
            }
            Section(sp, "IDENTICAL FILES", "Exact copies of one file. Removing the extra one changes nothing you can see.", identical, rep);
            Section(sp, "SAME FAMILY AND STYLE", scan.Finished && scan.Unreadable == 0 ? "The same font in files that aren't identical - usually another version." : "The same font in more than one file - usually another version.", styles, rep);
            Section(sp, "SAME POSTSCRIPT NAME, DIFFERENT FAMILY", "For information only: these can be quite different fonts, so Hallow Fonts doesn't suggest removing any.", ps, rep);
            double at = dupScroll == null ? 0 : dupScroll.VerticalOffset;   // the check finishing redraws the page: stay where you were
            dupScroll = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -14, 0) };
            if (at > 0) dupScroll.ScrollToVerticalOffset(at);
            dock.Children.Add(dupScroll);
            return dock;
        }
        // the identical-files check: how far it is (with Stop), stopped (with Check again), or what it read
        UIElement CheckBar(SameFileScan scan)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 10), MinHeight = 28, LastChildFill = true };
            var t = Bits.Muted(""); t.TextWrapping = TextWrapping.Wrap;
            Button b = null;
            if (scan.Cancelled) { t.Text = "Stopped after " + scan.Done + " of " + Fmt.Count(scan.Total, "file") + " - there may be more identical files."; b = Ui.Ghost("Check again", "Look for identical files again", () => { C.DropSameFiles(); Rebuild(); }); }
            else if (!scan.Finished)
            {
                Action show = () => t.Text = "Looking for identical files... " + scan.Done + " of " + scan.Total + " read"; show();
                C.SameFilesStep = show;
                b = StopCheckButton = Ui.Ghost("Stop", "Stop looking for identical files", () => { scan.Stop(); Rebuild(); });
            }
            else t.Text = (scan.Total == 0 ? "Checked for identical files: no two font files are the same size." : "Checked for identical files: " + Fmt.Count(scan.Total, "file") + " with the same size as another compared by SHA-256.") + (scan.Unreadable > 0 ? " " + Fmt.Count(scan.Unreadable, "file") + " couldn't be read." : "");
            if (b != null) { b.Padding = new Thickness(10, 4, 10, 4); b.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(b, Dock.Left); }
            var line = new StackPanel { Orientation = Orientation.Horizontal }; line.Children.Add(t); if (b != null) line.Children.Add(b);
            dp.Children.Add(line);
            return dp;
        }
        void Section(StackPanel sp, string title, string text, List<DupCard> cards, DupReport rep)
        {
            if (cards.Count == 0) return;
            var l = Ui.Label(title + " - " + cards.Count); l.Margin = new Thickness(2, sp.Children.Count == 0 ? 0 : 14, 0, 0); sp.Children.Add(l);
            var m = Bits.Wrap(text, "Muted"); m.Margin = new Thickness(2, 2, 0, 8); sp.Children.Add(m);
            foreach (var c in cards) { var card = Bits.Card(DupCardBody(c, rep), new Thickness(16, 12, 16, 12)); card.Margin = new Thickness(0, 0, 0, 10); sp.Children.Add(card); }
        }
        UIElement DupCardBody(DupCard c, DupReport rep)
        {
            bool info = c.Kind == DupKind.SamePostScript;
            var gsp = new StackPanel();
            var top = new DockPanel();
            var cnt = Bits.Muted(info ? "Information only" : Fmt.Count(c.Files.Count, "copy")); DockPanel.SetDock(cnt, Dock.Right); top.Children.Add(cnt);
            var nm = Bits.T((info ? "PostScript name: " : "") + c.Title, 13.5, "Text", FontWeights.SemiBold); if (!info) OpensFamily(nm, c.Files[0].Family);
            top.Children.Add(nm); gsp.Children.Add(top);
            var why = Bits.Wrap(c.Why, "Muted"); why.Margin = new Thickness(0, 3, 0, 8); gsp.Children.Add(why);
            gsp.Children.Add(DupRow(Bits.Muted(info ? "FONT" : "FILE"), Bits.Muted("VERSION"), Bits.Muted("WHERE"), Bits.Muted("ADDED"), Bits.Muted("SIZE"), Bits.Muted(info ? "FILE" : "")));
            foreach (var f in c.Files)
            {
                var fileT = Cell(f.FileName); fileT.ToolTip = f.File;
                var first = fileT; UIElement last = fileT;
                if (info) { first = Cell(f.Family + " " + f.Style); OpensFamily(first, f.Family); }
                else last = DupState(c, f, rep);
                gsp.Children.Add(DupRow(first, Cell(f.Bitmap ? "-" : Fmt.Num(f.Version)), Cell(f.Source == FontSource.User ? "Per-user" : "System"), Cell(Fmt.Date(f.Added)), Cell(Fmt.Size(f.Size)), last));
            }
            return gsp;
        }
        static TextBlock Cell(string text) { return Bits.T(text, 12, "Text", FontWeights.Normal); }
        void OpensFamily(TextBlock t, string family) { var fam = C.Find(family); if (fam == null) return; t.Cursor = Cursors.Hand; t.MouseLeftButtonUp += (s, e) => OpenDetail(fam); }
        static UIElement DupState(DupCard c, FontFace f, DupReport rep)
        {
            if (f == c.Keep) return Bits.Chip(c.Files.Any(x => x.Version < f.Version) ? "Keep - newest" : "Keep", "#6ED28C", "#6ED28C", 0x26);
            if (rep.IsCore(f)) return Bits.Chip("Windows' own - kept", "#8F88A0", "#8F88A0", 0x26);
            if (!rep.CanGo(c, f)) return Bits.Chip(f.Bitmap ? "Bitmap font - kept" : "Kept", "#8F88A0", "#8F88A0", 0x26);
            var what = c.Kind == DupKind.Identical ? "Same file" : f.Version < c.Keep.Version ? "Older" : "Extra";
            return f.Source == FontSource.System ? Bits.Chip(what + " - needs admin", "#FFB060", "#E0A030", 0x26) : Bits.AccentChip(what + " - can go");
        }
    }
}
