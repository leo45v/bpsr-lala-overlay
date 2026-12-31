using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The panel editor's right side: the panels on the screen, one line each, and the settings of the one you pick with a picture of how it looks.</summary>
public partial class App
{
    /// <summary>The panels of <see cref="PlaceList"/> in order: their icon and their name in the list of those that hide in menus. From <see cref="FirstBar"/> on, the bars.</summary>
    static readonly (string Glyph, string Menu)[] PanelMarks = { ("\uE707", "map"), ("\uE945", "now"), ("\uE8FD", "next"), ("\uE716", "party"), ("\uE8B0", "arrow"), ("\uE9D2", "stats"), ("\uEA8F", "tracking"), ("\uE9D9", "meter"), ("\uE95E", "life"), ("\uE7BA", "alerts"), ("\uEC32", "food"), ("\uE734", "vows") };
    const int FirstBar = 12, NoPanel = -1, MeterPlace = 7, VowPlace = 11;
    static (string Glyph, string Menu) MarkOf(int i) => i < FirstBar ? PanelMarks[i] : ("\uE916", "bars");
    /// <summary>The picture each panel has in <see cref="Preview"/>.</summary>
    static int PictureOf(int i) => i < 6 ? i : i == 6 ? 8 : i + 2;
    int openPanel = NoPanel, openPanelTab; Action editorAgain;

    static TextBlock Glyph(string glyph, double size, string color) => new() { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = size, Foreground = Hex(color), VerticalAlignment = VerticalAlignment.Center };
    static TextBlock Small(string s, double top = 0) => new() { Text = s, FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, 6) };

    /// <summary>A name, a slider and its value, in one line. It changes things while it moves; what is heavy waits for <paramref name="done"/>.</summary>
    static Grid SlideRow(string name, double min, double max, double step, double value, Func<double, string> text, Action<double> set, Action done = null)
    {
        var g = new Grid { Margin = new Thickness(0, 5, 0, 7) };
        foreach (var w in new[] { new GridLength(1, GridUnitType.Star), new GridLength(130), new GridLength(48) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var label = new TextBlock { Text = text(value), FontSize = 12, Foreground = Hex(Styles.Accent), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var s = new Slider { Minimum = min, Maximum = max, SmallChange = step, LargeChange = step, TickFrequency = step, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, Value = value, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(s, name);
        s.ValueChanged += (_, _) => { label.Text = text(s.Value); set(s.Value); };
        if (done != null) { s.PreviewMouseLeftButtonUp += (_, _) => done(); s.LostKeyboardFocus += (_, _) => done(); }
        g.Children.Add(new TextBlock { Text = name, FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0) });
        Grid.SetColumn(s, 1); g.Children.Add(s); Grid.SetColumn(label, 2); g.Children.Add(label); return g;
    }
    static Grid SettingRow(string name, UIElement control, string help = null, bool below = false)
    {
        var g = new Grid { Margin = new Thickness(0, 5, 0, 8) }; var n = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        n.Children.Add(new TextBlock { Text = name, FontSize = 12.5, Foreground = Hex(Styles.Ink), TextWrapping = TextWrapping.Wrap }); if (help != null) { var t = Small(help, 2); t.Margin = new Thickness(0, 2, 12, 0); n.Children.Add(t); }
        if (below) { g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); n.Margin = new Thickness(0, 0, 0, 6); Grid.SetRow(control, 1); }
        else { g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); Grid.SetColumn(control, 1); }
        g.Children.Add(n); g.Children.Add(control); return g;
    }

    /// <summary>Every panel, one line each: the eye shows or hides it, the rest of the line opens its settings.</summary>
    /// <param name="again">Draws the page again: a panel came or went.</param>
    /// <param name="light">Points at the box of a panel on the drawing of the screen.</param>
    Border PanelListCard(List<(string Name, Overlay W, Func<bool> On, Action<bool> SetOn, Action Save)> panels, Action again, Action<int, bool> light)
    {
        var list = new StackPanel(); int shown = panels.Count(p => p.On());
        var top = Spread(new TextBlock { Text = T("Paneles", "Panels"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) }, new TextBlock { Text = T($"{shown} de {panels.Count} en pantalla", $"{shown} of {panels.Count} on screen"), FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center });
        top.Margin = new Thickness(6, 0, 6, 8); list.Children.Add(top);
        for (int i = 0; i < panels.Count; i++)
        {
            int k = i; var p = panels[i]; bool on = p.On();
            var words = new StackPanel { Orientation = Orientation.Horizontal }; var glyph = Glyph(MarkOf(i).Glyph, 15, on ? Styles.Accent : "#6B6F77"); glyph.Width = 28; words.Children.Add(glyph);
            words.Children.Add(new TextBlock { Text = p.Name, FontSize = 13, Foreground = Hex(on ? Styles.Ink : "#85898F"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 176 });
            var gear = Glyph("\uE713", 12.5, Styles.Soft); gear.Margin = new Thickness(0, 0, 8, 0);
            var say = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var pupil = Glyph(on ? "\uE7B3" : "\uED1A", 14, on ? Styles.Accent : "#9A9EA6"); pupil.Margin = new Thickness(0, 0, 6, 0); say.Children.Add(pupil);
            say.Children.Add(new TextBlock { Text = on ? T("Visible", "Shown") : T("Oculto", "Hidden"), FontSize = 11.5, Foreground = Hex(on ? Styles.Ink : "#9A9EA6"), VerticalAlignment = VerticalAlignment.Center });
            var eye = new Border { Child = say, Width = 76, Padding = new Thickness(0, 4, 0, 5), CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1), Background = Hex(on ? "#2B2D33" : "#17181B"), BorderBrush = Hex(on ? "#4A4D55" : "#33363C"), Cursor = Cursors.Hand, ToolTip = on ? T("Clic para ocultarlo", "Click to hide it") : T("Clic para mostrarlo", "Click to show it") };
            eye.MouseEnter += (_, _) => eye.BorderBrush = Hex(Styles.Accent); eye.MouseLeave += (_, _) => eye.BorderBrush = Hex(on ? "#4A4D55" : "#33363C");
            eye.MouseLeftButtonUp += (_, e) => { e.Handled = true; p.SetOn(!on); again(); };
            System.Windows.Automation.AutomationProperties.SetName(eye, (on ? T("Quitar de la pantalla: ", "Take off the screen: ") : T("Mostrar en la pantalla: ", "Show on the screen: ")) + p.Name);
            var side = new StackPanel { Orientation = Orientation.Horizontal }; side.Children.Add(gear); side.Children.Add(eye);
            var row = new Border { Child = Spread(words, side), Padding = new Thickness(8, 4, 4, 4), Margin = new Thickness(0, 0, 0, 2), CornerRadius = new CornerRadius(7), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = T("Ver sus ajustes", "See its settings") };
            System.Windows.Automation.AutomationProperties.SetName(row, p.Name);
            row.MouseEnter += (_, _) => { row.Background = Hex("#24262B"); gear.Foreground = Hex(Styles.Accent); light(k, true); }; row.MouseLeave += (_, _) => { row.Background = Brushes.Transparent; gear.Foreground = Hex(Styles.Soft); light(k, false); };
            row.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenPanel(k); };
            list.Children.Add(row);
        }
        return Card(list, new Thickness(10, 14, 10, 12));
    }

    /// <summary>What is the same for every panel, and what the meter and the shortcuts need.</summary>
    Border AllPanelsCard(Action placed)
    {
        var s = new StackPanel(); s.Children.Add(Caption(T("Todos los paneles", "Every panel")));
        s.Children.Add(SlideRow(T("Tamaño", "Size"), 50, 200, 5, Math.Round(Overlay.Everything * 100), v => $"{v:0}%", v => { Overlay.Everything = v / 100; ApplyPanelScale(); placed(); }, SaveSizes));
        s.Children.Add(SlideRow(T("Opacidad", "Opacity"), 30, 100, 5, Math.Round(opacity * 100), v => $"{v:0}%", v => { opacity = v / 100; ApplyOpacity(); SaveEditor(); }));
        void Line() => s.Children.Add(new Border { Height = 1, Background = Hex(Styles.Line), Margin = new Thickness(0, 6, 0, 12) });
        Line(); s.Children.Add(Caption(T("Detección de combate", "Combat detection")));
        void Saved() { MeterSaved(); editorAgain?.Invoke(); }
        s.Children.Add(SettingRow(T("Estás en combate mientras", "You are in combat while"), Segmented(new[] { T("El juego diga", "Game says"), T("Golpees", "You hit"), T("Tu grupo", "Group hits") }, MeterLook.Combat, i => { MeterLook.Combat = i; Saved(); }), below: true));
        s.Children.Add(SettingRow(T("Y durante este tiempo después", "And this long after"), Tight(MeterLook.AfterSeconds.Select(x => $"{x:0} s").ToArray(), MeterLook.After, i => { MeterLook.After = i; Saved(); }), below: true));
        s.Children.Add(SettingRow(T("El medidor se actualiza cada", "The meter refreshes every"), Tight(new[] { "50 ms", "100", "250", "500", "1 s" }, MeterLook.Refresh, i => { MeterLook.Refresh = i; Saved(); }), below: true));
        Line(); s.Children.Add(Caption(T("Atajos", "Shortcuts")));
        foreach (var (name, keys) in new[] { (T("Editar sobre el juego", "Edit over the game"), "Ctrl+Shift+M"), (T("Ocultar o mostrar todos", "Hide or show all"), "Ctrl+Shift+H") })
            s.Children.Add(SettingRow(name, new Border { Child = new TextBlock { Text = keys, FontSize = 11.5, Foreground = Hex(Styles.Ink) }, Background = Hex("#141518"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 4) }));
        return Card(s, new Thickness(16, 14, 16, 10));
    }
    /// <summary>Choices with little room each.</summary>
    Border Tight(string[] names, int chosen, Action<int> pick)
    {
        var b = Segmented(names, chosen, pick); foreach (Border t in ((StackPanel)b.Child).Children) { t.Padding = new Thickness(7, 5, 7, 6); ((TextBlock)t.Child).FontSize = 11.5; } return b;
    }

    void ClosePanel() { if (openPanel == NoPanel) return; openPanel = NoPanel; Cover(null, null); editorAgain?.Invoke(); }
    /// <summary>Goes to the page where the rest of a panel is chosen.</summary>
    void PanelPage(int to) { ClosePanel(); openPage?.Invoke(to); }

    /// <summary>Over the page: the settings of one panel, and at its side how it looks.</summary>
    void OpenPanel(int i)
    {
        void Again() => OpenPanel(i);
        var all = PlaceList(Again); if (i < 0 || i >= all.Count) { ClosePanel(); return; }
        if (openPanel != i) openPanelTab = 0; openPanel = i;
        var p = all[i]; var bar = i >= FirstBar ? PlayingBars[i - FirstBar] : null; var (glyph, menu) = MarkOf(i);

        // How it looks: made again with each change.
        var stage = new Border { Width = 420, MinHeight = 210, Background = Hex("#454B55"), CornerRadius = new CornerRadius(11, 11, 0, 0), Padding = new Thickness(16) };
        void Draw()
        {
            FrameworkElement look; double scale = i == MeterPlace ? MeterLook.Scale : p.W.Zoom;
            if (i == MeterPlace) { var m = new MeterPanel { View = previewRaid ? MeterPanel.RaidSample() : MeterPanel.Sample(), Opacity = MeterLook.Opacity, IsHitTestVisible = false }; m.Refresh(); look = m; }
            else { if (bar == null) foreach (var en in new[] { false, true }) previews.Remove((PictureOf(i), en)); var pic = bar != null ? BarLook(bar) : Preview(PictureOf(i)); look = new Image { Source = pic, Width = pic.PixelWidth, Height = pic.PixelHeight, Opacity = opacity }; }
            look.LayoutTransform = new ScaleTransform(scale, scale);
            stage.Child = new Viewbox { Child = look, StretchDirection = StretchDirection.DownOnly, MaxHeight = 420, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }
        Draw();

        var box = new StackPanel(); void Row(string name, UIElement control, string help = null, bool below = false) => box.Children.Add(SettingRow(name, control, help, below));
        Button Go(string text, int to) { var b = MakeButton(text, (_, _) => PanelPage(to)); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 8); return b; }
        void Size() => box.Children.Add(SlideRow(T("Tamaño", "Size"), 50, 250, 10, Math.Round(p.W.Zoom * 100), v => $"{v:0}%", v => { p.W.Zoom = v / 100; if (i == 4) arrowMoved = true; Draw(); }, p.Save));
        void MeterOnes() { MeterSaved(); Again(); }
        UIElement Slide(double min, double max, double value, Func<double, string> text, Action<double> set) => SlideOnly(min, max, value, text, v => { set(v); Draw(); }, MeterOnes);
        Grid Line(string name, UIElement control, string help, bool below) => SettingRow(name, control, help, below || control is Border { Child: StackPanel { Children.Count: > 3 } });
        var tabs = new List<(string Name, int Id)>();
        switch (i)
        {
            case 0: Size(); box.Children.Add(Go(T("Elegir jefes y mecánicas", "Choose bosses and mechanics"), 2)); break;
            case 1 or 2:
                var q = i == 1 ? current : coming; Size();
                box.Children.Add(SlideRow(T("Ancho", "Width"), 140, 800, 10, Math.Round(q.HalfWidth), v => $"{v:0}", v => { q.HalfWidth = v; Draw(); }, SaveTimers));
                box.Children.Add(SlideRow(T("Alto de la barra", "Bar height"), 16, 110, 1, Math.Round(q.BarHeight), v => $"{v:0}", v => { q.BarHeight = v; Draw(); }, SaveTimers));
                box.Children.Add(SlideRow(T("Tamaño del texto", "Text size"), 9, 48, 1, Math.Round(q.TextHeight), v => $"{v:0}", v => { q.TextHeight = v; Draw(); }, SaveTimers));
                box.Children.Add(SlideRow(T("Pasa al grande a los", "Goes big at"), 2, 8, 1, TimerPanel.SoonSeconds, v => $"{v:0} s", v => TimerPanel.SoonSeconds = v, SaveTimers));
                Row(T("Mostrar iconos", "Show icons"), Switch(TimerPanel.WithIcons, x => { TimerPanel.WithIcons = x; SaveTimers(); Draw(); }), T("Vale para los dos paneles de avisos.", "For both alert panels."));
                box.Children.Add(Go(T("Elegir jefes y mecánicas", "Choose bosses and mechanics"), 2)); break;
            case 4:
                Size(); var center = MakeButton(T("Flecha al centro otra vez", "Arrow back to the center"), (_, _) => { arrowMoved = false; arrow.Zoom = 1; SavePositions(); CenterArrow(); Again(); }); center.HorizontalAlignment = HorizontalAlignment.Left; center.Margin = new Thickness(0, 6, 0, 8); box.Children.Add(center); break;
            case 5:
                Stats.Edited = Stats.For(PlayingSpec); Size();
                box.Children.Add(SlideRow(T("Tamaño de letra", "Text size"), 10, 22, 1, Stats.TextSize, v => $"{v:0}", v => { Stats.TextSize = v; Draw(); }, () => Stats.Save()));
                Row(T("Ancho ajustado", "Fitted width"), Switch(Stats.Edited.Fit, x => { Stats.Edited.Fit = x; Stats.Save(); Draw(); }), T("Los números quedan cerca de los nombres.", "The numbers stay close to the names."));
                Row(T("Mostrar", "Show"), Segmented(new[] { T("En peleas", "In fights"), T("Peleas y enfriamientos", "Fights and cooldowns"), T("Siempre", "Always") }, Stats.Edited.When switch { 1 => 0, 2 => 1, _ => 2 }, k => { Stats.Edited.When = k switch { 0 => 1, 1 => 2, _ => 0 }; Stats.Save(); Again(); }), below: true);
                box.Children.Add(Go(T("Elegir y ordenar los stats", "Choose and sort the stats"), 3)); break;
            case MeterPlace:
                tabs.AddRange(new[] { (T("Conteo", "Counting"), 0), (T("Columnas", "Columns"), 1), (T("Filas", "Rows"), 2), (T("Cabecera y pie", "Header and footer"), 3), (T("Entre combates", "Between fights"), 4), (T("Estilo", "Style"), 5) });
                MeterTab(box, tabs[Math.Clamp(openPanelTab, 0, tabs.Count - 1)].Id, Again, MeterOnes, Line, Slide); break;
            case 8: Size(); TeamTab(box, Line, MeterOnes, 1); break;
            case 9: Size(); TeamTab(box, Line, MeterOnes, 2); break;
            case 10: Size(); FoodTab(box, Line, (a, b, v, t, set) => Slide(a, b, v, t, set), MeterOnes, true); break;
            case VowPlace:
                box.Children.Add(Small(T("Quién tiene cada voto en el Oath Trial. Un círculo vacío es que todavía no eligió.", "Who has which vow in the Oath Trial. An empty circle means not picked yet.")));
                box.Children.Add(SlideRow(T("Tamaño", "Size"), 50, 200, 5, Math.Round(p.W.Zoom * 100), v => $"{v:0}%", v => { p.W.Zoom = v / 100; Draw(); }, p.Save));
                Row(T("Mostrar nombres", "Show names"), Switch(MeterLook.VowNames, x => { MeterLook.VowNames = x; MeterLook.VowGap = 0; MeterLook.Save(); Again(); }), T("Sin nombres quedan solo los iconos, para ponerlos al lado de la lista de grupo del juego: van en el mismo orden.", "Without names only the icons are left, to put them next to the game's party list: they go in the same order."));
                box.Children.Add(SlideRow(T("Separación entre filas", "Room between rows"), 24, 90, 1, MeterLook.VowGap > 0 ? MeterLook.VowGap : VowPanel.UsualGap, v => $"{v:0}", v => { MeterLook.VowGap = v == VowPanel.UsualGap ? 0 : v; Draw(); }, MeterLook.Save)); break;
            case >= FirstBar:
                Size();
                Row(T("Mostrar", "Show"), Segmented(new[] { T("En peleas", "In fights"), T("Peleas y enfriamientos", "Fights and cooldowns"), T("Siempre", "Always") }, Tracking.During switch { 1 => 0, 2 => 1, _ => 2 }, k => { Tracking.During = k switch { 0 => 1, 1 => 2, _ => 0 }; Tracking.Save(); Again(); }), T("Vale para todas tus barras.", "For all your bars."), true);
                var edit = MakeButton(T("Elegir qué muestra y su estilo", "Choose what it shows and its style"), (_, _) =>
                {
                    editClass = PlayingClass; editItem = -1; int at = Tracking.ProfileOf(editClass).Now.Bars.IndexOf(bar); editBar = Math.Max(0, at); PanelPage(4);
                }); edit.HorizontalAlignment = HorizontalAlignment.Left; edit.Margin = new Thickness(0, 6, 0, 8); box.Children.Add(edit); break;
            default: Size(); break;
        }
        // The same for every panel.
        if (i != VowPlace && (tabs.Count == 0 || openPanelTab == 0))
        {
            box.Children.Add(new Border { Height = 1, Background = Hex(Styles.Line), Margin = new Thickness(0, 6, 0, 8) });
            Row(T("Ocultar al abrir un menú del juego", "Hide when a game menu opens"), Switch(hiddenInMenus.Contains(menu), x => { if (x) hiddenInMenus.Add(menu); else hiddenInMenus.Remove(menu); SaveMenus(); }), bar != null ? T("Vale para todas tus barras.", "For all your bars.") : null);
        }
        if (i == MeterPlace) box.Children.Add(Go(T("Historial, jugadores y análisis", "History, players and analysis"), MeterPage));

        var card = new StackPanel(); var title = new StackPanel { Orientation = Orientation.Horizontal }; var mark = Glyph(glyph, 16, Styles.Accent); mark.Width = 28; title.Children.Add(mark);
        title.Children.Add(new TextBlock { Text = p.Name, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center });
        var head = Spread(title, SmallIcon("\uE8BB", T("Cerrar", "Close"), ClosePanel)); head.Margin = new Thickness(0, 0, 0, 10); card.Children.Add(head);
        if (tabs.Count > 0)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            for (int t = 0; t < tabs.Count; t++)
            {
                int k = t; bool on = t == openPanelTab; var name = new TextBlock { Text = tabs[t].Name, FontSize = 12.5, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(on ? Styles.Ink : Styles.Soft) };
                var tab = new Border { Child = name, Padding = new Thickness(10, 5, 10, 6), Background = Brushes.Transparent, BorderBrush = on ? Hex(Styles.Accent) : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand };
                tab.MouseEnter += (_, _) => name.Foreground = Hex(Styles.Ink); tab.MouseLeave += (_, _) => { if (!on) name.Foreground = Hex(Styles.Soft); };
                tab.MouseLeftButtonUp += (_, e) => { e.Handled = true; openPanelTab = k; Again(); }; row.Children.Add(tab);
            }
            card.Children.Add(row);
        }
        card.Children.Add(box);

        var side = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
        var under = new StackPanel { Margin = new Thickness(14, 2, 14, 8) }; var frame = new StackPanel(); frame.Children.Add(stage); frame.Children.Add(under); side.Children.Add(new Border { Child = frame, Background = Hex(Styles.Card), BorderBrush = Hex("#3A3D44"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12) });
        under.Children.Add(Small(T("Datos de ejemplo, para ver lo que cambias.", "Sample data, to see what you change."), 6));
        if (i == MeterPlace) under.Children.Add(Segmented(new[] { T("En grupo", "In a party"), T("En raid", "In a raid") }, previewRaid ? 1 : 0, k => { previewRaid = k == 1; Again(); }));
        var both = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, 24, 16, 24) };
        both.Children.Add(new Border { Child = card, Width = 420, VerticalAlignment = VerticalAlignment.Top, Background = Hex(Styles.Card), BorderBrush = Hex("#3A3D44"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 14, 18, 14) }); both.Children.Add(side);
        both.MouseLeftButtonUp += (_, e) => e.Handled = true; Cover(both, ClosePanel);
    }
    /// <summary>A slider and its value, for the rows that already have their name.</summary>
    static UIElement SlideOnly(double min, double max, double value, Func<double, string> text, Action<double> set, Action done)
    {
        var label = new TextBlock { Text = text(value), FontSize = 12, Foreground = Hex(Styles.Accent), Width = 46, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = 140, IsSnapToTickEnabled = true, TickFrequency = 1, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        s.ValueChanged += (_, _) => { set(s.Value); label.Text = text(s.Value); }; s.PreviewMouseLeftButtonUp += (_, _) => done(); s.LostKeyboardFocus += (_, _) => MeterLook.Save();
        var g = new StackPanel { Orientation = Orientation.Horizontal }; g.Children.Add(s); g.Children.Add(label); return g;
    }

    /// <summary>Test: opens every panel with each of its tabs, and takes each one off the screen and back.</summary>
    string TestPanels()
    {
        var said = new List<string>(); int n = PlaceList(() => { }).Count; var was = PlaceList(() => { }).Select(p => p.On()).ToArray();
        for (int i = 0; i < n; i++)
        {
            string name = PlaceList(() => { })[i].Name;
            try
            {
                OpenPanel(i); bool open = veil.Visibility == Visibility.Visible; for (int t = 0; t < (i == MeterPlace ? 6 : 1); t++) { openPanelTab = t; OpenPanel(i); veil.UpdateLayout(); }
                ClosePanel(); bool shut = veil.Visibility != Visibility.Visible;
                PlaceList(() => { })[i].SetOn(false); editorAgain(); bool off = !PlaceList(() => { })[i].On(); PlaceList(() => { })[i].SetOn(true); editorAgain(); bool on = PlaceList(() => { })[i].On();
                said.Add($"{(open && shut && off && on ? "ok" : "MAL")} {i} {name}: abre {open}, cierra {shut}, quita {off}, vuelve {on}");
            }
            catch (Exception e) { said.Add($"MAL {i} {name}: {e.Message} {e.StackTrace?.Split('\n')[0]}"); }
        }
        for (int i = 0; i < n; i++) if (PlaceList(() => { })[i].On() != was[i]) PlaceList(() => { })[i].SetOn(was[i]);
        return string.Join("\n", said);
    }
}
