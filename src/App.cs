using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Draws the map: north up, doors, footprints and the marked route.</summary>
public class MapCanvas : FrameworkElement
{
    static SolidColorBrush B(byte a, byte r, byte g, byte b) { var s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    static Pen P(Brush b, double g, bool dotted = false) { var p = new Pen(b, g) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; if (dotted) p.DashStyle = new DashStyle(new double[] { 2, 2 }, 0); p.Freeze(); return p; }
    static readonly Brush Backdrop = B(95, 12, 16, 24), WhiteInk = B(255, 255, 255, 255), Gold = B(255, 255, 209, 72), SoftGold = B(70, 255, 209, 72), SkyBlue = B(255, 125, 211, 252), Gray = B(255, 178, 188, 204), Footprint = B(255, 103, 232, 249), FoundFootprint = B(95, 103, 232, 249), Green = B(255, 110, 231, 160), SilverInk = B(255, 226, 232, 240);
    static readonly Pen Shadow = P(B(235, 8, 10, 16), 3.5), TrailPen = P(Gold, 3, true), TrailShadow = P(B(170, 8, 10, 16), 6), Edge = P(B(110, 255, 255, 255), 1), Outline = P(B(235, 8, 10, 16), 2);
    static readonly Typeface F = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    const double Side = 300;
    static readonly Brush RedInk = B(255, 255, 96, 88), SoftRed = B(60, 255, 70, 62);
    static readonly Brush Pink = B(255, 255, 122, 220), SoftPink = B(80, 255, 60, 200);
    static readonly Pen PinkEdge = P(B(240, 255, 92, 210), 2.5);
    static readonly Brush StrongRed = B(105, 255, 50, 44), SoftViolet = B(80, 170, 90, 255);
    static readonly Pen VioletEdge = P(B(240, 196, 140, 255), 2.5), DangerThin = P(B(150, 255, 120, 110), 1.3, true);
    static readonly Pen DangerEdge = P(B(230, 255, 96, 88), 2.5);
    static readonly Pen RouteShadow = P(B(200, 8, 10, 16), 13), RouteGold = P(B(235, 255, 199, 56), 8), ArrowEdge = P(B(245, 8, 10, 16), 4);
    View v; bool sample;

    public MapCanvas() { Width = Side; Height = Side; }
    public void Set(View n, bool ej) { v = n; sample = ej; InvalidateVisual(); }

    static void Caption(DrawingContext d, string s, double x, double y, double size, Brush c)
    {
        var f = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, F, size, c, 1.25);
        x = Math.Max(3, Math.Min(Side - f.Width - 3, x - f.Width / 2));
        var g = f.BuildGeometry(new Point(x, y));
        d.DrawGeometry(null, Shadow, g); d.DrawGeometry(c, null, g);
    }

    protected override void OnRender(DrawingContext d)
    {
        if (v == null) return;
        double k = (Side / 2 - (v.HalfSize == 32 ? 26 : 42)) / v.HalfSize;
        Point Place(double x, double z) => new(Side / 2 + (x - v.Cx) * k, Side / 2 - (z - v.Cz) * k);
        bool path = v.Route != null && v.Me != null;
        d.DrawRoundedRectangle(Backdrop, Edge, new Rect(1, 1, Side - 2, Side - 2), 14, 14);

        double angle = 0, missing = 0;
        d.PushClip(new RectangleGeometry(new Rect(2, 2, Side - 4, Side - 4), 13, 13));
        if (v.Danger is { } z0) d.DrawEllipse(SoftRed, DangerEdge, Place(z0.X, z0.Z), z0.R * k, z0.R * k);
        foreach (var c in v.Lanes ?? new())
        {
            var o = Place(c.X, c.Z);
            d.PushTransform(new MatrixTransform(ToggleMove(c.Angle, 1, o)));
            d.DrawRectangle(c.Tone == Tone.Own ? SoftViolet : c.Tone == Tone.Danger ? StrongRed : SoftRed, c.Tone == Tone.Alert ? null : c.Tone == Tone.Own ? VioletEdge : DangerThin, new Rect(-c.HalfWidth * k, -c.Reach * k, 2 * c.HalfWidth * k, c.Reach * k));
            d.Pop();
        }
        foreach (var q in (v.Zones ?? new()).OrderBy(q => q.Live))
            d.DrawEllipse(q.Mine ? (q.Live ? SoftViolet : null) : q.Live ? StrongRed : null, q.Mine ? VioletEdge : q.Live ? DangerEdge : DangerThin, Place(q.X, q.Z), q.R * k, q.R * k);
        if (v.Me is { } y0 && v.Goal is { } t)
        {
            // Up to the last footprint that is needed; the stretch to the bomb only shows up at the end.
            var ps = (v.Route is { Count: > 1 } r0 ? r0.SkipLast(1) : v.Route ?? v.Jumps ?? new() { t }).Select(q => Place(q.X, q.Z)).Prepend(Place(y0.X, y0.Z)).ToList();
            var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(ps[0], false, false); c.PolyLineTo(ps.Skip(1).ToList(), true, true); }
            d.DrawGeometry(null, path ? RouteShadow : TrailShadow, g); d.DrawGeometry(null, path ? RouteGold : TrailPen, g);
            var ahead = v.Ahead();
            missing = ahead.Missing;
            angle = Math.Atan2(ahead.X - y0.X, ahead.Z - y0.Z) * 180 / Math.PI;
        }
        void CloudAt(Point q, Brush c)
        {
            var g = new CombinedGeometry(new EllipseGeometry(new(q.X, q.Y + 2), 15, 8), new CombinedGeometry(new EllipseGeometry(new(q.X - 5, q.Y - 3), 7, 7), new EllipseGeometry(new(q.X + 5, q.Y - 4), 8, 8)));
            d.DrawGeometry(c, Outline, g);
        }
        foreach (var m in v.Markers.OrderBy(m => m.Highlighted))
        {
            var p = Place(m.X, m.Z);
            if (m.Highlighted && m.MarkerKind != MarkerKind.Cloud) { d.DrawEllipse(SoftGold, null, p, 24, 24); }
            switch (m.MarkerKind)
            {
                case MarkerKind.Footprint or MarkerKind.FoundFootprint:
                    var h = m.MarkerKind == MarkerKind.Footprint ? Footprint : FoundFootprint;
                    d.DrawEllipse(h, m.MarkerKind == MarkerKind.Footprint ? Outline : null, new Point(p.X - 3, p.Y + 2), 2.6, 4.2);
                    d.DrawEllipse(h, m.MarkerKind == MarkerKind.Footprint ? Outline : null, new Point(p.X + 3, p.Y - 2), 2.6, 4.2);
                    break;
                case MarkerKind.Bomb:
                    d.DrawEllipse(RedInk, Outline, p, 12, 12);
                    d.DrawLine(ArrowEdge, new(p.X + 7, p.Y - 9), new(p.X + 13, p.Y - 16)); d.DrawEllipse(Gold, null, new(p.X + 13, p.Y - 16), 4, 4);
                    if (!path || missing > 9) Caption(d, Localize("Bomb"), p.X, p.Y + 13, 14, Gold);
                    break;
                case MarkerKind.Door:
                    d.DrawRoundedRectangle(m.Flagged ? Gold : m.Highlighted ? SilverInk : m.Caption is "Empty" or "Go back" ? Gray : SkyBlue, Outline, new Rect(p.X - 7, p.Y - 10, 14, 20), 3, 3);
                    Caption(d, Localize(m.Caption), p.X, p.Y + 11, 12.5, m.Flagged ? Gold : WhiteInk);
                    if (m.Flagged) Caption(d, T("Por aquí", "This way"), p.X, p.Y - 28, 14, Gold);
                    break;
                case MarkerKind.Cloud:
                    d.DrawEllipse(m.Highlighted ? SkyBlue : Gray, Outline, p, 8, 8);
                    Caption(d, m.Caption, p.X, p.Y - 8, 11.5, WhiteInk);
                    break;
                case MarkerKind.Good or MarkerKind.Bad or MarkerKind.Neutral:
                    var tone = m.MarkerKind == MarkerKind.Good ? (m.Highlighted ? Gold : Green) : m.MarkerKind == MarkerKind.Bad ? RedInk : Gray;
                    if (m.Decoy) // an extra Nappo can come out of here
                    {
                        double beat = .5 + .5 * Math.Sin(Environment.TickCount64 / 110.0);
                        d.DrawEllipse(SoftPink, PinkEdge, p, 18 + 4 * beat, 18 + 4 * beat);
                        Icons.Draw(d, IconKind.Decoy, p.X - 13, p.Y - 13, 26);
                        break;
                    }
                    if (m.Flagged) d.DrawEllipse(tone, Outline, p, m.Caption == "" ? 5 : 8, m.Caption == "" ? 5 : 8); else d.DrawRoundedRectangle(tone, Outline, new Rect(p.X - 7, p.Y - 7, 14, 14), 2, 2);
                    if (m.Caption != "") Caption(d, m.Caption, p.X, p.Y + 9, m.Highlighted ? 14 : 11, m.MarkerKind == MarkerKind.Neutral ? WhiteInk : tone);
                    break;
                case MarkerKind.Flower:
                    for (int i = 0; i < 5; i++) d.DrawEllipse(m.Highlighted ? Gold : SkyBlue, Outline, new(p.X + 5 * Math.Sin(i * 1.2566), p.Y - 5 * Math.Cos(i * 1.2566)), 3.6, 3.6);
                    d.DrawEllipse(WhiteInk, null, p, 3, 3);
                    break;
                case MarkerKind.Crystal:
                    var gem = new StreamGeometry();
                    using (var q = gem.Open()) { q.BeginFigure(new(p.X, p.Y - 15), true, true); q.PolyLineTo(new Point[] { new(p.X + 9, p.Y - 3), new(p.X, p.Y + 13), new(p.X - 9, p.Y - 3) }, true, true); }
                    d.DrawGeometry(m.Highlighted ? Gold : Footprint, Outline, gem);
                    Caption(d, m.Caption, p.X, p.Y + 14, 12.5, m.Highlighted ? Gold : WhiteInk);
                    break;
                case MarkerKind.EmptySpot:
                    CloudAt(p, Gray);
                    Caption(d, Localize("Empty"), p.X, p.Y + 11, 12, Gray);
                    break;
                case MarkerKind.Nappo when v.Jumps != null:
                    CloudAt(p, Gold);
                    Caption(d, "Golden", p.X, p.Y + 11, 13.5, Gold);
                    break;
                case MarkerKind.Maybe:
                    Caption(d, "?", p.X, p.Y - 13, 20, Gray);
                    break;
                default:
                    var c = m.MarkerKind == MarkerKind.Nappo && m.Caption != "Golden Nappo" ? SilverInk : Gold;
                    d.DrawEllipse(c, Outline, p, 9, 9);
                    Caption(d, Localize(m.Caption), p.X, p.Y + 10, 13.5, c);
                    break;
            }
        }
        foreach (var q in v.Arrows ?? new())
        {
            d.PushTransform(new MatrixTransform(ToggleMove(q.Angle, .42, Place(q.X, q.Z))));
            d.DrawGeometry(null, ArrowEdge, Tip); d.DrawGeometry(RedInk, null, Tip);
            d.Pop();
        }
        d.Pop();
        if (v.AtRisk) // pulsing red edge: the player has to leave this spot
        {
            double beat = .5 + .5 * Math.Sin(Environment.TickCount64 / 90.0);
            d.DrawRoundedRectangle(null, new Pen(B((byte)(150 + 105 * beat), 255, 40, 36), 7), new Rect(4, 4, Side - 8, Side - 8), 12, 12);
        }
        if (v.Me is { } me)
        {
            var c = Place(me.X, me.Z);
            if (v.Goal == null || missing < 2) d.DrawEllipse(Green, Outline, c, 6, 6);
            else
            {
                double e = .62;
                d.PushTransform(new MatrixTransform(ToggleMove(angle, e, c)));
                d.DrawGeometry(null, ArrowEdge, Tip); d.DrawGeometry(v.Search == false ? RedInk : Green, null, Tip);
                d.Pop();
            }
        }
        Caption(d, sample ? T("Ejemplo: arrastra para mover", "Example: drag to move") : Localize(v.Room) + (v.Progress == null ? "" : " · " + v.Progress), Side / 2, 5, 13, WhiteInk);
        if (v.Alert != null) Caption(d, v.Alert, Side / 2, Side - 30, 15, SkyBlue);
        if (v.Step != null) Caption(d, T("Salta a la ", "Jump to ") + v.Step.ToLowerInvariant(), Side / 2, Side - 30, 15, Gold);
        else if (Math.Abs(v.Climb) >= 2) Caption(d, v.Climb > 0 ? T($"Está {v.Climb:0} m más arriba", $"{v.Climb:0} m higher up") : T($"Está {-v.Climb:0} m más abajo", $"{-v.Climb:0} m lower"), Side / 2, Side - 30, 15, Gold);
        if (path) Caption(d, v.Route.Count == 1 && missing < 4 ? T("¡Aquí está!", "Here it is!") : v.Search == true ? (v.Cooldown > 0 ? T("Quédate aquí", "Stay here") + $" · {Math.Ceiling(v.Cooldown):0} s" : T("¡Busca aquí!", "Search here!")) : T("Sigue la flecha", "Follow the arrow") + $" · {v.DistanceLeft:0} m", Side / 2, Side - 30, 15, Gold);
    }

    static readonly Geometry Tip = Geometry.Parse("M0,-24 L17,18 L0,8 L-17,18 Z");
    static Matrix ToggleMove(double degrees, double e, Point c) { var m = Matrix.Identity; m.Rotate(degrees); m.Scale(e, e); m.Translate(c.X, c.Y); return m; }
}

/// <summary>Arrow in the middle of the screen: up is where the character is facing.</summary>
public class Needle : FrameworkElement
{
    static SolidColorBrush B(byte a, byte r, byte g, byte b) { var s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    static readonly Brush Gold = B(235, 255, 206, 66), DarkGold = B(235, 176, 120, 20), Green = B(240, 74, 222, 128), DarkGreen = B(240, 22, 120, 62), SkyBlue = B(255, 125, 220, 255), RedInk = B(240, 255, 82, 82), DarkRed = B(240, 150, 24, 30);
    static readonly Pen Edge = new(B(220, 8, 10, 16), 5) { LineJoin = PenLineJoin.Round }, InkOutline = new(B(235, 8, 10, 16), 4) { LineJoin = PenLineJoin.Round };
    static readonly Typeface F = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static readonly Geometry Shape = Geometry.Parse("M0,-62 L46,2 L18,-6 L18,50 L-18,50 L-18,-6 L-46,2 Z");
    double turn, target, missing, climb, cooldown; bool fresh = true, noArrow; bool? search; string alert, step; BlockCue blockCue; double closing;

    /// <summary>Large caption below the arrow, or on its own when there is nowhere to point.</summary>
    public void SetAlert(string s, bool alone) { alert = s; noArrow = alone; }

    public Needle() { Width = 420; Height = 210; }
    public void Set(double g, double f, bool? b, double height = 0, double wait = 0, string stepName = null, BlockCue cue = BlockCue.No, double gap = 0) { blockCue = cue; closing = gap; step = stepName == null ? "" : stepName + " · "; cooldown = b == true ? wait : 0; target = g; missing = f; search = b; climb = height; if (fresh) { turn = g; fresh = false; } }
    public void LetGo() => fresh = true;

    /// <summary>Turns gradually toward the new direction, always the short way around.</summary>
    public void Step(double smooth = .5) { turn += Math.IEEERemainder(target - turn, 360) * smooth; InvalidateVisual(); }

    protected override void OnRender(DrawingContext d)
    {
        var (color, rimBrush) = search switch { true when cooldown > 0 => (Gold, DarkGold), true => (Green, DarkGreen), false => (RedInk, DarkRed), _ => (Gold, DarkGold) };
        Geometry Place(double drop)
        {
            var m = Matrix.Identity; m.Rotate(turn); m.Scale(1, .68); m.Translate(210, 68 + drop); // flattened, as if lying on the floor
            var g = Shape.Clone(); g.Transform = new MatrixTransform(m); return g;
        }
        void TextHeight(string s, double size, Brush c, double y)
        {
            var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, F, size, c, 1.25);
            var l = t.BuildGeometry(new Point(210 - t.Width / 2, y));
            d.DrawGeometry(null, InkOutline, l); d.DrawGeometry(c, null, l);
        }
        if (alert != null) TextHeight(alert, blockCue == BlockCue.Now ? 34 : 25, blockCue == BlockCue.Now ? Green : SkyBlue, 160);
        if (noArrow) return;
        if (blockCue != BlockCue.No) // next to the Silver: green when it is time to block, gold while waiting
        {
            bool current = blockCue is BlockCue.Now or BlockCue.UseCd or BlockCue.Safe; var ink = current ? Green : Gold; var c = new Point(210, 72); double beat = blockCue is BlockCue.Now or BlockCue.UseCd ? 5 * Math.Abs(Math.Sin(Environment.TickCount64 / 120.0)) : 0;
            d.DrawEllipse(null, new Pen(Edge.Brush, 17), c, 56 + beat, 36 + beat * .64); d.DrawEllipse(null, new Pen(ink, current ? 11 : 9), c, 56 + beat, 36 + beat * .64);
            d.DrawEllipse(ink, Edge, c, 13, 9);
            // The outer ring closes in on the fixed one: press when they meet.
            if (blockCue == BlockCue.GetReady) { double r = 56 + closing * 42; d.DrawEllipse(null, new Pen(Edge.Brush, 8), c, r, r * .64); d.DrawEllipse(null, new Pen(Brushes.White, 4), c, r, r * .64); }
            TextHeight(blockCue switch { BlockCue.Now => T("¡BLOQUEA!", "BLOCK!"), BlockCue.UseCd => T("¡USA EL CD YA!", "USE YOUR CD NOW!"), BlockCue.Safe => T("A salvo", "Safe"), BlockCue.GetReady => T("Prepara tu CD", "Get your CD ready"), _ => T("Espera aquí", "Wait here") }, blockCue is BlockCue.Now or BlockCue.UseCd ? 32 : 21, ink, 130);
            return;
        }
        if (search == true) // on the footprint: a still circle, because this close the direction changes with every step
        {
            var c = new Point(210, 72);
            d.DrawEllipse(null, new Pen(Edge.Brush, 17), c, 56, 36); d.DrawEllipse(null, new Pen(color, 9), c, 56, 36);
            d.DrawEllipse(color, Edge, c, 13, 9);
        }
        else
        {
        d.DrawGeometry(null, Edge, Place(9)); d.DrawGeometry(null, Edge, Place(0));
        for (int k = 9; k > 0; k -= 2) d.DrawGeometry(rimBrush, null, Place(k));
        d.DrawGeometry(color, null, Place(0));
        }
        TextHeight(cooldown > 0 ? T("Quédate aquí", "Stay here") + $" · {Math.Ceiling(cooldown):0} s" : search == true ? T("¡Busca aquí!", "Search here!") : search == false && missing < 5 ? $"{missing:0.0} m" : Math.Abs(climb) < 2 ? $"{step}{missing:0} m" : climb > 0 ? $"{step}{missing:0} m · {T("sube", "go up")} {climb:0} m" : step != "" ? $"{step}{missing:0} m" : $"{missing:0} m · {T("baja", "go down")} {-climb:0} m", search == true ? 21 : 18, cooldown > 0 ? Gold : search == true ? Green : Brushes.White, 134);
    }
}

/// <summary>The overlay on top of the game: transparent, and clicks go through except while moving it.</summary>
public class Overlay : Window
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
    readonly FrameworkElement content;
    readonly ScaleTransform zoom = new();
    readonly Action changed;
    bool moving;
    public double Zoom { get => zoom.ScaleX; set => zoom.ScaleX = zoom.ScaleY = Math.Max(.5, Math.Min(2.5, value)); }

    public Overlay(FrameworkElement what, string title, Action onChange)
    {
        changed = onChange; content = what; Title = title;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
        content.LayoutTransform = zoom; Content = content;
        SourceInitialized += (_, _) => ApplyStyle();
        MouseLeftButtonDown += (_, _) => { if (moving) { DragMove(); changed(); } };
        MouseWheel += (_, e) => { if (moving) { Zoom += e.Delta > 0 ? .1 : -.1; changed(); } };
    }

    void ApplyStyle()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (h == IntPtr.Zero) return;
        int v = GetWindowLong(h, -20) | 0x80 | 0x08000000;
        SetWindowLong(h, -20, moving ? v & ~0x20 : v | 0x20);
    }

    public void ToggleMove(bool si) { moving = si; Cursor = si ? Cursors.SizeAll : null; ApplyStyle(); }
    public void BringToFront() { var h = new WindowInteropHelper(this).Handle; if (h != IntPtr.Zero) SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
}

public class App : Application
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);

    // The folder and file names are the ones from the first versions, so saved positions are kept.
    static readonly string SettingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo");
    static readonly string PositionsFile = Path.Combine(SettingsFolder, "posicion.txt");
    static readonly View Sample = new("Door room", -50, -400, (-50, -405), new()
    {
        new(MarkerKind.Door, -50, -380, "Katana", false), new(MarkerKind.Door, -70, -400, "Bomb", true), new(MarkerKind.Door, -30, -400, "Campfire", false), new(MarkerKind.Door, -50, -420, "Empty", false)
    }, (-70, -400));

    readonly World world = new();
    Capture capture;
    Overlay overlay, arrow, smallWindow, big;
    readonly TimerPanel coming = new(false), current = new(true);
    Expander optionsPanel;
    CheckBox timersCheck; bool showTimers = true;
    static readonly string TimersFile = Path.Combine(SettingsFolder, "tiempos.txt");
    readonly MapCanvas map = new();
    readonly Needle needle = new();
    CheckBox arrowCheck;
    bool arrowMoved, showArrow = true;
    Window panel;
    TextBlock status, detail;
    Button moveButton, npcapButton, noNpcapButton, updateButton;
    TextBlock updateText; Updater.Release fresh; bool installing; string failure; string[] startArgs;
    ComboBox networkBox;
    bool moving;

    [STAThread]
    public static void Main(string[] a)
    {
        World.AlwaysShield = a.Contains("--shield"); if (a.Contains("--english")) English = true; if (a.Contains("--spanish")) English = false; World.WatchTeammate = a.Contains("--replay") && a.Contains("--teammate");
        if (a.Length > 1 && a[0] == "--replay") { Replay.Execute(a); return; }
        if (a.Length > 1 && a[0] == "--test-disguise") { Replay.Disguises(a[1]); return; }
        if (a.Length > 1 && a[0] == "--test-icons") { Replay.AllIcons(a[1]); return; }
        if (a.Length > 1 && a[0] == "--test-networks") { Replay.TestNetworks(a[1]); return; }
        if (Array.IndexOf(a, "--updates-from") is >= 0 and var o && o + 1 < a.Length) Updater.Origin = a[o + 1];
        if (a.Length > 1 && a[0] == "--test-update") // folder: installs there without opening anything
        {
            var n = Updater.Search().Result; string r = "current " + Updater.Current + ", new " + (n?.Version.ToString() ?? "no");
            try { if (n != null) { Updater.Install(n, a[1]).Wait(); r += ", installed"; } } catch (Exception x) { r += ", error " + x.GetBaseException().Message; }
            File.WriteAllText(Path.Combine(a[1], "result.txt"), r); return;
        }
        if (Array.IndexOf(a, "--after") is >= 0 and var q && q + 1 < a.Length && int.TryParse(a[q + 1], out int previous)) try { Process.GetProcessById(previous).WaitForExit(15000); } catch { }
        bool photo = a.Length > 1 && a[0] == "--photo";
        using var mx = new Mutex(true, photo ? "LalaOverlayPhoto" : "LalaOverlayBPSR", out bool only);
        if (!only && !a.Contains("--no-npcap")) { MessageBox.Show(T("El overlay ya está abierto.", "The overlay is already open."), AppTitle); return; }
        new App().Execute(a);
    }

    public const string AppTitle = "BPSR Lala Overlay";
    static Brush Hex(string h) => (Brush)new BrushConverter().ConvertFromString(h);

    static Button MakeButton(string s, RoutedEventHandler f)
    {
        var b = new Button { Content = s, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 8), Background = Hex("#2A3242"), Foreground = Hex("#E8ECF3"), BorderBrush = Hex("#3D4759"), Cursor = Cursors.Hand };
        var t = new ControlTemplate(typeof(Button));
        var m = new FrameworkElementFactory(typeof(Border));
        m.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        m.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        m.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        m.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        t.VisualTree = m; b.Template = t;
        b.MouseEnter += (_, _) => b.Background = Hex("#374156"); b.MouseLeave += (_, _) => b.Background = Hex("#2A3242");
        b.Click += f;
        return b;
    }

    void Execute(string[] a)
    {
        ShutdownMode = ShutdownMode.OnMainWindowClose; startArgs = a;
        arrow = new Overlay(needle, "Lala arrow (overlay)", () => { arrowMoved = true; SavePositions(); });
        overlay = new Overlay(map, "Lala map (overlay)", SavePositions) { Left = SystemParameters.PrimaryScreenWidth - 340, Top = 260, Zoom = 1 };
        double screenWidth = SystemParameters.PrimaryScreenWidth, screenHeight = SystemParameters.PrimaryScreenHeight;
        smallWindow = new Overlay(coming, "Lala timers (overlay)", SaveTimers) { Left = screenWidth - 325, Top = Math.Min(575, screenHeight - 230), Zoom = 1 };
        big = new Overlay(current, "Lala large timers (overlay)", SaveTimers) { Left = screenWidth / 2 - 194, Top = screenHeight * .1, Zoom = 1 };
        LoadPositions(); LoadTimers();
        capture = new Capture(world);
        capture.Selected = savedNetwork;
        capture.Begin(a.Contains("--no-npcap"));
        if (a.Contains("--photo")) English = a.Contains("--english");

        var body = BuildBody();
        panel = new Window { Width = 400, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanMinimize, Background = Hex("#14171F"), FontFamily = new FontFamily("Segoe UI"), Content = body, WindowStartupLocation = WindowStartupLocation.CenterScreen, Title = AppTitle };
        panel.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/nappo.ico"));
        MainWindow = panel;
        panel.SourceInitialized += (_, _) =>
        {
            var s = (HwndSource)PresentationSource.FromVisual(panel);
            RegisterHotKey(s.Handle, 1, 6, 0x4D);
            s.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) => { if (m == 0x312) { ToggleMove(); ok = true; } return IntPtr.Zero; });
        };
        panel.Closed += (_, _) => { capture.Halt(); overlay.Close(); arrow.Close(); smallWindow.Close(); big.Close(); };
        var turn = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        turn.Tick += (_, _) => needle.Step();
        arrow.IsVisibleChanged += (_, _) => { if (arrow.IsVisible) turn.Start(); else { turn.Stop(); needle.LetGo(); } };
        var clock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        int n = 0;
        clock.Tick += (_, _) => Pulse(n++);
        clock.Start();
        Pulse(0);
        // Checks for a new version on startup and every 6 hours.
        var updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        updateTimer.Tick += async (_, _) => { fresh ??= await Updater.Search(); };
        updateTimer.Start();
        panel.Loaded += async (_, _) => fresh = await Updater.Search();
        if (a.Length > 1 && a[0] == "--photo") // test: picture of the window, taken off screen
        {
            optionsPanel.IsExpanded = a.Contains("--options");
            panel.WindowStartupLocation = WindowStartupLocation.Manual; panel.Left = panel.Top = -9000; panel.ShowActivated = false; panel.ShowInTaskbar = false;
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            t.Tick += (_, _) =>
            {
                var d = new DrawingVisual();
                using (var x = d.RenderOpen()) { var z = new Rect(0, 0, body.ActualWidth + 36, body.ActualHeight + 32); x.DrawRectangle(panel.Background, null, z); x.DrawRectangle(new VisualBrush(body), null, new Rect(18, 16, body.ActualWidth, body.ActualHeight)); }
                var b = new RenderTargetBitmap((int)(body.ActualWidth + 36) * 2, (int)(body.ActualHeight + 32) * 2, 192, 192, PixelFormats.Pbgra32); b.Render(d);
                var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
                using (var o = File.Create(a[1])) e.Save(o);
                panel.Close();
            };
            t.Start();
        }
        Run(panel);
    }

    /// <summary>The new version notice; inside the dungeon it waits so the fight is not interrupted.</summary>
    void ShowUpdate()
    {
        if (updateText == null) return;
        ((UIElement)updateText.Parent).Visibility = fresh != null ? Visibility.Visible : Visibility.Collapsed;
        if (fresh == null) return;
        bool inside = World.IsDungeon(world.Scene);
        updateText.Text = installing ? T("Actualizando...", "Updating...") : failure ?? (T("Hay una versión nueva", "A new version is available") + $" ({fresh.Version})" + (inside ? T(". Podrás instalarla al salir de la mazmorra.", ". You can install it after leaving the dungeon.") : ""));
        updateButton.IsEnabled = !installing && !inside; updateButton.Opacity = updateButton.IsEnabled ? 1 : .45;
    }

    async void ApplyUpdate()
    {
        if (installing || fresh == null) return;
        installing = true; failure = null; ShowUpdate();
        try { await Updater.Install(fresh, AppContext.BaseDirectory); Updater.Relaunch(AppContext.BaseDirectory, startArgs); panel.Close(); }
        catch { installing = false; failure = T("No se pudo actualizar. La versión que tienes sigue funcionando; prueba más tarde.", "The update failed. Your current version still works; try again later."); ShowUpdate(); }
    }

    /// <summary>Everything in the window; it is rebuilt when the language changes.</summary>
    StackPanel BuildBody()
    {
        status = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Hex("#E8ECF3"), TextWrapping = TextWrapping.Wrap };
        detail = new TextBlock { FontSize = 13, Foreground = Hex("#A4AEBF"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) };
        moveButton = MakeButton(moving ? T("Listo, fijar", "Done, lock") : T("Mover mapa", "Move map"), (_, _) => ToggleMove());
        npcapButton = MakeButton(T("Descargar Npcap", "Download Npcap"), (_, _) => Process.Start(new ProcessStartInfo("https://npcap.com/#download") { UseShellExecute = true }));
        noNpcapButton = MakeButton(T("Usar sin Npcap", "Use without Npcap"), (_, _) => RestartAsAdmin());
        var buttons = new WrapPanel();
        foreach (var b in new[] { moveButton, npcapButton, noNpcapButton }) buttons.Children.Add(b);
        arrowCheck = new CheckBox { Content = T("Mostrar flecha en el centro", "Show arrow in the center"), IsChecked = showArrow, FontSize = 13, Foreground = Hex("#E8ECF3"), Margin = new Thickness(6, 0, 0, 8), VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        buttons.Children.Insert(1, arrowCheck);
        arrowCheck.Click += (_, _) => { showArrow = arrowCheck.IsChecked == true; SavePositions(); };
        timersCheck = new CheckBox { Content = T("Mostrar avisos y tiempos", "Show alerts and timers"), IsChecked = showTimers, FontSize = 13, Foreground = Hex("#E8ECF3"), Margin = new Thickness(6, 0, 0, 8), VerticalContentAlignment = VerticalAlignment.Center };
        timersCheck.Click += (_, _) => { showTimers = timersCheck.IsChecked == true; SaveTimers(); };
        buttons.Children.Insert(2, timersCheck);
        var networkLabel = new TextBlock { Text = T("Red del juego", "Game network"), FontSize = 12, Foreground = Hex("#A4AEBF"), Margin = new Thickness(0, 4, 0, 4) };
        networkBox = new ComboBox { FontSize = 13, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 8) };
        System.Windows.Automation.AutomationProperties.SetName(networkBox, T("Red del juego", "Game network"));
        ListNetworks();
        networkBox.DropDownOpened += (_, _) => ListNetworks();
        networkBox.SelectionChanged += (_, _) => { if (!listing && networkBox.SelectedItem is Network r && r.Id != capture.Selected) { capture.Selected = r.Id; SavePositions(); } };
        var help = new TextBlock { FontSize = 12, Foreground = Hex("#A4AEBF"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), Text = T("Para mover el mapa, la flecha o los avisos: presiona Ctrl+Shift+M, arrástralos, cambia el tamaño con la rueda del mouse y presiona Ctrl+Shift+M otra vez. El juego debe estar en ventana sin bordes.", "To move the map, the arrow or the alerts: press Ctrl+Shift+M, drag them, resize with the mouse wheel and press Ctrl+Shift+M again. The game must run in borderless window mode.") };
        var languageLabel = new TextBlock { Text = "Idioma / Language", FontSize = 12, Foreground = Hex("#A4AEBF"), Margin = new Thickness(0, 4, 0, 4) };
        var languageBox = new ComboBox { FontSize = 13, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 8), ItemsSource = new[] { "Español", "English" }, SelectedIndex = English ? 1 : 0 };
        System.Windows.Automation.AutomationProperties.SetName(languageBox, "Idioma / Language");
        languageBox.SelectionChanged += (_, _) => { bool en = languageBox.SelectedIndex == 1; if (en == English) return; English = en; SaveTimers(); Dispatcher.BeginInvoke(() => { panel.Content = BuildBody(); panel.Title = AppTitle; Pulse(0); }); };
        updateText = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex("#5BE08A"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        updateButton = MakeButton(T("Actualizar", "Update"), (_, _) => ApplyUpdate()); updateButton.HorizontalAlignment = HorizontalAlignment.Left;
        var updateBox = new StackPanel { Margin = new Thickness(0, 0, 0, 8) }; updateBox.Children.Add(updateText); updateBox.Children.Add(updateButton);
        ShowUpdate();
        var body = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
        foreach (UIElement e in new UIElement[] { updateBox, status, detail, buttons, optionsPanel = BuildOptions(), networkLabel, networkBox, languageLabel, languageBox, help }) body.Children.Add(e);
        return body;
    }

    bool listing; string savedNetwork = "";
    void ListNetworks()
    {
        listing = true;
        var l = Network.ListAll();
        var x = l.FirstOrDefault(r => r.Id == capture.Selected);
        if (x == null) l.Add(x = new Network(capture.Selected, T("La red elegida no está conectada", "The selected network is not connected")));
        networkBox.ItemsSource = l; networkBox.SelectedItem = x;
        listing = false;
    }

    int noData;
    void Pulse(int n)
    {
        var v = world.Look();
        bool visible = moving || v != null && GameInFront();
        if (visible) map.Set(moving ? v ?? Sample : v, moving);
        if (visible && !overlay.IsVisible) overlay.Show(); else if (!visible && overlay.IsVisible) overlay.Hide();
        var g = moving ? -35 : v?.Turn();
        // All alerts go in their panels: only the arrow stays in the center.
        bool preview = moving || optionsPanel?.IsExpanded == true && panel.IsActive;
        var all = !(visible || preview) || !showTimers ? null : preview ? TimerPanel.Sample : v?.Bars;
        double seg = Environment.TickCount64 / 1000.0;
        foreach (var (q, w) in new[] { (coming, smallWindow), (current, big) })
        {
            var mineList = all == null ? null : q.PickMine(all);
            bool any = mineList is { Count: > 0 };
            if (any) q.Set(mineList, seg);
            if (any && !w.IsVisible) w.Show(); else if (!any && w.IsVisible) { q.Set(new(), seg); w.Hide(); }
            if (any && n % 60 == 0) w.BringToFront();
        }
        bool aiming = visible && showArrow && (g != null || (v?.BlockCue ?? BlockCue.No) != BlockCue.No);
        if (aiming)
        {
            needle.SetAlert(null, false);
            if (moving) needle.Set(-35, 24, null); else Replay.Aim(needle, v);
            if (!arrowMoved) CenterArrow();
        }
        if (aiming && !arrow.IsVisible) arrow.Show(); else if (!aiming && arrow.IsVisible) arrow.Hide();
        if (n % 60 == 0 && visible) { overlay.BringToFront(); if (aiming) arrow.BringToFront(); }
        if (n % 15 != 0) return;

        bool missing = capture.WithoutNpcap && !Capture.IsAdmin;
        noData = capture.GameRunning && !world.Reading ? noData + 1 : 0;
        npcapButton.Visibility = missing || capture.WithoutNpcap && noData > 40 ? Visibility.Visible : Visibility.Collapsed;
        noNpcapButton.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
        (string a, string b) = missing ? (T("Falta Npcap", "Npcap is missing"), T("Es el mismo programa que usan los DPS meter. Instálalo y vuelve a abrir la app, o prueba sin él (pide permiso de administrador).", "It is the same program DPS meters use. Install it and reopen the app, or try without it (asks for administrator permission)."))
            : capture.Error != null ? (T("No se puede leer el juego", "Cannot read the game"), capture.Error + ".")
            : !capture.GameRunning ? (T("Abre el juego", "Open the game"), T("El mapa se activa solo.", "The map turns on by itself."))
            : capture.WithoutNpcap && noData > 40 ? (T("Windows no permite leer el juego", "Windows does not allow reading the game"), T("El modo sin Npcap no funciona en esta PC. Instala Npcap y vuelve a abrir la app.", "The mode without Npcap does not work on this PC. Install Npcap and reopen the app."))
            : !world.Reading ? (T("Juego detectado", "Game detected"), T("Esperando datos. Si no cambia, muévete, cambia de mapa o elige otra red.", "Waiting for data. If nothing changes, move around, change maps or pick another network."))
            : v != null ? (T("Mostrando el camino", "Showing the way"), Localize(v.Room) + ".")
            : World.IsDungeon(world.Scene) ? (T("Estás en la mazmorra", "You are in the dungeon"), T("El mapa aparece en las salas que lo necesitan y en la pelea final.", "The map appears in the rooms that need it and in the final fight."))
            : world.Scene == null ? (T("Listo", "Ready"), T("Si ya estás en la mazmorra del Nappo, el mapa aparece desde la próxima sala. Si no, aparece solo cuando entres.", "If you are already in the Nappo dungeon, the map appears from the next room on. Otherwise it appears by itself when you enter."))
            : (T("Listo", "Ready"), T("El mapa está oculto y aparece solo en la mazmorra del Nappo (Illusory Moonveil Wilds).", "The map is hidden and appears only in the Nappo dungeon (Illusory Moonveil Wilds)."));
        if (status.Text != a) status.Text = a;
        if (detail.Text != b) detail.Text = b;
        ShowUpdate();
    }

    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Rc r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Pt p);
    struct Rc { public int X, Y, X2, Y2; }
    struct Pt { public int X, Y; }

    // In the middle of the game window, slightly up so it does not cover the character.
    void CenterArrow()
    {
        double x = 0, y = 0, w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight;
        var v = GetForegroundWindow(); var p = new Pt();
        if (GameInFront() && GetClientRect(v, out var r) && r.X2 > 0 && ClientToScreen(v, ref p))
        {
            var e = VisualTreeHelper.GetDpi(arrow);
            x = p.X / e.DpiScaleX; y = p.Y / e.DpiScaleY; w = r.X2 / e.DpiScaleX; h = r.Y2 / e.DpiScaleY;
        }
        x += w / 2 - needle.Width * arrow.Zoom / 2; y += h * .36 - needle.Height * arrow.Zoom / 2;
        if (!(Math.Abs(arrow.Left - x) < 1)) arrow.Left = x;
        if (!(Math.Abs(arrow.Top - y) < 1)) arrow.Top = y;
    }

    static bool GameInFront() { GetWindowThreadProcessId(GetForegroundWindow(), out uint p); if (p != lastPid) { lastPid = p; lastIsGame = GameConnections.IsGame(p); } return lastIsGame; }
    static uint lastPid; static bool lastIsGame;

    void ToggleMove()
    {
        moving = !moving;
        overlay.ToggleMove(moving); arrow.ToggleMove(moving); smallWindow.ToggleMove(moving); big.ToggleMove(moving);
        moveButton.Content = moving ? T("Listo, fijar", "Done, lock") : T("Mover mapa", "Move map");
        Pulse(0);
    }

    void RestartAsAdmin()
    {
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--no-npcap") { UseShellExecute = true, Verb = "runas" }); panel.Close(); }
        catch { } // the user said no
    }

    // Panel sizes. While this is open, sample bars are shown so they can be adjusted by eye.
    Expander BuildOptions()
    {
        var stack = new StackPanel { Margin = new Thickness(4, 6, 4, 4) };
        var setters = new List<Action>(); bool loading = false;
        void AppTitle(string s) => stack.Children.Add(new TextBlock { Text = s, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex("#E8ECF3"), Margin = new Thickness(0, 6, 0, 2) });
        void AddSlider(string s, double min, double max, Func<double> getter, Action<double> setter, string unit = "")
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            foreach (var w in new[] { new GridLength(124), new GridLength(1, GridUnitType.Star), new GridLength(42) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            var t = new TextBlock { Text = s, FontSize = 12.5, Foreground = Hex("#A4AEBF"), VerticalAlignment = VerticalAlignment.Center };
            var b = new Slider { Minimum = min, Maximum = max, SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 15), IsMoveToPointEnabled = true, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(b, s);
            var v = new TextBlock { FontSize = 12.5, Foreground = Hex("#E8ECF3"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            b.ValueChanged += (_, _) => { v.Text = $"{b.Value:0}{unit}"; if (!loading) { setter(b.Value); SaveTimers(); } };
            Grid.SetColumn(b, 1); Grid.SetColumn(v, 2);
            foreach (UIElement e in new UIElement[] { t, b, v }) g.Children.Add(e);
            setters.Add(() => { b.Value = Math.Round(getter()); v.Text = $"{b.Value:0}{unit}"; });
            stack.Children.Add(g);
        }
        void Refresh() { loading = true; foreach (var f in setters) f(); loading = false; }
        foreach (var (s, q) in new[] { (T("Lo que está por salir", "About to happen"), current), (T("Lo que viene", "Coming up"), coming) })
        {
            AppTitle(s);
            AddSlider(T("Ancho", "Width"), 140, 800, () => q.HalfWidth, x => q.HalfWidth = x);
            AddSlider(T("Alto de la barra", "Bar height"), 16, 110, () => q.BarHeight, x => q.BarHeight = x);
            AddSlider(T("Tamaño del texto", "Text size"), 9, 48, () => q.TextHeight, x => q.TextHeight = x);
        }
        AppTitle("General");
        AddSlider(T("Pasa al grande a los", "Goes big at"), 2, 8, () => TimerPanel.SoonSeconds, x => TimerPanel.SoonSeconds = x, " s");
        var c = new CheckBox { Content = T("Mostrar iconos", "Show icons"), FontSize = 13, Foreground = Hex("#E8ECF3"), Margin = new Thickness(0, 6, 0, 8), VerticalContentAlignment = VerticalAlignment.Center };
        c.Click += (_, _) => { TimerPanel.WithIcons = c.IsChecked == true; SaveTimers(); };
        setters.Add(() => c.IsChecked = TimerPanel.WithIcons);
        stack.Children.Add(c);
        stack.Children.Add(MakeButton(T("Volver a los tamaños originales", "Reset sizes"), (_, _) => { current.ResetSizes(); coming.ResetSizes(); smallWindow.Zoom = big.Zoom = 1; TimerPanel.SoonSeconds = 4; TimerPanel.WithIcons = true; Refresh(); SaveTimers(); }));
        Refresh();
        return new Expander { Header = T("Tamaño de los avisos", "Alert size"), FontSize = 13, Foreground = Hex("#E8ECF3"), Content = stack, Margin = new Thickness(0, 0, 0, 6) };
    }

    void SaveTimers()
    {
        try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(TimersFile, string.Join(";", new[] { smallWindow.Left, smallWindow.Top, smallWindow.Zoom, big.Left, big.Top, big.Zoom, showTimers ? 1 : 0, coming.HalfWidth, coming.BarHeight, coming.TextHeight, current.HalfWidth, current.BarHeight, current.TextHeight, TimerPanel.SoonSeconds, TimerPanel.WithIcons ? 1 : 0, English ? 1 : 0 }.Select(x => x.ToString(CultureInfo.InvariantCulture)))); } catch { }
    }

    void LoadTimers()
    {
        try
        {
            var x = File.ReadAllText(TimersFile).Split(';').Select(q => double.Parse(q, CultureInfo.InvariantCulture)).ToArray();
            double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop;
            foreach (var (w, i) in new[] { (smallWindow, 0), (big, 3) })
                if (x[i] > l - 100 && x[i] < l + SystemParameters.VirtualScreenWidth - 80 && x[i + 1] > t - 50 && x[i + 1] < t + SystemParameters.VirtualScreenHeight - 80) { w.Left = x[i]; w.Top = x[i + 1]; w.Zoom = x[i + 2]; }
            showTimers = x[6] != 0;
            if (x.Length > 14) { (coming.HalfWidth, coming.BarHeight, coming.TextHeight, current.HalfWidth, current.BarHeight, current.TextHeight) = (x[7], x[8], x[9], x[10], x[11], x[12]); TimerPanel.SoonSeconds = Math.Clamp(x[13], 2, 8); TimerPanel.WithIcons = x[14] != 0; }
            English = x.Length > 15 && x[15] != 0; // before there was a language option everything was in Spanish
        }
        catch { }
    }

    void SavePositions()
    {
        try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(PositionsFile, string.Join(";", new[] { overlay.Left, overlay.Top, overlay.Zoom }.Select(x => x.ToString(CultureInfo.InvariantCulture)).Append(capture.Selected).Append(showArrow ? "1" : "0").Concat(arrowMoved ? new[] { arrow.Left, arrow.Top, arrow.Zoom }.Select(x => x.ToString(CultureInfo.InvariantCulture)) : Array.Empty<string>()))); } catch { }
    }

    void LoadPositions()
    {
        try
        {
            var t0 = File.ReadAllText(PositionsFile).Split(';');
            if (t0.Length > 3) savedNetwork = t0[3].Trim();
            var x = t0.Take(3).Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop;
            if (x[0] > l - 200 && x[0] < l + SystemParameters.VirtualScreenWidth - 80 && x[1] > t - 50 && x[1] < t + SystemParameters.VirtualScreenHeight - 80) { overlay.Left = x[0]; overlay.Top = x[1]; }
            overlay.Zoom = x[2];
            if (t0.Length > 4) showArrow = t0[4].Trim() != "0";
            if (t0.Length > 7)
            {
                var y = t0.Skip(5).Take(3).Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                if (y[0] > l - 100 && y[0] < l + SystemParameters.VirtualScreenWidth - 80 && y[1] > t - 50 && y[1] < t + SystemParameters.VirtualScreenHeight - 80) { arrow.Left = y[0]; arrow.Top = y[1]; arrow.Zoom = y[2]; arrowMoved = true; }
            }
        }
        catch { }
    }
}

/// <summary>Plays back a recording without opening windows and saves what would have been shown.</summary>
static class Replay
{
    public static void TestNetworks(string output) // listens for a few seconds with each option, switching on the fly
    {
        var m = new World(); var c = new Capture(m); var s = new StringWriter();
        c.Begin(false);
        foreach (var r in Network.ListAll().Append(new Network("missing", "disconnected network")).Append(new Network("", "Automatic again")))
        {
            c.Selected = r.Id; Thread.Sleep(700); m.Forget(); Thread.Sleep(4500);
            s.WriteLine($"{r.Label}: game {c.GameRunning}, reading {m.Reading}, error {c.Error ?? "-"}, {m.Summary()}");
        }
        File.WriteAllText(output, s.ToString());
    }

    public static void AllIcons(string output)
    {
        var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var d = v.RenderOpen())
        {
            d.DrawRectangle(new SolidColorBrush(Color.FromRgb(74, 100, 88)), null, new Rect(0, 0, 760, 260)); int i = 0;
            foreach (var q in Enum.GetValues<IconKind>())
            {
                double x = 10 + i % 7 * 106, y = 10 + i++ / 7 * 125;
                Icons.Draw(d, q, x, y, 64); Icons.Draw(d, q, x + 68, y + 38, 26);
                d.DrawText(new FormattedText(q.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, Brushes.White, 1.25), new Point(x, y + 70));
            }
        }
        var r = new RenderTargetBitmap(1520, 520, 192, 192, PixelFormats.Pbgra32); r.Render(v);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r));
        using var o = File.Create(output); e.Save(o);
    }

    public static void Aim(Needle needle, View v) => needle.Set(v.Turn() ?? 0, v.DistanceLeft, v.Search, v.Climb, v.Cooldown, v.Step, v.BlockCue, v.Closing);

    public static void Disguises(string output)
    {
        var s = new StringWriter();
        var real = new List<Prop> { new(Shape.Chest, -60.3, -562.3), new(Shape.Chest, -57.1, -559.8), new(Shape.Rock, -69.8, -569.7), new(Shape.Rock, -45.8, -589), new(Shape.Rock, -44.8, -569.2), new(Shape.Chest, -41.6, -566.7), new(Shape.Tree, -66.8, -586.4) };
        void Case(string n, Shape f, double x, double z, List<Prop> l) { var r = Disguise.Decide(f, x, z, l); s.WriteLine($"{n} | {r.Says} | {(r.GoTo is { } v ? $"{v.X:0},{v.Z:0}" : "-")}"); }
        foreach (Shape f in Enum.GetValues<Shape>()) Case("real fight, I am " + f, f, -57, -574, real);
        Case("rock, loose chest and a bush near the other one", Shape.Rock, 0, 0, new() { new(Shape.Chest, 10, 0), new(Shape.Bush, 12, 0), new(Shape.Chest, 0, 20) });
        Case("bush, tree with a closer bush teammate", Shape.Bush, 0, 0, new() { new(Shape.Tree, 10, 0), new(Shape.Bush, 9, 6, true), new(Shape.Tree, 0, 20) });
        Case("campfire, the flat rock is a teammate", Shape.Campfire, 0, 0, new() { new(Shape.FlatRock, 6, 0, true), new(Shape.Tree, 0, 3) });
        Case("rock, only a bush next to it", Shape.Rock, 0, 0, new() { new(Shape.Bush, 2, 0) });
        Case("rock, nothing bad nearby", Shape.Rock, 0, 0, new() { new(Shape.Tree, 2, 0) });
        Case("tree already next to the bush", Shape.Tree, 0, 0, new() { new(Shape.Bush, 2, 0) });
        File.WriteAllText(output, s.ToString());
    }

    public static void Execute(string[] a) // --replay X.pcap folder
    {
        var m = new World(); var c = new Capture(m); var s = new StringWriter();
        string previous = null; double t0 = 0; int n = 0, k = 0;
        var w = Stopwatch.StartNew();
        var turns = new StringWriter(); var needle = new Needle(); int aloneCount = 0; var smallPanel = new TimerPanel(false); var bigPanel = new TimerPanel(true);
        void Observe(double t)
        {
            m.Clock = () => t;
            if (m.Look() is { } f && f.Turn() is { } gi) turns.WriteLine($"{t - t0:0.00};{f.Room};{gi:0.0};{f.DistanceLeft:0.0};{f.Facing:0};{f.Search};{f.Climb:0.0};{f.Cooldown:0.0};{f.Step}");
            k++;
            if (t0 == 0) t0 = t;
            if (m.Look() is { } z && (z.Turn() != null || z.Alert != null || z.BlockCue != BlockCue.No)) { needle.SetAlert(z.Alert, z.Turn() == null); Aim(needle, z); if (z.Turn() == null) aloneCount++; } // same as the app does live
            var v = m.Look();
            var x = v == null ? "hidden" : v.Room + " | me " + (v.Me is { } y ? $"{y.X:0},{y.Z:0}" : "?") + (v.AtRisk ? " | RISK" : "") + (v.BlockCue != BlockCue.No ? " | BLOCK " + v.BlockCue : "") + (v.Progress != null ? " | " + v.Progress : "") + (v.Zones is { Count: > 0 } ? $" | zones {v.Zones.Count(q => q.Live)}+{v.Zones.Count(q => !q.Live)}" : "") + (v.Goal is { } origin ? $" | goal {(v.Route?[0] ?? origin).X:0},{(v.Route?[0] ?? origin).Z:0}" : "") + " | " + string.Join(", ", v.Markers.Select(q => $"{(q.Decoy ? "CLONE" : q.MarkerKind)}:{q.Caption}@{q.X:0},{q.Z:0}{(q.Highlighted ? "*" : "")}").OrderBy(q => q));
            if (v?.Alert != null) x += " | " + v.Alert;
            if (v?.Bars != null)
            {
                x += " | " + string.Join(", ", v.Bars.Select(b => $"{(b.Now ? "NOW " : "")}{b.Label} {Math.Ceiling(b.Remaining):0}{(b.Now && b.Advice != null ? " [" + b.Advice + "]" : "")}"));
                foreach (var (q, f0) in new[] { (smallPanel, "small"), (bigPanel, "large") })
                {
                    q.Set(q.PickMine(v.Bars), t);
                    if (a.Length < 3 || File.Exists(Path.Combine(a[2], $"{f0}{Math.Floor(t - t0):0}.png"))) continue;
                    q.Measure(new Size(q.Width, q.Height)); q.Arrange(new Rect(0, 0, q.Width, q.Height)); q.UpdateLayout();
                    var rb = new RenderTargetBitmap((int)(q.Width * 1.5), (int)(q.Height * 1.5), 144, 144, PixelFormats.Pbgra32); rb.Render(q);
                    var eb = new PngBitmapEncoder(); eb.Frames.Add(BitmapFrame.Create(rb));
                    using var ob = File.Create(Path.Combine(a[2], $"{f0}{Math.Floor(t - t0):0}.png")); eb.Save(ob);
                }
            }
            if (x == previous) return;
            previous = x; s.WriteLine($"{t - t0:0.00} scene {m.Scene} {x}");
            if (v == null || a.Length < 3) return;
            var l = new MapCanvas(); l.Set(v, false);
            l.Measure(new Size(300, 300)); l.Arrange(new Rect(0, 0, 300, 300)); l.UpdateLayout();
            var r = new RenderTargetBitmap(450, 450, 144, 144, PixelFormats.Pbgra32); r.Render(l);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r));
            using var o = File.Create(Path.Combine(a[2], $"nappo{n++}.png")); e.Save(o);
        }
        c.PlayBack(a[1], Observe); Observe(t0);
        File.WriteAllText(Path.Combine(a.Length > 2 ? a[2] : ".", "turns.txt"), turns.ToString());
        int q0 = 0;
        foreach (var (g, f, bu) in new[] { (0.0, 1.0, (bool?)true), (-50, 6, false), (150, 14, false), (60, 22, null), (60, 14, null), (0, 1, true) })
        {
            var l = new Needle(); l.SetAlert(null, false); l.Set(g, f, bu, q0 == 4 ? 11 : 0, q0 == 5 ? 1.6 : 0, q0 == 4 ? T("Nube 2", "Cloud 2") : null, q0 == 0 ? BlockCue.Hold : q0 == 3 ? BlockCue.Now : BlockCue.No); if (q0 == 1) l.Set(0, 1, null, 0, 0, null, BlockCue.GetReady, .9); if (q0 == 2) l.Set(0, 1, null, 0, 0, null, BlockCue.UseCd); l.Step(); l.Measure(new Size(420, 210)); l.Arrange(new Rect(0, 0, 420, 210)); l.UpdateLayout();
            var r = new RenderTargetBitmap(840, 420, 192, 192, PixelFormats.Pbgra32); r.Render(l);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r));
            using var o = File.Create(Path.Combine(a.Length > 2 ? a[2] : ".", $"arrow{q0++}.png")); e.Save(o);
        }
        s.WriteLine($"packets {k}, captions without arrow {aloneCount}, reading {m.Reading}, {w.ElapsedMilliseconds} ms, {m.Summary()}");
        File.WriteAllText(Path.Combine(a.Length > 2 ? a[2] : ".", "replay.txt"), s.ToString());
    }
}
