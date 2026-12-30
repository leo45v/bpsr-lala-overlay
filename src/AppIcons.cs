using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Another icon for something on a bar: one of the game's, or a picture of the person.</summary>
public partial class App
{
    Tracking.Item iconFor; string iconQuery = "", iconSaid; readonly Dictionary<string, int> iconMore = new(); List<(string Icon, string Name, int Group)> iconList;
    const int IconFirst = 28, IconStep = 84;

    /// <summary>Every picture that can be chosen, once each, with a name to find it by and its group (1 of the class, 2 imagines, 3 emblems, 4 the rest).</summary>
    List<(string Icon, string Name, int Group)> IconChoices()
    {
        if (iconList != null) return iconList;
        var o = new List<(string, string, int)>(); var c = catalog ?? Catalog.Read();
        void Put(string icon, string name, int group) { if (!string.IsNullOrEmpty(icon) && icon.Contains('/') && !icon.EndsWith("_-4587170372366891142.png")) /* the only one there is no picture of */ o.Add((icon, name, group)); }
        foreach (var e in c.Skills.Where(e => e.Kind is 'S' or 'V' && e.Class == editClass)) Put(e.Icon, e.Name, 1);
        if (c.Suggested.TryGetValue(editClass, out var sug)) foreach (int id in sug) Put(c.BuffIcons.GetValueOrDefault(id), c.BuffNames.GetValueOrDefault(id, ""), 1);
        foreach (var e in c.Skills.Where(e => e.Kind == 'F')) Put(e.Icon, e.Name, 2);
        foreach (var e in Emblems.All) { Put(e.Icon, e.Name, 3); foreach (var n in e.Nodes) Put(n.Icon, n.Name, 3); }
        foreach (var e in c.Skills.Where(e => e.Kind is not 'F')) Put(e.Icon, e.Name, 4);
        foreach (var e in c.Buffs) Put(e.Icon, e.Name, 4);
        return iconList = o;
    }

    void OpenIcons(Tracking.Item it, Action again) { iconFor = iconFor == it ? null : it; iconQuery = ""; iconSaid = null; iconMore.Clear(); iconList = null; again(); }

    /// <summary>Under what is being set up: a search, a button to bring a picture and the ones there are.</summary>
    UIElement IconArea(Tracking.Item it, Action saved, Action again)
    {
        var all = new StackPanel();
        void Choose(string icon) { it.Own = icon == it.Given ? "" : icon; iconFor = null; iconList = null; saved(); }
        void Bring(string file) { var (icon, why) = IconStore.Bring(file); if (icon == null) { iconSaid = why; again(); } else Choose(icon); }

        var search = new TextBox { Text = iconQuery, Width = 260, FontSize = 13, Padding = new Thickness(8, 6, 8, 6), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink) };
        var hint = new TextBlock { Text = T("Busca un icono por nombre…", "Search an icon by name…"), FontSize = 13, Foreground = Hex("#7A7E86"), IsHitTestVisible = false, Margin = new Thickness(10, 7, 0, 0) };
        var sg = new Grid { VerticalAlignment = VerticalAlignment.Center }; sg.Children.Add(search); sg.Children.Add(hint);
        var top = new StackPanel { Orientation = Orientation.Horizontal }; top.Children.Add(sg);
        var bring = MakeButton(T("Subir una imagen", "Upload a picture"), (_, _) =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = T("Elige una imagen", "Choose a picture"), Filter = T("Imágenes", "Pictures") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.webp" };
            if (d.ShowDialog(panel) == true) Bring(d.FileName);
        }, true);
        bring.Margin = new Thickness(10, 0, 0, 0); bring.ToolTip = T("PNG, JPG o similar. Lala guarda una copia pequeña.", "PNG, JPG or the like. Lala keeps a small copy."); top.Children.Add(bring);
        if (it.Own != "") { var first = MakeButton(T("Volver al original", "Back to the original"), (_, _) => Choose("")); first.Margin = new Thickness(8, 0, 0, 0); top.Children.Add(first); }
        all.Children.Add(top);
        if (iconSaid != null) all.Children.Add(new TextBlock { Text = iconSaid, FontSize = 12, Foreground = Hex("#FF8A7A"), Margin = new Thickness(2, 8, 0, 0), TextWrapping = TextWrapping.Wrap });

        var results = new StackPanel(); all.Children.Add(results); var shown = new HashSet<Image>();
        UIElement Tile(string icon, string name, bool mine)
        {
            int from = pics.Count; var box = (Border)IconBox(icon, name, 38); foreach (var (p, _) in pics.Skip(from)) shown.Add(p);
            bool here = it.Icon == icon; box.BorderBrush = Hex(here ? Styles.Accent : "#34363C"); box.BorderThickness = new Thickness(2); box.Cursor = Cursors.Hand; box.ToolTip = mine ? T("Tu imagen", "Your picture") : name;
            if (!here) { box.MouseEnter += (_, _) => box.BorderBrush = Hex(Styles.Accent); box.MouseLeave += (_, _) => box.BorderBrush = Hex("#34363C"); }
            box.MouseLeftButtonUp += (_, _) => Choose(icon);
            var g = new Grid { Margin = new Thickness(0, 0, mine ? 2 : 6, 6) }; if (!mine) { g.Children.Add(box); return g; }
            var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(box);
            var x = SmallIcon("\uE711", T("Quitar esta imagen de Lala", "Take this picture out of Lala"), () =>
            {
                int used = Tracking.Everything().Count(i => i.Own == icon);
                if (used > 0 && MessageBox.Show(T($"Se usa en {used} {(used == 1 ? "sitio" : "sitios")}: ahí volverá el icono original. ¿Quitarla?", $"It is used in {used} {(used == 1 ? "place" : "places")}: the original icon will come back there. Take it out?"), "Lala Overlay", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                foreach (var i in Tracking.Everything()) if (i.Own == icon) i.Own = ""; IconStore.Forget(icon); saved();
            }, true); x.Width = x.Height = 20; x.VerticalAlignment = VerticalAlignment.Top; row.Children.Add(x); g.Children.Add(row); return g;
        }
        void Group(string name, List<(string Icon, string Name)> l, bool mine = false)
        {
            if (l.Count == 0) return; results.Children.Add(Caption(name, 10)); var wrap = new WrapPanel(); int most = mine ? l.Count : IconFirst + iconMore.GetValueOrDefault(name);
            foreach (var (icon, n) in l.Take(most)) wrap.Children.Add(Tile(icon, n, mine)); results.Children.Add(wrap);
            if (l.Count > most) { var more = MakeButton(T($"Ver más ({l.Count - most})", $"Show more ({l.Count - most})"), (_, _) => { iconMore[name] = iconMore.GetValueOrDefault(name) + IconStep; Show(); }); more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 2, 0, 4); results.Children.Add(more); }
        }
        void Show()
        {
            pics.RemoveAll(p => shown.Contains(p.Pic)); shown.Clear(); results.Children.Clear(); hint.Visibility = search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            string q = search.Text.Trim(); var seen = new HashSet<string>(); var by = new List<(string, string)>[5]; for (int i = 0; i < 5; i++) by[i] = new();
            foreach (var (icon, name, group) in IconChoices()) if ((q == "" || name.Contains(q, StringComparison.OrdinalIgnoreCase)) && seen.Add(icon)) by[group].Add((icon, name));
            if (q == "") Group(T("Tus imágenes", "Your pictures"), IconStore.Mine().Select(x => (x, "")).ToList(), true);
            Group(Classes.FirstOrDefault(c => c.Id == editClass).Name ?? "", by[1]); Group("Imagines", by[2]); Group(T("Emblemas", "Emblems"), by[3]); Group(T("Los demás", "The rest"), by[4]);
            if (results.Children.Count == 0) results.Children.Add(new TextBlock { Text = T("Nada con ese nombre.", "Nothing by that name."), FontSize = 12, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 8, 0, 0) });
        }
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; wait.Tick += (_, _) => { wait.Stop(); iconQuery = search.Text; iconMore.Clear(); Show(); };
        search.TextChanged += (_, _) => { hint.Visibility = search.Text == "" ? Visibility.Visible : Visibility.Collapsed; wait.Stop(); wait.Start(); };
        Show();
        all.Children.Add(new TextBlock { Text = T("Tus imágenes solo las ves tú: si compartes la barra, va el icono original.", "Only you see your pictures: if you share the bar, the original icon goes with it."), FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        return new Border { Child = all, Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(0, 12, 0, 0), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
    }

    /// <summary>Test: brings pictures (good and bad), puts them on, saves, shares and takes them away; says what came out.</summary>
    internal static void TestIcons(string folder, string[] files)
    {
        var o = new List<string>(); int wrong = 0; void Ok(string what, bool good) { if (!good) wrong++; o.Add($"{(good ? "ok   " : "WRONG")} {what}"); }
        IconStore.Folder = Path.Combine(folder, "iconos"); string mine = null;
        foreach (var f in files)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); var (icon, why) = IconStore.Bring(f); bool bad = Path.GetFileName(f).StartsWith("mal"); Ok($"{Path.GetFileName(f)}: {icon ?? why} {clock.ElapsedMilliseconds} ms", bad == (icon == null)); if (icon == null) continue; mine ??= icon;
            var img = IconStore.Get(icon) as System.Windows.Media.Imaging.BitmapSource; Ok($"   drawn {img?.PixelWidth}x{img?.PixelHeight}, {new FileInfo(Path.Combine(IconStore.Folder, icon)).Length} bytes", img != null); Ok("   the same again is not kept twice", IconStore.Bring(f).Icon == icon);
        }
        var names = Catalog.Read(); const string Game = "emblem/s2talent01_08.png";
        Tracking.Item I(int id, string own) => new() { Kind = 'B', Id = id, Name = names.BuffNames[id], Icon = names.BuffIcons.GetValueOrDefault(id, ""), Own = own, Alias = own == Game ? "Cinco" : "", WarnBefore = 3, SayBefore = true };
        var bar = new Tracking.Bar { Name = "x", Items = { I(3006191, Game), I(3006192, mine), I(3006102, "") } }; var pr = new Tracking.Preset { Bars = { } }; pr.Bars.Clear(); pr.Bars.Add(bar);
        var copy = Sharing.Copy(bar); Ok("saved and read", Tracking.Lines(copy).SequenceEqual(Tracking.Lines(bar)) && copy.Items.Zip(bar.Items).All(x => (x.First.Own, x.First.Icon, x.First.Given) == (x.Second.Own, x.Second.Icon, x.Second.Given)));
        var got = Sharing.Read(Sharing.Write(3, pr, null, names, 1920, 1080), names, 1920, 1080, out var no); var gi = got?.Bars[0].Items; Ok("shared: the game's one goes, the picture does not " + no, gi != null && gi[0].Own == Game && gi[0].Alias == "Cinco" && gi[1].Own == "" && gi[1].Icon == bar.Items[1].Given && gi[2].Own == "");
        Ok("shared without the look: none", Sharing.Fresh(got, false, false)[0].Items.All(i => i.Own == ""));
        foreach (var evil in new[] { "../../x.png", "C:/x.png", "/x.png", "emblem/nope.png", "mios/abc.png" }) { var b = Sharing.Copy(new Tracking.Bar { Items = { I(3006191, evil) } }); Ok($"from outside: {evil}", evil == "emblem/nope.png" || b.Items[0].Own == ""); bar.Items[0].Own = evil; var r = Sharing.Read(Sharing.Write(3, pr, null, names, 1920, 1080), names, 1920, 1080, out _); Ok("   in a code", r.Bars[0].Items[0].Own == ""); }
        IconStore.Forget(mine); Ok("taken away", !IconStore.Mine().Contains(mine) && IconStore.Get(mine) == null && Sharing.Copy(bar).Items[1].Icon == bar.Items[1].Given); IconStore.Forget(Game); IconStore.Forget("mios/../../x.png");
        o.Add(wrong == 0 ? "ALL OK" : $"{wrong} WRONG"); File.WriteAllLines(Path.Combine(folder, "iconos.txt"), o);
    }
}
