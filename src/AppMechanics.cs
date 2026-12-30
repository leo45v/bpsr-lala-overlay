using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The bosses in a list, by place, and beside it the alerts of the chosen one. In a narrow window the alerts open under the boss.</summary>
public partial class App
{
    string mechBoss = "";

    UIElement BuildMechanics()
    {
        const double ListWide = 330, ListLeast = 270, Gap = 16, DetailWide = 500, Least = 340;
        if (startArgs != null && Array.IndexOf(startArgs, "--off") is >= 0 and var no && no + 1 < startArgs.Length) Mechanics.TurnOff(startArgs[no + 1].Split(',')); // test pictures, not saved
        var page = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, Width = ListWide + Gap + DetailWide };
        page.Children.Add(Heading(T("Jefes y mecánicas", "Bosses and mechanics")));
        page.Children.Add(new TextBlock { Text = T("Elige un jefe para ver sus avisos y apaga los que no quieras. Lo que te mató siempre se muestra.", "Choose a boss to see its alerts and turn off the ones you do not want. What killed you is always shown."), FontSize = 12.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });

        // Name and what it is on the left, the switch on the right; the whole line can be clicked.
        (Border Line, CheckBox On) Option(string name, string what, bool on, Action<bool> set)
        {
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            words.Children.Add(new TextBlock { Text = name, FontSize = 13, Foreground = Hex(Styles.Ink), TextWrapping = TextWrapping.Wrap });
            words.Children.Add(new TextBlock { Text = what, FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            var c = new CheckBox { IsChecked = on, VerticalAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(c, name);
            c.Checked += (_, _) => set(true); c.Unchecked += (_, _) => set(false);
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); Grid.SetColumn(c, 1); g.Children.Add(words); g.Children.Add(c);
            var line = new Border { Child = g, Background = Brushes.Transparent, Cursor = Cursors.Hand, Padding = new Thickness(14, 8, 8, 9) };
            line.MouseEnter += (_, _) => line.Background = MeterDetail.Hex("#FFFFFF", .03); line.MouseLeave += (_, _) => line.Background = Brushes.Transparent;
            line.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is DependencyObject d && IsInside(d, c)) return; c.IsChecked = c.IsChecked != true; };
            return (line, c);
        }
        Border Box(UIElement inside) => new() { Child = inside, Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(0, 4, 0, 4) };

        page.Children.Add(Box(Option(T("Marcas del grupo en el mapa", "Group marks on the map"), T("Los números del piso y los símbolos sobre los jugadores.", "The numbers on the floor and the symbols on players."), Mechanics.IsOn(TeamMark.Key), on => Mechanics.Set(TeamMark.Key, on)).Line));

        var cols = new Grid { Margin = new Thickness(0, 6, 0, 0) }; cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ListWide) }); cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Gap) }); cols.ColumnDefinitions.Add(new ColumnDefinition());
        page.Children.Add(cols); var list = new StackPanel(); cols.Children.Add(list);
        var aside = new Border { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 30, 0, 0) }; Grid.SetColumn(aside, 2); cols.Children.Add(aside); // level with the first boss
        bool narrow = false; var rows = new List<(Mechanics.Place Place, Mechanics.Boss Boss, Border Row, Border Under, Action Draw)>();

        UIElement Alerts(Mechanics.Place place, Mechanics.Boss boss)
        {
            var s = new StackPanel(); bool on = Mechanics.IsOn(boss.Key);
            if (!narrow)
            {
                var head = new StackPanel { Margin = new Thickness(14, 8, 14, 10) }; head.Children.Add(new TextBlock { Text = boss.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) }); head.Children.Add(new TextBlock { Text = place.Name, FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 2, 0, 0) });
                s.Children.Add(head);
            }
            if (!on) s.Children.Add(new TextBlock { Text = T("Este jefe está apagado: no avisa de nada.", "This boss is off: it gives no alerts."), FontSize = 12, Foreground = Hex("#F2C230"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 2, 14, 8) });
            var all = new StackPanel { IsEnabled = on, Opacity = on ? 1 : .45 };
            foreach (var m in boss.Mechs)
            {
                var (line, _) = Option(m.Name, m.What, Mechanics.IsOn(m.Key), x => { Mechanics.Set(m.Key, x); foreach (var r in rows) if (r.Boss == boss) r.Draw(); });
                line.BorderBrush = Hex(Styles.Line); line.BorderThickness = new Thickness(0, narrow && all.Children.Count == 0 ? 0 : 1, 0, 0); all.Children.Add(line);
            }
            s.Children.Add(all); return s;
        }
        void Fill()
        {
            aside.Child = null;
            foreach (var r in rows)
            {
                r.Draw(); bool here = r.Boss.Key == mechBoss; r.Under.Child = narrow && here ? Alerts(r.Place, r.Boss) : null; r.Under.Visibility = r.Under.Child == null ? Visibility.Collapsed : Visibility.Visible;
                if (!narrow && here) aside.Child = Box(Alerts(r.Place, r.Boss));
            }
            Follow();
        }
        // The alerts stay in sight when the list is longer than the window.
        void Follow()
        {
            if (narrow || behind == null || !cols.IsVisible) { aside.RenderTransform = null; return; }
            cols.UpdateLayout(); double top; try { top = cols.TransformToAncestor(behind).Transform(new Point()).Y + aside.Margin.Top; } catch (InvalidOperationException) { return; }
            aside.RenderTransform = new TranslateTransform(0, Math.Clamp(8 - top, 0, Math.Max(0, cols.ActualHeight - aside.Margin.Top - aside.ActualHeight)));
        }

        foreach (var place in Mechanics.All)
        {
            list.Children.Add(new TextBlock { Text = place.Name.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 10, 0, 6) });
            var group = new StackPanel(); list.Children.Add(Box(group));
            foreach (var boss in place.Bosses)
            {
                var arrow = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 9, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 10, 0) };
                var name = new TextBlock { Text = boss.Name, FontSize = 13, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                var count = new TextBlock { FontSize = 11.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
                var on = new CheckBox { IsChecked = Mechanics.IsOn(boss.Key), VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Encender o apagar todo este jefe", "Turn this whole boss on or off") }; System.Windows.Automation.AutomationProperties.SetName(on, boss.Name);
                var g = new Grid(); foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
                Grid.SetColumn(name, 1); Grid.SetColumn(count, 2); Grid.SetColumn(on, 3); foreach (UIElement e in new UIElement[] { arrow, name, count, on }) g.Children.Add(e);
                var row = new Border { Child = g, Cursor = Cursors.Hand, Height = 33, CornerRadius = new CornerRadius(6), Margin = new Thickness(4, 0, 4, 0), Padding = new Thickness(7, 0, 4, 0), BorderThickness = new Thickness(3, 0, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(row, boss.Name);
                var under = new Border { Visibility = Visibility.Collapsed, Padding = new Thickness(0, 4, 0, 4) }; group.Children.Add(row); group.Children.Add(under);
                void Draw()
                {
                    bool here = boss.Key == mechBoss, lit = Mechanics.IsOn(boss.Key); int active = boss.Mechs.Count(m => Mechanics.IsOn(m.Key));
                    row.Background = here ? Hex(Styles.AccentDark) : row.IsMouseOver ? Hex("#1C1D21") : Brushes.Transparent; row.BorderBrush = here ? Hex(Styles.Accent) : Brushes.Transparent; name.FontWeight = here ? FontWeights.SemiBold : FontWeights.Normal; name.Foreground = Hex(lit ? Styles.Ink : Styles.Soft);
                    arrow.Text = narrow && here ? "\uE70D" : "\uE76C"; count.Text = !lit ? T("Apagado", "Off") : active < boss.Mechs.Length ? T($"{active} de {boss.Mechs.Length}", $"{active} of {boss.Mechs.Length}") : ""; // all of them on: nothing to say
                }
                row.MouseEnter += (_, _) => Draw(); row.MouseLeave += (_, _) => Draw();
                row.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is DependencyObject d && IsInside(d, on)) return; mechBoss = narrow && mechBoss == boss.Key ? "" : boss.Key; Fill(); };
                on.Click += (_, _) => { Mechanics.Set(boss.Key, on.IsChecked == true); if (mechBoss == boss.Key) Fill(); else Draw(); };
                rows.Add((place, boss, row, under, Draw));
            }
        }
        void Fit()
        {
            if (behind == null) return; double room = behind.ActualWidth - 48 - 16; if (room <= 0) return;
            bool was = narrow; narrow = room < ListLeast + Gap + Least; page.Width = narrow ? Math.Max(320, room) : Math.Min(room, ListWide + Gap + DetailWide);
            cols.ColumnDefinitions[0].Width = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(Math.Clamp(room - Gap - DetailWide, ListLeast, ListWide)); cols.ColumnDefinitions[1].Width = new GridLength(narrow ? 0 : Gap); cols.ColumnDefinitions[2].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            if (!narrow && mechBoss == "") mechBoss = rows[0].Boss.Key; if (was != narrow || aside.Child == null && !narrow) Fill(); else Follow();
        }
        SizeChangedEventHandler sized = (_, _) => Fit(); ScrollChangedEventHandler moved = (_, _) => Follow(); ScrollViewer heard = null;
        page.Loaded += (_, _) => { if (heard == null && behind != null) { heard = behind; heard.SizeChanged += sized; heard.ScrollChanged += moved; } Fit(); };
        page.Unloaded += (_, _) => { if (heard != null) { heard.SizeChanged -= sized; heard.ScrollChanged -= moved; heard = null; } };
        if (startArgs != null && Array.IndexOf(startArgs, "--boss") is >= 0 and var at && at + 1 < startArgs.Length) mechBoss = startArgs[at + 1]; // test pictures
        else if (mechBoss == "") mechBoss = rows[0].Boss.Key;
        if (startArgs != null && Array.IndexOf(startArgs, "--press") is >= 0 and var p && p + 1 < startArgs.Length) // test pictures: the same click as the mouse, on each of these bosses
            page.Loaded += (_, _) => { foreach (var k in startArgs[p + 1].Split(',')) rows.First(r => r.Boss.Key == k).Row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }); };
        Fill(); return page;
    }
}
