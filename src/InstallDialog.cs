// Hallow Fonts - the install dialog: what each dropped / opened file is (a preview in that font, read straight from the file),
// whether it's new, an update of your own older copy, already installed or not a font, the exact steps, then "Install for me".
// Per user, no admin: nothing is written until the button is clicked. More files can be dropped onto it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowFonts
{
    public class InstallDialog : Window
    {
        readonly Controller C;
        public FontPlan Plan; public string Result; public bool Done, ShowSteps;
        public InstallDialog(Controller c, FontPlan plan)
        {
            C = c; Plan = plan;
            Title = "Install fonts"; Width = 640; Height = 560; MinWidth = 520; MinHeight = 380; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
            AllowDrop = true;
            DragOver += (s, e) => { e.Effects = MainWindow.FontFiles(e.Data).Count > 0 && !Done ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) =>
            {
                if (Done) return;
                var more = MainWindow.FontFiles(e.Data); if (more.Count == 0) return;
                Plan = C.PlanInstall(Plan.Files.Select(f => f.Source).Concat(more));
                Build();
            };
            Build();
        }
        public void Build()
        {
            Ui.Prepare(this);
            var dock = new DockPanel { Margin = new Thickness(22, 18, 22, 18) };
            var willInstall = Plan.Files.Count(f => f.WillInstall);
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var t = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Bits.Ic("download", 18, Ui.Res("Muted")); ic.Margin = new Thickness(0, 0, 10, 0); t.Children.Add(ic);
            t.Children.Add(Bits.T(Done ? "Fonts installed" : "Install fonts", 17, "Text", FontWeights.SemiBold));
            head.Children.Add(t);
            var sub = Bits.Wrap(Done ? (Result ?? "") : "Just for you - no admin needed. Each font is copied to your own fonts folder, registered for your account and made available to apps right away.", "Muted");
            sub.Margin = new Thickness(0, 6, 0, 0); head.Children.Add(sub);
            DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);

            // buttons
            var btns = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (Done)
            {
                var ok = Bits.Accent("Done", null, () => Close()); ok.IsDefault = true; right.Children.Add(ok);
            }
            else
            {
                var cancel = Ui.Btn("Cancel", null, () => Close()); cancel.IsCancel = true; right.Children.Add(cancel);
                var go = Bits.Accent("Install for me", willInstall == 0 ? "Nothing new to install" : "Install " + Fmt.Count(willInstall, "font") + " for your account", Install);
                go.IsEnabled = willInstall > 0 && !C.Busy; go.Margin = new Thickness(8, 0, 0, 0); right.Children.Add(go);
            }
            DockPanel.SetDock(right, Dock.Right); btns.Children.Add(right);
            if (!Done && Plan.Steps.Count > 0)
            {
                var steps = new Button { Content = ShowSteps ? "Hide the steps" : "Show the steps", Style = Ui.St("Flat"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 6, 10, 6) };
                steps.Click += (s, e) => { ShowSteps = !ShowSteps; Build(); };
                btns.Children.Add(steps);
            }
            else if (!Done) btns.Children.Add(Bits.Muted(Plan.Files.Count == 0 ? "Drop .ttf / .otf / .ttc files here." : ""));
            DockPanel.SetDock(btns, Dock.Bottom); dock.Children.Add(btns);

            var list = new StackPanel();
            if (Plan.Files.Count > 1)
            {
                var summary = Ui.Label((willInstall + " TO INSTALL" + (Plan.Files.Count - willInstall > 0 ? ", " + (Plan.Files.Count - willInstall) + " SKIPPED" : "")).ToUpperInvariant());
                list.Children.Add(summary);
            }
            foreach (var v in Plan.Files) list.Children.Add(FileRow(v));
            if (ShowSteps && !Done)
            {
                var ss = new StackPanel();
                ss.Children.Add(Ui.Label("WHAT HAPPENS"));
                int n = 1;
                foreach (var s in Plan.Steps) { var line = Bits.Wrap(n++ + ".  " + s.Describe(), "Text"); line.Margin = new Thickness(0, 1, 0, 1); ss.Children.Add(line); }
                var card = Bits.Card(ss, new Thickness(14, 10, 14, 10)); card.Margin = new Thickness(0, 6, 0, 0);
                list.Children.Add(card);
            }
            dock.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            Content = dock;
        }
        UIElement FileRow(FileVerdict v)
        {
            var g = new DockPanel();
            var chip = Done && v.WillInstall ? StateAfter(v) : Bits.StatusChip(v.Status);
            chip.VerticalAlignment = VerticalAlignment.Top; chip.Margin = new Thickness(10, 2, 0, 0);
            DockPanel.SetDock(chip, Dock.Right); g.Children.Add(chip);
            var sp = new StackPanel();
            var face = v.Faces.FirstOrDefault();
            LooseFonts.Register(v.Source);   // 1.3: a file that is not installed is drawn from a private copy (the original is not held open)
            if (face != null)
            {
                var pv = FaceFonts.Preview(face, face.Family + " - " + (string.IsNullOrEmpty(C.S.SampleText) ? "Aa Bb Cc 123" : C.S.SampleText), 24, false);
                sp.Children.Add(new Border { Child = pv, Height = 36, ClipToBounds = true });
            }
            sp.Children.Add(Bits.T(v.Title + (face != null && v.Faces.Count == 1 ? "" : ""), 12.5, "Text", FontWeights.SemiBold));
            var note = Bits.Wrap(Path.GetFileName(v.Source) + (v.Note != null ? "  -  " + v.Note : ""), "Muted"); note.FontSize = 11.5; note.Margin = new Thickness(0, 1, 0, 0);
            sp.Children.Add(note);
            g.Children.Add(sp);
            var b = Bits.Card(g, new Thickness(14, 8, 12, 10)); b.Margin = new Thickness(0, 0, 0, 8);
            if (!v.WillInstall) b.Opacity = 0.78;
            return b;
        }
        Border StateAfter(FileVerdict v)
        {
            var copy = Plan.Steps.FirstOrDefault(s => s.Kind == StepKind.Copy && s.From == v.Source);
            var add = Plan.Steps.FirstOrDefault(s => s.Kind == StepKind.AddResource && s.Path == v.Dest);
            if (copy != null && copy.Ok && add != null && add.Ok) return Bits.Chip("Installed", "#6ED28C", "#6ED28C", 0x26);
            return Bits.Chip("Didn't install", "#E05A64", "#E05A64", 0x30);
        }
        void Install()
        {
            if (C.SnapMode) return;
            C.Run(Plan, false, problem =>
            {
                int ok = Plan.Files.Count(v => v.WillInstall && Plan.Steps.Any(s => s.Kind == StepKind.AddResource && s.Path == v.Dest && s.Ok));
                Done = true;
                Result = (ok > 0 ? "Installed " + Fmt.Count(ok, "font") + " for you. Apps that were already open may need a restart to show " + (ok == 1 ? "it" : "them") + "." : "Nothing was installed.") + (problem != null ? "\n" + problem : "");
                Build();
            });
        }
        // --snap / tests: the finished state from a plan that was run
        public void ShowDone(string result) { Done = true; Result = result; Build(); }
    }
}
