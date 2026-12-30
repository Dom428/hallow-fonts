// Hallow Fonts - Font Awesome icons (path data in Icons.g.cs). Buttons get their icon from their label,
// so a label that changes ("Pause history" -> "Resume history") changes its icon too.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HallowFonts
{
    public static partial class Icons
    {
        static readonly Dictionary<string, Geometry> cache = new Dictionary<string, Geometry>();

        // exact label -> icon
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Cancel", "xmark" }, { "x", "xmark" }, { "Close", "xmark" }, { "OK", "check" }, { "Settings", "gear" }, { "Check for updates", "arrows-rotate" },
            { "Updating...", "spinner" }, { "Crash reports", "folder-open" }, { "Open the data folder", "folder-open" }, { "Rescan", "arrows-rotate" }, { "Done", "check" },
            { "Install", "download" }, { "Install for me", "download" }, { "Install fonts...", "download" }, { "Uninstall", "trash-can" }, { "Uninstall...", "trash-can" },
            { "Remove with admin...", "shield-halved" }, { "Remove extra copies", "broom" }, { "Export family...", "file-export" }, { "Export", "file-export" },
            { "Compare", "right-left" }, { "Clear", "xmark" }, { "Back", "arrow-left" }, { "Copy", "copy" }, { "Copy the code", "copy" }, { "Copy character", "copy" }, { "Favourite", "star" },
            { "New collection", "plus" }, { "Add to collection", "layer-group" }, { "Open folder", "folder-open" }, { "Show file", "folder-open" }, { "Delete collection", "trash-can" },
            { "Preview a folder...", "folder-open" }, { "Add files...", "plus" }, { "Specimen PDF...", "file-export" }, { "Tick all not installed", "check" }, { "Untick all", "xmark" },   // 1.3
            { "History", "clock-rotate-left" }, { "Undo", "rotate-left" }, { "Save as set...", "layer-group" }, { "New set...", "plus" }, { "Add folder...", "folder-open" },   // 1.4
            { "Switch all off", "power-off" }, { "Clear history...", "broom" }, { "More", "ellipsis" }, { "Show all", "chevron-down" }, { "Show fewer", "chevron-right" },
        };
        static readonly string[][] Prefixes = { new[] { "Update", "download" }, new[] { "Remove ", "trash-can" }, new[] { "Install ", "download" } };   // 1.3: "Install 3 ticked..."
        public static string ForLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return null;
            string n; if (Labels.TryGetValue(label.Trim(), out n)) return n;
            foreach (var p in Prefixes) if (label.StartsWith(p[0], StringComparison.OrdinalIgnoreCase)) return p[1];
            return null;
        }
        public static bool Has(string name) { return name != null && Data.ContainsKey(name); }

        public static Geometry Get(string name)
        {
            if (name == null) return null;
            Geometry g;
            if (!cache.TryGetValue(name, out g))
            {
                string d; if (!Data.TryGetValue(name, out d)) return null;
                g = Geometry.Parse(d); g.Freeze(); cache[name] = g;
            }
            return g;
        }

        // A standalone icon.
        public static FrameworkElement Make(string name, double size, Brush fill)
        {
            return new Path { Data = Get(name), Fill = fill, Stretch = Stretch.Uniform, Width = size, Height = size, SnapsToDevicePixels = true };
        }
        // Icon + text for places that aren't styled buttons.
        public static FrameworkElement WithText(string name, string text, double size, Brush fill)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Make(name, size, fill); ic.Margin = new Thickness(0, 0, 7, 0); ic.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(ic); sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }
    }

    // Used by the button styles in Theme.xaml.
    public class IconConv : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { return Icons.Get(Icons.ForLabel(v as string)); }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
    public class IconVis : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { return Icons.ForLabel(v as string) != null ? Visibility.Visible : Visibility.Collapsed; }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
    public class IconGap : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { var s = v as string; return s != null && s.Length > 1 ? new Thickness(0, 0, 7, 0) : new Thickness(0); }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
    public class LabelVis : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { var s = v as string; return s != null && s.Length == 1 && Icons.ForLabel(s) != null ? Visibility.Collapsed : Visibility.Visible; }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
}
