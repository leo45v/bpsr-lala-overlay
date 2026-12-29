using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The two windows of the tracking page to pass bars to somebody: the code to copy, and the one to bring a code in.</summary>
public partial class App
{
    enum Passing { None, Share, Import }
    Passing passing; bool shareAll = true, copied; string importText = "", importWhy; Sharing.Found brought; bool bringLook = true, bringPlace = true, bringApart; int bringTo = -1, bringLacks; readonly HashSet<int> bringSkip = new();
    string[] undoTracks; int undoVersion, undoClass, undoBar; string undoSays;
    readonly List<TrackPanel> sharePanels = new();
    static double ScreenW => SystemParameters.PrimaryScreenWidth;
    static double ScreenH => SystemParameters.PrimaryScreenHeight;

    static TextBlock Words(string s, double size = 12.5, string color = null, bool bold = false) => new() { Text = s, FontSize = size, Foreground = Hex(color ?? Styles.Ink), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    internal static string ClassName(int c) => c == Tracking.General ? "General" : Classes.FirstOrDefault(x => x.Id == c).Name ?? "?";
    static string Many(int bars, int things) => (bars == 1 ? T("1 barra", "1 bar") : T($"{bars} barras", $"{bars} bars")) + " · " + T($"{things} buffs y skills", $"{things} buffs and skills");

    /// <summary>Opens the window to bring a code in, with the one just copied already read.</summary>
    void OpenImport(string given, Action again)
    {
        passing = Passing.Import; importText = ""; importWhy = null; brought = null; bringLook = bringPlace = true;
        if (given == null) try { if (Clipboard.ContainsText()) given = Clipboard.GetText(); } catch { } // another program may have it taken
        if (Sharing.Looks(given)) TakeCode(given);
        again();
    }
    void TakeCode(string s)
    {
        importText = s; bringSkip.Clear(); brought = Sharing.Read(s, catalog ??= Catalog.Read(), ScreenW, ScreenH, out importWhy); if (brought == null) return;
        var prof = Tracking.ProfileOf(brought.Class); (bringTo, bringLacks) = Sharing.Nearest(brought, prof, Math.Clamp(prof.Active, 0, prof.Presets.Count - 1)); bringApart = bringTo < 0;
    }
    /// <summary>The bars as they would be, how many things do not fit, and which preset they go to (-1: a new one).</summary>
    (List<Tracking.Bar> Bars, int Left, int Into, int Had) Outcome()
    {
        var prof = Tracking.ProfileOf(brought.Class); int open = Math.Clamp(prof.Active, 0, prof.Presets.Count - 1);
        if (!bringApart && bringTo >= 0) { var mine = prof.Presets[bringTo].Bars; var (b, l) = Sharing.Add(brought, mine, bringLook, bringPlace, false, bringSkip); return (b, l, bringTo, mine.Count); }
        if (!brought.Whole) { var mine = prof.Presets[open].Bars; var (b, l) = Sharing.Add(brought, mine, bringLook, bringPlace, true); return (b, l, open, mine.All(x => x.Items.Count == 0) ? 0 : mine.Count); }
        return (Sharing.Fresh(brought, bringLook, bringPlace, bringSkip), 0, -1, 0);
    }
    void Accept(Action again)
    {
        var (bars, _, into, had) = Outcome(); undoTracks = Tracking.All().ToArray(); undoClass = editClass; undoBar = editBar; var prof = Tracking.ProfileOf(brought.Class);
        if (into >= 0) { prof.Presets[into].Bars = bars; prof.Active = into; undoSays = T($"Se agregó a «{prof.Presets[into].Name}».", $"Added to \"{prof.Presets[into].Name}\"."); editBar = brought.Whole || bars.Count == had ? 0 : bars.Count - 1; }
        else
        {
            int at = prof.Presets.FindIndex(p => p.Bars.All(b => b.Items.Count == 0)); if (at < 0) { if (prof.Presets.Count >= MaxPresets) return; prof.Presets.Add(new()); at = prof.Presets.Count - 1; } // an empty one is used before making another
            var to = prof.Presets[at]; to.Name = Sharing.FreeName(brought.Name, prof.Presets.Where(p => p != to).ToList()); to.Spec = brought.Spec; to.Bars = bars; prof.Active = at; editBar = 0; undoSays = T($"Se agregó el preajuste «{to.Name}».", $"Preset \"{to.Name}\" added.");
        }
        editClass = brought.Class; editItem = -1; passing = Passing.None; brought = null; Tracking.Save(); undoVersion = Tracking.Version; again();
    }
    /// <summary>Takes away the open preset or bar, with a way back. The last one leaves an empty one in its place.</summary>
    void RemovePreset(Action again)
    {
        var prof = Tracking.ProfileOf(editClass); undoTracks = Tracking.All().ToArray(); undoClass = editClass; undoBar = editBar; undoSays = T($"Se quitó el preajuste «{prof.Now.Name}».", $"Preset \"{prof.Now.Name}\" removed.");
        prof.Presets.Remove(prof.Now); if (prof.Presets.Count == 0) prof.Presets.Add(new() { Name = T("Preajuste 1", "Preset 1") }); prof.Active = 0; editBar = 0; editItem = -1; Tracking.Save(); undoVersion = Tracking.Version; again();
    }
    void RemoveBar(Action again)
    {
        var bars = Tracking.ProfileOf(editClass).Now.Bars; var bar = bars[Math.Clamp(editBar, 0, bars.Count - 1)]; undoTracks = Tracking.All().ToArray(); undoClass = editClass; undoBar = editBar; undoSays = T($"Se quitó la barra «{bar.Name}».", $"Bar \"{bar.Name}\" removed.");
        bars.Remove(bar); if (bars.Count == 0) bars.Add(new() { Name = T("Barra 1", "Bar 1") }); editBar = 0; editItem = -1; Tracking.Save(); undoVersion = Tracking.Version; again();
    }
    void Undo(Action again) { if (undoTracks == null || undoVersion != Tracking.Version) return; Tracking.Load(undoTracks); undoTracks = null; editClass = undoClass; editBar = undoBar; editItem = -1; Tracking.Save(); again(); }

    /// <summary>What was just added, with a way back while nothing else has changed.</summary>
    UIElement UndoLine(Action again)
    {
        if (undoTracks == null || undoVersion != Tracking.Version) return null;
        var back = MakeButton(T("Deshacer", "Undo"), (_, _) => Undo(again)); back.Margin = new Thickness(12, 0, 0, 0);
        return new Border { Background = Hex("#15231B"), BorderBrush = Hex("#2C5A3F"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(14, 7, 8, 7), Margin = new Thickness(0, 0, 0, 12), Child = Spread(Words("✓  " + undoSays, 13, "#6EE7A0", true), back) };
    }

    /// <summary>Over the page, not in it: the page behind stays still and dark until the window is closed.</summary>
    Grid veil; ScrollViewer behind; Action veilClose;
    void Cover(UIElement card, Action close)
    {
        if (veil == null) return; veilClose = close; double at = veil.Children.Count > 0 && veil.Children[0] is ScrollViewer was ? was.VerticalOffset : 0; bool opens = veil.Visibility != Visibility.Visible; veil.Children.Clear(); behind.IsEnabled = card == null;
        if (card == null) { veil.Visibility = Visibility.Collapsed; return; }
        // It moves by itself only in a window too small for it.
        var room = new ScrollViewer { Content = card, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; room.Resources[SystemColors.ControlBrushKey] = Brushes.Transparent; if (at > 0) room.Loaded += (_, _) => room.ScrollToVerticalOffset(at);
        veil.Children.Add(room); veil.Visibility = Visibility.Visible; if (opens) veil.Focus();
    }
    UIElement WithPassing(UIElement page, Action again)
    {
        sharePanels.Clear(); if (passing == Passing.None) { Cover(null, null); return page; }
        void Close() { passing = Passing.None; brought = null; copied = false; again(); }
        var box = new StackPanel(); var x = SmallIcon("\uE8BB", T("Cerrar", "Close"), Close); box.Children.Add(Spread(Words(passing == Passing.Share ? T("Compartir tus barras", "Share your bars") : T("Importar barras", "Import bars"), 17, "#FFFFFF", true), x));
        if (passing == Passing.Share) ShareBox(box, again); else ImportBox(box, again, Close);
        var card = new Border { Child = box, Width = passing == Passing.Share ? 560 : 840, Background = Hex("#18191C"), BorderBrush = Hex("#3A3D44"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(22, 16, 22, 18), Margin = new Thickness(16), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        card.MouseLeftButtonUp += (_, e) => e.Handled = true; Cover(card, Close); return page;
    }
    static TextBox CodeBox(string text, bool read) => new() { Text = text, IsReadOnly = read, FontFamily = new FontFamily("Consolas"), FontSize = 12.5, Padding = new Thickness(10, 8, 10, 8), TextWrapping = TextWrapping.Wrap, MaxHeight = 126, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Foreground = Hex(Styles.Ink), Background = Hex("#101113"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink) };

    void ShareBox(StackPanel box, Action again)
    {
        var prof = Tracking.ProfileOf(editClass); var bar = prof.Now.Bars[Math.Clamp(editBar, 0, prof.Now.Bars.Count - 1)]; if (bar.Items.Count == 0) shareAll = true;
        var full = prof.Now.Bars.Where(b => b.Items.Count > 0).ToList();
        if (full.Count == 0) { var none = Words(T("Esta clase todavía no tiene buffs ni skills en sus barras. Agrega alguno y vuelve.", "This class has no buffs or skills on its bars yet. Add some and come back."), 13, Styles.Soft); none.Margin = new Thickness(0, 12, 0, 6); box.Children.Add(none); return; }
        var which = Segmented(new[] { T($"Solo «{bar.Name}»", $"Only \"{bar.Name}\""), T($"Todo «{prof.Now.Name}»", $"All of \"{prof.Now.Name}\"") }, shareAll ? 1 : 0, i => { if (i == 0 && bar.Items.Count == 0) return; shareAll = i == 1; copied = false; again(); }); which.Margin = new Thickness(0, 12, 0, 10); box.Children.Add(which);
        foreach (var b in shareAll ? full : new List<Tracking.Bar> { bar })
        {
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 3) }; var n = Words(b.Name, 12.5, null, true); n.Width = 104; n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel.SetDock(n, Dock.Left); line.Children.Add(n);
            var icons = new WrapPanel(); foreach (var i in b.Items) { var ic = (FrameworkElement)IconBox(i.Icon, i.Shown, 28); ic.Margin = new Thickness(0, 0, 4, 4); ic.ToolTip = i.Shown; icons.Children.Add(ic); } line.Children.Add(icons); box.Children.Add(line);
        }
        string code = Sharing.Write(editClass, prof.Now, shareAll ? null : bar, catalog ??= Catalog.Read(), ScreenW, ScreenH);
        var text = CodeBox(code, true); text.Margin = new Thickness(0, 12, 0, 6); text.GotKeyboardFocus += (_, _) => text.SelectAll(); box.Children.Add(text);
        box.Children.Add(Words(T($"{code.Length} letras: entra en un mensaje de Discord. Lleva qué va, cómo se ve y dónde va. No lleva nombres de jugadores.", $"{code.Length} letters: it fits in a Discord message. It has what is on them, how they look and where they go. It has no names of players."), 12, Styles.Soft));
        var copy = MakeButton(copied ? T("✓ Copiado", "✓ Copied") : T("Copiar código", "Copy code"), (_, _) => { try { Clipboard.SetText(code); copied = true; } catch { copied = false; } again(); }, true); copy.Margin = new Thickness(0, 14, 0, 0); copy.HorizontalAlignment = HorizontalAlignment.Right; box.Children.Add(copy);
    }

    void ImportBox(StackPanel box, Action again, Action close)
    {
        var foot = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Button Foot(string s, Action a, bool main = false) { var b = MakeButton(s, (_, _) => a(), main); b.Margin = new Thickness(10, 0, 0, 0); foot.Children.Add(b); return b; }
        void End(string says, string color = null) { var g = Spread(Words(says, 12.5, color ?? Styles.Soft), foot); g.Margin = new Thickness(0, 16, 0, 0); box.Children.Add(g); }
        if (brought == null)
        {
            var how = Words(T("Copia el código que te pasaron y toca «Pegar».", "Copy the code you were given and press \"Paste\"."), 13, Styles.Soft); how.Margin = new Thickness(0, 8, 0, 10); box.Children.Add(how);
            var code = CodeBox(importText, false); code.MinHeight = 74; code.AcceptsReturn = true; var hint = new TextBlock { Text = "LALA1-…", FontFamily = new FontFamily("Consolas"), FontSize = 12.5, Foreground = Hex("#6A6E76"), Margin = new Thickness(13, 10, 0, 0), IsHitTestVisible = false, Visibility = importText == "" ? Visibility.Visible : Visibility.Collapsed };
            var why = Words(importWhy ?? "", 13, "#FF8A80", true); why.Margin = new Thickness(0, 8, 0, 0); why.Visibility = importWhy == null ? Visibility.Collapsed : Visibility.Visible;
            code.TextChanged += (_, _) => { hint.Visibility = code.Text == "" ? Visibility.Visible : Visibility.Collapsed; TakeCode(code.Text); if (brought != null) { again(); return; } why.Text = importWhy ?? ""; why.Visibility = importWhy == null ? Visibility.Collapsed : Visibility.Visible; };
            var both = new Grid(); both.Children.Add(code); both.Children.Add(hint); box.Children.Add(both); box.Children.Add(why);
            Foot(T("Cancelar", "Cancel"), close); Foot(T("Pegar", "Paste"), () => { string s = ""; try { s = Clipboard.GetText(); } catch { } if (s == "") { importWhy = T("No hay nada copiado.", "Nothing is copied."); importText = ""; } else TakeCode(s); again(); }, true); End(T("Un código malo no cambia nada de lo tuyo.", "A bad code changes nothing of yours."));
            return;
        }
        var prof = Tracking.ProfileOf(brought.Class); var title = new StackPanel { Orientation = Orientation.Horizontal }; var tint = Classes.FirstOrDefault(c => c.Id == brought.Class).Color ?? "#3FA9F5";
        if (brought.Class != Tracking.General) { var em = Emblem(brought.Class, Hex(tint), 18); em.Margin = new Thickness(0, 0, 8, 0); title.Children.Add(em); }
        title.Children.Add(Words(brought.Whole ? brought.Name : brought.Bars[0].Name, 15, "#FFFFFF", true)); var about = Words(ClassName(brought.Class) + (Talents.Of(brought.Spec) is { } sp ? " " + Talents.GameName(sp) : "") + " · " + Many(brought.Bars.Count, brought.Things), 12.5, Styles.Soft); about.Margin = new Thickness(12, 1, 0, 0); title.Children.Add(about);
        var other = MakeButton(T("Usar otro código", "Use another code"), (_, _) => { brought = null; importText = ""; importWhy = null; again(); }); other.Margin = new Thickness(0); var top = Spread(title, other); top.Margin = new Thickness(0, 12, 0, 12); box.Children.Add(top);

        bool have = bringTo >= 0 && bringLacks == 0; string where = bringTo >= 0 ? prof.Presets[bringTo].Name : "";
        if (bringTo >= 0)
        {
            var pick = Segmented(new[] { have ? T($"Ya lo tienes en «{where}»", $"You have it in \"{where}\"") : T($"Agregar lo que falta a «{where}»", $"Add what \"{where}\" lacks"), brought.Whole ? T("Crear un preajuste nuevo", "Make a new preset") : T("Agregar como barra aparte", "Add as another bar") }, bringApart ? 1 : 0, i => { bringApart = i == 1; again(); }); pick.Margin = new Thickness(0, 0, 0, 12); box.Children.Add(pick);
        }
        var (bars, left, into, had) = Outcome(); bool nothing = have && !bringApart;
        bool full = into < 0 && prof.Presets.Count >= MaxPresets && prof.Presets.All(p => p.Bars.Any(b => b.Items.Count > 0));

        // Each bar of the code, to leave out the ones not wanted.
        bool adds = bringTo >= 0 && !bringApart; var lacks = Sharing.Missing(brought, adds ? prof.Presets[bringTo].Bars : new()); int coming = lacks.Where((m, i) => !bringSkip.Contains(i)).Sum(m => m.Lacks.Count); bool none = !nothing && coming == 0;
        var list = new StackPanel { Width = 408 }; list.Children.Add(Words(brought.Bars.Count == 1 ? T("Qué trae", "What it has") : T("Qué barras quieres", "Which bars you want"), 13.5, "#FFFFFF", true));
        for (int i = 0; i < brought.Bars.Count; i++)
        {
            int at = i; var b = brought.Bars[i]; var (yours, less) = lacks[i]; bool got = less.Count == 0, on = !bringSkip.Contains(i);
            var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) }); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var n = Words(b.Name, 13, null, true); n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; n.ToolTip = b.Name; name.Children.Add(n);
            if (adds) name.Children.Add(Words(got ? T("Ya la tienes", "You have it") : yours < 0 ? T("Nueva", "New") : less.Count == 1 ? T("Falta 1", "Lacks 1") : T($"Faltan {less.Count}", $"Lacks {less.Count}"), 12, got ? Styles.Soft : "#6EE7A0")); line.Children.Add(name);
            // Bright: what comes in. Dark: what is already there or left out.
            var icons = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) }; foreach (var it in b.Items) { var ic = (FrameworkElement)IconBox(it.Icon, it.Shown, 26); ic.Margin = new Thickness(0, 0, 4, 4); ic.ToolTip = it.Shown; ic.Opacity = on && less.Contains(it) ? 1 : .32; icons.Children.Add(ic); } Grid.SetColumn(icons, 1); line.Children.Add(icons);
            if (!got && brought.Bars.Count > 1) { var sw = Switch(on, v => { if (v) bringSkip.Remove(at); else bringSkip.Add(at); again(); }, b.Name); sw.Margin = new Thickness(10, 0, 0, 0); sw.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(sw, 2); line.Children.Add(sw); }
            list.Children.Add(new Border { Child = line, BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 7, 0, 5), Margin = new Thickness(0, i == 0 ? 8 : 0, 0, 0) });
        }

        // How it will be on the screen: what comes in, with a line around it.
        double w = 362, k = w / ScreenW; var screen = new Canvas { Width = w, Height = ScreenH * k, Background = Hex("#24282E"), ClipToBounds = true };
        for (int i = 0; i < bars.Count; i++)
        {
            var b = Sharing.Copy(bars[i]); if (!b.Visible) continue; if (b.Items.Count == 0) continue; PlaceNew(b, i);
            var p = new TrackPanel { Style = b, Opacity = b.Opacity }; p.Set(TrackPanel.Sample(b), true); sharePanels.Add(p);
            var frame = new Border { Child = p, BorderThickness = new Thickness(i >= had && had > 0 ? 3 : 0), BorderBrush = Hex(Styles.Accent), CornerRadius = new CornerRadius(8), LayoutTransform = new ScaleTransform(k * b.Zoom, k * b.Zoom) }; Canvas.SetLeft(frame, b.Left * k); Canvas.SetTop(frame, b.Top * k); screen.Children.Add(frame);
        }
        var side = new StackPanel { Width = w + 2, Margin = new Thickness(22, 0, 0, 0) }; side.Children.Add(Words(T("Así queda en tu pantalla", "How it will be on your screen"), 13.5, "#FFFFFF", true)); side.Children.Add(new Border { Child = screen, BorderBrush = Hex("#3A3D44"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 8, 0, 0) });
        if (had > 0 && bars.Count > had) { var cap = Words(T("Las barras nuevas llevan borde.", "The new bars have a border."), 12, Styles.Soft); cap.Margin = new Thickness(0, 6, 0, 0); side.Children.Add(cap); }
        void Option(string name, string help, UIElement end) { var t = new StackPanel(); t.Children.Add(Words(name, 13, null, true)); t.Children.Add(Words(help, 12, Styles.Soft)); ((FrameworkElement)end).Margin = new Thickness(12, 0, 0, 0); side.Children.Add(new Border { Child = Spread(t, end), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 9, 0, 9), Margin = new Thickness(0, side.Children.Count < 4 ? 8 : 0, 0, 0) }); }
        if (!nothing)
        {
            Option(T("Traer cómo se ve", "Bring how they look"), T("Forma, aro, colores, tamaño y alertas.", "Shape, ring, colors, size and alerts."), Switch(bringLook, v => { bringLook = v; again(); }));
            Option(T("Traer dónde va", "Bring where they go"), T("Su lugar, ajustado a tu pantalla.", "Their place, fitted to your screen."), Switch(bringPlace, v => { bringPlace = v; again(); }));
        }
        var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); body.ColumnDefinitions.Add(new ColumnDefinition()); body.Children.Add(list); Grid.SetColumn(side, 1); body.Children.Add(side); box.Children.Add(body);

        string says = nothing ? T("No le falta nada: no hay nada que agregar.", "It lacks nothing: there is nothing to add.") : full ? T($"Ya tienes {MaxPresets} preajustes, que es el máximo. Quita uno para agregar este.", $"You already have {MaxPresets} presets, the most there can be. Remove one to add this.")
            : into < 0 ? none ? T("Elige al menos una barra.", "Choose at least one bar.") : T("Entra como un preajuste nuevo. Lo tuyo no se toca.", "It comes in as a new preset. Yours are not touched.")
            : bringApart || bringTo < 0 ? T($"Entra como una barra más en «{prof.Presets[into].Name}». Lo tuyo no se toca.", $"It comes in as one more bar in \"{prof.Presets[into].Name}\". Yours are not touched.")
            : none ? T("Elige al menos una barra.", "Choose at least one bar.") : coming - left == 1 ? T("Se agrega 1 buff o skill. Tus barras conservan su diseño y su lugar.", "1 buff or skill is added. Your bars keep their look and place.") : T($"Se agregan {coming - left} buffs y skills. Tus barras conservan su diseño y su lugar.", $"{coming - left} buffs and skills are added. Your bars keep their look and place.");
        if (left > 0 && !full && !nothing) says += T($" No entran {left}: el máximo es {MaxBars} barras, con {MaxItems} cada una.", $" {left} do not fit: the most is {MaxBars} bars, with {MaxItems} each.");
        if (nothing) Foot(T("Cerrar", "Close"), close, true); else { Foot(T("Cancelar", "Cancel"), close); if (!full && !none && coming > left) Foot(T("Agregar", "Add"), () => Accept(again), true); } End(says, full || none || left > 0 && !nothing ? "#F2C230" : null);
    }
    /// <summary>A bar never placed goes near the middle, one under another.</summary>
    static void PlaceNew(Tracking.Bar b, int k) { if (double.IsNaN(b.Left) || double.IsNaN(b.Top)) { b.Left = ScreenW / 2 - 160 - 60 * (k / 3); b.Top = ScreenH * (.55 + .07 * (k % 3)); } }

    /// <summary>Test pictures: --share-do share, one, paste, or a file with a code; with --accept, already added; with --undo, taken back.</summary>
    static string shareDo; static bool shareAccept, shareUndo, shareApart, shareBare; static string shareSkip;
    /// <summary>Test: with the window open, the wheel over it and over the dark part must not move the page behind; after closing, it must.</summary>
    static string shareWheel;
    void TestWheel(Action again)
    {
        var o = new List<string>(); var go = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(.3) }; int step = 0; double was = 0;
        IEnumerable<UIElement> Inside(DependencyObject d) { if (d is UIElement u) yield return u; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) foreach (var c in Inside(VisualTreeHelper.GetChild(d, i))) yield return c; }
        void Turn(UIElement on) { for (int i = 0; i < 4; i++) on.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) { RoutedEvent = UIElement.MouseWheelEvent }); }
        go.Tick += (_, _) =>
        {
            switch (step++)
            {
                case 0: behind.ScrollToVerticalOffset(150); break;
                case 1: was = behind.VerticalOffset; passing = Passing.Share; again(); break;
                case 2: o.Add($"open: page {was:0} -> {behind.VerticalOffset:0}"); foreach (var u in Inside(veil).ToList()) Turn(u); break;
                case 3: o.Add($"wheel over all {Inside(veil).Count()} parts: {behind.VerticalOffset:0} {(behind.VerticalOffset == was && was > 0 ? "ok" : "WRONG")}"); shareAll = false; again(); break;
                case 4: o.Add($"another choice: {behind.VerticalOffset:0} {(behind.VerticalOffset == was ? "ok" : "WRONG")}"); veilClose(); break;
                case 5: o.Add($"closed: {behind.VerticalOffset:0}, veil {veil.Visibility}, enabled {behind.IsEnabled} {(behind.VerticalOffset == was && behind.IsEnabled && veil.Visibility == Visibility.Collapsed ? "ok" : "WRONG")}"); Turn(behind); break;
                case 6: o.Add($"wheel after closing: {behind.VerticalOffset:0} {(behind.VerticalOffset > was ? "ok" : "WRONG")}"); System.IO.File.WriteAllLines(shareWheel, o); go.Stop(); break;
            }
        };
        go.Start();
    }
    /// <summary>Test: the names of the preset, the bar and a buff, as they are typed.</summary>
    void TestNames(Action again)
    {
        var o = new List<string>(); var go = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        IEnumerable<T1> All<T1>(DependencyObject d) where T1 : DependencyObject { if (d is T1 u) yield return u; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) foreach (var c in All<T1>(VisualTreeHelper.GetChild(d, i))) yield return c; }
        go.Tick += (_, _) =>
        {
            go.Stop(); var pr = Tracking.ProfileOf(editClass).Now; var b = pr.Bars[0]; var it = b.Items[0]; string own = it.Name, was = b.Name;
            void Ok(string what, bool ok) => o.Add((ok ? "ok    " : "WRONG ") + what); int Seen(string s) => All<TextBlock>(behind).Count(t => t.Text == s && t.Visibility == Visibility.Visible); TextBox Box(string s) => All<TextBox>(behind).First(t => t.Text == s); void Leave(TextBox t) => t.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, t, t) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
            var box = Box(was); box.Text = was + "5"; box.Text = was + "51"; Ok("bar: kept, saved and shown while typing, same box", b.Name == was + "51" && Tracking.All().Any(l => l.EndsWith(";" + was + "51")) && Seen(was + "51") == 1 && box.IsLoaded);
            box.Text = ""; Ok("bar left empty keeps its name", b.Name == was + "51"); Leave(box); Ok("and the box gets it back", box.Text == was + "51"); box.Text = "a;b"; Leave(box); Ok("the sign that would break the file is changed", b.Name == "a,b" && box.Text == "a,b");
            var p = Box(pr.Name); p.Text = "Otro"; Ok("preset", pr.Name == "Otro" && Seen("Otro") == 1 && p.IsLoaded);
            var c = Box(it.Shown); c.Text = "Mi buff"; Ok("buff", it.Alias == "Mi buff" && it.Name == own && Seen("Mi buff") == 1 && c.IsLoaded); c.Text = ""; Ok("buff empty: its own name", it.Alias == "" && Seen(own) >= 1); Leave(c); Ok("and the box shows it", c.Text == own && it.Alias == ""); c.Text = "Mi buff";
            System.IO.File.WriteAllLines(shareWheel, o);
        };
        go.Start();
    }
    void ShareForPicture(Action again)
    {
        if (shareWheel != null && shareDo == "names") { shareDo = null; editClass = Tracking.LastClass; editBar = 0; editItem = 0; again(); TestNames(again); return; }
        if (shareWheel != null && shareDo == "share") { TestWheel(again); editClass = Tracking.LastClass; again(); return; }
        if (shareWheel != null && shareDo == "remove")
        {
            shareDo = null; var o = new List<string>(); void Ok(string what, bool ok) => o.Add((ok ? "ok    " : "WRONG ") + what); editClass = Tracking.LastClass; editBar = 0; var was = Tracking.All(); Tracking.Profile P() => Tracking.ProfileOf(editClass); int bars = P().Now.Bars.Count;
            RemoveBar(again); Ok("a bar goes", P().Now.Bars.Count == bars - 1); Undo(again); Ok("and comes back", Tracking.All().SequenceEqual(was));
            while (P().Now.Bars.Any(b => b.Items.Count > 0)) RemoveBar(again); Ok("the last bar leaves an empty one", P().Now.Bars.Count == 1 && P().Now.Bars[0].Items.Count == 0); Undo(again); Ok("undo brings only the last one", P().Now.Bars.Count == 1 && P().Now.Bars[0].Items.Count > 0);
            Tracking.Load(was.ToArray()); RemovePreset(again); Ok("the only preset leaves an empty one", P().Presets.Count == 1 && P().Now.Bars.Count == 1 && P().Now.Bars[0].Items.Count == 0); Undo(again); Ok("and comes back whole", Tracking.All().SequenceEqual(was));
            P().Presets.Add(new() { Name = "Dos" }); P().Active = 1; RemovePreset(again); Ok("with two: only the open one goes", P().Presets.Count == 1 && P().Now.Name != "Dos" && Tracking.All().SequenceEqual(was)); RemovePreset(again); System.IO.File.WriteAllLines(shareWheel, o); return;
        }
        if (shareDo is not { } w) return; shareDo = null; editClass = Tracking.LastClass;
        if (w is "share" or "one") { passing = Passing.Share; shareAll = w == "share"; editBar = 2; again(); return; }
        OpenImport(w == "paste" ? "" : System.IO.File.ReadAllText(w), again); if (brought == null && w != "paste") { TakeCode(System.IO.File.ReadAllText(w)); again(); }
        if (shareSkip != null) { foreach (var n in shareSkip.Split(',')) bringSkip.Add(int.Parse(n)); again(); }
        if (shareApart) bringApart = true; if (shareBare) bringLook = bringPlace = false; if (shareApart || shareBare) again(); if (shareAccept) Accept(again); if (shareUndo) Undo(again);
    }
}
