using System.Windows;
using System.Windows.Media;

namespace LalaOverlay;

/// <summary>A mark the group put with the game's own menu: a number on the ground (0 to 9) or a symbol on a teammate (1 to 6).</summary>
public readonly record struct TeamMark(bool Ground, int What, double X, double Z, bool Mine = false, long On = 0)
{
    /// <summary>The key of the switch in the page of bosses and mechanics.</summary>
    public const string Key = "map.marks";
    static readonly Brush[] Numbers = Inks("#FF4DF0", "#FFDC3C", "#FF8033", "#B8F23C", "#3CF0DC", "#8A5CFF", "#46A0FF", "#FF4C8C", "#FF5038", "#46E67D");
    static readonly Brush[] Symbols = Inks("#3C9CFF", "#FF8033", "#FFDC3C", "#FF7ABF", "#CC55E0", "#F0563A");
    static readonly Brush Dark = Ink("#D2080A10");
    static readonly Pen Edge = Line(Ink("#EB080A10"), 3.2);
    static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);
    /// <summary>The six symbols as the game shows them, in a box from -10 to 10.</summary>
    static readonly Geometry[] Shapes =
    {
        Shape("F0 M-9,-9 H9 V9 H-9 Z M-3.5,-3.5 V3.5 H3.5 V-3.5 Z"),
        Shape("F1 M0,-10 L10,8.5 H-10 Z"),
        Shape("F0 M-10,0 A10,10 0 1 1 10,0 A10,10 0 1 1 -10,0 Z M-5,0 A5,5 0 1 0 5,0 A5,5 0 1 0 -5,0 Z"),
        Star(),
        Shape("F1 M-1,-1 L-1,-10 L8,-3 L1,-1 Z M1,-1 L10,-1 L3,8 L1,1 Z M1,1 L1,10 L-8,3 L-1,1 Z M-1,1 L-10,1 L-3,-8 L-1,-1 Z"),
        Shape("F1 M-3.6,-10 H3.6 V-3.6 H10 V3.6 H3.6 V10 H-3.6 V3.6 H-10 V-3.6 H-3.6 Z"),
    };
    static SolidColorBrush Ink(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    static Brush[] Inks(params string[] c) => c.Select(x => (Brush)Ink(x)).ToArray();
    static Pen Line(Brush b, double w) { var p = new Pen(b, w) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static Geometry Shape(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
    static Geometry Star()
    {
        var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < 10; i++)
        {
            double r = i % 2 == 0 ? 10.5 : 5, a = i * Math.PI / 5; var q = new Point(r * Math.Sin(a), -r * Math.Cos(a)); if (i == 0) c.BeginFigure(q, true, true); else c.LineTo(q, true, true);
        }
        g.Freeze(); return g;
    }

    /// <summary>On the map: the number on its spot; the symbol over the player, or beside your own arrow, whose name goes above.</summary>
    public void Draw(DrawingContext d, Point p)
    {
        if (Ground)
        {
            var ink = Numbers[What]; d.DrawEllipse(Dark, Line(ink, 2), p, 11, 11);
            var f = new FormattedText(What.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 16, ink, 1.25);
            d.DrawText(f, new Point(p.X - f.Width / 2, p.Y - f.Height / 2)); return;
        }
        var at = Mine ? new Point(p.X + 19, p.Y) : new Point(p.X, p.Y - 15); double k = .85;
        d.PushTransform(new MatrixTransform(k, 0, 0, k, at.X, at.Y)); d.DrawGeometry(null, Edge, Shapes[What - 1]); d.DrawGeometry(Symbols[What - 1], null, Shapes[What - 1]); d.Pop();
    }
}

public partial class World
{
    readonly List<(int Number, double X, double Z)> groundMarks = new(); readonly List<(long Who, int Symbol)> mateMarks = new();
    /// <summary>The game sends all the marks each time one changes: the ones on the ground (number plus one, and where) and the ones on players (who, and which symbol).</summary>
    void OnMarks(ReadOnlySpan<byte> d)
    {
        groundMarks.Clear(); mateMarks.Clear(); var all = new Pb(d);
        while (all.Next())
        {
            if (all.Field != 1) continue; var r = new Pb(all.Payload);
            while (r.Next())
            {
                if (r.Field is not (1 or 2)) continue; bool ground = r.Field == 1; long first = 0, second = 0; (double X, double Y, double Z, double? Facing) at = default; bool placed = false; var m = new Pb(r.Payload);
                while (m.Next()) if (m.Field == 1) first = m.Num; else if (m.Field == 2) { if (ground) { at = ReadPoint(m.Payload); placed = true; } else second = m.Num; }
                if (ground && placed && first is >= 1 and <= 10) groundMarks.Add(((int)first - 1, at.X, at.Z)); else if (!ground && second is >= 1 and <= 6) mateMarks.Add((first << 16 | 640, (int)second));
            }
        }
    }
    /// <summary>The marks to draw now: those on the ground, and those on the players in sight.</summary>
    List<TeamMark> MarksNow()
    {
        if (groundMarks.Count + mateMarks.Count == 0) return null; var l = new List<TeamMark>();
        foreach (var g in groundMarks) l.Add(new(true, g.Number, g.X, g.Z));
        foreach (var (who, symbol) in mateMarks) if (entities.TryGetValue(who, out var e) && e.HasPosition) l.Add(new(false, symbol, e.X, e.Z, who == me, who));
        return l;
    }
    /// <summary>Title of the map where there is nothing else to tell but the marks.</summary>
    public static string MarksRoom => Language.T("Marcas del grupo", "Group marks");
    /// <summary>In any dungeon or raid without a map of its own: you in the middle, the group and the marks close by.</summary>
    View LookMarks()
    {
        if (groundMarks.Count + mateMarks.Count == 0 || !Mechanics.IsOn(TeamMark.Key) || !entities.TryGetValue(me, out var p) || !p.HasPosition) return null;
        const double Reach = 45; double Away(double x, double z) => Math.Max(Math.Abs(x - p.X), Math.Abs(z - p.Z));
        var near = groundMarks.Where(g => Away(g.X, g.Z) <= Reach).Select(g => Away(g.X, g.Z)).Concat(mateMarks.Where(q => q.Who != me && entities.TryGetValue(q.Who, out var e) && e.HasPosition && Away(e.X, e.Z) <= Reach).Select(q => Away(entities[q.Who].X, entities[q.Who].Z))).ToList();
        if (near.Count == 0) return null; // left behind
        var ms = Teammates(p).Select(e => new Marker(e.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, e.X, e.Z, "", false, true)).ToList();
        double side = Math.Ceiling(Math.Max(16, near.Max() + 2) / 4) * 4; // in steps, so it does not breathe with each one of them
        return new(MarksRoom, p.X, p.Z, (p.X, p.Z), ms, null, null, side, MeName: "");
    }
    /// <summary>For the replays: what was read.</summary>
    public string MarksSaid { get { lock (gate) return "ground " + string.Join(" ", groundMarks.Select(g => FormattableString.Invariant($"{g.Number}@{g.X:0.0},{g.Z:0.0}"))) + " | mates " + string.Join(" ", mateMarks.Select(q => $"{q.Who >> 16}={q.Symbol}")); } }
}
