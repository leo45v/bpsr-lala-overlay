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
    static readonly Brush SoftGreen = B(70, 90, 230, 140);
    static readonly Pen GreenEdge = P(B(240, 110, 231, 160), 2.5);
    static readonly Pen VioletEdge = P(B(240, 196, 140, 255), 2.5), DangerThin = P(B(150, 255, 120, 110), 1.3, true);
    static readonly Pen DangerEdge = P(B(230, 255, 96, 88), 2.5);
    static readonly Pen RouteShadow = P(B(200, 8, 10, 16), 13), RouteGold = P(B(235, 255, 199, 56), 8), ArrowEdge = P(B(245, 8, 10, 16), 4);
    View v; bool sample;

    public MapCanvas() { Width = Side; Height = Side; }
    /// <summary>Over the game: the positions arrive some 12 times a second, and in between everything moves toward them instead of jumping.</summary>
    public bool Smooth; long smoothAt;
    public void Set(View n, bool ej) { v = Smooth && !ej && n?.MeName != null ? Toward(v, n) : n; sample = ej; InvalidateVisual(); }
    View Toward(View a, View b)
    {
        long now = Environment.TickCount64; double k = 1 - Math.Exp(-(now - smoothAt) / 55.0); bool fresh = now - smoothAt > 600; smoothAt = now;
        if (fresh || a == null || a.Room != b.Room || a.Me == null || b.Me == null) return b;
        double Near(double x, double y) => Math.Abs(y - x) > 6 ? y : x + (y - x) * k;
        var ms = b.Markers;
        if (a.Markers.Count == ms.Count) ms = ms.Select((m, i) => a.Markers[i] is var o && o.MarkerKind == m.MarkerKind && o.Caption == m.Caption && m.MarkerKind != MarkerKind.Safe && Math.Abs(o.X - m.X) < 6 && Math.Abs(o.Z - m.Z) < 6 ? m with { X = Near(o.X, m.X), Z = Near(o.Z, m.Z) } : m).ToList();
        return b with { Cx = Near(a.Cx, b.Cx), Cz = Near(a.Cz, b.Cz), Me = (Near(a.Me.Value.X, b.Me.Value.X), Near(a.Me.Value.Z, b.Me.Value.Z)), Markers = ms, Marks = b.Marks?.Select(m => !m.Ground && a.Marks?.FirstOrDefault(o => o.On == m.On && !o.Ground) is { On: not 0 } o ? m with { X = Near(o.X, m.X), Z = Near(o.Z, m.Z) } : m).ToList(), HalfSize = a.HalfSize + (b.HalfSize - a.HalfSize) * k };
    }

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
            d.DrawRectangle(c.Tone == Tone.Good ? SoftGreen : c.Tone == Tone.Own ? SoftViolet : c.Tone == Tone.Danger ? StrongRed : SoftRed, c.Tone == Tone.Good ? GreenEdge : c.Tone == Tone.Alert ? null : c.Tone == Tone.Own ? VioletEdge : DangerThin, new Rect(-c.HalfWidth * k, -c.Reach * k, 2 * c.HalfWidth * k, c.Reach * k));
            d.Pop();
        }
        foreach (var q in (v.Zones ?? new()).Where(q => q.Gap != null))
        {
            // A circle with a slice missing.
            var o = Place(q.X, q.Z);
            Point Rim(double g) => Place(q.X + Math.Sin(g * Math.PI / 180) * q.R, q.Z + Math.Cos(g * Math.PI / 180) * q.R);
            var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(o, true, true); c.LineTo(Rim(q.Gap.Value + q.HalfGap), true, true); c.ArcTo(Rim(q.Gap.Value - q.HalfGap), new Size(q.R * k, q.R * k), 0, q.HalfGap < 90, SweepDirection.Clockwise, true, true); }
            d.DrawGeometry(q.Good ? SoftGreen : StrongRed, q.Good ? GreenEdge : DangerEdge, g); // green: it does not reach this player
        }
        foreach (var c in (v.Lanes ?? new()).Where(c => c.Tag != null)) // its turn, at both ends
            foreach (double at in new[] { 3.5, c.Reach - 5.5 })
            {
                var o = Place(c.X + Math.Sin(c.Angle * Math.PI / 180) * at, c.Z + Math.Cos(c.Angle * Math.PI / 180) * at);
                Caption(d, c.Tag, Math.Clamp(o.X, 14, Side - 14), Math.Clamp(o.Y - 11, 22, Side - 26), 17, c.Tone == Tone.Danger ? WhiteInk : Gold);
            }
        foreach (var q in (v.Zones ?? new()).Where(q => q.Gap == null).OrderBy(q => q.Live))
            d.DrawEllipse(q.Good ? SoftGreen : q.Mine ? (q.Live ? SoftViolet : null) : q.Live ? StrongRed : null, q.Good ? GreenEdge : q.Mine ? VioletEdge : q.Live ? DangerEdge : DangerThin, Place(q.X, q.Z), q.R * k, q.R * k);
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
        foreach (var m in v.Marks ?? new()) if (m.Ground) m.Draw(d, Place(m.X, m.Z)); // under the players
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
                    if (m.Decoy) // an extra Nappo can come out of here; in the raid, a light figure that chases someone
                    {
                        double beat = .5 + .5 * Math.Sin(Environment.TickCount64 / 110.0);
                        d.DrawEllipse(SoftPink, PinkEdge, p, 18 + 4 * beat, 18 + 4 * beat);
                        Icons.Draw(d, m.Flagged ? IconKind.Figure : IconKind.Decoy, p.X - 13, p.Y - 13, 26);
                        if (m.Caption.Length is 1 or 2 && char.IsAsciiDigit(m.Caption[0])) Caption(d, m.Caption, p.X, p.Y - 14, 21, WhiteInk); // the seconds it has left
                        break;
                    }
                    if (m.Flagged) d.DrawEllipse(tone, Outline, p, m.Caption == "" ? 5 : 8, m.Caption == "" ? 5 : 8); else d.DrawRoundedRectangle(tone, Outline, new Rect(p.X - 7, p.Y - 7, 14, 14), 2, 2);
                    if (m.Caption != "") Caption(d, m.Caption, p.X, p.Y + 9, m.Highlighted ? 14 : 11, m.MarkerKind == MarkerKind.Neutral ? WhiteInk : tone);
                    break;
                case MarkerKind.Safe:
                    d.DrawEllipse(Green, Outline, p, 10, 10);
                    Caption(d, m.Caption == "" ? "✓" : m.Caption, p.X, p.Y - 10, 14, WhiteInk);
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
                d.DrawGeometry(null, ArrowEdge, Tip); d.DrawGeometry(v.Search == false || v.Safe == false ? RedInk : Green, null, Tip);
                d.Pop();
            }
            if (v.MeName != null) { if (v.Goal == null || missing < 2) d.DrawEllipse(v.Safe == true ? Green : v.Safe == false ? RedInk : Gold, Outline, c, 8, 8); Caption(d, v.MeName, c.X, c.Y - 28, 13, Gold); }
        }
        foreach (var m in v.Marks ?? new()) if (!m.Ground && Place(m.X, m.Z) is var at && at.X is > 8 and < Side - 8 && at.Y is > 20 and < Side - 8) m.Draw(d, at);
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
    readonly Border frame; readonly TextBlock tag; readonly Func<string> named;
    bool moving;
    readonly List<Border> grips = new(); readonly Grid root; readonly System.Windows.Controls.Primitives.Popup label; Rect seen;
    /// <summary>While placing: one was dropped (it may go to the grid), and one was changed.</summary>
    public static Action<Overlay> Landed, Placed;
    public void DragIt() { DragMove(); Hug(); Landed?.Invoke(this); changed(); Placed?.Invoke(this); }
    /// <summary>In front of the other windows that stay on top.</summary>
    public void Raise() { var h = new WindowInteropHelper(this).Handle; if (h != IntPtr.Zero) SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
    /// <summary>Test: the names are not opened (off screen they would be brought into it).</summary>
    public static bool NoNames;
    internal Rect Seen => seen; internal FrameworkElement Root => root; internal string Called => tag.Text;
    /// <summary>While placing: the frame and the corners go around what is really drawn, at its real size, not around the empty room some panels keep.</summary>
    public void Hug()
    {
        if (!moving || named == null || !IsVisible || root.ActualWidth <= 0) return;
        var all = new Rect(0, 0, root.ActualWidth, root.ActualHeight); var b = VisualTreeHelper.GetDescendantBounds(content);
        var r = b.IsEmpty ? all : content.TransformToAncestor(root).TransformBounds(b); if (!b.IsEmpty) { r.Inflate(4, 4); r.Intersect(all); if (r.IsEmpty || r.Width < 24 || r.Height < 16) r = all; }
        if (Math.Abs(r.X - seen.X) < .5 && Math.Abs(r.Y - seen.Y) < .5 && Math.Abs(r.Width - seen.Width) < .5 && Math.Abs(r.Height - seen.Height) < .5) return;
        seen = r; var m = new Thickness(r.X, r.Y, all.Width - r.Right, all.Height - r.Bottom); frame.Margin = m; foreach (var g in grips) g.Margin = m; ShowName();
    }
    /// <summary>The name, right above the frame; under it when there is no room above.</summary>
    void ShowName()
    {
        bool on = moving && named != null && IsVisible && !NoNames; if (!on) { if (label.IsOpen) label.IsOpen = false; return; }
        const double high = 19; double up = seen.Y - high; try { if (Top + up < System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).Bounds.Top / VisualTreeHelper.GetDpi(this).DpiScaleY) up = seen.Bottom; } catch { }
        label.HorizontalOffset = seen.X + 1; label.VerticalOffset = up + .01; label.VerticalOffset = up; // changing it is what makes it follow the window
        if (!label.IsOpen) label.IsOpen = true;
    }
    struct CursorAt { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorAt p);
    // Resizing from a corner: the opposite corner stays where it is.
    bool sizing, fromLeft, fromTop; double startZoom, startW, startH, anchorX, anchorY; Point startMouse;
    Point Mouse() { GetCursorPos(out var p); var d = VisualTreeHelper.GetDpi(this); return new Point(p.X / d.DpiScaleX, p.Y / d.DpiScaleY); }
    void StartSizing(bool left, bool top)
    {
        sizing = true; fromLeft = left; fromTop = top; startZoom = Zoom; startW = ActualWidth; startH = ActualHeight; startMouse = Mouse();
        anchorX = left ? Left + ActualWidth : Left; anchorY = top ? Top + ActualHeight : Top;
    }
    void Sizing()
    {
        var m = Mouse(); double dx = (m.X - startMouse.X) * (fromLeft ? -1 : 1), dy = (m.Y - startMouse.Y) * (fromTop ? -1 : 1);
        Zoom = startZoom * Math.Max((startW + dx) / startW, (startH + dy) / startH);
        UpdateLayout();
        if (fromLeft) Left = anchorX - ActualWidth; if (fromTop) Top = anchorY - ActualHeight;
    }
    /// <summary>The general size of all panels, on top of each one's own.</summary>
    public static double Everything = 1;
    double own = 1;
    public double Zoom { get => own; set { own = Math.Max(.5, Math.Min(2.5, value)); Rescale(); } }
    /// <summary>The size it is drawn at.</summary>
    public double Drawn => own * Everything;
    public void Rescale() => zoom.ScaleX = zoom.ScaleY = Drawn;

    public Overlay(FrameworkElement what, string title, Action onChange, Func<string> name = null)
    {
        changed = onChange; content = what; Title = title; named = name;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
        content.LayoutTransform = zoom; Rescale();
        // While panels are being placed, each one shows a frame with its name, as on an editor over the game.
        frame = new Border { BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        tag = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black, Padding = new Thickness(6, 1, 6, 2), IsHitTestVisible = false };
        root = new Grid { Background = Brushes.Transparent }; root.Children.Add(content); root.Children.Add(frame);
        // The name goes outside, in a window of its own: inside, it covered the panel and made its window wider than it is.
        label = new System.Windows.Controls.Primitives.Popup { Child = tag, AllowsTransparency = true, StaysOpen = true, Focusable = false, PlacementTarget = root, Placement = System.Windows.Controls.Primitives.PlacementMode.Relative };
        LocationChanged += (_, _) => ShowName(); IsVisibleChanged += (_, _) => ShowName(); Closed += (_, _) => label.IsOpen = false;
        foreach (var (h, v) in new[] { (HorizontalAlignment.Left, VerticalAlignment.Top), (HorizontalAlignment.Right, VerticalAlignment.Top), (HorizontalAlignment.Left, VerticalAlignment.Bottom), (HorizontalAlignment.Right, VerticalAlignment.Bottom) })
        {
            var grip = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(3), HorizontalAlignment = h, VerticalAlignment = v, Visibility = Visibility.Collapsed, Cursor = (h == HorizontalAlignment.Left) == (v == VerticalAlignment.Top) ? Cursors.SizeNWSE : Cursors.SizeNESW, BorderBrush = Brushes.White, BorderThickness = new Thickness(1) };
            bool left = h == HorizontalAlignment.Left, top = v == VerticalAlignment.Top;
            // Only one is seen, so that they do not cover the first letters; the others work too and appear under the mouse.
            if (left || top) { grip.Opacity = 0; grip.MouseEnter += (_, _) => grip.Opacity = 1; grip.MouseLeave += (_, _) => { if (!sizing) grip.Opacity = 0; }; grip.LostMouseCapture += (_, _) => grip.Opacity = 0; }
            grip.MouseLeftButtonDown += (_, e) => { StartSizing(left, top); grip.CaptureMouse(); e.Handled = true; };
            grip.MouseMove += (_, e) => { if (sizing) Sizing(); };
            grip.MouseLeftButtonUp += (_, e) => { if (!sizing) return; sizing = false; grip.ReleaseMouseCapture(); changed(); Placed?.Invoke(this); e.Handled = true; };
            grip.LostMouseCapture += (_, _) => { if (sizing) { sizing = false; changed(); Placed?.Invoke(this); } };
            grips.Add(grip); root.Children.Add(grip);
        }
        Content = root; Recolor();
        SourceInitialized += (_, _) =>
        {
            ApplyStyle(); (PresentationSource.FromVisual(this) as HwndSource)?.AddHook(Hear);
            // Drawn without the graphics card: a see-through window has to be copied back from it at every change, and that waits its turn behind the game (more so while it makes up frames).
            if (PresentationSource.FromVisual(this) is HwndSource { CompositionTarget: { } target }) target.RenderMode = RenderMode.SoftwareOnly;
        };
        MouseLeftButtonDown += (_, _) => { if (moving) DragIt(); };
        MouseWheel += (_, e) => { if (moving) { Zoom += e.Delta > 0 ? .1 : -.1; changed(); Placed?.Invoke(this); } };
    }

    /// <summary>Is it one of the panels over the game (they never take the front by themselves).</summary>
    internal static bool Is(IntPtr h) => (GetWindowLong(h, -20) & 0x08000080) == 0x08000080;
    /// <summary>A click on a panel does not take the front from the game, whatever is clicked on it.</summary>
    static IntPtr Hear(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) { if (m != 0x21) return IntPtr.Zero; done = true; return new IntPtr(3); }
    void ApplyStyle()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (h == IntPtr.Zero) return;
        int v = GetWindowLong(h, -20) | 0x80 | 0x08000000;
        SetWindowLong(h, -20, moving || clickable ? v & ~0x20 : v | 0x20);
    }
    /// <summary>Out of sight for a while (a menu of the game is open), without closing or forgetting anything. The clicks go to the game.</summary>
    public bool Veiled { get => content.Visibility != Visibility.Visible; set { if (value != Veiled) content.Visibility = value ? Visibility.Hidden : Visibility.Visible; } }
    bool clickable;
    /// <summary>Takes clicks even when not being placed (the meter's rows and buttons), without taking the focus from the game.</summary>
    public bool Clickable { get => clickable; set { clickable = value; ApplyStyle(); } }

    /// <summary>The frame shown while moving takes the accent color picked in the window.</summary>
    public void Recolor()
    {
        var c = (Brush)new BrushConverter().ConvertFromString(Styles.Accent); c.Freeze();
        frame.BorderBrush = c; tag.Background = c; foreach (var g in grips) g.Background = c; tag.Foreground = (Brush)new BrushConverter().ConvertFromString(Styles.OnAccent);
    }
    public void ToggleMove(bool si)
    {
        moving = si; Cursor = si ? Cursors.SizeAll : null; ApplyStyle();
        var show = si && named != null ? Visibility.Visible : Visibility.Collapsed;
        frame.Visibility = show; if (named != null) tag.Text = named(); if (si) Recolor();
        foreach (var g in grips) g.Visibility = show;
        seen = default; Hug(); ShowName();
    }
    /// <summary>How big the panel is on screen, also while it is hidden.</summary>
    public Size Box
    {
        get
        {
            double w = double.IsNaN(content.Width) ? content.ActualWidth : content.Width, h = double.IsNaN(content.Height) ? content.ActualHeight : content.Height;
            return new Size(Math.Max(40, w) * Drawn, Math.Max(40, h) * Drawn);
        }
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint which);
    /// <summary>Back over the game, only if the game has got in front of it: moving windows about makes Windows compose the whole screen again.</summary>
    public void BringToFront()
    {
        var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return;
        var game = GetForegroundWindow(); bool over = (GetWindowLong(h, -20) & 8) == 0; // it is no longer one of those that stay on top
        int most = 2000; for (var w = GetWindow(h, 3); !over && w != IntPtr.Zero && most-- > 0; w = GetWindow(w, 3)) over = w == game;
        if (over) { Raised++; SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
    }
    internal static int Raised; // tests
}

public partial class App : Application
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

    World world = new();
    Capture capture;
    Overlay overlay, arrow, smallWindow, big, partyWindow;
    readonly PartyPanel party = new(); bool showParty = true;
    static readonly string PartyFile = Path.Combine(SettingsFolder, "grupo.txt"), PeopleFile = Path.Combine(SettingsFolder, "jugadores.txt");
    string savedPeople;
    static readonly string CastsFile = System.IO.Path.Combine(SettingsFolder, "casteos.txt"); string savedCasts = "";
    static readonly string FoodFile = Path.Combine(SettingsFolder, "comida.txt"); string savedFood = "";
    static readonly string TalentsFile = Path.Combine(SettingsFolder, "talentos.txt"); string savedTalents = "";
    void SaveTalents() { if (NoSaving) return; var t = world.TalentsSaved; if (t != "" && t != savedTalents) try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(TalentsFile, t); savedTalents = t; } catch { } }
    void LoadTalents() { try { world.TalentsSaved = File.ReadAllText(TalentsFile); } catch { } }
    void SaveFood() { if (NoSaving) return; var f = world.FoodSaved; if (f != savedFood) try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(FoodFile, f); savedFood = f; } catch { } }
    void SavePeople() { if (NoSaving) return; SaveFood(); SaveTalents(); if (MeterLook.On) { var c = world.CastTimes; if (c != savedCasts) try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(CastsFile, c); savedCasts = c; } catch { } } var x = world.People; if (x == savedPeople || x == "") return; try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(PeopleFile, x); savedPeople = x; } catch { } }
    readonly TimerPanel coming = new(false), current = new(true);
    Expander optionsPanel;
    bool showTimers = true;
    static readonly string TimersFile = Path.Combine(SettingsFolder, "tiempos.txt");
    readonly MapCanvas map = new();
    readonly Needle needle = new();
    bool arrowMoved, showArrow = true;
    Window panel;
    TextBlock status, detail;
    Button moveButton, npcapButton, noNpcapButton, updateButton;
    TextBlock updateText; Updater.Release fresh; bool installing; string failure; string[] startArgs;
    ComboBox networkBox;
    bool moving;
    static readonly string LookFile = Path.Combine(SettingsFolder, "apariencia.txt");
    static readonly string EditorFile = Path.Combine(SettingsFolder, "paneles.txt");
    bool showMap = true, showComing = true, showCurrent = true, snap = true; double opacity = 1;
    /// <summary>How fine the editor's grid is: cells across the screen.</summary>
    int gridSize = 1; static readonly int[] GridCells = { 32, 64, 128, 256 };
    void SaveEditor() { if (NoSaving) return; try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(EditorFile, string.Join(";", new[] { opacity, showMap ? 1 : 0, showComing ? 1 : 0, showCurrent ? 1 : 0, snap ? 1 : 0, showStats ? 1 : 0, statsWindow.Left, statsWindow.Top, statsWindow.Zoom, 1, 0, 0, 1, 1, 0, 0, 1, showTrackAlerts ? 1 : 0, alertWindow.Left, alertWindow.Top, alertWindow.Zoom, gridSize }.Select(x => x.ToString(CultureInfo.InvariantCulture)))); } catch { } }
    void LoadEditor()
    {
        LoadMenus();
        try { var x = File.ReadAllText(EditorFile).Split(';').Select(q => double.Parse(q, CultureInfo.InvariantCulture)).ToArray(); opacity = Math.Clamp(x[0], .3, 1); showMap = x[1] != 0; showComing = x[2] != 0; showCurrent = x[3] != 0; snap = x[4] != 0;
            void Place(Overlay w, int i) { double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop; if (x[i] > l - 100 && x[i] < l + SystemParameters.VirtualScreenWidth - 80 && x[i + 1] > t - 50 && x[i + 1] < t + SystemParameters.VirtualScreenHeight - 80) { w.Left = x[i]; w.Top = x[i + 1]; } w.Zoom = x[i + 2]; }
            if (x.Length > 8) { showStats = x[5] != 0; Place(statsWindow, 6); }
            if (x.Length > 20) { showTrackAlerts = x[17] != 0; Place(alertWindow, 18); }
            if (x.Length > 21) gridSize = Math.Clamp((int)x[21], 0, GridCells.Length - 1); } catch { }
        if (!showTimers) { showComing = showCurrent = false; showTimers = true; } // the old single switch
        ApplyOpacity();
    }
    void ApplyOpacity() { foreach (var w in Panels) if (w != foodWin) w.Opacity = opacity; } // food has its own background
    Overlay[] Panels => new[] { overlay, arrow, smallWindow, big, partyWindow, statsWindow, alertWindow, lifeWin, noticeWin, foodWin }.Concat(barWins.Select(b => b.W)).Concat(MeterWindows).ToArray();
    readonly StatsPanel statsPanel = new(); Overlay statsWindow; bool showStats;
    readonly TrackAlerts trackAlerts = new(); Overlay alertWindow; bool showTrackAlerts = true;

    [STAThread]
    public static void Main(string[] a)
    {
        World.AlwaysShield = a.Contains("--shield"); if (a.Contains("--english")) English = true; if (a.Contains("--spanish")) English = false; World.WatchTeammate = a.Contains("--replay") && a.Contains("--teammate");
        if (a.Length > 1 && a[0] == "--replay") { World.SaveMine = false; if (Array.IndexOf(a, "--mine-folder") is >= 0 and var mf && mf + 1 < a.Length) { World.MineFolder = a[mf + 1]; World.SaveMine = true; } int fo = Array.IndexOf(a, "--follow"); if (fo > 0) World.FollowTest = new(); Replay.Execute(a); if (fo > 0) File.WriteAllLines(a[fo + 1], World.FollowTest); return; }
        if (a.Length > 1 && a[0] == "--test-disguise") { Replay.Disguises(a[1]); return; }
        if (a.Length > 1 && a[0] == "--meter-photos") { if (Array.IndexOf(a, "--icons-from") is >= 0 and var mi && mi + 1 < a.Length) IconStore.Origin = a[mi + 1]; TestExtras(a); MeterPhotos(a[1]); return; }
        if (Array.IndexOf(a, "--history-from") is >= 0 and var hf && hf + 1 < a.Length) MeterHistory.FolderOverride = a[hf + 1];
        if (Array.IndexOf(a, "--history-run") is >= 0 and var hr && hr + 1 < a.Length) histPick = (int.Parse(a[hr + 1]), a.Contains("--history-fight")); if (Array.IndexOf(a, "--share") is >= 0 and var sh && sh + 1 < a.Length) sharePhoto = a[sh + 1]; if (Array.IndexOf(a, "--fight-tab") is >= 0 and var ft && ft + 1 < a.Length) fightTab = int.Parse(a[ft + 1]); if (Array.IndexOf(a, "--fight-foe") is >= 0 and var ff0 && ff0 + 1 < a.Length) foeOn = a[ff0 + 1]; // test pictures of the history
        if (Array.IndexOf(a, "--history-show") is >= 0 and var hs && hs + 1 < a.Length) histShow = a[hs + 1];
        if (Array.IndexOf(a, "--dummy-from") is >= 0 and var df && df + 1 < a.Length) Dummy.FileOverride = a[df + 1]; // test pictures of the dummy page
        if (a.Length > 3 && a[0] == "--test-list") { Modules.TestList(a[1], a[2].Replace('_', ' '), a[3]); return; }
        if (a.Length > 1 && a[0] == "--test-reports") { TestReports(a[1]); return; }
        if (a.Length > 2 && a[0] == "--test-icons") { TestIcons(a[1], a[2..]); return; }
        if (a.Length > 2 && a[0] == "--test-sharing") { Sharing.Test(a[1], a[2]); return; }
        if (a.Length > 2 && a[0] == "--test-modules") { Modules.Test(a[1], a[2]); return; }
        if (Array.IndexOf(a, "--modules-from") is >= 0 and var mo && mo + 1 < a.Length) World.ModulesFrom = a[mo + 1]; if (Array.IndexOf(a, "--modules-do") is >= 0 and var md && md + 1 < a.Length) modulesDo = a[md + 1]; // test pictures of the modules page
        if (a.Length > 1 && a[0] == "--test-dummy") { Replay.TestDummy(a[1]); return; }
        if (a.Length > 1 && a[0] == "--test-icons") { Replay.AllIcons(a[1]); return; }
        if (a.Length > 1 && a[0] == "--test-networks") { Replay.TestNetworks(a[1]); return; }
        if (Array.IndexOf(a, "--updates-from") is >= 0 and var o && o + 1 < a.Length) Updater.Origin = a[o + 1];
        if (a.Length > 1 && a[0] == "--test-update") // folder: installs there without opening anything
        {
            var n = Updater.Search().Result; string r = "current " + Updater.Current + ", new " + (n?.Version.ToString() ?? "no");
            try { if (n != null) { Updater.Install(n, a[1]).Wait(); r += ", installed"; } } catch (Exception x) { r += ", error " + x.GetBaseException().Message; }
            File.WriteAllText(Path.Combine(a[1], "result.txt"), r); return;
        }
        if (a.Length > 1 && a[0] == "--test-update-open") // folder: the whole update, with the return to the previous version when the new one does not open
        {
            var n = Updater.Search().Result; string r = "current " + Updater.Current + ", new " + (n?.Version.ToString() ?? "no");
            try { if (n != null) { Updater.InstallAndOpen(n, a[1], new[] { "--test-opened", a[1] }).Wait(); r += ", opened"; } } catch (Exception x) { r += ", " + x.GetBaseException().GetType().Name + " " + (x.InnerException as Updater.DidNotOpen)?.Message; }
            File.WriteAllText(Path.Combine(a[1], "result.txt"), r); return;
        }
        if (Array.IndexOf(a, "--after") is >= 0 and var q && q + 1 < a.Length && int.TryParse(a[q + 1], out int previous)) { Updater.SayRunning(previous); try { Process.GetProcessById(previous).WaitForExit(15000); } catch { } }
        if (a.Length > 1 && a[0] == "--test-opened") { File.WriteAllText(Path.Combine(a[1], "opened.txt"), Updater.Current.ToString()); return; }
        if (a.Length > 5 && a[0] == "--test-glide") { MeterPanel.TestGlide(a[1], int.Parse(a[2]), int.Parse(a[3]), a[4] == "1", a[5] == "1"); return; }
        if (a.Length > 2 && a[0] == "--preview-skyward") { PreviewSkyward(a[1], a[2]); return; }
        bool photo = a.Length > 1 && a[0] == "--photo";
        using var mx = TakeTurn(photo ? "LalaOverlayPhoto" : "LalaOverlayBPSR", out bool only);
        if (!only && !photo && !a.Contains("--beside")) { ShowRunning(); return; } // --beside: test, next to the one that is open
        new App().Execute(a);
    }

    /// <summary>Marks this copy as the open one. When the one already open runs as administrator, Windows does not even let this one look: that means there is one.</summary>
    static Mutex TakeTurn(string name, out bool only)
    {
        try { return new Mutex(true, name, out only); }
        catch (UnauthorizedAccessException) { only = false; return null; }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, int m, int action, IntPtr info);
    static readonly int OpenAgain = RegisterWindowMessage("LalaOverlayOpenAgain");
    /// <summary>Opened twice: brings up the window that is already there, but never on top of the game. The other one is asked to show itself: shown from here while it is in the tray, it would not draw and stay black.</summary>
    static void ShowRunning()
    {
        if (GameInFront()) return;
        var h = FindWindow(null, AppTitle);
        if (h != IntPtr.Zero) { AllowSetForegroundWindow(-1); PostMessage(h, OpenAgain, IntPtr.Zero, IntPtr.Zero); }
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    /// <summary>A dark title bar, the same color as the window, instead of the white one.</summary>
    static void DarkTitle(IntPtr h)
    {
        try { int on = 1, caption = 0x1F1714, text = 0xF3ECE8, border = 0x382B25; DwmSetWindowAttribute(h, 20, ref on, 4); DwmSetWindowAttribute(h, 35, ref caption, 4); DwmSetWindowAttribute(h, 36, ref text, 4); DwmSetWindowAttribute(h, 34, ref border, 4); } catch { }
    }

    public const string AppTitle = "BPSR Lala Overlay";
    static Brush Hex(string h) => (Brush)new BrushConverter().ConvertFromString(h);

    static Button MakeButton(string s, RoutedEventHandler f, bool accent = false)
    {
        string normal = accent ? Styles.Accent : "#222428", over = accent ? Styles.AccentOver : "#2E3136";
        var b = new Button { Content = s, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 8), Background = Hex(normal), Foreground = Hex(accent ? Styles.OnAccent : "#E8ECF3"), BorderBrush = Hex("#303237"), Cursor = Cursors.Hand, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal };
        var t = new ControlTemplate(typeof(Button));
        var m = new FrameworkElementFactory(typeof(Border));
        m.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        m.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        m.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        m.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        t.VisualTree = m; b.Template = t;
        b.MouseEnter += (_, _) => b.Background = Hex(over); b.MouseLeave += (_, _) => b.Background = Hex(normal);
        b.Click += f;
        return b;
    }

    void Execute(string[] a)
    {
        ShutdownMode = ShutdownMode.OnMainWindowClose; startArgs = a;
        // A mistake in the window must not close the app: it is written down and the app goes on.
        DispatcherUnhandledException += (_, e) =>
        {
            try { Directory.CreateDirectory(SettingsFolder); File.AppendAllText(Path.Combine(SettingsFolder, "errores.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} v{Updater.Current}\n{e.Exception}\n\n"); } catch { }
            Trouble.Fail(world, e.Exception);
            e.Handled = true; editorDragging = false;
        };
        arrow = new Overlay(needle, "Lala arrow (overlay)", () => { arrowMoved = true; SavePositions(); }, () => T("Flecha", "Arrow"));
        overlay = new Overlay(map, "Lala map (overlay)", SavePositions, () => T("Mapa", "Map")) { Left = SystemParameters.PrimaryScreenWidth - 340, Top = 260, Zoom = 1 };
        double screenWidth = SystemParameters.PrimaryScreenWidth, screenHeight = SystemParameters.PrimaryScreenHeight;
        smallWindow = new Overlay(coming, "Lala timers (overlay)", SaveTimers, () => T("Lo que viene", "Coming up")) { Left = screenWidth - 325, Top = Math.Min(575, screenHeight - 230), Zoom = 1 };
        big = new Overlay(current, "Lala large timers (overlay)", SaveTimers, () => T("Lo que está por salir", "About to happen")) { Left = screenWidth / 2 - 194, Top = screenHeight * .1, Zoom = 1 };
        LoadMyStats();
        statsWindow = new Overlay(statsPanel, "Lala stats (overlay)", SaveEditor, () => T("Stats del personaje", "Character stats")) { Left = 20, Top = screenHeight * .1, Zoom = 1 };
        Stats.Load();
        alertWindow = new Overlay(trackAlerts, "Lala tracking alerts (overlay)", SaveEditor, () => T("Avisos de rastreo", "Tracking alerts")) { Left = screenWidth / 2 - 210, Top = screenHeight * .2, Zoom = 1 };
        Tracking.Load(); world.Tracking = Tracking.On;
        MeterLook.Load(); MakeTeamWindows(); World.MeterClearsOnZone = MeterLook.ClearOnZone; World.SaveFights = MeterLook.SaveFights; World.KeepPlayers = MeterLook.KeepPlayers; world.MeterOn = MeterLook.On; TestExtras(Environment.GetCommandLineArgs()); ApplyExtras(); if (MeterLook.On) Task.Run(CountSavedPulls);
        if (Array.IndexOf(a, "--icons-from") is >= 0 and var ic && ic + 1 < a.Length) IconStore.Origin = a[ic + 1]; // test: icons from a folder
        if (a.Contains("--track-sample")) // test pictures: some picks in memory only, nothing is saved
        {
            Tracking.On = true; Tracking.LastClass = 1; if (Array.IndexOf(a, "--search") is >= 0 and var sq && sq + 1 < a.Length) trackQuery = a[sq + 1]; editBar = Array.IndexOf(a, "--tab") is >= 0 and var tb && tb + 1 < a.Length ? int.Parse(a[tb + 1]) : 0; if (a.Contains("--adding")) editItem = 0;
            Tracking.Item B(int id, string n, string ic, int warn = 0, bool gain = false, bool loss = false) => new() { Kind = 'B', Id = id, Name = n, Icon = ic, WarnBefore = warn, OnGain = gain, OnLoss = loss };
            Tracking.Item S(int id, string n, string ic, int ch = 1, bool ready = false) => new() { Kind = 'S', Id = id, Name = n, Icon = ic, Charges = ch, OnReady = ready };
            var b1 = new Tracking.Bar { Name = "Barra 1", Size = 44 }; b1.Items.AddRange(new[] { S(1705, "Overdrive", "stormblade/skill/weapon_tdl-01_skill_101_1_924013895986459687.png", 5, true), S(1719, "Scythe Wheel", "stormblade/skill/weapon_tdl-01_kx04_7614798060604092699.png"), S(1715, "Moonstrike", "stormblade/skill/weapon_tdl-01_tg02_-857792875300157552.png", 1, true), B(2200641, "Chaos Breaker", "buff/taidao162_-4394392484815470849.png", 5, true) });
            var b2 = new Tracking.Bar { Name = "Buffs", Tracks = 1, Bars = true, Size = 30 }; b2.Items.AddRange(new[] { B(2200641, "Chaos Breaker", "buff/taidao162_-4394392484815470849.png", 5, true), B(2200231, "Thundercut Final Strike Mark", "buff/taidao150_-7716163340458354964.png", 0, false, true), B(510072, "Haste", "", 3) });
            var b3 = new Tracking.Bar { Name = "Party", Tracks = 3, Size = 34, Visible = false }; b3.Items.AddRange(new[] { B(2200641, "Chaos Breaker", "buff/taidao162_-4394392484815470849.png"), B(2200231, "Thundercut Final Strike Mark", "buff/taidao150_-7716163340458354964.png") });
            if (Array.IndexOf(a, "--example") is >= 0 and var ex && ex + 1 < a.Length) Sigils.FirstExample = int.Parse(a[ex + 1]);
            if (a.Contains("--sigils")) { var sg = B(Sigils.Id, Sigils.Name, Sigils.Icon); sg.Charges = 80; sg.ShowsUlt = a.Contains("--ult-time"); var su = B(Sigils.LastId, Sigils.LastName, Sigils.LastIcon); foreach (var q in new[] { b1, b2, b3 }) { q.Items.Insert(0, su); q.Items.Insert(0, sg); } b3.Only = "Lala"; b3.Visible = true; }
            if (a.Contains("--skyward")) { Tracking.LastClass = 4; var w = new Tracking.Bar { Name = "Skyward", Tracks = 1, Size = 44, Rings = a.Contains("--rings"), Round = !a.Contains("--square"), Ending = a.Contains("--rings") ? 2 : 0 }; w.Items.AddRange(Catalog.Wind.Select(x => B(x.Key, x.Value.Name, x.Value.Icon))); Tracking.Profiles[4] = new() { Presets = new() { new() { Name = "Preajuste 1", Spec = 108, Bars = new() { w } } } }; Tracking.LastSpec[4] = 108; }
            if (a.Contains("--formless")) { Tracking.LastClass = 3; if (a.Contains("--food-sample")) { MeterLook.Food = 2; MeterLook.FoodTells = true; } if (a.Contains("--stats-sets")) { Stats.Sets.Add(new() { Spec = 128, When = 1, Rows = Stats.Shown.Take(5).ToList() }); Stats.Sets.Add(new() { Spec = 102 }); var q = Stats.Sets[1].Rows; q.Add(new(11760, "#A3E635", "Red. CD")); q.Add(new(12530, "#C4B5FD")); } if (a.Contains("--stats-fit")) foreach (var q in Stats.Sets) q.Fit = true; var f = new Tracking.Bar { Name = "HomeBuff", Tracks = 1, Size = 44 }; f.Items.AddRange(Catalog.Clearer.Select(x => B(x.Key, x.Value.Name, x.Value.Icon))); if (a.Contains("--grid")) { f.Columns = 6; f.Inside = f.Keep = true; f.Ending = Array.IndexOf(a, "--ending") is >= 0 and var en ? int.Parse(a[en + 1]) : 0; if (f.Ending > 0) TrackPanel.Time = () => 6300; f.Back = "#1E3A5F"; f.Solid = 60; f.Items[1].WarnBefore = 2; f.Items[3].WarnBefore = 1; } if (a.Contains("--backed")) { f.Bars = true; f.Size = 28; f.Back = "#4C1D95"; f.Solid = 50; f.Items.RemoveRange(6, f.Items.Count - 6); } Tracking.Profiles[3] = new() { Presets = new() { new() { Name = "Preajuste 1", Spec = 128, Bars = new() { f } }, new() { Name = "Preajuste 2" } } }; Tracking.LastSpec[3] = 128; }
            Tracking.Profiles[1] = new() { Presets = new() { new() { Name = "Preajuste 1", Bars = new() { b1, b2, b3 } }, new() { Name = "Raid" } } };
        }
        if (Array.IndexOf(a, "--icons-in") is >= 0 and var ii && ii + 1 < a.Length) IconStore.Folder = a[ii + 1]; // test pictures: icons kept in another folder, and the list of them open
        if (Array.IndexOf(a, "--track-from") is >= 0 and var tf && tf + 1 < a.Length) { NoSaving = true; Tracking.Load(File.ReadAllLines(a[tf + 1])); shareDo = Array.IndexOf(a, "--share-do") is >= 0 and var sd && sd + 1 < a.Length ? a[sd + 1] : null; shareAccept = a.Contains("--accept"); shareUndo = a.Contains("--undo"); shareApart = a.Contains("--apart"); shareBare = a.Contains("--bare"); shareSkip = Array.IndexOf(a, "--skip") is >= 0 and var sk && sk + 1 < a.Length ? a[sk + 1] : null; shareWheel = Array.IndexOf(a, "--wheel") is >= 0 and var wh && wh + 1 < a.Length ? a[wh + 1] : null; } // test pictures
        if (Array.IndexOf(a, "--pick-icon") is >= 0 and var pi && pi + 1 < a.Length) { NoSaving = true; editItem = int.Parse(a[pi + 1]); iconFor = Tracking.ProfileOf(Tracking.LastClass).Now.Bars[editBar].Items[editItem]; if (Array.IndexOf(a, "--find-icon") is >= 0 and var fi && fi + 1 < a.Length) iconQuery = a[fi + 1]; if (Array.IndexOf(a, "--own-icon") is >= 0 and var oi && oi + 1 < a.Length) iconFor.Own = a[oi + 1]; if (a.Contains("--icon-chosen")) iconFor = null; }
        partyWindow = new Overlay(party, "Lala party (overlay)", SaveParty, () => T("Lista del grupo", "Party list")) { Left = 20, Top = screenHeight * .32, Zoom = 1 };
        LoadPositions(); LoadTimers(); LoadParty(); LoadEditor(); Mechanics.Load();
        try { world.People = File.ReadAllText(PeopleFile); } catch { }
        LoadTalents();
        try { savedFood = File.ReadAllText(FoodFile); world.FoodSaved = savedFood; } catch { }
        try { if (MeterLook.On) world.CastTimes = savedCasts = File.ReadAllText(CastsFile); } catch { }
        capture = new Capture(world);
        capture.Selected = savedNetwork;
        capture.Begin(a.Contains("--no-npcap"));
        if (a.Contains("--photo")) English = a.Contains("--english");
        Tracking.NameOwn(); // the language is known only now

        if (a.Contains("--dummy-compare")) dummyCompare = true; // test pictures of the dummy page
        if (Array.IndexOf(a, "--meter-tab") is >= 0 and var mt && mt + 1 < a.Length && int.TryParse(a[mt + 1], out int mn)) { meterTab = mn; previewRaid = a.Contains("--raid"); } // test pictures of the meter's settings
        if (Array.IndexOf(a, "--page") is >= 0 and var pg && pg + 1 < a.Length && int.TryParse(a[pg + 1], out int pn)) page = pn; // test pictures of each tab
        try { var c = File.ReadAllText(LookFile).Trim(); Styles.Parse(c); Styles.Chosen = c; } catch { }
        Styles.Apply(this);
        LoadSizes(); if (Array.IndexOf(a, "--window-size") is >= 0 and var wz && wz + 2 < a.Length) (windowW, windowH) = (double.Parse(a[wz + 1]), double.Parse(a[wz + 2])); if (Array.IndexOf(a, "--window-scale") is >= 0 and var ws && ws + 1 < a.Length) windowScale = double.Parse(a[ws + 1], System.Globalization.CultureInfo.InvariantCulture); // test
        ApplyPanelScale();
        var body = BuildBody();
        panel = new Window { Width = Math.Min(windowW, SystemParameters.WorkArea.Width), Height = Math.Min(windowH, SystemParameters.WorkArea.Height - 40), MinWidth = 700, MinHeight = 480, ResizeMode = ResizeMode.CanResize, Background = Hex("#111214"), FontFamily = new FontFamily("Segoe UI"), Content = body, WindowStartupLocation = WindowStartupLocation.CenterScreen, Title = AppTitle };
        panel.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/nappo-window.ico"));
        System.Windows.Shell.WindowChrome.SetWindowChrome(panel, new System.Windows.Shell.WindowChrome { CaptionHeight = 36, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
        MainWindow = panel; ApplyWindowScale();
        panel.SizeChanged += (_, _) => { if (panel.WindowState == WindowState.Normal) { windowW = panel.ActualWidth; windowH = panel.ActualHeight; } };
        if (a.Contains("--no-panels")) overlaysHidden = true; // test: nothing over the game
        if (a.Contains("--quiet")) { panel.ShowActivated = false; panel.WindowState = WindowState.Minimized; } // does not take the focus away from the game
        panel.SourceInitialized += (_, _) =>
        {
            var s = (HwndSource)PresentationSource.FromVisual(panel);
            DarkTitle(s.Handle); try { ChangeWindowMessageFilterEx(s.Handle, OpenAgain, 1, IntPtr.Zero); } catch { } // so that a second opening reaches it when it runs as administrator
            RegisterHotKey(s.Handle, 1, 6, 0x4D); RegisterHotKey(s.Handle, 2, 6, 0x48); // Ctrl+Shift+M: edit over the game; Ctrl+Shift+H: hide or show all panels
            s.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) => { if (m == OpenAgain) { FromTray(); ok = true; } if (m == 0x18 && w != IntPtr.Zero && inTray) Dispatcher.BeginInvoke(FromTray); // shown by another program (an older copy of this one) while in the tray: it would stay black
                if (m == 0x312) { if (w == (IntPtr)2) overlaysHidden = !overlaysHidden; else ToggleMove(); ok = true; } return IntPtr.Zero; });
        };
        panel.Closing += (_, e) => { if (!quitting) { e.Cancel = true; Dispatcher.BeginInvoke(AskClose); } };
        panel.Closed += (_, _) => { foreach (var step in new Action[] { () => { if (!a.Contains("--photo")) SaveSizes(); }, SaveMyStats, () => tray?.Dispose(), SavePeople, capture.Halt, () => { foreach (var w in Panels) w.Close(); } }) try { step(); } catch { } };
        SessionEnding += (_, _) => quitting = true; // Windows is turning off: no question
        int turns = 0; var turn = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        turn.Tick += (_, _) => { if (light && !moving && ++turns % 4 != 0) return; needle.Step(light && !moving ? .9 : .5); };
        arrow.IsVisibleChanged += (_, _) => { if (arrow.IsVisible) turn.Start(); else { turn.Stop(); needle.LetGo(); } };
        var clock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        int n = 0;
        // With nothing on screen it looks 10 times a second instead of 30, so it takes less from the game.
        clock.Tick += (_, _) => { bool idle = !moving && Panels.All(w => !w.IsVisible); if (idle && n % 3 != 0) { n++; return; } Pulse(n++); };
        clock.Start();
        Pulse(0);
        if (!a.Contains("--photo")) StartReports();
        // Checks for a new version on startup and every ten minutes (a file of a few letters).
        var updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        updateTimer.Tick += async (_, _) => { if (fresh != null || searching) return; var found = await Updater.Search(); if (fresh != null) return; fresh = found; if (fresh != null) { ShowUpdate(); if (!WasBlocked(fresh)) NotifyUpdate(); } };
        updateTimer.Start();
        // On opening, a new version installs itself right away (outside dungeons and raids): nobody has to notice the notice.
        panel.Loaded += async (_, _) =>
        {
            var found = await Updater.Search(); fresh ??= found; ShowUpdate();
            if (fresh != null && !World.IsDungeon(world.Scene) && !World.IsRaid(world.Scene) && !a.Contains("--no-auto-update") && !WasBlocked(fresh)) ApplyUpdate();
            else if (fresh != null && !WasBlocked(fresh)) NotifyUpdate();
        };
        if (a.Length > 1 && a[0] == "--photo") // test: picture of the window, taken off screen
        {
            panel.WindowStartupLocation = WindowStartupLocation.Manual; panel.Left = panel.Top = -9000; panel.ShowActivated = false; panel.ShowInTaskbar = false; if (Array.IndexOf(a, "--down") is >= 0 and var dn) { var go = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; go.Tick += (_, _) => { go.Stop(); void Down(DependencyObject o) { if (o is ScrollViewer sv && sv.ScrollableHeight > 0) sv.ScrollToVerticalOffset(double.Parse(a[dn + 1])); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Down(VisualTreeHelper.GetChild(o, i)); } Down(panel); }; go.Start(); }
            if (Array.IndexOf(a, "--test-moving") is >= 0 and var tm) { var go = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; go.Tick += (_, _) => { go.Stop(); TestMoving(a[tm + 1]); }; go.Start(); }
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Array.IndexOf(a, "--photo-after") is >= 0 and var pa && pa + 1 < a.Length ? int.Parse(a[pa + 1]) : 4) };
            t.Tick += (_, _) =>
            {
                var d = new DrawingVisual();
                using (var x = d.RenderOpen()) { var z = new Rect(0, 0, body.ActualWidth + 36, body.ActualHeight + 32); x.DrawRectangle(panel.Background, null, z); x.DrawRectangle(new VisualBrush(body), null, new Rect(18, 16, body.ActualWidth, body.ActualHeight)); }
                var b = new RenderTargetBitmap((int)(body.ActualWidth + 36) * 2, (int)(body.ActualHeight + 32) * 2, 192, 192, PixelFormats.Pbgra32); b.Render(d);
                var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
                using (var o = File.Create(a[1])) e.Save(o); if (Array.IndexOf(a, "--foe-photos") is >= 0 and var fp && fp + 1 < a.Length) FoePhotos(a[fp + 1]);
                Quit();
            };
            t.Start();
        }
        Run(panel);
    }

    /// <summary>The new version notice; inside the dungeon it waits so the fight is not interrupted.</summary>
    void ShowUpdate()
    {
        ShowSearch();
        if (updateText == null) return;
        ((UIElement)updateText.Parent).Visibility = fresh != null ? Visibility.Visible : Visibility.Collapsed;
        if (fresh == null) return;
        bool inside = World.IsDungeon(world.Scene) || World.IsRaid(world.Scene);
        updateText.Text = installing ? T("Actualizando...", "Updating...") : failure ?? (WasBlocked(fresh) ? BlockedText() : T("Hay una versión nueva", "A new version is available") + $" ({fresh.Version})" + (inside ? T(". Podrás instalarla al salir de la mazmorra.", ". You can install it after leaving the dungeon.") : ""));
        updateButton.IsEnabled = !installing && !inside; updateButton.Opacity = updateButton.IsEnabled ? 1 : .45;
    }

    Border titleUpdate; TextBlock titleUpdateText;
    TextBlock updateLink; bool searching; string searched; long searchedAt;
    /// <summary>Under the version, on every page: looks for a new one right now, and installs it when there is one.</summary>
    async void LookNow()
    {
        if (searching || installing) return;
        if (fresh != null) { if (!World.IsDungeon(world.Scene) && !World.IsRaid(world.Scene)) ApplyUpdate(); return; }
        searching = true; ShowSearch();
        var found = await Updater.Search(); searching = false; fresh ??= found; searchedAt = Environment.TickCount64;
        searched = fresh != null ? null : Updater.Unreachable ? T("No se pudo buscar. Prueba otra vez", "Could not check. Try again") : T("Ya tienes la última", "You have the latest");
        ShowUpdate();
    }
    void ShowSearch()
    {
        if (titleUpdate != null)
        {
            // At the top of the window, on every page: a new version is not something to look for.
            titleUpdate.Visibility = fresh != null || installing ? Visibility.Visible : Visibility.Collapsed;
            if (fresh != null)
            {
                bool wait = World.IsDungeon(world.Scene) || World.IsRaid(world.Scene);
                titleUpdateText.Text = installing ? T("Actualizando...", "Updating...") : failure != null ? T("Falló. Probar otra vez", "Failed. Try again") : wait ? T($"Versión {fresh.Version}: al salir de aquí", $"Version {fresh.Version}: after you leave") : T($"Actualizar a {fresh.Version}", $"Update to {fresh.Version}");
                titleUpdate.Opacity = wait || installing ? .6 : 1; titleUpdate.ToolTip = failure;
            }
        }
        if (updateLink == null) return;
        if (searched != null && Environment.TickCount64 - searchedAt > 8000) searched = null;
        bool inside = World.IsDungeon(world.Scene) || World.IsRaid(world.Scene);
        string s = installing ? T("Actualizando...", "Updating...") : searching ? T("Buscando...", "Checking...") : fresh != null ? inside ? T($"{fresh.Version}: al salir de aquí", $"{fresh.Version}: after you leave") : failure != null ? T("Falló. Probar otra vez", "Failed. Try again") : T($"Actualizar a {fresh.Version}", $"Update to {fresh.Version}") : searched ?? T("Buscar actualización", "Check for updates");
        if (updateLink.Text != s) { updateLink.Text = s; updateLink.Foreground = Hex(fresh != null ? "#5BE08A" : "#9A9EA6"); }
    }

    /// <summary>A new version while the app is open: a notice next to the clock (also when the window is hidden), and the button in the window.</summary>
    void NotifyUpdate()
    {
        if (fresh == null) return;
        try
        {
            bool made = tray == null;
            MakeTray();
            bool was = tray.Visible; tray.Visible = true;
            tray.BalloonTipClicked -= OpenForUpdate; tray.BalloonTipClicked += OpenForUpdate;
            tray.ShowBalloonTip(8000, AppTitle, T($"Hay una versión nueva ({fresh.Version}). Haz clic para actualizar.", $"A new version is available ({fresh.Version}). Click to update."), System.Windows.Forms.ToolTipIcon.Info);
            if (made || !was) { var hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) }; hide.Tick += (_, _) => { hide.Stop(); if (panel.IsVisible && tray != null) tray.Visible = false; }; hide.Start(); }
        }
        catch { } // a notice that cannot be shown: the button in the window is still there
    }
    void OpenForUpdate(object _, EventArgs __) => Dispatcher.Invoke(() => { FromTray(); ApplyUpdate(); });

    /// <summary>The version Windows did not let open here: it is not installed again by itself, only with the button.</summary>
    static readonly string BlockedFile = Path.Combine(SettingsFolder, "bloqueada.txt");
    static bool WasBlocked(Updater.Release n) { try { return File.ReadAllText(BlockedFile).Trim() == n.Version.ToString(); } catch { return false; } }
    static string BlockedText() => T("Windows no dejó abrir la versión nueva. Lala volvió sola a la que tenías, y puedes seguir usándola. Si quieres, prueba otra vez en unos días.", "Windows did not let the new version open. Lala went back to the one you had, and you can keep using it. If you want, try again in a few days.");
    async void ApplyUpdate()
    {
        if (installing || fresh == null) return;
        installing = true; failure = null; ShowUpdate();
        try { await Updater.InstallAndOpen(fresh, AppContext.BaseDirectory, startArgs); Quit(); }
        catch (Updater.DidNotOpen x)
        {
            try { File.WriteAllText(BlockedFile, fresh.Version.ToString()); File.AppendAllText(Path.Combine(SettingsFolder, "errores.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} v{Updater.Current} update {fresh.Version}\n{x}\n\n"); } catch { }
            installing = false; failure = BlockedText(); ShowUpdate();
        }
        catch (Exception x) { try { File.AppendAllText(Path.Combine(SettingsFolder, "errores.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} v{Updater.Current} update\n{x}\n\n"); } catch { } installing = false; failure = x is UnauthorizedAccessException ? T("Windows no deja cambiar los archivos en esta carpeta. Cierra la app, muévela a otra carpeta (por ejemplo, Documentos) y ábrela de nuevo.", "Windows does not allow changing the files in this folder. Close the app, move it to another folder (for example, Documents) and open it again.") : T("No se pudo actualizar. La versión que tienes sigue funcionando; prueba más tarde.", "The update failed. Your current version still works; try again later."); ShowUpdate(); }
    }

    /// <summary>Everything in the window; it is rebuilt when the language changes.</summary>
    Grid BuildBody()
    {
        status = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Hex("#E8ECF3"), TextWrapping = TextWrapping.Wrap };
        detail = new TextBlock { FontSize = 13, Foreground = Hex("#9A9EA6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) };
        npcapButton = MakeButton(T("Descargar Npcap", "Download Npcap"), (_, _) => Process.Start(new ProcessStartInfo("https://npcap.com/#download") { UseShellExecute = true }));
        noNpcapButton = MakeButton(T("Usar sin Npcap", "Use without Npcap"), (_, _) => RestartAsAdmin());
        var npcap = new WrapPanel();
        foreach (var b in new[] { npcapButton, noNpcapButton }) npcap.Children.Add(b);
        var networkLabel = new TextBlock { Text = T("Red del juego", "Game network"), FontSize = 12, Foreground = Hex("#9A9EA6"), Margin = new Thickness(0, 4, 0, 4) };
        networkBox = new ComboBox { FontSize = 13, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 8) };
        System.Windows.Automation.AutomationProperties.SetName(networkBox, T("Red del juego", "Game network"));
        ListNetworks();
        networkBox.DropDownOpened += (_, _) => ListNetworks();
        networkBox.SelectionChanged += (_, _) => { if (!listing && networkBox.SelectedItem is Network r && r.Id != capture.Selected) { capture.Selected = r.Id; SavePositions(); } };
        var help = new TextBlock { FontSize = 12, Foreground = Hex("#9A9EA6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), Text = T("Para acomodar los paneles sobre el juego: presiona el botón o Ctrl+Shift+M. Cada panel muestra un marco verde con su nombre: arrástralo y cambia su tamaño con la rueda del mouse. Al terminar, presiona otra vez. El juego debe estar en ventana sin bordes.", "To place the panels over the game: press the button or Ctrl+Shift+M. Each panel shows a green frame with its name: drag it and resize it with the mouse wheel. When done, press again. The game must run in borderless window mode.") };
        var languageLabel = new TextBlock { Text = "Idioma / Language", FontSize = 12, Foreground = Hex("#9A9EA6"), Margin = new Thickness(0, 4, 0, 4) };
        var languageBox = new ComboBox { FontSize = 13, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 8), ItemsSource = new[] { "Español", "English" }, SelectedIndex = English ? 1 : 0 };
        System.Windows.Automation.AutomationProperties.SetName(languageBox, "Idioma / Language");
        languageBox.SelectionChanged += (_, _) => { bool en = languageBox.SelectedIndex == 1; if (en == English) return; English = en; Tracking.NameOwn(); Tracking.Save(); SaveTimers(); Dispatcher.BeginInvoke(() => { panel.Content = BuildBody(); ApplyWindowScale(); panel.Title = AppTitle; Pulse(0); }); };
        updateText = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex("#5BE08A"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        updateButton = MakeButton(T("Actualizar", "Update"), (_, _) => ApplyUpdate()); updateButton.HorizontalAlignment = HorizontalAlignment.Left;
        var updateBox = new StackPanel { Margin = new Thickness(0, 0, 0, 8) }; updateBox.Children.Add(updateText); updateBox.Children.Add(updateButton);
        ShowUpdate();
        var home = new StackPanel { MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (UIElement e in new UIElement[] { updateBox, status, detail, npcap, networkLabel, networkBox, languageLabel, languageBox }) home.Children.Add(e);
        var sizes = new StackPanel { MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left };
        sizes.Children.Add(Heading(T("Tamaño de los avisos", "Alert size")));
        sizes.Children.Add(new TextBlock { Text = T("Mientras estás en esta página, los avisos de ejemplo se ven sobre el juego para ajustarlos a ojo.", "While you are on this page, sample alerts show over the game so you can adjust them by eye."), FontSize = 12.5, Foreground = Hex("#9A9EA6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
        optionsPanel = BuildOptions(); var options = (UIElement)optionsPanel.Content; optionsPanel.Content = null; sizes.Children.Add(options);
        var pages = new (string Name, string Glyph, UIElement Page)[]
        {
            (T("Inicio", "Home"), "\uE80F", home),
            (T("Editor de paneles", "Panel editor"), "\uE7F4", BuildEditor()),
            (T("Jefes y mecánicas", "Bosses and mechanics"), "\uE7FC", BuildMechanics()),
            (T("Stats del personaje", "Character stats"), "\uE9D2", BuildStats()),
            (T("Buffs y enfriamientos", "Buffs and cooldowns"), "\uE916", BuildTracking()),
            (T("Medidor de daño", "Damage meter"), "\uE9D9", BuildMeter()),
            (T("Comida y serums", "Food and serums"), "\uEC32", BuildFood()),
            (T("Módulos", "Modules"), "\uE950", BuildModules()),
            (T("Tamaño de avisos", "Alert size"), "\uE8D3", sizes),
            (T("Apariencia", "Appearance"), "\uE790", BuildLook()),
            (T("Muñeco de entrenamiento", "Training dummy"), "\uE7C1", BuildDummy()),
            (T("Historial de combates", "Fight history"), "\uE81C", BuildHistory()),
            (T("Informes enviados", "Reports sent"), "\uE724", BuildReports()),
        };
        var nav = new StackPanel { Margin = new Thickness(12, 16, 12, 16) };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 18) };
        brand.Children.Add(new Image { Source = panel?.Icon ?? BitmapFrame.Create(new Uri("pack://application:,,,/nappo-window.ico")), Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) });
        brand.Children.Add(new TextBlock { Text = "Lala Overlay", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Hex("#E8ECF3"), VerticalAlignment = VerticalAlignment.Center });
        nav.Children.Add(brand);
        nav.Children.Add(new TextBlock { Text = T("CONFIGURACIÓN", "SETTINGS"), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex("#6A6E77"), Margin = new Thickness(10, 0, 0, 8) });
        var holder = new ContentControl { Margin = new Thickness(24, 14, 24, 20) };
        // Away from the edge: there Windows takes the mouse to change the size of the window, and the bar could not be grabbed.
        var scroller = new ScrollViewer { Margin = new Thickness(0, 0, 7, 0), Content = holder, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; scroller.Resources[SystemColors.ControlBrushKey] = Brushes.Transparent; // the corner between both bars
        behind = scroller; veil = new Grid { Background = MeterDetail.Hex("#0B0C0E", .8), Visibility = Visibility.Collapsed, Focusable = true, FocusVisualStyle = null }; veil.MouseLeftButtonUp += (_, _) => veilClose?.Invoke(); veil.KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; veilClose?.Invoke(); } };
        var layers = new Grid(); layers.Children.Add(scroller); layers.Children.Add(veil);
        var tabs = new List<Border>();
        void Open(int i)
        {
            page = i; holder.Content = pages[i].Page; scroller.ScrollToTop();
            for (int k = 0; k < tabs.Count; k++) { tabs[k].Background = k == i ? Hex(Styles.AccentDark) : Brushes.Transparent; tabs[k].BorderBrush = k == i ? Hex(Styles.Accent) : Brushes.Transparent; }
            editorShown?.Invoke(i == 1); statsShown?.Invoke(i == 3); trackShown?.Invoke(i == 4); meterShown?.Invoke(i == MeterPage); foodShown?.Invoke(i == FoodPage); modulesShown?.Invoke(i == ModulesPage); dummyShown?.Invoke(i == DummyPage); historyShown?.Invoke(i == HistoryPage); reportsShown?.Invoke(i == ReportsPage);
        }
        for (int i = 0; i < pages.Length; i++)
        {
            int k = i;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = pages[i].Glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 15, Foreground = Hex("#9A9EA6"), Width = 26, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = pages[i].Name, FontSize = 13.5, Foreground = Hex("#E8ECF3"), VerticalAlignment = VerticalAlignment.Center });
            var tab = new Border { Child = row, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 4), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            tab.MouseLeftButtonUp += (_, _) => Open(k);
            tab.MouseEnter += (_, _) => { if (page != k) tab.Background = Hex("#1C1D21"); };
            tab.MouseLeave += (_, _) => { if (page != k) tab.Background = Brushes.Transparent; };
            System.Windows.Automation.AutomationProperties.SetName(tab, pages[i].Name);
            tabs.Add(tab); nav.Children.Add(tab);
        }
        openPage = Open;
        // Our own title bar, like the rest of the window: the game state, minimize and close.
        titleDot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Hex("#6A6E77"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        titleState = new TextBlock { FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center };
        var pill = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center }; pill.Children.Add(titleDot); pill.Children.Add(titleState);
        Border Chrome(string glyph, bool danger, Action click)
        {
            var b = new Border { Width = 46, Height = 36, Background = Brushes.Transparent, Cursor = Cursors.Arrow, Child = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex("#D0D3D8"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            b.MouseEnter += (_, _) => b.Background = Hex(danger ? "#C42B1C" : "#2A2C31"); b.MouseLeave += (_, _) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonUp += (_, _) => click(); return b;
        }
        var chrome = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        titleUpdateText = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Hex("#0E2A1B"), VerticalAlignment = VerticalAlignment.Center };
        var newer = new StackPanel { Orientation = Orientation.Horizontal }; newer.Children.Add(new TextBlock { Text = "\uE896", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Foreground = Hex("#0E2A1B"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) }); newer.Children.Add(titleUpdateText);
        titleUpdate = new Border { Child = newer, Background = Hex("#5BE08A"), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 3, 11, 4), Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Visibility = Visibility.Collapsed };
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(titleUpdate, true); titleUpdate.MouseLeftButtonUp += (_, _) => LookNow();
        chrome.Children.Add(titleUpdate);
        chrome.Children.Add(pill);
        chrome.Children.Add(Chrome("\uE921", false, () => panel.WindowState = WindowState.Minimized));
        chrome.Children.Add(Chrome("\uE8BB", true, AskClose));
        var topBar = new Border { Height = 36, BorderBrush = Hex("#1F2024"), BorderThickness = new Thickness(0, 0, 0, 1), Child = chrome };
        ShowGameState();
        nav.Children.Add(new TextBlock { Text = "v" + Updater.Current.ToString(3), FontSize = 11, Foreground = Hex("#575B63"), Margin = new Thickness(10, 30, 0, 0) });
        updateLink = new TextBlock { FontSize = 12, TextDecorations = TextDecorations.Underline, Cursor = Cursors.Hand, Margin = new Thickness(10, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left }; updateLink.MouseLeftButtonUp += (_, _) => LookNow(); nav.Children.Add(updateLink); ShowSearch();
        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition());
        Grid.SetColumn(topBar, 1); root.Children.Add(topBar); Grid.SetRow(layers, 1); if (!Environment.GetCommandLineArgs().Contains("--photo")) AskOnOpening(root);
        var side = new Border { Background = Hex("#0B0C0E"), BorderBrush = Hex("#1F2024"), BorderThickness = new Thickness(0, 0, 1, 0), Child = nav, MinWidth = 200 };
        Grid.SetRowSpan(side, 2); root.Children.Add(side); Grid.SetColumn(layers, 1); root.Children.Add(layers);
        Open(Math.Clamp(page, 0, pages.Length - 1));
        return root;
    }

    /// <summary>The accent color, picked from a row of circles; the rainbow one opens a slider for any color.</summary>
    UIElement BuildLook()
    {
        var all = new StackPanel { MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };
        all.Children.Add(Heading(T("Apariencia", "Appearance")));
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 24, 0) };
        words.Children.Add(new TextBlock { Text = T("Color de acento", "Accent color"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        words.Children.Add(new TextBlock { Text = T("El color de los botones, lo resaltado y el marco de los paneles al moverlos.", "The color of buttons, highlights and the panel frames while moving them."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var custom = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 14, 0, 0) };
        void Pick(string c)
        {
            if (c.Equals(Styles.Chosen, StringComparison.OrdinalIgnoreCase)) return;
            Styles.Chosen = c; Styles.Apply(this); foreach (var w in Panels) w.Recolor();
            try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(LookFile, c); } catch { }
            Dispatcher.BeginInvoke(() => { panel.Content = BuildBody(); ApplyWindowScale(); Pulse(0); });
        }
        bool isCustom = !Styles.Colors.Any(c => c.Equals(Styles.Chosen, StringComparison.OrdinalIgnoreCase));
        foreach (var c in Styles.Colors.Append("*"))
        {
            bool rainbow = c == "*", here = rainbow ? isCustom : c.Equals(Styles.Chosen, StringComparison.OrdinalIgnoreCase);
            Brush fill = rainbow ? new LinearGradientBrush(new GradientStopCollection { new(Styles.Parse("#EE6B6B"), 0), new(Styles.Parse("#F2C230"), .25), new(Styles.Parse("#3CCB94"), .5), new(Styles.Parse("#4A9BE8"), .75), new(Styles.Parse("#EE7DBA"), 1) }, 45) : Hex(c);
            var dot = new System.Windows.Shapes.Ellipse { Width = 22, Height = 22, Fill = fill };
            var ring = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(2), BorderBrush = here ? Hex("#E8ECF3") : Brushes.Transparent, Margin = new Thickness(2, 0, 2, 0), Child = dot, Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = rainbow ? T("Otro color", "Another color") : null };
            ring.MouseEnter += (_, _) => { if (ring.BorderBrush == Brushes.Transparent) ring.BorderBrush = Hex("#4A4D54"); };
            ring.MouseLeave += (_, _) => { if (!here) ring.BorderBrush = Brushes.Transparent; };
            ring.MouseLeftButtonUp += (_, _) => { if (rainbow) custom.Visibility = custom.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; else Pick(c); };
            dots.Children.Add(ring);
        }
        // Any color: a rainbow slider and a preview.
        var hue = new Slider { Minimum = 0, Maximum = 359, Width = 300, HorizontalAlignment = HorizontalAlignment.Left, IsMoveToPointEnabled = true };
        hue.Template = null;
        var strip = new Border { Width = 300, Height = 12, CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left, Cursor = Cursors.Hand,
            Background = new LinearGradientBrush(new GradientStopCollection(Enumerable.Range(0, 7).Select(i => new GradientStop(Styles.Parse(Styles.FromHue(Math.Min(359, i * 60))), i / 6.0))), 0) };
        var swatch = new Border { Width = 40, Height = 24, CornerRadius = new CornerRadius(6), Background = Hex(Styles.Chosen), Margin = new Thickness(14, 0, 0, 0) };
        string draft = Styles.Chosen; bool down = false;
        void At(Point q) { draft = Styles.FromHue(Math.Clamp(q.X / strip.Width, 0, 1) * 359); swatch.Background = Hex(draft); }
        strip.MouseLeftButtonDown += (_, e) => { down = true; strip.CaptureMouse(); At(e.GetPosition(strip)); };
        strip.MouseMove += (_, e) => { if (down) At(e.GetPosition(strip)); };
        strip.MouseLeftButtonUp += (_, _) => { down = false; strip.ReleaseMouseCapture(); Pick(draft); };
        var line = new StackPanel { Orientation = Orientation.Horizontal }; line.Children.Add(strip); line.Children.Add(swatch);
        custom.Children.Add(new TextBlock { Text = T("Toca la barra para elegir cualquier color", "Click the bar to pick any color"), FontSize = 12, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 8) });
        custom.Children.Add(line);
        if (isCustom) custom.Visibility = Visibility.Visible;
        Grid.SetColumn(dots, 1); row.Children.Add(words); row.Children.Add(dots);
        var inner = new StackPanel(); inner.Children.Add(row); inner.Children.Add(custom);
        all.Children.Add(new Border { Child = inner, Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 14, 18, 14) });
        all.Children.Add(SizeCard());
        return all;
    }

    Action<bool> statsShown;
    // Each character's last stats, so the panel has them right away next time.
    static readonly string MyStatsFile = Path.Combine(SettingsFolder, "mis-stats.txt");
    Dictionary<long, Dictionary<int, long>> knownStats = new(); int statsSaved;
    void LoadMyStats()
    {
        try
        {
            foreach (var l in File.ReadAllLines(MyStatsFile))
            {
                var p = l.Split(' '); if (p.Length < 2 || !long.TryParse(p[0], out long u)) continue;
                var d = new Dictionary<int, long>();
                foreach (var x in p.Skip(1)) { var q = x.Split('='); if (q.Length == 2 && int.TryParse(q[0], out int i) && long.TryParse(q[1], out long v) && Stats.IsStat(i)) d[i] = v; }
                if (d.Count > 0) knownStats[u] = d;
            }
        }
        catch { }
        world.Remember(knownStats.ToDictionary(k => k.Key, k => new Dictionary<int, long>(k.Value)));
    }
    void SaveMyStats()
    {
        var (v, ver) = world.MyStats; long me = world.Me;
        if (ver == statsSaved || me == 0 || v.Count == 0) return;
        statsSaved = ver; knownStats.Remove(me); knownStats[me] = v;
        while (knownStats.Count > 20) knownStats.Remove(knownStats.Keys.First());
        try { Directory.CreateDirectory(SettingsFolder); File.WriteAllLines(MyStatsFile, knownStats.Select(k => k.Key + " " + string.Join(" ", k.Value.Select(x => $"{x.Key}={x.Value}")))); } catch { }
    }
    /// <summary>
    /// The stats page: the rows of the stats panel, which can be dragged by the handle or moved with the arrows,
    /// recolored and hidden, and the other stats of the game to add. A live picture of the panel sits on the right.
    /// </summary>
    /// <summary>For which spec is the list open: the general one, those of a spec, a new one, and when it shows.</summary>
    bool statsFight;
    UIElement StatsFor(Action open)
    {
        var all = new StackPanel(); var chips = new WrapPanel(); var used = Stats.For(PlayingSpec);
        UIElement Name(Talents.Spec s, bool strong)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal };
            if (s != null) { var em = Emblem(s.Class, new SolidColorBrush(ClassColor(s.Class)), 15); em.Margin = new Thickness(0, 0, 6, 0); r.Children.Add(em); }
            r.Children.Add(new TextBlock { Text = s == null ? "General" : Talents.GameName(s), FontSize = 12, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center });
            return r;
        }
        foreach (var x in Stats.Sets)
        {
            bool here = x == Stats.Edited; var spec = Talents.Of(x.Spec); if (x.Spec != 0 && spec == null) continue;
            var r = (StackPanel)Name(spec, here);
            if (x == used) r.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Hex("#6EE7A0"), Margin = new Thickness(7, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = T("La que se usa ahora en el juego", "The one used now in the game") });
            if (here && x.Spec != 0) { var del = SmallIcon("\uE74D", T("Quitar esta lista: esa spec usará la general", "Remove this list: that spec will use the general one"), () => { Stats.Remove(x); open(); }, true); del.Width = del.Height = 20; del.Margin = new Thickness(5, 0, -4, 0); r.Children.Add(del); }
            var chip = new Border { Child = r, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 6), MinHeight = 30, CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, BorderThickness = new Thickness(1), Background = Hex(here ? Styles.AccentDark : "#1C1D21"), BorderBrush = Hex(here ? Styles.Accent : Styles.Line) };
            if (!here) chip.MouseLeftButtonUp += (_, _) => { Stats.Edited = x; open(); };
            chips.Children.Add(chip);
        }
        var add = new Border { Padding = new Thickness(8, 6, 10, 4), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = new TextBlock { Text = T("+ Para otra spec", "+ For another spec"), FontSize = 12, Foreground = Hex(Styles.Soft) }, ToolTip = T("Empieza como copia de la que está abierta", "Starts as a copy of the one open") };
        var pop = new System.Windows.Controls.Primitives.Popup { PlacementTarget = add, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 4 };
        var pick = new WrapPanel { Width = 380 };
        foreach (var s in Talents.Specs.Where(s => Stats.Sets.All(x => x.Spec != s.Id)).OrderBy(s => s.Class == PlayingClass ? 0 : 1).ThenBy(s => s.Class))
        {
            var o = new Border { Child = Name(s, false), Padding = new Thickness(8, 4, 10, 4), Margin = new Thickness(3), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, BorderThickness = new Thickness(1), Background = Hex("#24262B"), BorderBrush = Hex(Styles.Line) };
            o.MouseEnter += (_, _) => o.BorderBrush = Hex(Styles.Accent); o.MouseLeave += (_, _) => o.BorderBrush = Hex(Styles.Line);
            o.MouseLeftButtonUp += (_, _) => { pop.IsOpen = false; Stats.Add(s.Id); open(); };
            pick.Children.Add(o);
        }
        pop.Child = new Border { Child = pick, Background = Hex("#1C1D21"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(6) };
        add.MouseLeftButtonUp += (_, _) => pop.IsOpen = true;
        if (pick.Children.Count > 0) chips.Children.Add(add);
        all.Children.Add(chips); all.Children.Add(pop);
        all.Children.Add(new TextBlock { Text = Stats.Edited.Spec == 0 ? T("Se usa con las specs que no tengan su propia lista.", "Used with the specs that have no list of their own.") : T($"Se carga sola cuando juegas {Talents.GameName(Talents.Of(Stats.Edited.Spec))}.", $"Loads by itself when you play {Talents.GameName(Talents.Of(Stats.Edited.Spec))}."), FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 0, 0, 10) });
        var when = new StackPanel { Orientation = Orientation.Horizontal };
        when.Children.Add(new TextBlock { Text = T("Mostrar", "Show"), FontSize = 12.5, Foreground = Hex(Styles.Ink), Width = 66, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) });
        when.Children.Add(Segmented(new[] { T("En peleas", "In fights"), T("Peleas y enfriamientos", "Fights and cooldowns"), T("Siempre", "Always") }, Stats.Edited.When switch { 1 => 0, 2 => 1, _ => 2 }, i => { Stats.Edited.When = i switch { 0 => 1, 1 => 2, _ => 0 }; Stats.Save(); open(); }));
        when.ToolTip = T("Los enfriamientos son los de las skills de tus barras", "Cooldowns are those of the skills on your bars");
        all.Children.Add(when);
        return all;
    }

    UIElement BuildStats()
    {
        var all = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(560) });
        all.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel();
        left.Children.Add(Heading(T("Stats del personaje", "Character stats")));
        left.Children.Add(new TextBlock { Text = T("Arrastra desde ⠿ o usa las flechas para ordenar. Toca el color para cambiarlo. Se ven al estar en el juego; actívalos en el Editor de paneles.", "Drag from ⠿ or use the arrows to sort. Click the color to change it. They show while in the game; turn them on in the Panel editor."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -4, 0, 12) });

        var whose = new StackPanel { Margin = new Thickness(0, 0, 0, 14) }; left.Children.Add(whose);
        var list = new StackPanel();
        var shownCard = new Border { Child = list, Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(6) };
        var shownTitle = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), Margin = new Thickness(2, 0, 0, 8) };
        left.Children.Add(shownTitle); left.Children.Add(shownCard);

        var hiddenWrap = new WrapPanel();
        left.Children.Add(new TextBlock { Text = T("Agregar stats", "Add stats"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), Margin = new Thickness(2, 18, 0, 8) });
        left.Children.Add(new Border { Child = hiddenWrap, Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 10, 4, 4) });

        // Right: the live panel, the text size and a reset.
        var right = new StackPanel { Margin = new Thickness(24, 0, 0, 0), Width = 300 };
        right.Children.Add(new TextBlock { Text = T("Así se ve", "How it looks"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), Margin = new Thickness(2, 34, 0, 8) });
        var look = new StatsPanel { OfEdited = true };
        var lookBox = new Border { Child = new Viewbox { Child = look, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 276 }, Background = new LinearGradientBrush(Styles.Parse("#2A3340"), Styles.Parse("#1B1F26"), 90), CornerRadius = new CornerRadius(10), Padding = new Thickness(12), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1) };
        right.Children.Add(lookBox);
        var sizeRow = new Grid { Margin = new Thickness(2, 16, 0, 0) };
        sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); sizeRow.ColumnDefinitions.Add(new ColumnDefinition()); sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        var sizeText = new TextBlock { FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        var size = new Slider { Minimum = 10, Maximum = 22, Value = Stats.TextSize, IsSnapToTickEnabled = true, TickFrequency = 1, Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var sizeName = new TextBlock { Text = T("Tamaño de letra", "Text size"), FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(size, 1); Grid.SetColumn(sizeText, 2); sizeRow.Children.Add(sizeName); sizeRow.Children.Add(size); sizeRow.Children.Add(sizeText);
        right.Children.Add(sizeRow);
        var fitRow = new Grid { Margin = new Thickness(2, 14, 0, 0) }; fitRow.ColumnDefinitions.Add(new ColumnDefinition()); fitRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var fitText = new StackPanel(); fitText.Children.Add(new TextBlock { Text = T("Ancho ajustado", "Fitted width"), FontSize = 12.5, Foreground = Hex(Styles.Ink) });
        fitText.Children.Add(new TextBlock { Text = T("Los números quedan cerca de los nombres.", "The numbers stay close to the names."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 12, 0) });
        var fit = new Border { VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(fit, 1); fitRow.Children.Add(fitText); fitRow.Children.Add(fit); right.Children.Add(fitRow);
        var reset = new Border { Background = Hex("#1C1D21"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(2, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Cursor = Cursors.Hand, Child = new TextBlock { Text = T("Volver a los de siempre", "Back to the defaults"), FontSize = 12.5, Foreground = Hex(Styles.Ink) } };
        reset.MouseEnter += (_, _) => reset.Background = Hex("#24262B"); reset.MouseLeave += (_, _) => reset.Background = Hex("#1C1D21");
        right.Children.Add(reset);
        Grid.SetColumn(right, 1); all.Children.Add(left); all.Children.Add(right);

        int drawn = 0;
        IReadOnlyDictionary<int, long> Values() { var v = world.MyStats.Values; return v.Count > 0 ? v : StatsPanel.SampleValues; }
        void Changed(bool save = true)
        {
            if (save) Stats.Save();
            previews.Remove((5, false)); previews.Remove((5, true));
            look.Sample = world.StatsVersion == 0; look.Set(Values(), ++drawn);
            shownTitle.Text = T($"En el panel · {Stats.Shown.Count}", $"On the panel · {Stats.Shown.Count}");
        }

        const double RowHeight = 42;
        Stats.Edited = Stats.For(PlayingSpec); size.Value = Stats.TextSize;
        void ShowFit() => fit.Child = Switch(Stats.Edited.Fit, x => { Stats.Edited.Fit = x; Changed(); ShowFit(); });
        ShowFit();
        void Open() { size.Value = Stats.TextSize; ShowFit(); Fill(); Changed(false); ShowValues(); }
        var labels = new Dictionary<int, TextBlock>();
        Border dragged = null; double grabY = 0; int from = -1;
        void Fill()
        {
            list.Children.Clear(); labels.Clear(); hiddenWrap.Children.Clear();
            whose.Children.Clear(); whose.Children.Add(StatsFor(Open));
            if (Stats.Shown.Count == 0) list.Children.Add(new TextBlock { Text = T("No hay ninguno. Agrega stats desde abajo.", "None yet. Add stats from below."), FontSize = 12.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(10) });
            for (int i = 0; i < Stats.Shown.Count; i++) list.Children.Add(MakeRow(Stats.Shown[i]));
            foreach (var s in Stats.All.Where(s => Stats.Shown.All(r => r.Id != s.Id)))
            {
                var chip = new Border { Background = Hex("#1C1D21"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 4, 12, 4), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, ToolTip = T("Agregar al panel", "Add to the panel") };
                var cp = new StackPanel { Orientation = Orientation.Horizontal };
                cp.Children.Add(new TextBlock { Text = "+", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Hex(Styles.Accent), Margin = new Thickness(0, -1, 6, 0) });
                cp.Children.Add(new TextBlock { Text = s.Name, FontSize = 12, Foreground = Hex(Styles.Ink) });
                chip.Child = cp;
                chip.MouseEnter += (_, _) => chip.BorderBrush = Hex(Styles.Accent); chip.MouseLeave += (_, _) => chip.BorderBrush = Hex(Styles.Line);
                chip.MouseLeftButtonUp += (_, _) => { Stats.Shown.Add(new(s.Id, s.Color)); Fill(); Changed(); };
                hiddenWrap.Children.Add(chip);
            }
            if (hiddenWrap.Children.Count == 0) hiddenWrap.Children.Add(new TextBlock { Text = T("Ya están todos en el panel.", "They are all on the panel."), FontSize = 12, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 0, 0, 6) });
        }
        void Move(int a, int b) { if (b < 0 || b >= Stats.Shown.Count || a == b) return; var r = Stats.Shown[a]; Stats.Shown.RemoveAt(a); Stats.Shown.Insert(b, r); Fill(); Changed(); }

        Border Icon(string glyph, string tip, Action click, bool danger = false)
        {
            var b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = tip, Child = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            b.MouseEnter += (_, _) => { b.Background = Hex(danger ? "#3A1E22" : "#2A2C31"); ((TextBlock)b.Child).Foreground = Hex(danger ? "#EE6B6B" : Styles.Ink); };
            b.MouseLeave += (_, _) => { b.Background = Brushes.Transparent; ((TextBlock)b.Child).Foreground = Hex(Styles.Soft); };
            b.MouseLeftButtonUp += (_, e) => { click(); e.Handled = true; };
            return b;
        }

        Border MakeRow(Stats.Row r)
        {
            var s = Stats.Of(r.Id);
            var g = new Grid { Height = RowHeight - 4 };
            foreach (var w in new[] { 26.0, 34, -1, 96, 30, 30, 30 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            var row = new Border { Child = g, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 0, 4), Background = Hex("#1C1D21"), BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1) };
            row.MouseEnter += (_, _) => { if (dragged == null) row.BorderBrush = Hex(Styles.Line); }; row.MouseLeave += (_, _) => { if (dragged != row) row.BorderBrush = Brushes.Transparent; };

            // The handle: press and drag up or down; the rows trade places as it passes them.
            var grip = new TextBlock { Text = "⠿", FontSize = 16, Foreground = Hex("#6A6E77"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.SizeNS, Background = Brushes.Transparent, Padding = new Thickness(6, 4, 6, 4), ToolTip = T("Arrastrar para ordenar", "Drag to sort") };
            grip.MouseLeftButtonDown += (_, e) =>
            {
                dragged = row; from = list.Children.IndexOf(row); grabY = e.GetPosition(list).Y - from * RowHeight;
                row.BorderBrush = Hex(Styles.Accent); row.Background = Hex("#24262B"); Panel.SetZIndex(row, 10);
                grip.CaptureMouse(); e.Handled = true;
            };
            grip.MouseMove += (_, e) =>
            {
                if (dragged != row) return;
                double y = e.GetPosition(list).Y - grabY;
                int at = Math.Max(0, Math.Min((int)Math.Round(y / RowHeight), Stats.Shown.Count - 1)), now = list.Children.IndexOf(row);
                if (at != now) { list.Children.RemoveAt(now); list.Children.Insert(at, row); var x = Stats.Shown[now]; Stats.Shown.RemoveAt(now); Stats.Shown.Insert(at, x); Changed(false); }
                row.RenderTransform = new TranslateTransform(0, Math.Clamp(y - at * RowHeight, -RowHeight / 2, RowHeight / 2));
            };
            grip.MouseLeftButtonUp += (_, _) =>
            {
                if (dragged != row) return;
                grip.ReleaseMouseCapture(); dragged = null; row.RenderTransform = null; row.Background = Hex("#1C1D21"); row.BorderBrush = Brushes.Transparent; Panel.SetZIndex(row, 0);
                if (list.Children.IndexOf(row) != from) Changed();
            };
            g.Children.Add(grip);

            // The color: a swatch that opens the palette, and the code next to it.
            var swatch = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(5), Background = Hex(r.Color), BorderBrush = Hex("#3A3D44"), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, ToolTip = T("Cambiar color", "Change color") };
            Grid.SetColumn(swatch, 1); g.Children.Add(swatch);
            var name = new TextBlock { Text = r.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(r.Color), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(6, 0, 2, 0) };
            var value = new TextBlock { FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            labels[r.Id] = value;
            var nameLine = new DockPanel(); DockPanel.SetDock(value, Dock.Right); nameLine.Children.Add(value);
            // The name: its pencil (or the name itself) opens a box to give it another one, only in this list.
            var usual = new TextBlock { Text = r.Own != null ? s.Name : "", FontSize = 11, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(4, 1, 6, 0) };
            var named = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = T("Cambiar el nombre solo en esta lista", "Change the name only in this list") };
            named.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); named.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); named.ColumnDefinitions.Add(new ColumnDefinition());
            var pencil = new TextBlock { Text = "\uE70F", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 5, 0) };
            Grid.SetColumn(pencil, 1); Grid.SetColumn(usual, 2); named.Children.Add(name); named.Children.Add(pencil); named.Children.Add(usual); nameLine.Children.Add(named);
            named.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true; if (nameLine.Children.Count > 2) return;
                var box = new TextBox { Text = r.Name, MaxLength = 30, FontSize = 13, Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Accent), CaretBrush = Hex(Styles.Ink), SelectionBrush = Hex(Styles.Accent), Padding = new Thickness(5, 3, 5, 3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), ToolTip = T("Vacío: vuelve al nombre de siempre", "Empty: back to the usual name") };
                bool open = true; named.Visibility = Visibility.Collapsed; nameLine.Children.Add(box); box.Focus(); box.SelectAll();
                void Close(bool keep)
                {
                    if (!open) return; open = false; nameLine.Children.Remove(box); named.Visibility = Visibility.Visible;
                    int i = Stats.Shown.FindIndex(x => x.Id == r.Id); if (!keep || i < 0 || !ReferenceEquals(Stats.Shown[i], r)) return;
                    var own = Stats.OwnName(r.Id, box.Text); if (own == r.Own) return;
                    r = Stats.Shown[i] = r with { Own = own }; name.Text = r.Name; usual.Text = own != null ? s.Name : ""; Changed();
                }
                box.KeyDown += (_, k) => { if (k.Key == Key.Enter) { k.Handled = true; Close(true); } else if (k.Key == Key.Escape) { k.Handled = true; Close(false); } };
                box.LostKeyboardFocus += (_, _) => Close(true);
            };
            Grid.SetColumn(nameLine, 2); g.Children.Add(nameLine);
            var hex = new TextBox { Text = r.Color, FontSize = 12, FontFamily = new FontFamily("Consolas"), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink), SelectionBrush = Hex(Styles.Accent), Padding = new Thickness(6, 3, 6, 3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), MaxLength = 7 };
            void SetColor(string c)
            {
                c = Stats.ValidColor(c); if (c == null) { hex.Text = Stats.Shown.First(x => x.Id == r.Id).Color; return; }
                int i = Stats.Shown.FindIndex(x => x.Id == r.Id); if (i < 0) return;
                Stats.Shown[i] = Stats.Shown[i] with { Color = c }; r = Stats.Shown[i];
                hex.Text = c; swatch.Background = Hex(c); name.Foreground = Hex(c); Changed();
            }
            hex.KeyDown += (_, e) => { if (e.Key == Key.Enter) { SetColor(hex.Text); Keyboard.ClearFocus(); } };
            hex.LostKeyboardFocus += (_, _) => SetColor(hex.Text);
            Grid.SetColumn(hex, 3); g.Children.Add(hex);

            var pop = new System.Windows.Controls.Primitives.Popup { PlacementTarget = swatch, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 6 };
            var palette = new WrapPanel { Width = 7 * 28 };
            foreach (var c in new[] { "#F87171", "#EF4444", "#FB923C", "#FDBA74", "#FACC15", "#FDE68A", "#A3E635", "#22C55E", "#34D399", "#2DD4BF", "#6EE7FF", "#22D3EE", "#38BDF8", "#60A5FA", "#818CF8", "#A78BFA", "#C4B5FD", "#C084FC", "#F472B6", "#94A3B8", "#E8ECF3" })
            {
                var dot = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Hex(c), Margin = new Thickness(3), Cursor = Cursors.Hand, BorderThickness = new Thickness(2), BorderBrush = c == r.Color ? Hex("#E8ECF3") : Brushes.Transparent };
                dot.MouseLeftButtonUp += (_, _) => { pop.IsOpen = false; SetColor(c); };
                palette.Children.Add(dot);
            }
            pop.Child = new Border { Child = palette, Background = Hex("#1C1D21"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(6) };
            swatch.MouseLeftButtonUp += (_, _) => pop.IsOpen = true;

            var up = Icon("\uE70E", T("Subir", "Move up"), () => Move(list.Children.IndexOf(row), list.Children.IndexOf(row) - 1));
            var down = Icon("\uE70D", T("Bajar", "Move down"), () => Move(list.Children.IndexOf(row), list.Children.IndexOf(row) + 1));
            var hide = Icon("\uE711", T("Quitar del panel", "Remove from the panel"), () => { Stats.Shown.RemoveAll(x => x.Id == r.Id); Fill(); Changed(); }, true);
            Grid.SetColumn(up, 4); Grid.SetColumn(down, 5); Grid.SetColumn(hide, 6);
            foreach (var b in new[] { up, down, hide }) { b.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(b); }
            return row;
        }

        void ShowValues()
        {
            var (v, _) = world.MyStats;
            foreach (var (id, t) in labels) t.Text = v.TryGetValue(id, out var x) ? Stats.Format(Stats.Of(id), x) : "";
        }
        size.ValueChanged += (_, _) => { Stats.TextSize = size.Value; sizeText.Text = size.Value.ToString("0"); Changed(); };
        sizeText.Text = Stats.TextSize.ToString("0");
        reset.MouseLeftButtonUp += (_, _) => { Stats.Reset(); size.Value = Stats.TextSize; Fill(); Changed(false); ShowValues(); };

        // While the page is open the values on each row follow the game, once a second and only if they changed.
        int seen = -1;
        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clock.Tick += (_, _) => { int ver = world.StatsVersion; if (ver == seen) return; seen = ver; ShowValues(); Changed(false); };
        statsShown = on => { if (on) { seen = -1; Fill(); clock.Start(); } else clock.Stop(); };
        Fill(); Changed(false); ShowValues();
        return all;
    }

    // Closing: leave for good, or hide in the tray next to the clock while the panels keep working. The answer can be remembered.
    static readonly string CloseFile = Path.Combine(SettingsFolder, "cerrar.txt");
    bool quitting; System.Windows.Forms.NotifyIcon tray;
    /// <summary>Closing in the middle of a fight saves it first.</summary>
    void Quit()
    {
        // Whatever fails or hangs on the way, the program ends: without its window it could only be closed from the Task Manager.
        if (!leaving) new System.Threading.Thread(() => { System.Threading.Thread.Sleep(8000); Environment.Exit(0); }) { IsBackground = true }.Start();
        leaving = quitting = true; try { World.SaveNow = true; world.ReadMeter(m => { m.End(); return 0; }); } catch { }
        try { panel.Close(); } finally { Shutdown(); }
    }
    Window asking; bool leaving;
    void AskClose()
    {
        if (asking != null) { asking.Activate(); return; } // the question is already open
        string saved = null; try { saved = File.ReadAllText(CloseFile).Trim(); } catch { }
        if (saved == "exit") { Quit(); return; }
        if (saved == "tray") { ToTray(); return; }
        // Closed from the taskbar while minimized or in the tray: bring the window back, or the question would be hidden with it.
        if (inTray || !panel.IsVisible) FromTray();
        if (panel.WindowState == WindowState.Minimized) panel.WindowState = WindowState.Normal;
        panel.Activate();
        var w = new Window { Owner = panel, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, FontFamily = panel.FontFamily };
        var all = new StackPanel { Width = 400 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        head.Children.Add(new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(9), Background = Hex(Styles.AccentDark), Margin = new Thickness(0, 0, 14, 0), Child = new TextBlock { Text = "\uE7E8", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 17, Foreground = Hex(Styles.Accent), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        head.Children.Add(new TextBlock { Text = T("¿Cerrar Lala Overlay?", "Close Lala Overlay?"), FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center });
        all.Children.Add(head);
        all.Children.Add(new TextBlock { Text = T("Minimizada en la bandeja, los paneles y los avisos siguen funcionando mientras juegas.", "Minimized to the tray, the panels and alerts keep working while you play."), FontSize = 13, Foreground = Hex("#C4C8CF"), TextWrapping = TextWrapping.Wrap, LineHeight = 19 });
        var never = new CheckBox { Content = T("No volver a preguntar", "Don't ask again"), Foreground = Hex(Styles.Soft), FontSize = 12.5, Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        all.Children.Add(never);
        Border Button(string text, bool main, Action click)
        {
            var b = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand, Background = main ? Hex(Styles.Accent) : Brushes.Transparent, Child = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(main ? Styles.OnAccent : Styles.Ink) } };
            b.MouseEnter += (_, _) => b.Background = Hex(main ? Styles.AccentOver : "#24262B"); b.MouseLeave += (_, _) => b.Background = main ? Hex(Styles.Accent) : Brushes.Transparent;
            b.MouseLeftButtonUp += (_, _) => click(); return b;
        }
        void Choose(string what)
        {
            if (never.IsChecked == true) try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(CloseFile, what); } catch { }
            w.Close(); if (what == "exit") Quit(); else ToTray();
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        buttons.Children.Add(Button(T("Salir", "Exit"), false, () => Choose("exit")));
        buttons.Children.Add(Button(T("Minimizar a la bandeja", "Minimize to tray"), true, () => Choose("tray")));
        all.Children.Add(buttons);
        var x = new TextBlock { Text = "\uE8BB", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand, Padding = new Thickness(6), Margin = new Thickness(0, -10, -12, 0) };
        x.MouseLeftButtonUp += (_, _) => w.Close();
        var grid = new Grid(); grid.Children.Add(all); grid.Children.Add(x);
        w.Content = new Border { Child = grid, Background = Hex("#18191C"), BorderBrush = Hex("#2E3036"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(24, 22, 24, 20), Margin = new Thickness(16),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = .55, Color = Colors.Black } };
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        asking = w; w.Closed += (_, _) => asking = null; w.ShowDialog();
    }
    /// <summary>Hides the window; an icon by the clock brings it back or closes the app.</summary>
    void ToTray() { MakeTray(); tray.Visible = true; panel.Hide(); inTray = true; }
    /// <summary>The icon by the clock, always with its menu: the notice of a new version uses the same one, and without the menu the app could not be opened or closed from it.</summary>
    void MakeTray()
    {
        if (tray != null) return;
        tray = new System.Windows.Forms.NotifyIcon { Text = AppTitle };
        try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { } tray.Icon ??= System.Drawing.SystemIcons.Application; // without a picture Windows does not show it
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(T("Abrir", "Open"), null, (_, _) => FromTray());
        menu.Items.Add(T("Salir", "Exit"), null, (_, _) => Dispatcher.Invoke(Quit));
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) FromTray(); };
    }
    bool inTray;
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    /// <summary>The only way to bring the window back, from wherever it is asked (the icon, the gear of the meter, a second opening). If WPF believes it is shown and Windows has it hidden, showing it does nothing: it is hidden for both first.</summary>
    void FromTray() => Dispatcher.Invoke(() => { var h = new WindowInteropHelper(panel).Handle; bool away = inTray || !panel.IsVisible || !IsWindowVisible(h); inTray = false; if (away) { ShowWindow(h, 0); if (panel.IsVisible) panel.Hide(); } panel.Show(); if (panel.WindowState == WindowState.Minimized) panel.WindowState = WindowState.Normal; if (!startArgs.Contains("--no-panels")) panel.Activate(); if (tray != null) tray.Visible = false; if (away) Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, Redraw); });
    /// <summary>Back from the tray the window can stay undrawn until its size changes: one pixel more, and back.</summary>
    void Redraw()
    {
        if (panel.WindowState != WindowState.Normal || !panel.IsVisible) return;
        double w = panel.ActualWidth; panel.Width = w + 1;
        var back = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; back.Tick += (_, _) => { back.Stop(); if (Math.Abs(panel.ActualWidth - w - 1) < 1) panel.Width = w; }; back.Start();
    }

    static bool IsInside(DependencyObject d, DependencyObject parent) { for (; d != null; d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d == parent) return true; return false; }
    System.Windows.Shapes.Ellipse titleDot; TextBlock titleState;
    /// <summary>The small state at the top right: whether the game is open and being read.</summary>
    void ShowGameState()
    {
        if (titleState == null || capture == null) return;
        bool reading = capture.GameRunning && world.Reading;
        string text = reading ? T("Leyendo el juego", "Reading the game") : capture.GameRunning ? T("Juego abierto, esperando datos", "Game open, waiting for data") : T("El juego no está abierto", "The game is not open");
        if (titleState.Text != text) { titleState.Text = text; titleDot.Fill = Hex(reading ? "#3CCB94" : capture.GameRunning ? "#F2C230" : "#6A6E77"); }
    }

    static TextBlock Heading(string s) => new() { Text = s, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Hex("#E8ECF3"), Margin = new Thickness(0, 0, 0, 10) };

    int page;
    Action<bool> editorShown; bool editorDragging;
    DispatcherTimer editorClock;

    /// <summary>
    /// The screen in small, with a box per panel that can be dragged, and the list of panels with a switch and a size each.
    /// It only redraws while it is open and the window is not minimized, so it costs nothing during the game.
    /// </summary>
    UIElement BuildEditor()
    {
        var host = new ContentControl();
        var screens = Screens();
        if (screenIndex < 0 || screenIndex >= screens.Count)
        {
            var c = new Point(overlay.Left + overlay.Box.Width / 2, overlay.Top + overlay.Box.Height / 2);
            screenIndex = Math.Max(0, screens.FindIndex(r => r.Contains(c)));
        }
        void Show(int m) { screenIndex = m; host.Content = BuildEditorFor(screens, m, Show); if (page == 1) editorShown?.Invoke(true); }
        Show(Math.Min(screenIndex, screens.Count - 1));
        return host;
    }

    int screenIndex = -1;
    readonly Dictionary<(int, bool), BitmapSource> previews = new();
    /// <summary>A small picture of each panel with sample content, made once, for the boxes of the editor.</summary>
    BitmapSource Preview(int i)
    {
        if (previews.TryGetValue((i, English), out var c)) return c;
        FrameworkElement e;
        switch (i)
        {
            case 0: { var m = new MapCanvas(); m.Set(Sample, true); e = m; break; }
            case 1 or 2:
            {
                var from = i == 1 ? current : coming; var q = new TimerPanel(i == 1) { HalfWidth = from.HalfWidth, BarHeight = from.BarHeight, TextHeight = from.TextHeight };
                q.Set(q.PickMine(TimerPanel.Sample), Environment.TickCount64 / 1000.0); e = q; break;
            }
            case 3: { var q = new PartyPanel(); q.Set(PartyPanel.Sample); e = q; break; }
            case 5: { var q = new StatsPanel { Sample = true }; q.Set(StatsPanel.SampleValues, -1); e = q; break; }
            case 8: { var q = new TrackAlerts(); q.ShowSample(true); e = q; break; }
            case 9: { var q = new MeterPanel { View = MeterPanel.Sample() }; q.Refresh(); e = q; break; }
            case 10: { var q = new LifePanel(); q.Set(LifePanel.Sample(true)); e = q; break; }
            case 11: { var q = new NoticePanel(); q.ShowSample(true); e = q; break; }
            case 12: { var q = new FoodPanel(); q.Set(FoodPanel.Sample(false), 0); e = q; break; }
            default: { var q = new Needle(); q.Set(-35, 24, null); for (int s = 0; s < 40; s++) q.Step(); e = q; break; }
        }
        e.Measure(new Size(e.Width, e.Height)); e.Arrange(new Rect(0, 0, e.Width, e.Height)); e.UpdateLayout();
        var b = new RenderTargetBitmap((int)Math.Max(1, e.Width), (int)Math.Max(1, e.Height), 96, 96, PixelFormats.Pbgra32); b.Render(e); b.Freeze();
        return previews[(i, English)] = b;
    }
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorFound f, IntPtr data);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    delegate bool MonitorFound(IntPtr m, IntPtr dc, ref Rc r, IntPtr data);
    /// <summary>Each monitor, left to right, in the same units as the window positions.</summary>
    static List<Rect> Screens()
    {
        var l = new List<Rect>();
        double f = SystemParameters.VirtualScreenWidth / Math.Max(1, GetSystemMetrics(78));
        try { EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr _, IntPtr _, ref Rc r, IntPtr _) => { l.Add(new Rect(r.X * f, r.Y * f, (r.X2 - r.X) * f, (r.Y2 - r.Y) * f)); return true; }, IntPtr.Zero); } catch { }
        if (l.Count == 0) l.Add(new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight));
        return l.OrderBy(r => r.X).ThenBy(r => r.Y).ToList();
    }

    /// <summary>What can be placed: its name, its window, whether it is shown and how to keep it. Turning on some of them needs the page drawn again.</summary>
    List<(string Name, Overlay W, Func<bool> On, Action<bool> SetOn, Action Save)> PlaceList(Action again)
    {
        var panels = new (string Name, Overlay W, Func<bool> On, Action<bool> SetOn, Action Save)[]
        {
            (T("Mapa", "Map"), overlay, () => showMap, x => { showMap = x; SaveEditor(); }, SavePositions),
            (T("Lo que está por salir", "About to happen"), big, () => showCurrent, x => { showCurrent = x; SaveEditor(); }, SaveTimers),
            (T("Lo que viene", "Coming up"), smallWindow, () => showComing, x => { showComing = x; SaveEditor(); }, SaveTimers),
            (T("Lista del grupo", "Party list"), partyWindow, () => showParty, x => { showParty = x; SaveParty(); }, SaveParty),
            (T("Flecha", "Arrow"), arrow, () => showArrow, x => { showArrow = x; SavePositions(); }, () => { arrowMoved = true; SavePositions(); }),
            (T("Stats del personaje", "Character stats"), statsWindow, () => showStats, x => { showStats = x; SaveEditor(); }, SaveEditor),
            (T("Avisos de rastreo", "Tracking alerts"), alertWindow, () => showTrackAlerts, x => { showTrackAlerts = x; SaveEditor(); }, SaveEditor),
            (T("Medidor de daño", "Damage meter"), MeterEditorWindow(), () => MeterLook.On && MeterLook.Shown, x => { if (x && !MeterLook.On) SetMeter(true); else { MeterLook.Shown = x; MeterLook.Save(); } again(); }, SaveMeterPlace),
            (T("Vida del grupo y la raid", "Party and raid life"), lifeWin, () => MeterLook.On && MeterLook.Life > 0, x => { if (x && !MeterLook.On) { AnyNotice = false; SetMeter(true, false); } MeterLook.Life = x ? 1 : 0; MeterLook.Save(); again(); }, SaveTeamPlaces),
            (T("Avisos de la pelea", "Fight alerts"), noticeWin, () => MeterLook.On && AnyNotice, x => { if (x && !MeterLook.On) { MeterLook.Life = 0; SetMeter(true, false); } AnyNotice = x; MeterLook.Save(); again(); }, SaveTeamPlaces),
            (T("Comida y serums", "Food and serums"), foodWin, () => MeterLook.Food > 0, x => { MeterLook.Food = x ? 1 : 0; MeterLook.Save(); again(); }, SaveTeamPlaces),
        }.ToList();
        // The bars of the class you play, each its own panel.
        SyncBars(); var playing = PlayingBars;
        for (int bk = 0; bk < playing.Count && bk < barWins.Count; bk++) { int bi = bk; var tb = playing[bi]; panels.Add((tb.Name, barWins[bi].W, () => tb.Visible, x => { tb.Visible = x; Tracking.Save(); }, () => SaveBar(bi))); }
        return panels;
    }

    UIElement BuildEditorFor(List<Rect> screens, int monitor, Action<int> pick)
    {
        var area = screens[monitor];
        double vl = area.X, vt = area.Y, vw = area.Width, vh = area.Height;
        const double CanvasWidth = 560; double k = CanvasWidth / vw, ch = vh * k, step = CanvasWidth / GridCells[gridSize], every = gridSize == 0 ? 1 : 2;
        var canvas = new Canvas { Width = CanvasWidth, Height = ch, Background = Hex("#0A0A0C"), ClipToBounds = true };
        var line = Hex("#17181B"); var mid = Hex("#27292E");
        for (double x = step * every; x < CanvasWidth; x += step * every) canvas.Children.Add(new System.Windows.Shapes.Line { X1 = x, X2 = x, Y2 = ch, Stroke = line, StrokeThickness = 1 });
        for (double y = step * every; y < ch; y += step * every) canvas.Children.Add(new System.Windows.Shapes.Line { Y1 = y, Y2 = y, X2 = CanvasWidth, Stroke = line, StrokeThickness = 1 });
        canvas.Children.Add(new System.Windows.Shapes.Line { X1 = CanvasWidth / 2, X2 = CanvasWidth / 2, Y2 = ch, Stroke = mid, StrokeThickness = 1 });
        canvas.Children.Add(new System.Windows.Shapes.Line { Y1 = ch / 2, Y2 = ch / 2, X2 = CanvasWidth, Stroke = mid, StrokeThickness = 1 });
        var frameBorder = new Border { Child = canvas, BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left };

        var panels = PlaceList(() => pick(monitor)); var playing = PlayingBars;
        var boxes = new List<Action>(); Action afterResize = null;
        for (int pi = 0; pi < panels.Count; pi++)
        {
            var p = panels[pi]; var look = pi < 6 ? Preview(pi) : pi == 6 ? Preview(8) : pi < 11 ? Preview(pi + 2) : BarLook(playing[pi - 11]);
            var chip = new Border { Background = Hex("#D9101318"), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0, 4, 1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(2),
                Child = new TextBlock { Text = p.Name, FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), TextTrimming = TextTrimming.CharacterEllipsis } };
            // The corner: drag it to make the panel bigger or smaller.
            var corner = new Border { Width = 16, Height = 16, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -5, -5), Cursor = Cursors.SizeNWSE, ToolTip = T("Arrastra la esquina para cambiar el tamaño", "Drag the corner to resize"),
                Child = new Border { Width = 9, Height = 9, BorderBrush = Hex("#B5B9C0"), BorderThickness = new Thickness(0, 0, 2, 2), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var inside = new Grid { Background = new ImageBrush(look) { Stretch = Stretch.Fill, Opacity = .9 } }; inside.Children.Add(chip); inside.Children.Add(corner);
            var box = new Border { Child = inside, BorderBrush = Hex("#50535A"), BorderThickness = new Thickness(1), Background = Hex("#33101318"), Cursor = Cursors.SizeAll, ToolTip = T("Arrastra para mover · esquina o rueda del mouse para el tamaño", "Drag to move · corner or mouse wheel for size") };
            box.MouseEnter += (_, _) => box.BorderBrush = Hex(Styles.Accent); box.MouseLeave += (_, _) => box.BorderBrush = Hex("#50535A");
            canvas.Children.Add(box);
            void Place()
            {
                double zw = look.Width * p.W.Drawn, zh = look.Height * p.W.Drawn; box.Width = Math.Max(30, zw * k); box.Height = Math.Max(18, zh * k);
                Canvas.SetLeft(box, (p.W.Left - vl) * k); Canvas.SetTop(box, (p.W.Top - vt) * k);
                box.Opacity = p.On() ? 1 : .35;
            }
            boxes.Add(Place);
            Point grab = default; bool dragging = false;
            box.MouseLeftButtonDown += (_, e) => { dragging = true; editorDragging = true; grab = e.GetPosition(box); box.CaptureMouse(); Panel.SetZIndex(box, 1); if (p.W == arrow) arrowMoved = true; e.Handled = true; };
            box.MouseMove += (_, e) =>
            {
                if (!dragging) return;
                var q = e.GetPosition(canvas); double x = q.X - grab.X, y = q.Y - grab.Y;
                x = Math.Max(0, Math.Min(x, CanvasWidth - box.Width)); y = Math.Max(0, Math.Min(y, ch - box.Height));
                Canvas.SetLeft(box, x); Canvas.SetTop(box, y);
                p.W.Left = vl + x / k; p.W.Top = vt + y / k;
            };
            box.MouseLeftButtonUp += (_, _) =>
            {
                if (!dragging) return; dragging = false; editorDragging = false; box.ReleaseMouseCapture(); Panel.SetZIndex(box, 0);
                if (snap)
                {
                    double x = Math.Max(0, Math.Min(Math.Round(Canvas.GetLeft(box) / step) * step, CanvasWidth - box.Width)), y = Math.Max(0, Math.Min(Math.Round(Canvas.GetTop(box) / step) * step, ch - box.Height));
                    p.W.Left = vl + x / k; p.W.Top = vt + y / k;
                }
                Place(); p.Save();
            };
            box.LostMouseCapture += (_, _) => { if (dragging) { dragging = false; editorDragging = false; p.Save(); } };
            box.MouseWheel += (_, e) => { p.W.Zoom += e.Delta > 0 ? .1 : -.1; p.Save(); Place(); afterResize?.Invoke(); e.Handled = true; };
            bool sizing = false;
            corner.MouseEnter += (_, _) => ((Border)corner.Child).BorderBrush = Hex(Styles.Accent); corner.MouseLeave += (_, _) => { if (!sizing) ((Border)corner.Child).BorderBrush = Hex("#B5B9C0"); };
            corner.MouseLeftButtonDown += (_, e) => { sizing = true; editorDragging = true; corner.CaptureMouse(); Panel.SetZIndex(box, 1); e.Handled = true; };
            corner.MouseMove += (_, e) =>
            {
                if (!sizing) return;
                var q = e.GetPosition(canvas); double w = q.X - Canvas.GetLeft(box), h = q.Y - Canvas.GetTop(box);
                p.W.Zoom = Math.Max(w / (look.Width * k), h / (look.Height * k)) / Overlay.Everything; Place();
            };
            corner.MouseLeftButtonUp += (_, e) => { if (!sizing) return; sizing = false; editorDragging = false; corner.ReleaseMouseCapture(); Panel.SetZIndex(box, 0); p.Save(); afterResize?.Invoke(); e.Handled = true; };
            corner.LostMouseCapture += (_, _) => { if (sizing) { sizing = false; editorDragging = false; p.Save(); afterResize?.Invoke(); } };
        }
        void PlaceAll() { foreach (var f in boxes) f(); }

        // The list on the right: show or hide each panel and its size.
        var list = new StackPanel { Width = 280 };
        var card = new Border { Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 14, 16, 14), Child = list, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        var cardTop = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        cardTop.Children.Add(new TextBlock { Text = T("En pantalla", "On screen"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        cardTop.Children.Add(new TextBlock { Text = T($"{panels.Count} paneles", $"{panels.Count} panels"), FontSize = 12, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });
        list.Children.Add(cardTop);
        var refreshers = new List<Action>(); afterResize = () => refreshers.ForEach(f => f());
        foreach (var p in panels)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 6) };
            foreach (var w in new[] { new GridLength(28), new GridLength(1, GridUnitType.Star), new GridLength(44) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            var eye = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Mostrar u ocultar", "Show or hide") };
            var name = new TextBlock { Text = p.Name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            var size = new TextBlock { FontSize = 12, Foreground = Hex("#9A9EA6"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var slider = new Slider { Minimum = 50, Maximum = 250, SmallChange = 10, LargeChange = 10, TickFrequency = 10, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, Margin = new Thickness(28, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(slider, T("Tamaño de ", "Size of ") + p.Name);
            bool loading = false;
            void Refresh()
            {
                bool on = p.On(); eye.Text = on ? "\uE7B3" : "\uED1A"; eye.Foreground = Hex(on ? "#D0D3D8" : "#4A4D54"); name.Foreground = Hex(on ? "#E8ECF3" : "#7D8698");
                loading = true; slider.Value = Math.Round(p.W.Zoom * 100); loading = false; size.Text = $"{slider.Value:0}%";
            }
            eye.MouseLeftButtonUp += (_, _) => { p.SetOn(!p.On()); Refresh(); PlaceAll(); };
            slider.ValueChanged += (_, _) => { size.Text = $"{slider.Value:0}%"; if (loading) return; p.W.Zoom = slider.Value / 100; p.Save(); PlaceAll(); };
            refreshers.Add(Refresh); Refresh();
            Grid.SetColumn(name, 1); Grid.SetColumn(size, 2);
            foreach (UIElement e in new UIElement[] { eye, name, size }) g.Children.Add(e);
            list.Children.Add(g); list.Children.Add(slider);
        }
        list.Children.Add(new Border { Height = 1, Background = Hex(Styles.Line), Margin = new Thickness(0, 10, 0, 12) });
        list.Children.Add(new TextBlock { Text = T("TODOS LOS PANELES", "ALL PANELS"), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 6) });
        var og = new Grid(); og.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) }); og.ColumnDefinitions.Add(new ColumnDefinition()); og.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        var oText = new TextBlock { Text = T("Opacidad", "Opacity"), FontSize = 13, Foreground = Hex("#E8ECF3"), VerticalAlignment = VerticalAlignment.Center };
        var oValue = new TextBlock { FontSize = 12, Foreground = Hex("#9A9EA6"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Text = $"{opacity * 100:0}%" };
        var oSlider = new Slider { Minimum = 30, Maximum = 100, Value = Math.Round(opacity * 100), TickFrequency = 5, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(oSlider, T("Opacidad", "Opacity"));
        oSlider.ValueChanged += (_, _) => { opacity = oSlider.Value / 100; oValue.Text = $"{oSlider.Value:0}%"; ApplyOpacity(); SaveEditor(); };
        Grid.SetColumn(oSlider, 1); Grid.SetColumn(oValue, 2); og.Children.Add(oText); og.Children.Add(oSlider); og.Children.Add(oValue);
        list.Children.Add(og);
        list.Children.Add(MakeButton(T("Flecha al centro otra vez", "Arrow back to the center"), (_, _) => { arrowMoved = false; arrow.Zoom = 1; SavePositions(); CenterArrow(); PlaceAll(); refreshers.ForEach(f => f()); }));
        ((Button)list.Children[^1]).Margin = new Thickness(0, 10, 0, 0); ((Button)list.Children[^1]).HorizontalAlignment = HorizontalAlignment.Left;

        // Under the screen: snap to the grid and edit directly over the game.
        var snapCheck = new CheckBox { Content = new TextBlock { Text = T("Ajustar a la cuadrícula", "Snap to grid"), FontSize = 12, Foreground = Hex(Styles.Ink) }, IsChecked = snap };
        snapCheck.Click += (_, _) => { snap = snapCheck.IsChecked == true; SaveEditor(); };
        // How fine the grid is.
        var sizes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        string[] sizeNames = { T("Grande", "Large"), T("Media", "Medium"), T("Fina", "Fine"), T("Muy fina", "Very fine") };
        for (int gi = 0; gi < sizeNames.Length; gi++)
        {
            int gk = gi; bool on = gi == gridSize;
            var chipG = new Border { Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(0, 0, 3, 0), CornerRadius = new CornerRadius(4), Cursor = Cursors.Hand, Background = on ? Hex(Styles.AccentDark) : Brushes.Transparent,
                Child = new TextBlock { Text = sizeNames[gi], FontSize = 11, Foreground = Hex(on ? Styles.Accent : Styles.Soft) }, ToolTip = T("Tamaño de la cuadrícula", "Grid size") };
            chipG.MouseLeftButtonUp += (_, e) => { gridSize = gk; SaveEditor(); pick(monitor); e.Handled = true; };
            sizes.Children.Add(chipG);
        }
        var snapRow = new StackPanel { Orientation = Orientation.Horizontal }; snapRow.Children.Add(snapCheck); snapRow.Children.Add(sizes);
        var bar = new Border { Child = snapRow, Background = Hex("#E6151A24"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 12, 6) };
        Canvas.SetLeft(bar, 10); bar.Loaded += (_, _) => Canvas.SetTop(bar, ch - bar.ActualHeight - 10); Panel.SetZIndex(bar, 5); canvas.Children.Add(bar);
        moveButton = MakeButton(moving ? T("Listo, fijar", "Done, lock") : T("Editar sobre el juego", "Edit over the game"), (_, _) => ToggleMove(), true);
        moveButton.Margin = new Thickness(0); moveButton.VerticalAlignment = VerticalAlignment.Center;
        var hint = new TextBlock { FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, MaxWidth = CanvasWidth, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0), Text = T("Arrastra los cuadros para mover los paneles; la esquina o la rueda del mouse cambian su tamaño. Con \"Editar sobre el juego\" (o Ctrl+Shift+M) los paneles salen de ejemplo con un marco y los mueves o agrandas desde las esquinas directo en la pantalla. Ctrl+Shift+H oculta o muestra todos los paneles. El juego debe estar en ventana sin bordes.", "Drag the boxes to move the panels; the corner or the mouse wheel changes their size. With \"Edit over the game\" (or Ctrl+Shift+M) the panels show as samples with a frame and you move them or resize them from the corners right on the screen. Ctrl+Shift+H hides or shows all panels. The game must run in borderless window mode.") };

        var left = new StackPanel();
        if (screens.Count > 1)
        {
            var monitors = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < screens.Count; i++)
            {
                int m = i; bool here = i == monitor;
                var tile = new Border { Width = 86, Height = 46, Margin = new Thickness(0, 0, 8, 0), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), BorderBrush = Hex(here ? Styles.Accent : Styles.Line), Background = Hex(here ? Styles.AccentDark : Styles.Card), Cursor = Cursors.Hand };
                int count = panels.Count(p => screens[i].Contains(new Point(p.W.Left + p.W.Box.Width / 2, p.W.Top + p.W.Box.Height / 2)));
                var words = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                words.Children.Add(new TextBlock { Text = T("Pantalla ", "Screen ") + (i + 1), FontSize = 12.5, Foreground = Hex("#E8ECF3"), HorizontalAlignment = HorizontalAlignment.Center });
                words.Children.Add(new TextBlock { Text = count == 0 ? T("vacía", "empty") : count == 1 ? T("1 panel", "1 panel") : T($"{count} paneles", $"{count} panels"), FontSize = 10.5, Foreground = Hex("#9A9EA6"), HorizontalAlignment = HorizontalAlignment.Center });
                tile.Child = words; tile.Width = 96;
                tile.ToolTip = count > 0 ? T($"{count} paneles en esta pantalla", $"{count} panels on this screen") : T("Sin paneles aquí", "No panels here");
                tile.MouseLeftButtonUp += (_, _) => { if (m != monitor) pick(m); };
                monitors.Children.Add(tile);
            }
            left.Children.Add(monitors);
        }
        left.Children.Add(frameBorder); left.Children.Add(hint); left.Children.Add(MenuChoice(CanvasWidth));
        var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(left); row.Children.Add(card);
        var top = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        top.Children.Add(Heading(T("Editor de paneles", "Panel editor"))); moveButton.HorizontalAlignment = HorizontalAlignment.Right; moveButton.VerticalAlignment = VerticalAlignment.Top; top.Children.Add(moveButton);
        var all = new StackPanel(); all.Children.Add(top); all.Children.Add(row);

        // Redraws only while this page is open and the window can be seen.
        editorClock?.Stop();
        editorClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        editorClock.Tick += (_, _) => { if (editorDragging || panel == null || panel.WindowState == WindowState.Minimized || !panel.IsVisible) return; PlaceAll(); if (moving) refreshers.ForEach(f => f()); };
        editorShown = on => { if (on) { PlaceAll(); refreshers.ForEach(f => f()); editorClock.Start(); } else editorClock.Stop(); };
        PlaceAll();
        return all;
    }

    /// <summary>One section per raid or dungeon, one per boss, and a switch for each mechanic with what it warns about.</summary>
    UIElement BuildMechanics()
    {
        var list = new StackPanel { MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
        list.Children.Add(Heading(T("Jefes y mecánicas", "Bosses and mechanics")));
        list.Children.Add(new TextBlock { Text = T("Apaga lo que no quieras ver. Lo que te mató siempre se muestra.", "Turn off what you do not want to see. What killed you is always shown."), FontSize = 12.5, Foreground = Hex("#9A9EA6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
        var marks = new CheckBox { IsChecked = Mechanics.IsOn(TeamMark.Key), Margin = new Thickness(2, 0, 0, 4), Content = new TextBlock { Text = T("Mostrar en el mapa las marcas del grupo (números del piso y símbolos)", "Show the group's marks on the map (ground numbers and symbols)"), FontSize = 13, TextWrapping = TextWrapping.Wrap } };
        marks.Click += (_, _) => Mechanics.Set(TeamMark.Key, marks.IsChecked == true); list.Children.Add(marks);
        foreach (var place in Mechanics.All)
        {
            list.Children.Add(new TextBlock { Text = place.Name.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 12, 0, 8) });
            foreach (var boss in place.Bosses)
            {
                var items = new StackPanel { Margin = new Thickness(0, 6, 0, 2) };
                foreach (var m in boss.Mechs)
                {
                    var c = new CheckBox { IsChecked = Mechanics.IsOn(m.Key), Margin = new Thickness(0, 5, 0, 5) };
                    var words = new StackPanel();
                    words.Children.Add(new TextBlock { Text = m.Name, FontSize = 13, Foreground = Hex(Styles.Ink) });
                    words.Children.Add(new TextBlock { Text = m.What, FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, MaxWidth = 520, Margin = new Thickness(0, 1, 0, 0) });
                    c.Content = words; System.Windows.Automation.AutomationProperties.SetName(c, m.Name);
                    var key = m.Key; c.Click += (_, _) => Mechanics.Set(key, c.IsChecked == true);
                    items.Children.Add(c);
                }
                var all = new CheckBox { IsChecked = Mechanics.IsOn(boss.Key), VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Activar o apagar todo este jefe", "Turn this whole boss on or off") };
                System.Windows.Automation.AutomationProperties.SetName(all, boss.Name);
                int count = boss.Mechs.Length;
                var chevron = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                title.Children.Add(new TextBlock { Text = boss.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
                var sub = new TextBlock { FontSize = 11.5, Foreground = Hex(Styles.Soft) }; title.Children.Add(sub);
                void Count() { int on = boss.Mechs.Count(x => Mechanics.IsOn(x.Key)); sub.Text = !Mechanics.IsOn(boss.Key) ? T("Apagado", "Off") : T($"{on} de {count} avisos activos", $"{on} of {count} alerts on"); }
                foreach (CheckBox c in items.Children) c.Click += (_, _) => Count();
                var head = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand };
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(title, 1); Grid.SetColumn(all, 2);
                head.Children.Add(chevron); head.Children.Add(title); head.Children.Add(all);
                var body = new Border { Child = items, BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(22, 4, 0, 0) };
                bool open = startArgs?.Contains("--options") == true && boss == place.Bosses[0];
                void Show() { body.Visibility = open ? Visibility.Visible : Visibility.Collapsed; chevron.Text = open ? "\uE70D" : "\uE76C"; }
                head.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is DependencyObject d && IsInside(d, all)) return; open = !open; Show(); };
                void Dim() { items.IsEnabled = all.IsChecked == true; items.Opacity = items.IsEnabled ? 1 : .45; Count(); }
                var bossKey = boss.Key; all.Click += (_, _) => { Mechanics.Set(bossKey, all.IsChecked == true); Dim(); };
                Dim(); Show();
                var stack = new StackPanel(); stack.Children.Add(head); stack.Children.Add(body);
                var card = new Border { Child = stack, Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 0, 8) };
                card.MouseEnter += (_, _) => card.BorderBrush = Hex("#34363C"); card.MouseLeave += (_, _) => card.BorderBrush = Hex(Styles.Line);
                list.Children.Add(card);
            }
        }
        return list;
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

    int noData, statsDrawn = -1;
    void Pulse(int n)
    {
        LookAtLoading(); VeilInMenus(); if (moving && n % 4 == 0) foreach (var w in Panels) w.Hug();
        var v = world.Look(); map.Smooth = true;
        // Light: fifteen times a second, and at full pace while something is about to land. It has to be dodged by looking at this.
        bool draw = !light || moving || n % 2 == 0 || v != null && (v.AtRisk || v.Bars?.Any(b => b.Now) == true);
        bool visible = moving || v != null && GameInFront();
        if (visible && (draw || !overlay.IsVisible)) map.Set(moving ? v ?? Sample : v, moving);
        bool mapOn = visible && showMap; // hidden in the editor: not shown while placing the panels either, here and in the rest
        if (mapOn && !overlay.IsVisible) overlay.Show(); else if (!mapOn && overlay.IsVisible) overlay.Hide();
        var g = moving ? -35 : v?.Turn();
        // All alerts go in their panels: only the arrow stays in the center.
        bool preview = moving || page == 8 && panel.IsActive;
        var all = !(visible || preview) || !showTimers ? null : preview ? TimerPanel.Sample : Mechanics.Filter(v?.Room, v?.Bars);
        double seg = Environment.TickCount64 / 1000.0;
        foreach (var (q, w) in new[] { (coming, smallWindow), (current, big) })
        {
            bool on = q == coming ? showComing : showCurrent;
            var mineList = all == null || !on ? null : q.PickMine(all);
            bool any = mineList is { Count: > 0 };
            if (any && (draw || !w.IsVisible)) q.Set(mineList, seg);
            if (any && !w.IsVisible) w.Show(); else if (!any && w.IsVisible) { q.Set(new(), seg); w.Hide(); }
            if (any && n % 60 == 0) w.BringToFront();
        }
        if (n % 300 == 0) SaveMyStats();
        if (showStats && n % 3 == 0)
        {
            var use = Stats.For(PlayingSpec); if (use != Stats.Playing) { Stats.Playing = use; Stats.Version++; previews.Remove((5, false)); previews.Remove((5, true)); }
            statsFight = use.When != 0;
        }
        world.FollowFight = showStats && statsFight || MeterLook.Food is 1 or 3;
        bool statsOn = showStats && (moving || world.Reading && GameInFront() && (Stats.Playing.When == 0 || world.SinceFight < 10 || Stats.Playing.When == 2 && Tracking.On && coolingNow));
        if (statsOn)
        {
            if (moving) { statsPanel.Sample = true; statsPanel.Set(StatsPanel.SampleValues, -1); }
            else { statsPanel.Sample = false; int ver = world.StatsVersion * 1024 + Stats.Version; if (ver != statsDrawn) { statsDrawn = ver; statsPanel.Set(world.MyStats.Values, ver); } }
        }
        else statsDrawn = -1;
        if (statsOn && !statsWindow.IsVisible) statsWindow.Show(); else if (!statsOn && statsWindow.IsVisible) statsWindow.Hide();
        if (statsOn && n % 60 == 0) statsWindow.BringToFront();
        PulseVoid(n);
        PulseTracking(n);
        PulseMeter();
        PulseTeam(n);
        TrimWhenAway(n);
        var who = !showParty || !visible ? null : moving ? PartyPanel.Sample : Mechanics.Filter(v?.Room, v?.Party);
        bool anyone = who is { Count: > 0 };
        if (anyone && (draw || !partyWindow.IsVisible)) party.Set(who);
        if (anyone && !partyWindow.IsVisible) partyWindow.Show(); else if (!anyone && partyWindow.IsVisible) partyWindow.Hide();
        if (anyone && n % 60 == 0) partyWindow.BringToFront();
        bool aiming = visible && showArrow && (g != null || (v?.BlockCue ?? BlockCue.No) != BlockCue.No);
        if (aiming)
        {
            needle.SetAlert(null, false);
            if (moving) needle.Set(-35, 24, null); else Replay.Aim(needle, v);
            if (!arrowMoved) CenterArrow();
        }
        if (aiming && !arrow.IsVisible) arrow.Show(); else if (!aiming && arrow.IsVisible) arrow.Hide();
        if (n % 60 == 0 && visible) { if (mapOn) overlay.BringToFront(); if (aiming) arrow.BringToFront(); }
        if (n % 15 != 0) return;

        bool missing = capture.WithoutNpcap && !Capture.IsAdmin;
        noData = capture.GameRunning && !world.Reading ? noData + 1 : 0;
        if (n % 1800 == 0) SavePeople();
        npcapButton.Visibility = missing || capture.WithoutNpcap && noData > 40 ? Visibility.Visible : Visibility.Collapsed;
        noNpcapButton.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
        (string a, string b) = missing ? (T("Falta Npcap", "Npcap is missing"), T("Es el mismo programa que usan los DPS meter. Instálalo y vuelve a abrir la app, o prueba sin él (pide permiso de administrador).", "It is the same program DPS meters use. Install it and reopen the app, or try without it (asks for administrator permission)."))
            : capture.Error != null ? (T("No se puede leer el juego", "Cannot read the game"), capture.Error + ".")
            : !capture.GameRunning ? (T("Abre el juego", "Open the game"), T("El mapa se activa solo.", "The map turns on by itself."))
            : capture.WithoutNpcap && noData > 40 ? (T("Windows no permite leer el juego", "Windows does not allow reading the game"), T("El modo sin Npcap no funciona en esta PC. Instala Npcap y vuelve a abrir la app.", "The mode without Npcap does not work on this PC. Install Npcap and reopen the app."))
            : !world.Reading ? (T("Juego detectado", "Game detected"), T("Esperando datos. Si no cambia, muévete, cambia de mapa o elige otra red.", "Waiting for data. If nothing changes, move around, change maps or pick another network."))
            : v != null && v.Room == World.MarksRoom ? (T("Mostrando las marcas del grupo", "Showing the group's marks"), T("En el mapa.", "On the map.")) : v != null ? (T("Mostrando el camino", "Showing the way"), Localize(v.Room) + ".")
            : World.IsRaid(world.Scene) ? (T("Estás en la raid", "You are in the raid"), T("Por ahora hay avisos para Lampsis: Polar Night y para Lampsis en Nightmare.", "For now there are alerts for Lampsis: Polar Night and for Lampsis in Nightmare."))
            : World.IsDungeon(world.Scene) ? (T("Estás en la mazmorra", "You are in the dungeon"), T("El mapa aparece en las salas que lo necesitan y en la pelea final.", "The map appears in the rooms that need it and in the final fight."))
            : world.Scene == null ? (T("Listo", "Ready"), T("Si ya estás en la mazmorra del Nappo, el mapa aparece desde la próxima sala. Si no, aparece solo cuando entres.", "If you are already in the Nappo dungeon, the map appears from the next room on. Otherwise it appears by itself when you enter."))
            : (T("Listo", "Ready"), T("El mapa está oculto y aparece solo en la mazmorra del Nappo (Illusory Moonveil Wilds) y en la raid (Twilight's Edge).", "The map is hidden and appears only in the Nappo dungeon (Illusory Moonveil Wilds) and the raid (Twilight's Edge)."));
        ShowGameState();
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
        x += w / 2 - needle.Width * arrow.Drawn / 2; y += h * .36 - needle.Height * arrow.Drawn / 2;
        if (!(Math.Abs(arrow.Left - x) < 1)) arrow.Left = x;
        if (!(Math.Abs(arrow.Top - y) < 1)) arrow.Top = y;
    }

    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
    bool trimmed; long leftAt;
    /// <summary>
    /// While the settings window is closed, minimized or left open behind the game, once: the memory only it used goes back to Windows.
    /// The panels over the game keep what they use; what comes back later is read again from disk, little by little.
    /// </summary>
    void TrimWhenAway(int n)
    {
        if (n % 15 != 0) return;
        GetWindowThreadProcessId(GetForegroundWindow(), out uint front); // not IsActive: a window opened while the game is in front believes it is active
        bool away = MainWindow == null || !MainWindow.IsVisible || MainWindow.WindowState == WindowState.Minimized || front != Environment.ProcessId;
        if (!away || moving) { trimmed = false; leftAt = 0; return; }
        if (leftAt == 0) leftAt = Environment.TickCount64;
        if (trimmed || Environment.TickCount64 - leftAt < 10_000) return;
        trimmed = true;
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        try { SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1); } catch { }
    }

    /// <summary>All panels hidden with Ctrl+Shift+H.</summary>
    static bool overlaysHidden;
    /// <summary>The game is on a loading screen: nothing over it until it ends.</summary>
    static bool gameLoading;
    /// <summary>What to do when a loading screen begins or ends: the panels go away (each one's clock hides and shows it), and this program lets the game go first.</summary>
    void LookAtLoading()
    {
        bool now = world.Loading; if (now == gameLoading) return; gameLoading = now;
        try { using var me = Process.GetCurrentProcess(); me.PriorityClass = now ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal; } catch { }
    }
    /// <summary>One of the panels of this app has the front: a click on it took it from the detail or from the game.</summary>
    static bool PanelInFront() { var h = GetForegroundWindow(); GetWindowThreadProcessId(h, out uint p); return !gameLoading && p == Environment.ProcessId && Overlay.Is(h); }
    static bool GameInFront()
    {
        if (overlaysHidden || gameLoading) return false; var h = GetForegroundWindow(); GetWindowThreadProcessId(h, out uint p);
        // Between one window and the next Windows says for an instant that there is none; and a panel of this app that was clicked on is still the game's. Neither is leaving the game: hiding for that made the panels blink and lose the click.
        if (h == IntPtr.Zero) { if (noneSince == 0) noneSince = Environment.TickCount64; if (Environment.TickCount64 - noneSince < 400) return lastIsGame; } else noneSince = 0;
        if (p == Environment.ProcessId && Overlay.Is(h)) return lastIsGame;
        if (p != lastPid) { lastPid = p; lastIsGame = GameConnections.IsGame(p); }
        return lastIsGame;
    }
    static uint lastPid; static bool lastIsGame; static long noneSince;

    /// <summary>Test: a bar with the Skyward buffs over a picture of the game, at three moments of a recorded fight.</summary>
    static void PreviewSkyward(string back, string file)
    {
        var icons = Catalog.Read().BuffIcons; int[] ids = { 3051571, 3002412, 3002541, 2205261, 2205271, 3210181 }; var bg = new BitmapImage(); bg.BeginInit(); bg.CacheOption = BitmapCacheOption.OnLoad; bg.UriSource = new Uri(back); bg.EndInit();
        // For each: seconds left (-1: it has no time, 0: not there), total, stacks.
        var things = ids.Select(id => new Tracking.Item { Id = id, Name = "", Icon = Catalog.Wind.TryGetValue(id, out var w) && w.Icon != "" ? w.Icon : icons.GetValueOrDefault(id, "") }).ToList();
        TrackPanel.Time = () => 700; const double W = 330, H = 96, X0 = 110; bool square = Environment.GetCommandLineArgs().Contains("--square"); int cols = square ? 4 : 3;
        var v = new DrawingVisual(); double wide = X0 + (W + 10) * cols + 10, high = 66 + 6 * (H + 10) + 10;
        using (var d = v.RenderOpen())
        {
            void Text(string s, double x, double y, double size, Brush c) => d.DrawText(new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, c, 2), new Point(x, y));
            d.DrawRectangle(Hex("#101114"), null, new Rect(0, 0, wide, high)); Text("Estilo", 14, 34, 13, Hex(Styles.Soft));
            double[] col = Enumerable.Range(0, cols).Select(q => X0 + q * (W + 10)).ToArray();
            for (int k = 0; k < cols; k++) { Text(new[] { "Solo aro", "Segundos debajo", "Segundos dentro", "Sin aro (como ahora)" }[k], col[k] + 4, 8, 15, Brushes.White); for (int q = 0; q < 5; q++) Text(new[] { "lleno", "por la mitad", "se acaba", "lanzas", "listas" }[q], col[k] + 14 + q * 63 - (q == 1 ? 10 : 0), 38, 11, Hex(Styles.Soft)); }
            for (int e = 0; e < 6; e++)
            {
                double y = 60 + e * (H + 10); Text(e == TrackPanel.Ring ? "Colores" : TrackPanel.EndingNames[e], 14, y + 34, 16, Brushes.White);
                for (int k = 0; k < cols; k++)
                {
                    var bar = new Tracking.Bar { Tracks = 1, Size = 52, Spacing = 11, Keep = true, Rings = k < 3, Round = !square, Solid = 0, Ending = e, NoTime = k == 0, Inside = k == 2 }; var p = new TrackPanel { Style = bar };
                    TrackPanel.Cell B(int n, double left, double total, int st, int last = 0) => TrackPanel.Toned(new(things[n].Icon, "", st > 1 ? $"{st}" : "", Tracking.Seconds(left), left / total, last > 0 && left <= last, false, false, false, Left: left, Total: total, Last: last), things[n], bar);
                    p.Set(new() { B(3, 17.6, 18, 1), B(4, 2.7, 5, 5, 1), B(3, 2.4, 18, 1, 3), TrackPanel.Toned(TrackPanel.Arrows(things[1], 8, 3.2, 10), things[1], bar), TrackPanel.Toned(TrackPanel.Arrows(things[1], 8, 0, 10), things[1], bar) }, true);
                    p.Measure(new Size(p.Width, p.Height)); p.Arrange(new Rect(0, 0, p.Width, p.Height)); p.UpdateLayout(); double x = col[k];
                    d.PushClip(new RectangleGeometry(new Rect(x, y, W, H), 8, 8)); double z = 1920.0 / bg.PixelWidth * 1.15; d.DrawImage(bg, new Rect(x - 760 * 1.15, y - 700 * 1.15, bg.PixelWidth * z, bg.PixelHeight * z)); d.Pop();
                    d.DrawRectangle(new VisualBrush(p) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, p.Width, p.Height), Stretch = Stretch.Fill }, null, new Rect(x + (W - p.Width) / 2, y + (H - p.Height) / 2, p.Width, p.Height));
                }
            }
        }
        var img = new RenderTargetBitmap((int)wide * 2, (int)high * 2, 192, 192, PixelFormats.Pbgra32); img.Render(v); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img)); using var o = File.Create(file); enc.Save(o);
    }

    /// <summary>Test: which panels are seen while placing them, with all on and with each one off. Off screen and without saving.</summary>
    void TestMoving(string file)
    {
        var said = new List<string>(); arrowMoved = true; Overlay.NoNames = NoSaving = true; SyncBars(); void Away() { foreach (var w in Panels) { w.Left = -9000; w.Top = -9000; } } Away();
        bool any = AnyNotice; (string Name, Overlay W, Func<bool> Get, Action<bool> Set)[] all =
        {
            ("map", overlay, () => showMap, x => showMap = x), ("now", big, () => showCurrent, x => showCurrent = x), ("next", smallWindow, () => showComing, x => showComing = x), ("party", partyWindow, () => showParty, x => showParty = x),
            ("arrow", arrow, () => showArrow, x => showArrow = x), ("stats", statsWindow, () => showStats, x => showStats = x), ("tracking", alertWindow, () => showTrackAlerts, x => showTrackAlerts = x),
            ("life", lifeWin, () => MeterLook.Life > 0, x => MeterLook.Life = x ? 1 : 0), ("notices", noticeWin, () => AnyNotice, x => AnyNotice = x), ("food", foodWin, () => MeterLook.Food > 0, x => MeterLook.Food = x ? 1 : 0),
        };
        foreach (var p in all) p.Set(true); string Seen() => string.Join(" ", all.Where(p => p.W.IsVisible).Select(p => p.Name));
        ToggleMove(); Away(); said.Add($"all on, meter {MeterLook.On}: {Seen()}");
        // Each one as it is seen while placing it, with its frame and its name.
        foreach (var w in Panels) w.UpdateLayout(); foreach (var w in Panels) w.Hug(); foreach (var w in Panels) w.UpdateLayout();
        var pic = new DrawingVisual(); double px = 20, py = 250, row = 0;
        using (var d = pic.RenderOpen())
        {
            d.DrawRectangle(Hex("#3C5A48"), null, new Rect(0, 0, 1700, 1100)); d.DrawRectangle(((Border)GridLines(1700, 1100)).Background, null, new Rect(0, 0, 1700, 1100)); undo.Add(lastSeen); doneList = true; snap = true; var bar = DoneBar(); bar.Measure(new Size(900, 900)); bar.Arrange(new Rect(bar.DesiredSize)); bar.UpdateLayout(); d.DrawRectangle(new VisualBrush(bar), null, new Rect(450, 14, bar.DesiredSize.Width, bar.DesiredSize.Height));
            foreach (var w in Panels.Where(w => w.IsVisible && w.Root.ActualWidth > 0))
            {
                double a = w.Root.ActualWidth, h = w.Root.ActualHeight; if (px + a > 1690) { px = 20; py += row + 34; row = 0; } row = Math.Max(row, h);
                said.Add($"{w.Called}: window {a:0}x{h:0}, box {w.Box.Width:0}x{w.Box.Height:0}, frame {w.Seen.X:0},{w.Seen.Y:0} {w.Seen.Width:0}x{w.Seen.Height:0}");
                d.DrawRectangle(new VisualBrush(w.Root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, a, h) }, null, new Rect(px, py, a, h));
                var ft = new FormattedText(w.Called, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Hex(Styles.OnAccent), 1.25); d.DrawRectangle(Hex(Styles.Accent), null, new Rect(px + w.Seen.X + 1, py + w.Seen.Y - 19, ft.Width + 12, 19)); d.DrawText(ft, new Point(px + w.Seen.X + 7, py + w.Seen.Y - 18)); px += a + 20;
            }
        }
        var img = new RenderTargetBitmap(1700, 1100, 96, 96, PixelFormats.Pbgra32); img.Render(pic); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img)); using (var o = File.Create(Path.ChangeExtension(file, ".paneles.png"))) enc.Save(o);
        foreach (var p in all) { p.Set(false); Pulse(1); string off = Seen(); p.Set(true); Pulse(1); said.Add($"{p.Name} off: {(p.W.IsVisible && !off.Split(' ').Contains(p.Name) && off.Split(' ').Length == all.Length - 1 ? "ok" : "WRONG")} | {off}"); }
        foreach (var p in all) p.Set(false); Pulse(1); said.Add($"all off: [{Seen()}]"); foreach (var p in all) p.Set(true); TestPlacing(said); ToggleMove(); said.Add($"locked again: [{Seen()}]");
        File.WriteAllLines(file, said);
    }

    void ToggleMove()
    {
        moving = !moving;
        foreach (var w in Panels) w.ToggleMove(moving);
        moveButton.Content = moving ? T("Listo, fijar", "Done, lock") : T("Editar sobre el juego", "Edit over the game");
        Pulse(0); ShowDone();
    }

    void RestartAsAdmin()
    {
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath, $"--no-npcap --after {Environment.ProcessId}") { UseShellExecute = true, Verb = "runas" }); Quit(); }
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
            var t = new TextBlock { Text = s, FontSize = 12.5, Foreground = Hex("#9A9EA6"), VerticalAlignment = VerticalAlignment.Center };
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

    void SaveParty()
    {
        if (NoSaving) return;
        try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(PartyFile, string.Join(";", new[] { partyWindow.Left, partyWindow.Top, partyWindow.Zoom, showParty ? 1 : 0 }.Select(x => x.ToString(CultureInfo.InvariantCulture)))); } catch { }
    }

    void LoadParty()
    {
        try
        {
            var x = File.ReadAllText(PartyFile).Split(';').Select(q => double.Parse(q, CultureInfo.InvariantCulture)).ToArray();
            double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop;
            if (x[0] > l - 100 && x[0] < l + SystemParameters.VirtualScreenWidth - 80 && x[1] > t - 50 && x[1] < t + SystemParameters.VirtualScreenHeight - 80) { partyWindow.Left = x[0]; partyWindow.Top = x[1]; }
            partyWindow.Zoom = x[2]; showParty = x[3] != 0;
        }
        catch { }
    }

    void SaveTimers()
    {
        if (NoSaving) return;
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
        if (NoSaving) return;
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
    /// <summary>Test of the training dummy: made-up hits on a dummy and on another monster, each kind of goal; writes what came out.</summary>
    public static void TestDummy(string folder)
    {
        Directory.CreateDirectory(folder); Dummy.FileOverride = Path.Combine(folder, "muneco.txt"); if (File.Exists(Dummy.FileOverride)) File.Move(Dummy.FileOverride, Dummy.FileOverride + "." + DateTime.Now.Ticks + ".old");
        var m = new Meter(); var r = new System.Text.StringBuilder(); long me = (123L << 16) | 640;
        m.IsMe = u => u == me;
        r.AppendLine($"dummy 114 {m.IsDummy(114)} '{m.MonsterName(114)}', 20093 {m.IsDummy(20093)}, boss 2 {m.IsDummy(2)}");
        Meter.Hit H(int target, long v, bool crit = false) => new(9000 + target, target, false, me, me, 1001 + (int)(v % 3), false, v, false, v, 0, true, false, crit, false, false, false, false);
        bool Who(long u, Meter.Fighter f) => true;
        // 1) time limit 10 s, starts with the first hit on a dummy; hits on another monster do not count.
        m.Dummy.Arm("A", 0, 10, 0, false, 0);
        m.Add(H(2, 999_999), 1, null, Who); // not a dummy: nothing
        r.AppendLine($"armed {m.Dummy.Armed} running {m.Dummy.Running}");
        for (int i = 0; i < 30; i++) { m.Tick(2 + i * .5); m.Add(H(114, 1000 + i, i % 4 == 0), 2 + i * .5, null, Who); }
        m.Tick(20);
        // 2) damage goal 50,000.
        m.Dummy.Arm("B", 1, 0, 50_000, false, 20);
        for (int i = 0; i < 100 && m.Dummy.Done.Count < 2; i++) { m.Tick(30 + i); m.Add(H(114, 2000, true), 30 + i, null, Who); }
        // 3) no limit: ends after the pause; started right away.
        m.Dummy.Arm("C", 0, 0, 0, true, 200);
        for (int i = 0; i < 5; i++) { m.Tick(201 + i); m.Add(H(114, 500), 201 + i, null, Who); }
        m.Tick(206 + Meter.Pause + 1);
        // The app was opened next to the dummy: its hits come without saying what it is.
        m.Dummy.Arm("E", 0, 5, 0, false, 250);
        for (int i = 0; i < 12; i++) { m.Tick(251 + i * .5); m.Add(H(0, 700) with { Target = (179L << 16) | 64 }, 251 + i * .5, null, Who); if (i == 4) r.AppendLine($"unknown dummy: waiting {m.Dummy.Waiting != null} running {m.Dummy.Running} secs {m.Dummy.Now?.Seconds:0.#}"); }
        r.AppendLine($"ended {m.Dummy.Ended?.Name} at {m.Dummy.EndedAt:0.#}");
        // 4) stopped by hand while waiting: nothing saved.
        m.Dummy.Arm("D", 0, 60, 0, false, 300); m.Dummy.Stop(301);
        foreach (var x in m.Dummy.Done) r.AppendLine($"{x.Name}: goal {x.Goal} limit {x.Limit} target {x.Target} reached {x.Reached} secs {x.Seconds:0.##} dmg {x.Damage} hits {x.Hits} crits {x.Crits} max {x.Max} dps {x.Dps:0} skills {x.Skills.Count}");
        var again = new Meter().Dummy.Done; r.AppendLine($"reloaded {again.Count}: " + string.Join(", ", again.Select(x => $"{x.Name} {x.Damage} {x.Seconds:0.##} {x.Skills.Count}")));
        File.WriteAllText(Path.Combine(folder, "result.txt"), r.ToString());
    }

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
            d.DrawRectangle(new SolidColorBrush(Color.FromRgb(74, 100, 88)), null, new Rect(0, 0, 760, 385)); int i = 0;
            foreach (var q in Enum.GetValues<IconKind>())
            {
                double x = 10 + i % 7 * 106, y = 10 + i++ / 7 * 125;
                Icons.Draw(d, q, x, y, 64); Icons.Draw(d, q, x + 68, y + 38, 26);
                d.DrawText(new FormattedText(q.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, Brushes.White, 1.25), new Point(x, y + 70));
            }
        }
        var r = new RenderTargetBitmap(1520, 770, 192, 192, PixelFormats.Pbgra32); r.Render(v);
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
        string saveTo = Array.IndexOf(a, "--save-fights") is >= 0 and var sf && sf + 1 < a.Length ? a[sf + 1] : null; // test: save the fights there, as the app would
        bool meterOnly = a.Contains("--meter"); string meterOut = meterOnly && a.Length > 3 ? a[3] : "."; if (a.Contains("--keep-players")) World.KeepPlayers = true; if (meterOnly) a = a.Take(2).ToArray(); // test: only the damage meter, written to meter.txt
        var m = new World(); var c = new Capture(m); var s = new StringWriter();
        if (Array.IndexOf(a, "--people") is >= 0 and var w0 && w0 + 1 < a.Length) m.People = File.ReadAllText(a[w0 + 1]);
        string previous = null; double t0 = 0; int n = 0, k = 0;
        var w = Stopwatch.StartNew();
        var turns = new StringWriter(); var needle = new Needle(); int aloneCount = 0; var smallPanel = new TimerPanel(false); var bigPanel = new TimerPanel(true);
        var parties = new StringWriter(); int partySecond = -1;
        var offKeys = Array.IndexOf(a, "--off") is >= 0 and var o0 && o0 + 1 < a.Length ? a[o0 + 1].Split(',') : null; // test: mechanics turned off
        if (offKeys != null) Mechanics.TurnOff(offKeys);
        // test: --track 1714,1715 writes each second your buffs and those skills' cooldowns, as the panels would show them
        var tracked = Array.IndexOf(a, "--track") is >= 0 and var tr && tr + 1 < a.Length ? a[tr + 1].Split(',').Select(int.Parse).ToArray() : null;
        var track = new StringWriter(); int trackSecond = -1; var buffs = new List<(int Id, int Stacks, double Ends, double Total)>();
        m.Tracking = tracked != null; if (Array.IndexOf(a, "--people") is >= 0 and var pe && pe + 1 < a.Length) m.People = File.ReadAllText(a[pe + 1]);
        long memBefore = GC.GetTotalMemory(true);
        if (meterOnly) { World.MeterClearsOnZone = false; World.SaveFights = saveTo != null; MeterHistory.FolderOverride = saveTo; World.SaveNow = true; m.MeterOn = true; App.TestExtras(Environment.GetCommandLineArgs()); m.MarkBoss = MeterLook.BossMarks; m.ChangeMeter(x => x.Audit = new()); }
        double first = 0; var args = Environment.GetCommandLineArgs(); double reenterAt = Array.IndexOf(args, "--reenter") is >= 0 and var re && re + 1 < args.Length ? double.Parse(args[re + 1], System.Globalization.CultureInfo.InvariantCulture) : 0; if (reenterAt > 0) World.Entering = new(); if (Array.IndexOf(args, "--drop-hits") is >= 0 and var dh && dh + 2 < args.Length) World.DropHits = (double.Parse(args[dh + 1]), double.Parse(args[dh + 2])); double failAt = Array.IndexOf(args, "--fail") is >= 0 and var fa && fa + 1 < args.Length ? double.Parse(args[fa + 1]) : 0; double liveAt = Array.IndexOf(args, "--live") is >= 0 and var li && li + 1 < args.Length && double.TryParse(args[li + 1], out double la) ? la : 0;
        var fallen = args.Contains("--fallen") ? new StringWriter() : null; var fallenNow = new Dictionary<long, bool>(); var struckNow = new Dictionary<long, double>(); var fallenAt = new Dictionary<long, double>(); int struckLit = 0; // test: who goes gray in the meter and when
        var pace = args.Contains("--pace") ? new StringWriter() : null; double paceAt = 0; if (pace != null) World.GearLog = new();
        // test: --arrows <player> <file>: what the counter of the Phantom Arrows would say
        string arrowsTo = null, arrowsSaid = null; double arrowsAt = 0; int arrowsLast = 0; if (Array.IndexOf(args, "--arrows") is >= 0 and var ar && ar + 2 < args.Length) { World.Pretend = long.Parse(args[ar + 1]); arrowsTo = args[ar + 2]; }
        // test: --window 1050,1070 draws only between those seconds of the recording, twice a second at most, and names each picture by its second
        var window = Array.IndexOf(args, "--window") is >= 0 and var wi && wi + 1 < args.Length ? args[wi + 1].Split(',').Select(double.Parse).ToArray() : null; double drawnAt = 0;
        string marksSaid = null;
        bool Draws(double t) => window == null || t - t0 >= window[0] && t - t0 <= window[1];
        void Observe(double t)
        {
            m.Clock = () => t;
            if (first == 0) { first = t; if (World.DropHits is { } off) World.DropHits = (t + off.From, t + off.To); }
            if (failAt > 0 && t - first > failAt) { failAt = 0; try { new List<int>()[3].ToString(); } catch (Exception wrong) { Trouble.Fail(m, wrong); } } // test: --fail <second>, an error inside the app
            if (arrowsTo != null && t - arrowsAt >= .15)
            {
                arrowsAt = t; m.MyBuffs(buffs); if (buffs.Where(x => x.Id == TrackPanel.ArrowsOut).Select(x => x.Stacks).DefaultIfEmpty(-1).Max() is >= 0 and var sent) arrowsLast = sent;
                double back = buffs.Where(x => x.Id == TrackPanel.ArrowsBack).Select(x => x.Ends - t).DefaultIfEmpty(0).Max(); string say = back > 0 ? $"count {arrowsLast}, coming back" : $"count {arrowsLast}, ready";
                if (say != arrowsSaid) { arrowsSaid = say; File.AppendAllText(arrowsTo, FormattableString.Invariant($"{t - first:0.0} {say} {back:0.0}\n")); }
            }
            if (args.Contains("--marks") && m.MarksSaid is var said && said != marksSaid) { marksSaid = said; Console.WriteLine($"{t - first:0.0} {said}"); File.AppendAllText(Path.Combine(a[2], "marks.txt"), $"{t - first:0.0} {said}\n"); } // test
            if (pace != null) m.ReadMeter(x => { if (x.Now is { Ended: false } pf && pf.Total(Meter.All) > 0 && t - paceAt >= .2) { paceAt = t; pace.WriteLine(FormattableString.Invariant($"{pf.Start:0.00};{t - pf.Start:0.00};{t - pf.Last:0.00};{pf.Seconds(Meter.All, t):0.00};{pf.Total(Meter.All)};{pf.Idle:0.00};{pf.People.Count}")); } return 0; }); // test: the live clock of the fight, five times a second
            if (reenterAt > 0 && t - first > reenterAt) { reenterAt = 0; foreach (var (method, data) in World.Entering.ToList()) m.HandleMessage(method, data); } // test: --reenter <second>, as when the connection drops
            if (fallen != null) m.ReadMeter(x => { if (x.Now is { } nf) foreach (var p in nf.People.Values) { bool on = m.IsFallen(nf, p); if (p.StruckAt > struckNow.GetValueOrDefault(p.Uuid)) { struckNow[p.Uuid] = p.StruckAt; if (on && fallenNow.GetValueOrDefault(p.Uuid)) fallen.WriteLine($"{t - first:0.0} HIT WHILE GRAY {p.Name} {p.Uuid} | since {t - fallenAt.GetValueOrDefault(p.Uuid):0.0}"); else struckLit++; } if (fallenNow.GetValueOrDefault(p.Uuid) == on) continue; fallenNow[p.Uuid] = on; fallenAt[p.Uuid] = t; fallen.WriteLine($"{t - first:0.0} {(on ? "GRAY " : "color")} {p.Name} {p.Uuid} | {m.StateOf(p.Uuid)} | down {p.Down} deaths {p.Deaths} ended {nf.Ended}"); } return 0; });
            if (liveAt > 0 && t - first > liveAt) { App.MeterReplayPhoto(m, meterOut); Environment.Exit(0); } // test: the meter in the middle of a fight
            if (tracked != null && t0 != 0 && (int)(t - t0) != trackSecond)
            {
                trackSecond = (int)(t - t0); m.MyBuffs(buffs); var on = buffs.Select(b => b.Id).ToHashSet(); var st = m.MyStats.Values;
                double red = st.GetValueOrDefault(11760) / 10000.0, boost = st.GetValueOrDefault(11960) / 10000.0;
                if (args.Contains("--food")) track.WriteLine($"{trackSecond} food " + string.Join(" / ", m.FoodNow(false).Select(p => $"{p.Seen}{(p.FoodKnown ? "+F" : "")}{(p.SerumKnown ? "+S" : "")} {(p.Food.Id == 0 ? "-" : Food.Of(p.Food.Id).Short + " " + FoodPanel.Left(p.Food, t))} ; {(p.Serum.Id == 0 ? "-" : Food.Of(p.Serum.Id).Short + " " + FoodPanel.Left(p.Serum, t))}")));
                { var mb = new Dictionary<int, (int, double, double)>(); foreach (var q in buffs) mb[q.Id] = (Math.Max(q.Stacks, mb.GetValueOrDefault(q.Id).Item1), q.Ends, q.Total); track.WriteLine(FormattableString.Invariant($"{t:0.000} moon {m.MyMoon(mb)}")); }
                track.WriteLine($"{trackSecond} sigils {m.SigilsNow()}"); { var near = new List<(string Who, int Class, Sigils.Now Now)>(); m.PartySigils(near); if (near.Count > 0) track.WriteLine($"{trackSecond} party " + string.Join(" ", near.Select(x => $"{x.Who}:{x.Now.Text}/{x.Now.Window}s")) + " | near " + string.Join(",", m.PlayersNear().Select(x => x.Name))); }
                track.WriteLine($"{trackSecond} | spec {m.MySpec} | buffs " + string.Join(" ", buffs.Select(b => $"{b.Id}x{b.Stacks}" + (b.Ends > 0 ? $"({b.Ends - t:0.0})" : ""))) + (m.TargetBuffs(buffs) ? " | enemy " + string.Join(" ", buffs.Select(b => $"{b.Id}x{b.Stacks}" + (b.Ends > 0 ? $"({b.Ends - t:0.0})" : ""))) : "") + " | cd " + string.Join(" ", tracked.Select(id => Cd(id))));
                string Cd(int id) { if (!m.TryCooldown(id, out var cd)) return id + ":-"; var r = Tracking.Cooldown(cd, Tracking.ChargesNow(id, 2, on.Contains, cd), t, red, boost, 0); return $"{id}:{r.Ready}/{r.Left:0.0}/{r.Each:0.0}[d{cd.Duration} p{cd.Passed} k{cd.Kind}]"; }
            }
            if (meterOnly && tracked == null) { if (t0 == 0) t0 = t; return; } // only the numbers are looked at
            if (m.Look() is { } f && f.Turn() is { } gi) turns.WriteLine($"{t - t0:0.00};{f.Room};{gi:0.0};{f.DistanceLeft:0.0};{f.Facing:0};{f.Search};{f.Climb:0.0};{f.Cooldown:0.0};{f.Step}");
            k++;
            if (t0 == 0) t0 = t;
            if (m.Look() is { } z && (z.Turn() != null || z.Alert != null || z.BlockCue != BlockCue.No)) { needle.SetAlert(z.Alert, z.Turn() == null); Aim(needle, z); if (z.Turn() == null) aloneCount++; } // same as the app does live
            var v = m.Look();
            if (v != null && offKeys != null) v = v with { Bars = Mechanics.Filter(v.Room, v.Bars), Party = Mechanics.Filter(v.Room, v.Party) };
            var x = v == null ? "hidden" : v.Room + " | me " + (v.Me is { } y ? $"{y.X:0},{y.Z:0}" : "?") + (v.AtRisk ? " | RISK" : "") + (v.Safe == true ? " | SAFE" : "") + (v.BlockCue != BlockCue.No ? " | BLOCK " + v.BlockCue : "") + (v.Progress != null ? " | " + v.Progress : "") + (v.Zones is { Count: > 0 } ? $" | zones {v.Zones.Count(q => q.Live)}+{v.Zones.Count(q => !q.Live)}" : "") + (v.Goal is { } origin ? $" | goal {(v.Route?[0] ?? origin).X:0},{(v.Route?[0] ?? origin).Z:0}" : "") + " | " + string.Join(", ", v.Markers.Select(q => $"{(q.Decoy ? "CLONE" : q.MarkerKind)}:{q.Caption}@{q.X:0},{q.Z:0}{(q.Highlighted ? "*" : "")}").OrderBy(q => q));
            if (v?.Alert != null) x += " | " + v.Alert;
            if (v?.Bars != null)
            {
                x += " | " + string.Join(", ", v.Bars.Select(b => $"{(b.Now ? "NOW " : "")}{b.Label} {Math.Ceiling(b.Remaining):0}{(b.Now && b.Advice != null ? " [" + b.Advice + "]" : "")}"));
                foreach (var (q, f0) in new[] { (smallPanel, "small"), (bigPanel, "large") })
                {
                    q.Set(q.PickMine(v.Bars), t);
                    if (a.Length < 3 || !Draws(t) || File.Exists(Path.Combine(a[2], $"{f0}{Math.Floor(t - t0):0}.png"))) continue;
                    q.Measure(new Size(q.Width, q.Height)); q.Arrange(new Rect(0, 0, q.Width, q.Height)); q.UpdateLayout();
                    var rb = new RenderTargetBitmap((int)(q.Width * 1.5), (int)(q.Height * 1.5), 144, 144, PixelFormats.Pbgra32); rb.Render(q);
                    var eb = new PngBitmapEncoder(); eb.Frames.Add(BitmapFrame.Create(rb));
                    using var ob = File.Create(Path.Combine(a[2], $"{f0}{Math.Floor(t - t0):0}.png")); eb.Save(ob);
                }
            }
            if (a.Length > 2 && Draws(t) && v?.Party is { Count: > 0 } mates && (int)((t - t0) / 1) is var second && second != partySecond)
            {
                partySecond = second; parties.WriteLine($"{t - t0:0.0} " + string.Join(" | ", mates.Select(r => (r.Tank ? "TANK " : "") + r.Name + " " + r.What + (r.Left is { } left ? $" {left:0}" : ""))));
                var pp = new PartyPanel(); pp.Set(mates); pp.Measure(new Size(pp.Width, pp.Height)); pp.Arrange(new Rect(0, 0, pp.Width, pp.Height)); pp.UpdateLayout();
                var rp = new RenderTargetBitmap((int)(pp.Width * 1.5), (int)(pp.Height * 1.5), 144, 144, PixelFormats.Pbgra32); rp.Render(pp);
                var ep = new PngBitmapEncoder(); ep.Frames.Add(BitmapFrame.Create(rp)); using var op = File.Create(Path.Combine(a[2], $"party{second}.png")); ep.Save(op);
            }
            if (x == previous) return;
            previous = x; s.WriteLine($"{t - t0:0.00} scene {m.Scene} {x}");
            if (v == null || a.Length < 3 || !Draws(t) || window != null && t - drawnAt < .5) return;
            drawnAt = t;
            if (window != null && Array.IndexOf(a, "--panels") >= 0) // the two panels of timers, as they are shown over the game
                foreach (bool about in new[] { false, true })
                {
                    var tp = new TimerPanel(about); var some = tp.PickMine(Mechanics.Filter(v.Room, v.Bars) ?? new()); if (some.Count == 0) continue; tp.Set(some, t);
                    tp.Measure(new Size(tp.Width, tp.Height)); tp.Arrange(new Rect(0, 0, tp.Width, tp.Height)); tp.UpdateLayout();
                    var tr = new RenderTargetBitmap((int)(tp.Width * 1.5), (int)(tp.Height * 1.5), 144, 144, PixelFormats.Pbgra32); tr.Render(tp);
                    var te = new PngBitmapEncoder(); te.Frames.Add(BitmapFrame.Create(tr)); using var to = File.Create(Path.Combine(a[2], FormattableString.Invariant($"{(about ? "now" : "coming")}{t - t0:0.0}.png"))); te.Save(to);
                }
            var l = new MapCanvas(); l.Set(v, false);
            l.Measure(new Size(300, 300)); l.Arrange(new Rect(0, 0, 300, 300)); l.UpdateLayout();
            var r = new RenderTargetBitmap(450, 450, 144, 144, PixelFormats.Pbgra32); r.Render(l);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r));
            using var o = File.Create(Path.Combine(a[2], window != null ? FormattableString.Invariant($"map{t - t0:0.0}.png") : $"nappo{n++}.png")); e.Save(o);
        }
        c.PlayBack(a[1], Observe); Observe(t0);
        if (meterOnly)
        {
            var (myP, myE) = m.MyBuild;
            string mine = "my build: " + (myP == null ? "none" : string.Join("\n  ", myP.Select(x => $"slot {x.Slot} cfg {x.Config} refine {x.Refine} perf {x.Perfection}/{x.MaxPerfection} sigil {x.Sigil} lv {x.SigilLevel} attrs {string.Join(",", x.Attrs.Select(q => $"{q.Kind}{(q.School ? "s" : "")}:{q.Id}@{q.Roll}"))}"))) + "\nemblem: " + (myE == null ? "none" : string.Join(",", myE)) + "\n";
            string report = mine + m.GearReport() + m.ReadMeter(x => $"players seen {x.Persons.Count}, with gear {x.Persons.Values.Count(k => k.Gear.Length > 0)}, with imagines {x.Persons.Values.Count(k => k.Imagines.Length > 0)}\n" + string.Join("\n", x.Persons.Values.Take(12).Select(k => $"  {k.Name} power {k.Power} gear {k.Gear.Length} gs {(k.Gear.Length > 0 ? k.Gear.Average(g => x.Gear.TryGetValue(g.Id, out var q) ? q.Gs : 0) : 0):0} imagines {string.Join(", ", k.Imagines.Select(i => (x.Imagines.TryGetValue(i.Id, out var n) ? n.Name : i.Id.ToString()) + " T" + i.Tier))}")) + "\n" + MeterReport.Text(x)) + m.TeamReport;
            if (fallen != null) File.WriteAllText(Path.Combine(meterOut, "fallen.txt"), fallen + $"hits in full: {struckLit}\n");
            if (pace != null) { File.WriteAllText(Path.Combine(meterOut, "pace.txt"), pace.ToString()); File.WriteAllText(Path.Combine(meterOut, "gear.txt"), World.GearLog.ToString()); }
            App.MeterReplayPhoto(m, meterOut);
            long withAudit = GC.GetTotalMemory(true);
            m.ChangeMeter(x => x.Audit = null); long withMeter = GC.GetTotalMemory(true);
            m.MeterOn = false; long withoutMeter = GC.GetTotalMemory(true);
            File.WriteAllText(Path.Combine(meterOut, "meter.txt"), $"managed memory: start {memBefore / 1048576.0:0.0} MB; end with test audit {withAudit / 1048576.0:0.0} MB; meter only {withMeter / 1048576.0:0.0} MB; meter off {withoutMeter / 1048576.0:0.0} MB\n" + report);

            return;
        }
        if (parties.ToString() != "" && a.Length > 2) File.WriteAllText(Path.Combine(a[2], "party.txt"), parties.ToString());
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
        if (tracked != null && a.Length > 2) File.WriteAllText(Path.Combine(a[2], "track.txt"), track.ToString());
        if (a.Length > 2 && m.MyStats is { Version: > 0 } ms) File.WriteAllText(Path.Combine(a[2], "stats.txt"), string.Join("\n", ms.Values.Where(x => Stats.IsStat(x.Key)).OrderBy(x => x.Key).Select(x => $"{x.Key} {Stats.Of(x.Key).En} {Stats.Format(Stats.Of(x.Key), x.Value)}")));
    }
}
