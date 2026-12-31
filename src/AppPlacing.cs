using static LalaOverlay.Language;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace LalaOverlay;

/// <summary>Placing the panels over the game itself: a bar at the top with what there is to do, and the grid they snap to.</summary>
public partial class App
{
    /// <summary>Test: nothing of what is done is kept.</summary>
    internal static bool NoSaving;
    Overlay doneWin, gridWin; StackPanel doneBody; bool doneList;

    // What can be undone: how everything was before each change.
    record Arranged(List<(Overlay W, double Left, double Top, double Zoom, bool On)> All, bool Arrow);
    readonly List<Arranged> undo = new(); Arranged lastSeen; Overlay lastMoved; long lastMovedAt; bool arranging;
    Arranged Now() => new(PlaceList(() => { }).Select(p => (p.W, p.W.Left, p.W.Top, p.W.Zoom, p.On())).ToList(), arrowMoved);
    bool Same(Arranged a, Arranged b) => a.Arrow == b.Arrow && a.All.Count == b.All.Count && a.All.Zip(b.All).All(x => x.First.W == x.Second.W && x.First.On == x.Second.On && Math.Abs(x.First.Zoom - x.Second.Zoom) < .001
        && (x.First.W == arrow && !a.Arrow || Math.Abs(x.First.Left - x.Second.Left) < .5 && Math.Abs(x.First.Top - x.Second.Top) < .5));
    /// <summary>Something changed. Several turns of the wheel in a row over one panel are one change.</summary>
    void Noted(Overlay who = null)
    {
        if (!moving || arranging || lastSeen == null) return;
        var now = Now(); if (Same(now, lastSeen)) return;
        long at = Environment.TickCount64; if (!(who != null && who == lastMoved && at - lastMovedAt < 700 && undo.Count > 0)) undo.Add(lastSeen);
        if (undo.Count > 60) undo.RemoveAt(0); lastMoved = who; lastMovedAt = at; lastSeen = now; FillBar();
    }
    void SaveAllPlaces()
    {
        SaveEditor(); SaveTimers(); SaveParty(); SavePositions(); SaveTeamPlaces(); SaveMeterPlace(); for (int k = 0; k < barWins.Count; k++) SaveBar(k);
    }
    /// <summary>Several panels changed at once: kept, and drawn where they are now.</summary>
    void Arrange(Action what) { arranging = true; try { what(); SaveAllPlaces(); } finally { arranging = false; } Pulse(0); }
    void Undo()
    {
        if (undo.Count == 0) return; var s = undo[^1]; undo.RemoveAt(undo.Count - 1);
        Arrange(() =>
        {
            foreach (var x in PlaceList(() => { }).ToList())
            {
                int i = s.All.FindIndex(a => a.W == x.W); if (i < 0) continue; var was = s.All[i];
                x.W.Zoom = was.Zoom; if (!double.IsNaN(was.Left)) { x.W.Left = was.Left; x.W.Top = was.Top; } if (x.On() != was.On) x.SetOn(was.On);
            }
            arrowMoved = s.Arrow; if (!arrowMoved) CenterArrow();
        });
        lastSeen = Now(); lastMoved = null; FillBar();
    }
    /// <summary>The screen where most of the panels are.</summary>
    Rect PlacingScreen()
    {
        var l = Screens(); var seen = Panels.Where(w => w.IsVisible).ToList();
        return l.OrderByDescending(r => seen.Count(w => r.Contains(new Point(w.Left + w.Box.Width / 2, w.Top + w.Box.Height / 2)))).ThenByDescending(r => r.Contains(new Point(1, 1))).First();
    }
    /// <summary>Every panel where it is the first time the program is opened, on the screen being used; the bars one under another, so that none covers the next.</summary>
    void FirstPlaces()
    {
        var a = PlacingScreen(); void At(Overlay w, double x, double y) { if (w == null) return; w.Left = a.X + x; w.Top = a.Y + y; }
        At(overlay, a.Width - 340, 260); At(smallWindow, a.Width - 325, Math.Min(575, a.Height - 230)); At(big, a.Width / 2 - 194, a.Height * .1); At(statsWindow, 20, a.Height * .1); At(alertWindow, a.Width / 2 - 210, a.Height * .2);
        At(partyWindow, 20, a.Height * .32); At(lifeWin, a.Width - 560, a.Height * .12); At(foodWin, a.Width - 300, a.Height * .42); At(vowWin, 250, a.Height * .3); At(noticeWin, a.Width / 2 + 190, a.Height * .45); At(meterWin, 24, a.Height * .32);
        double left = a.Width / 2 - 160, top = a.Height * .55, wide = 0;
        for (int k = 0; k < barWins.Count && k < PlayingBars.Count; k++)
        {
            var b = barWins[k].W.Box; if (top + b.Height > a.Height * .93 && wide > 0) { left += wide + 16; top = a.Height * .55; wide = 0; }
            At(barWins[k].W, left, top); top += b.Height + 26; wide = Math.Max(wide, b.Width);
        }
        arrowMoved = false; CenterArrow();
    }
    /// <summary>With the grid on, what is dropped goes to the nearest line, by the edge that is seen.</summary>
    void ToGrid(Overlay w)
    {
        if (!snap || !moving || w == vowWin) return; /* the vows line up with the list of the game */ var mid = new Point(w.Left + w.Box.Width / 2, w.Top + w.Box.Height / 2); var all = Screens(); int i = all.FindIndex(r => r.Contains(mid)); if (i < 0) return;
        var a = all[i]; double step = a.Width / GridCells[gridSize];
        w.Left = a.X + Math.Round((w.Left + w.Seen.X - a.X) / step) * step - w.Seen.X; w.Top = a.Y + Math.Round((w.Top + w.Seen.Y - a.Y) / step) * step - w.Seen.Y;
    }

    void ShowDone()
    {
        Overlay.Landed = ToGrid; Overlay.Placed = Noted;
        if (!moving) { doneWin?.Close(); gridWin?.Close(); doneWin = gridWin = null; doneBody = null; undo.Clear(); lastSeen = null; return; }
        undo.Clear(); lastMoved = null; lastSeen = Now(); if (doneWin != null || Overlay.NoNames) return;
        doneList = false; var a = PlacingScreen(); ShowGrid();
        doneWin = new Overlay(DoneBar(), "Lala placing panels (overlay)", () => { }) { Clickable = true }; doneWin.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) doneWin?.DragMove(); };
        doneWin.Left = doneWin.Top = -9000; doneWin.Show(); doneWin.UpdateLayout(); doneWin.Left = a.X + (a.Width - doneWin.ActualWidth) / 2; doneWin.Top = a.Y + 14;
    }
    /// <summary>The lines of the grid, under the panels. The clicks go through.</summary>
    void ShowGrid()
    {
        gridWin?.Close(); gridWin = null; if (!snap || !moving || Overlay.NoNames) return;
        var a = PlacingScreen(); double k = Overlay.Everything; var lines = GridLines(a.Width / k, a.Height / k);
        gridWin = new Overlay(lines, "Lala grid (overlay)", () => { }) { Left = a.X, Top = a.Y }; gridWin.Show();
        foreach (var w in Panels) if (w.IsVisible) w.Raise(); doneWin?.Raise();
    }
    FrameworkElement GridLines(double w, double h)
    {
        double step = w / GridCells[gridSize]; var pen = new Pen(Hex("#38FFFFFF"), 1); var cell = new GeometryDrawing(null, pen, new GeometryGroup { Children = { new LineGeometry(new Point(0, 0), new Point(step, 0)), new LineGeometry(new Point(0, 0), new Point(0, step)) } });
        var brush = new DrawingBrush(cell) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, step, step), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, step, step) }; brush.Freeze();
        return new Border { Width = w, Height = h, Background = brush, IsHitTestVisible = false };
    }

    FrameworkElement DoneBar()
    {
        doneBody = new StackPanel { Width = 760 }; FillBar();
        return new Border { Child = doneBody, Background = Hex("#F2121418"), BorderBrush = Hex(Styles.Accent), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 12, 11), Cursor = Cursors.SizeAll };
    }
    void FillBar()
    {
        if (doneBody == null) return; doneBody.Children.Clear();
        // on: null, something to press; true or false, a switch.
        Border Press(string icon, string text, Action f, bool? on = null, bool can = true, string tip = null)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; var ink = Hex(on == false ? "#9A9EA6" : Styles.Ink);
            if (icon != null) row.Children.Add(new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, Foreground = ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 7, 0) });
            row.Children.Add(new TextBlock { Text = text, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
            var b = new Border { Child = row, CornerRadius = new CornerRadius(7), Padding = new Thickness(11, 6, 11, 7), Margin = new Thickness(0, 0, 6, 0), BorderThickness = new Thickness(1), Background = Hex(on == true ? Styles.AccentDark : "#24272D"), BorderBrush = Hex(on == true ? Styles.Accent : "#444851"), Cursor = can ? Cursors.Hand : Cursors.Arrow, Opacity = can ? 1 : .4, ToolTip = tip };
            b.MouseLeftButtonDown += (_, e) => e.Handled = true; if (!can) return b;
            b.MouseEnter += (_, _) => b.BorderBrush = Hex(Styles.AccentOver); b.MouseLeave += (_, _) => b.BorderBrush = Hex(on == true ? Styles.Accent : "#444851");
            b.MouseLeftButtonUp += (_, e) => { e.Handled = true; f(); }; return b;
        }
        var top = new DockPanel { LastChildFill = false }; doneBody.Children.Add(top);
        top.Children.Add(new TextBlock { Text = T("Acomodar paneles", "Place the panels"), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center });
        var ok = MakeButton(T("✓  Listo", "✓  Done"), (_, _) => { if (moving) ToggleMove(); }, true); ok.FontSize = 14; ok.Margin = new Thickness(4, 0, 0, 0); ok.Padding = new Thickness(20, 6, 20, 7); ok.Focusable = false;
        var right = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(right, Dock.Right); top.Children.Add(right);
        right.Children.Add(Press("\uE7A7", T("Deshacer", "Undo"), Undo, can: undo.Count > 0, tip: T("Deshace el último cambio", "Undoes the last change")));
        right.Children.Add(Press("\uE72C", T("Posiciones iniciales", "Reset positions"), () => { Arrange(FirstPlaces); Noted(); }, tip: T("Todos los paneles vuelven a su lugar de inicio. Se puede deshacer.", "Every panel goes back to its first place. It can be undone.")));
        right.Children.Add(Press("\uE72C", T("Tamaños iniciales", "Reset sizes"), () => { Arrange(() => { foreach (var p in PlaceList(() => { })) p.W.Zoom = 1; }); Noted(); }, tip: T("Todos los paneles vuelven al 100 %. Se puede deshacer.", "Every panel goes back to 100%. It can be undone.")));
        right.Children.Add(ok);

        var list = PlaceList(() => { }); var second = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 0) }; doneBody.Children.Add(second);
        second.Children.Add(Press(doneList ? "\uE70E" : "\uE70D", T("Paneles", "Panels") + $" ({list.Count(p => p.On())}/{list.Count})", () => { doneList = !doneList; FillBar(); }, tip: T("Elige cuáles se ven", "Choose which ones are seen")));
        second.Children.Add(Press("\uE80A", T("Cuadrícula", "Grid"), () => { snap = !snap; SaveEditor(); ShowGrid(); FillBar(); }, snap, tip: T("Al soltar un panel, se alinea con las líneas", "When you drop a panel, it lines up with the grid")));
        string[] sizes = { T("Grande", "Large"), T("Media", "Medium"), T("Fina", "Fine"), T("Muy fina", "Very fine") };
        if (snap) second.Children.Add(Press(null, T("Líneas: ", "Lines: ") + sizes[gridSize], () => { gridSize = (gridSize + 1) % GridCells.Length; SaveEditor(); ShowGrid(); FillBar(); }, tip: T("Cambia el tamaño de la cuadrícula", "Changes the grid size")));
        second.Children.Add(new TextBlock { Text = T("Arrastra para mover. Esquina o rueda del mouse: tamaño.", "Drag to move. Corner or mouse wheel: size."), FontSize = 12, Foreground = Hex("#C9CEDA"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        if (!doneList) return;
        var chips = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; doneBody.Children.Add(chips);
        foreach (var p in list)
        {
            var c = Press(p.On() ? "\uE7B3" : "\uED1A", p.Name, () => { arranging = true; try { p.SetOn(!p.On()); } finally { arranging = false; } Pulse(0); Noted(); FillBar(); doneWin?.Raise(); }, p.On()); c.Margin = new Thickness(0, 0, 6, 6); chips.Children.Add(c);
        }
    }

    /// <summary>Test: what the bar does, without a mouse. Nothing is kept.</summary>
    void TestPlacing(List<string> said)
    {
        string Look() => string.Join(" ", PlaceList(() => { }).Select(p => $"{p.W.Left:0},{p.W.Top:0},{p.W.Zoom:0.##},{(p.On() ? 1 : 0)}"));
        // As many bars as some people have.
        while (PlayingBars.Count is > 0 and < 12) PlayingBars.Add(new Tracking.Bar { Name = $"Barra {PlayingBars.Count + 1}", Left = 100, Top = 100, Items = PlayingBars[0].Items }); Tracking.Version++; SyncBars(); PulseTracking(0); foreach (var w in Panels) w.UpdateLayout(); Pulse(1);
        void Say(string what, bool ok) => said.Add($"{what}: {(ok ? "ok" : "WRONG")}");
        undo.Clear(); lastMoved = null; lastSeen = Now(); string a = Look(); var list = PlaceList(() => { });
        overlay.Left += 50; Noted(overlay); string b = Look(); partyWindow.Zoom = 1.5; Noted(partyWindow); partyWindow.Zoom = 1.6; Noted(partyWindow); Say("the wheel twice is one change", undo.Count == 2); string c = Look();
        foreach (var p in list) { bool was = p.On(); p.SetOn(!was); Say($"switch {p.Name}", p.On() == !was); Noted(); } Say("each switch can be undone", undo.Count == 2 + list.Count); string d = Look();
        Arrange(() => { foreach (var p in PlaceList(() => { })) p.W.Zoom = 1; }); Noted(); Say("sizes at 100%", PlaceList(() => { }).All(p => p.W.Zoom == 1)); int n = undo.Count; if (n > 2 + list.Count) { Undo(); Say("sizes undone", Look() == d); }
        Arrange(FirstPlaces); Noted(); var at = PlacingScreen(); Say("first places on the screen", PlaceList(() => { }).All(p => p.W.Left >= at.X - 1 && p.W.Top >= at.Y - 1 && p.W.Left < at.Right && p.W.Top < at.Bottom));
        var bs = barWins.Take(PlayingBars.Count).Select(x => new Rect(x.W.Left, x.W.Top, x.W.Box.Width, x.W.Box.Height)).ToList(); Say($"{bs.Count} bars apart", !bs.Any(x => bs.Any(y => x != y && x.IntersectsWith(y))));
        Undo(); Say("places undone", Look() == d); foreach (var _ in list) Undo(); Say("switches undone", Look() == c); Undo(); Say("size undone", Look() == b); Undo(); Say("move undone", Look() == a && undo.Count == 0);
        bool s0 = snap; int g0 = gridSize; snap = true; var sc = Screens()[0];
        for (int g = 0; g < GridCells.Length; g++) { gridSize = g; overlay.Left = sc.X + 333; overlay.Top = sc.Y + 217; overlay.Hug(); ToGrid(overlay); double st = sc.Width / GridCells[g], x = (overlay.Left + overlay.Seen.X - sc.X) / st, y = (overlay.Top + overlay.Seen.Y - sc.Y) / st; Say($"grid {GridCells[g]}, off by {Math.Abs(x - Math.Round(x)) * st:0.##}", Math.Abs(x - Math.Round(x)) * st < 1 && Math.Abs(y - Math.Round(y)) * st < 1 && Math.Abs(overlay.Left - sc.X - 333) <= st); }
        snap = s0; gridSize = g0;
    }
}
