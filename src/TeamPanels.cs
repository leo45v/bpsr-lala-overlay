using System.Globalization;
using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The life of your team over the game, by groups: each cell fills with the life, and marks who the boss is on, who is low, who is down and the debuffs of the fight.</summary>
public sealed class LifePanel : FrameworkElement
{
    const double CW = 122, CH = 34, Gap = 5, Top = 24, Head = 17, Foot = 21;
    List<World.Mate> mates = new(); int drawn; long drawnAt;
    public LifePanel() { Width = 144; Height = 120; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }
    public void Set(List<World.Mate> l)
    {
        var sum = new HashCode(); foreach (var m in l) { sum.Add(m with { Harm = null }); if (m.Harm != null) foreach (var x in m.Harm) sum.Add(x); }
        int now = sum.ToHashCode(); if (now == drawn && Environment.TickCount64 - drawnAt < 2000) return; // nothing new to show
        drawn = now; drawnAt = Environment.TickCount64; mates = l; var groups = l.GroupBy(m => m.Group).ToList(); bool several = groups.Count > 1;
        double w = 16 + Math.Max(1, groups.Count) * (CW + Gap) - Gap, h = Top + (several ? Head : 0) + Math.Max(1, groups.Count == 0 ? 1 : groups.Max(g => g.Count())) * (CH + 4) + Foot;
        if (w != Width) Width = w; if (h != Height) Height = h;
        InvalidateVisual();
    }

    internal static readonly Typeface Semi = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    internal static readonly Typeface Plain = new("Segoe UI");
    internal static double Say(DrawingContext d, string s, double size, Brush b, double x, double y, double max = 1000, bool right = false, bool strong = false, double dpi = 1.25)
    {
        var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, strong ? Semi : Plain, size, b, dpi) { MaxTextWidth = Math.Max(8, max), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        d.DrawText(t, new Point(right ? x - t.WidthIncludingTrailingWhitespace : x, y)); return t.WidthIncludingTrailingWhitespace;
    }

    protected override void OnRender(DrawingContext d)
    {
        var soft = MeterPanel.B(Styles.Soft); var ink = MeterPanel.B("#FFFFFF");
        d.DrawRoundedRectangle(MeterPanel.B("#121418", .86), new Pen(MeterPanel.B("#FFFFFF", .08), 1), new Rect(.5, .5, Width - 1, Height - 1), 8, 8);
        var groups = mates.GroupBy(m => m.Group).OrderBy(g => g.Key).ToList(); bool several = groups.Count > 1;
        Say(d, several ? T("VIDA DE LA RAID", "RAID LIFE") : T("VIDA DEL GRUPO", "PARTY LIFE"), 9.5, soft, 10, 6, strong: true);
        double x = 8;
        foreach (var g in groups)
        {
            double y = Top; if (several) { Say(d, "G" + g.Key, 10, soft, x + 2, y - 1, strong: true); y += Head; }
            foreach (var m in g) { Cell(d, m, new Rect(x, y, CW, CH), ink, soft); y += CH + 4; }
            x += CW + Gap;
        }
        double fx = 10, fy = Height - Foot + 3;
        foreach (var (n, k) in new[] { (T("lo apunta el jefe", "boss is on them"), "#F2A030"), (T("vida baja", "low"), "#FF5A5A") })
        {
            if (fx + 40 > Width) break;
            d.DrawRoundedRectangle(null, new Pen(MeterPanel.B(k), 2), new Rect(fx, fy + 2, 8, 8), 1.5, 1.5); fx += 13 + Say(d, n, 10, soft, fx + 13, fy, several ? 200 : k == "#F2A030" ? 74 : 40) + 9;
        }
    }

    static void Cell(DrawingContext d, World.Mate m, Rect r, Brush ink, Brush soft)
    {
        bool away = m.Life < 0 && !m.Down, dead = m.Down, low = !dead && !away && m.Life < .35; var color = MeterPanel.ColorOf(m.Class);
        d.PushClip(new RectangleGeometry(r, 4, 4));
        d.DrawRectangle(MeterPanel.B(dead || away ? "#1A1B1F" : "#24262C"), null, r);
        if (!dead && m.Life > 0) d.DrawRectangle(low ? MeterPanel.B("#D9434E", .66) : MeterPanel.B(color, .56), null, new Rect(r.X, r.Y, r.Width * m.Life, r.Height));
        d.Pop();
        if (m.Class != 0) { d.PushOpacityMask(MeterPanel.Mask(m.Class)); d.DrawRectangle(dead || away ? soft : ink, null, new Rect(r.X + 6, r.Y + 5, 14, 14)); d.Pop(); }
        int harms = Math.Min(2, m.Harm?.Count ?? 0); double room = r.Width - 30 - (dead ? 0 : harms * 22);
        Say(d, m.Name == "" ? "?" : m.Name, 12, dead || away ? soft : ink, r.X + 24, r.Y + 1, room, strong: true);
        Say(d, dead ? T("☠ caído", "☠ down") : away ? T("lejos", "far away") : $"{Math.Ceiling(m.Life * 100):0}%", 10.5, dead ? MeterPanel.B("#FF8A7A") : away ? soft : MeterPanel.B("#E8ECF3"), r.X + 24, r.Y + 17, room);
        if (!dead && harms > 0)
        {
            double ix = r.Right - 24;
            foreach (var (id, stacks) in m.Harm.OrderByDescending(h => h.Stacks).Take(2))
            {
                var pic = IconStore.Get(World.HarmOf(id).Icon); var q = new Rect(ix, r.Y + 5, 19, 19);
                d.DrawRoundedRectangle(MeterPanel.B("#2A2C31"), null, q, 3, 3); if (pic != null) d.DrawImage(pic, q);
                if (stacks > 1) { d.DrawRoundedRectangle(MeterPanel.B("#101114"), null, new Rect(q.Right - 9, q.Bottom - 6, stacks > 9 ? 14 : 10, 13), 3, 3); Say(d, stacks.ToString(), 9.5, stacks >= 5 ? MeterPanel.B("#FF8A7A") : ink, q.Right - 7, q.Bottom - 6, strong: true); }
                ix -= 22;
            }
        }
        if (m.Aimed || low) d.DrawRoundedRectangle(null, new Pen(MeterPanel.B(m.Aimed ? "#F2A030" : "#FF5A5A"), 2), new Rect(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), 4, 4);
    }

    public static List<World.Mate> Sample(bool raid)
    {
        double[] life = { .92, .78, 1, .64, .31, .88, 0, .97, .71, 1, .83, .55, .86, .94, 0, .74, .9, 1, .22, .81 }; int[] stacks = { 0, 3, 0, 0, 5, 0, 0, 0, 5, 0, 1, 0, 0, 0, 0, 0, 0, 0, 5, 0 };
        return (raid ? MeterPanel.RaidSample() : MeterPanel.Sample()).Rows.Take(raid ? 20 : 5).Select((r, i) => new World.Mate(i + 1, r.Name, r.Class, raid ? r.Group : 1, life[i], life[i] == 0, r.Name == (raid ? "Kai" : "Toru"), r.Me, stacks[i] > 0 ? new() { (881613, stacks[i]) } : null)).ToList();
    }
}

/// <summary>One card of the alerts of the fight.</summary>
public sealed class Notice
{
    public string Kind = "", Title = "", Sub = "", Color = "#FFFFFF", Edge = "#6E737C"; public double Until;
    public List<(string Name, int Class)> People = new();
    /// <summary>The last hits: when (seconds before), what, how much, the life left (0..1; -1 not known).</summary>
    public List<(string When, string Name, string Amount, double Life)> Blows = new();
    internal double High => 14 + 24 + (Sub != "" ? 18 : 0) + (People.Count > 0 ? 24 : 0) + (Blows.Count > 0 ? 5 + Blows.Count * 20 : 0);
}

/// <summary>Cards that appear over the game for a moment: a debuff on several of the team, what killed you, a new record.</summary>
public sealed class NoticePanel : FrameworkElement
{
    const double Gap = 10;
    readonly List<Notice> cards = new(); bool sample;
    public NoticePanel() { Width = 400; Height = 60; }
    public bool Any => cards.Count > 0;
    public void Add(Notice n) { if (sample) return; cards.RemoveAll(c => c.Kind == n.Kind); cards.Add(n); Fit(); }
    public void Remove(string kind) { if (cards.RemoveAll(c => c.Kind == kind) > 0) Fit(); }
    public void Tick(double now) { if (!sample && cards.RemoveAll(c => c.Until < now) > 0) Fit(); }
    public void ShowSample(bool on) { if (on == sample) return; sample = on; cards.Clear(); if (on) cards.AddRange(Samples()); Fit(); }
    void Fit() { Height = Math.Max(10, cards.Sum(c => c.High + Gap)); InvalidateVisual(); }

    public static List<Notice> Samples() => new()
    {
        new() { Kind = "debuff", Title = T("Void Corruption x5 en 3 de la raid", "Void Corruption x5 on 3 of the raid"), Color = "#FF8A7A", Edge = "#FF5A5A", People = { ("Sora", 2), ("Yuki", 2), ("Shin", 5) } },
        new() { Kind = "death", Title = T("Te mató Gold Stone Sprout", "Killed by Gold Stone Sprout"), Sub = T("de Lampsis  ·  bajaste de 88% a 0 en 1.4 s", "from Lampsis  ·  you went from 88% to 0 in 1.4 s"), Blows = { ("-1.4 s", "Light Spear", "61K", .74), ("-0.6 s", "Beam Barrage", "138K", .39), ("0.0 s", "Gold Stone Sprout", "455K", 0) } },
        new() { Kind = "record", Title = T("¡Nuevo récord contra Lampsis!", "New record against Lampsis!"), Sub = T("92.0K DPS  ·  +6% sobre tu mejor marca (86.8K)", "92.0K DPS  ·  +6% over your best (86.8K)"), Color = "#F2C230", Edge = "#F2C230" },
    };

    protected override void OnRender(DrawingContext d)
    {
        double y = 1; var ink = MeterPanel.B(Styles.Ink); var soft = MeterPanel.B("#B5B9C0");
        foreach (var n in cards)
        {
            double h = n.High, w = Width - 2, x = 15, right = Width - 15;
            d.DrawRoundedRectangle(MeterPanel.B("#121418", .9), new Pen(MeterPanel.B(n.Edge), 1.4), new Rect(1, y, w, h), 8, 8);
            double q = y + 7; LifePanel.Say(d, n.Title, 16, MeterPanel.B(n.Color), x, q, right - x, strong: true); q += 24;
            if (n.Sub != "") { LifePanel.Say(d, n.Sub, 12, soft, x, q, right - x); q += 18; }
            if (n.People.Count > 0)
            {
                double px = x;
                for (int i = 0; i < n.People.Count; i++)
                {
                    var (name, cls) = n.People[i]; if (px > right - 90 && i < n.People.Count - 1) { LifePanel.Say(d, $"+{n.People.Count - i}", 12.5, soft, px, q + 2, strong: true); break; }
                    if (cls != 0) { d.PushOpacityMask(MeterPanel.Mask(cls)); d.DrawRectangle(MeterPanel.B(MeterPanel.ColorOf(cls)), null, new Rect(px, q + 3, 15, 15)); d.Pop(); }
                    px += 20 + LifePanel.Say(d, name, 12.5, ink, px + 20, q + 2, Math.Min(90, right - px - 20), strong: true) + 13;
                }
                q += 24;
            }
            if (n.Blows.Count > 0) q += 5;
            foreach (var (when, name, amount, life) in n.Blows)
            {
                LifePanel.Say(d, when, 11.5, soft, x, q + 1); LifePanel.Say(d, name, 12.5, ink, x + 52, q, 175); LifePanel.Say(d, amount, 12.5, MeterPanel.B("#FF7A6B"), right - 86, q, right: true);
                if (life >= 0) { d.DrawRoundedRectangle(MeterPanel.B("#3A1E22"), null, new Rect(right - 74, q + 6, 74, 7), 3, 3); if (life > 0) d.DrawRoundedRectangle(MeterPanel.B("#E05555"), null, new Rect(right - 74, q + 6, Math.Max(3, 74 * life), 7), 3, 3); }
                q += 20;
            }
            y += h + Gap;
        }
    }
}
