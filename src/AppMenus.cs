using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Tells when one of the game's menus is open. While playing, the game hides the mouse pointer to turn the camera; it shows it again when a menu opens.
/// Alt also brings it out for a moment, to click on something: that is not a menu.
/// </summary>
public sealed class MenuWatch
{
    /// <summary>How long the pointer has to stay out, so that a glimpse of it does not make the panels blink.</summary>
    public const double Wait = .35;
    double since = -1;
    public bool Open { get; private set; }

    /// <param name="ours">The window in front is this app's: clicking on the meter changes nothing.</param>
    public bool Look(bool game, bool ours, bool pointer, bool alt, double now)
    {
        if (ours) return Open;
        if (!game || !pointer) { since = -1; return Open = false; }
        if (alt && !Open) { since = -1; return false; }
        if (since < 0) since = now;
        return Open = Open || now - since >= Wait;
    }
}

/// <summary>Which panels go away while a menu of the game is open. None unless the player picks them.</summary>
public partial class App
{
    [StructLayout(LayoutKind.Sequential)] struct PointerInfo { public int Size, Flags; public IntPtr Shape; public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref PointerInfo p);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static readonly string MenusFile = Path.Combine(SettingsFolder, "menus.txt");
    readonly HashSet<string> hiddenInMenus = new(); readonly MenuWatch menuWatch = new(); bool veiled;
    internal static bool menuTest; // test pictures: as if a menu were open
    internal static (int X, int Y)? pointerTest;
    /// <summary>The meter is there to be clicked on, and Alt cannot be told from a menu when the game runs as administrator (Windows does not show its keys): it takes longer to go away, and it stays or comes back when the pointer is on it or close to it.</summary>
    const double MeterWait = 1.5; const int MeterNear = 40;
    double veiledSince;
    [StructLayout(LayoutKind.Sequential)] struct WindowEdges { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out WindowEdges edges);
    static bool PointerNear(Window w, int x, int y) => GetWindowRect(new System.Windows.Interop.WindowInteropHelper(w).Handle, out var e) && x >= e.Left - MeterNear && x < e.Right + MeterNear && y >= e.Top - MeterNear && y < e.Bottom + MeterNear;

    void LoadMenus() { try { foreach (var k in File.ReadAllText(MenusFile).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) hiddenInMenus.Add(k); } catch { } }
    void SaveMenus() { if (NoSaving) return; try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(MenusFile, string.Join(",", hiddenInMenus)); } catch { } }

    IEnumerable<(string Key, Overlay W)> MenuPanels()
    {
        yield return ("map", overlay); yield return ("now", big); yield return ("next", smallWindow); yield return ("party", partyWindow); yield return ("arrow", arrow); yield return ("stats", statsWindow);
        yield return ("tracking", alertWindow); yield return ("meter", meterWin); yield return ("life", lifeWin); yield return ("alerts", noticeWin); yield return ("food", foodWin); yield return ("vows", vowWin);
        foreach (var (_, w) in barWins) yield return ("bars", w);
    }

    /// <summary>Called by the app's clock: takes the chosen panels away while a menu is open, and brings them back when it closes.</summary>
    void VeilInMenus()
    {
        // The vows go with the list of the game, which is not there in a menu.
        bool any = hiddenInMenus.Count > 0 || MeterLook.VowList && vowWin is { IsVisible: true }; if (!any && !veiled) return;
        bool menu = false; int x = 0, y = 0; double now = Environment.TickCount64 / 1000.0;
        if (!moving && any)
        {
            var p = new PointerInfo { Size = Marshal.SizeOf<PointerInfo>() }; bool pointer = GetCursorInfo(ref p) && (p.Flags & 1) != 0; (x, y) = pointerTest ?? (p.X, p.Y);
            GetWindowThreadProcessId(GetForegroundWindow(), out uint front);
            menu = menuTest || menuWatch.Look(GameInFront(), front == Environment.ProcessId, pointer, GetAsyncKeyState(0x12) < 0, now);
        }
        if (menu && !veiled) veiledSince = now;
        veiled = menu;
        foreach (var (key, w) in MenuPanels()) if (w != null) w.Veiled = menu && (key == "vows" || hiddenInMenus.Contains(key)) && (key != "meter" || now - veiledSince >= MeterWait && !PointerNear(w, x, y));
    }

    /// <summary>The choice in the panel editor: a button per panel.</summary>
    UIElement MenuChoice(double width)
    {
        var s = new StackPanel { Margin = new Thickness(0, 18, 0, 0), MaxWidth = width, HorizontalAlignment = HorizontalAlignment.Left };
        s.Children.Add(new TextBlock { Text = T("Ocultar al abrir un menú del juego", "Hide when a game menu opens"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        s.Children.Add(new TextBlock { Text = T("Los que marques desaparecen mientras tengas abierto el perfil, la mochila, el mapa u otra ventana, y vuelven al cerrarla. El medidor tarda un poco más y vuelve al acercarle el puntero, para que puedas hacerle clic con Alt.", "The ones you pick go away while the profile, the bag, the map or another window is open, and come back when you close it. The meter takes a little longer and comes back when the pointer gets close, so that you can click on it with Alt."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 9) });
        var row = new WrapPanel(); var draw = new List<Action>();
        (string Key, string Name)[] all = { ("meter", T("Medidor de daño", "Damage meter")), ("stats", T("Stats del personaje", "Character stats")), ("bars", T("Barras de buffs", "Buff bars")), ("map", T("Mapa", "Map")), ("party", T("Lista del grupo", "Party list")), ("life", T("Vida del grupo y la raid", "Party and raid life")),
            ("arrow", T("Flecha", "Arrow")), ("next", T("Lo que viene", "Coming up")), ("now", T("Lo que está por salir", "About to happen")), ("alerts", T("Avisos de la pelea", "Fight alerts")), ("food", T("Comida y serums", "Food and serums")), ("tracking", T("Avisos de rastreo", "Tracking alerts")) };
        void Add(string name, Func<bool> on, Action click)
        {
            var t = new TextBlock { FontSize = 12 }; var b = new Border { Child = t, CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 4, 10, 5), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, BorderThickness = new Thickness(1) };
            draw.Add(() => { bool x = on(); t.Text = (x ? "✓  " : "") + name; t.Foreground = Hex(x ? Styles.Ink : Styles.Soft); b.Background = x ? Hex(Styles.AccentDark) : Hex(Styles.Card); b.BorderBrush = Hex(x ? Styles.Accent : Styles.Line); });
            b.MouseLeftButtonUp += (_, _) => { click(); SaveMenus(); draw.ForEach(f => f()); }; row.Children.Add(b);
        }
        bool Every() => all.All(a => hiddenInMenus.Contains(a.Key));
        Add(T("Todos", "All"), Every, () => { bool off = Every(); hiddenInMenus.Clear(); if (!off) foreach (var a in all) hiddenInMenus.Add(a.Key); });
        foreach (var (key, name) in all) Add(name, () => hiddenInMenus.Contains(key), () => { if (!hiddenInMenus.Remove(key)) hiddenInMenus.Add(key); });
        draw.ForEach(f => f()); s.Children.Add(row); return s;
    }
}
