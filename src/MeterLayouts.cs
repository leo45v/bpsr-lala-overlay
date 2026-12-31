using System.Globalization;
using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The other ways the meter can arrange the same fight, besides the full list: by groups (raids), compact, bars only, table and thin line.
/// Each one keeps its own width; the look (dark, solid, floating, neon) applies to all of them.
/// </summary>
public sealed partial class MeterPanel
{
    public const int List = 0, Groups = 1, Compact = 2, BarsOnly = 3, Table = 4, Thin = 5;
    /// <summary>Which arrangement is in use: raids have their own.</summary>
    public int Layout => Force ?? (View.Raid ? MeterLook.RaidLayout : MeterLook.Layout);
    /// <summary>Drawn in this arrangement whatever is chosen (the pictures to choose from).</summary>
    public int? Force;
    bool Slim => Folded || Layout is Compact or BarsOnly && !View.Card && !View.ShowHistory && !View.Nearby;
    /// <summary>The arrangement the rows are drawn with now: the players nearby always use the list.</summary>
    int RowsAs => View.Nearby || View.Rows.Count > 0 && View.Rows[0].Skill && Layout == Groups ? List : Layout;
    double HeadH => Folded ? FoldedH : Slim ? 22 : Head;
    double RowH => View.Raid ? MeterLook.RaidRowHeight : MeterLook.RowHeight;
    const double GroupTitle = 20, TableHead = 18, ThinRow = 26;

    /// <summary>The rows by raid group, in the game's order; the ones without a known group go last.</summary>
    List<(int Group, List<MeterView.Row> Rows)> ByGroup() => View.Rows.GroupBy(r => r.Group).OrderBy(g => g.Key == 0 ? 99 : g.Key).Select(g => (g.Key, g.OrderByDescending(r => r.Total).ToList())).ToList();
    int GroupColumns(int groups) => Math.Clamp((int)(W / 250), 1, Math.Max(1, groups));
    double GroupsHeight()
    {
        var gs = ByGroup(); if (gs.Count == 0) return RowH;
        int cols = GroupColumns(gs.Count); double h = 0;
        for (int i = 0; i < gs.Count; i += cols) h += GroupTitle + gs.Skip(i).Take(cols).Max(g => g.Rows.Count) * RowH + 6;
        return h;
    }
    double RowsHeight() => RowsAs switch
    {
        Groups => GroupsHeight(),
        Table => TableHead + Math.Max(1, RowsShown) * RowH,
        Thin => Math.Max(1, RowsShown) * Math.Max(ThinRow, RowH),
        _ => Math.Max(1, RowsShown) * RowH,
    };

    static Color Strong(Color c, double alpha) => Color.FromArgb((byte)Math.Clamp(alpha * MeterLook.Bar, 0, 255), c.R, c.G, c.B);

    static bool ColumnOn(string key, bool table) => key switch { "power" => MeterLook.ShowPower && !table, "season" => MeterLook.ShowSeason && !table, "deaths" => MeterLook.ShowDeaths, "dps" => MeterLook.ShowDps, "hps" => MeterLook.ShowHps, "crit" => MeterLook.ShowCrit || table, "luck" => MeterLook.ShowLuck || table, "share" => MeterLook.ShowShare, _ => MeterLook.ShowTotal };
    static double ColumnWidth(string key) => key switch { "power" => 40, "season" => 34, "deaths" => 28, "dps" => 52, "hps" => 44, "crit" => 38, "luck" => 44, "share" => 44, _ => 48 };
    static string ColumnTitle(string key) => key switch { "deaths" => "\u2620", "dps" => "DPS", "hps" => "HPS", "crit" => T("Crít.", "Crit"), "luck" => T("Suerte", "Lucky"), "share" => "%", "power" => "AS", "season" => T("Temp.", "Season"), _ => T("Daño", "Damage") };
    static readonly string[] LeastNeeded = { "power", "luck", "crit", "season", "hps", "total", "deaths", "share" };
    /// <summary>The columns that fit in <paramref name="room"/>, in the chosen order.</summary>
    static List<(string Key, double Width)> Columns(double room, double wide, bool table)
    {
        var cols = MeterLook.Order.Where(k => ColumnOn(k, table)).Select(k => (Key: k, Width: ColumnWidth(k) * wide)).ToList();
        foreach (var k in LeastNeeded) { if (cols.Sum(c => c.Width) <= room) break; cols.RemoveAll(c => c.Key == k); }
        return cols;
    }
    /// <summary>The Season Strength has its own color, so it is not taken for the ability score next to it.</summary>
    const string SeasonColor = "#D9B871";
    static string Cell(string key, in MeterView.Row r, bool dash)
    {
        string none = dash ? "–" : "";
        return key switch
        {
            "power" => r.Power > 0 ? MeterLook.Short(r.Power) : none, "season" => r.Season > 0 ? r.Season.ToString() : none, "deaths" => r.Deaths > 0 ? r.Deaths.ToString() : none, "dps" => MeterLook.Short(r.Dps), "hps" => r.Hps >= 1000 ? MeterLook.Short(r.Hps) : none,
            "crit" => r.Crit > 0 ? $"{r.Crit * 100:0}%" : none, "luck" => r.Luck > 0 ? $"{r.Luck * 100:0}%" : none, "share" => Percent(r.Share), _ => MeterLook.Short(r.Total),
        };
    }

    /// <summary>Which attempt this is and how the earlier ones went: "PULL 5 · 4 ✕", with a ✓ once the boss is dead.</summary>
    /// <summary>The version, always in sight: a shared screen or a capture says which one it is.</summary>
    static readonly string Version = "v" + Updater.Current.ToString(3);
    /// <summary>The name and the version; narrow, only the version, which takes the same room. Gives how much further right the rest goes.</summary>
    double Named(DrawingContext d, Brush dim)
    {
        bool wide = W >= 400; if (wide) Put(d, "LALA", 9.5, dim, 10, 4, 14, Bold);
        double x = wide ? 13 + Text("LALA", 9.5, dim, Bold).Width : 10; Put(d, Version, 9.5, B("#8A9099"), x, 4, 14, Bold);
        return Math.Max(0, x + Text(Version, 9.5, dim, Bold).Width + 6 - 40);
    }
    /// <summary>It gets shorter when it does not fit: "PULL 5 ✓ 2 wipes", "P5 ✓ ✕2", "P5 ✓". Without d it only measures. Gives where it ends.</summary>
    double PullTag(DrawingContext d, double x, int shorter)
    {
        if (View.Pull <= 0 || x < 0) return Math.Max(0, x);
        void Say(string s, string color, Typeface f = null) { var t = Text(s, 9.5, B(color), f ?? Bold); if (d == null) { } else if (Slim && Layout == BarsOnly) Over(d, s, 9.5, B(color), x, 4, 14, f ?? Bold); else d.DrawText(t, new Point(x, 4 + (14 - t.Height) / 2)); x += t.Width + 5; }
        Say(shorter > 0 || Slim && W < 300 ? $"P{View.Pull}" : $"PULL {View.Pull}", View.Won ? "#43D17A" : Styles.Ink);
        if (View.Won) Say("✓", "#43D17A", Symbols);
        if (shorter > 1) return x;
        if (View.Wipes > 0) Say(Slim || shorter > 0 ? $"✕{View.Wipes}" : View.Wipes == 1 ? "1 wipe" : $"{View.Wipes} wipes", "#FF8A7A");
        if (View.Kills > 0 && !View.Won) Say($"✓{View.Kills}", "#43D17A", Symbols);
        return x;
    }
    int PullLength(double x, double limit) { for (int i = 0; i < 2; i++) if (PullTag(null, x, i) <= limit) return i; return 2; }

    bool HasRecap => MeterLook.ShowRecap && View.Recap.Count > 0 && !View.ShowHistory && !View.Card && !View.Nearby;
    double RecapHeight => HasRecap ? View.Recap.Count * 16 + 8 : 0;
    double DrawRecap(DrawingContext d, double y)
    {
        if (!HasRecap) return y;
        double h = RecapHeight - 4;
        d.DrawRoundedRectangle(MeterLook.Style == 2 || Slim ? B("#121418", .82) : B("#FFFFFF", .05), null, new Rect(8, y, W - 16, h), 4, 4);
        double ty = y + 2;
        foreach (var (text, color) in View.Recap) { Put(d, text, 11, B(color), 14, ty, 16, ty < y + 3 ? Bold : Semi, max: W - 28); ty += 16; }
        return y + RecapHeight;
    }

    // Unlocked, the right edge changes the width and the bottom one how many rows fit.
    int pulling; public Action Resized;
    int EdgeAt(Point p) => Folded || MeterLook.Locked || View.Card ? 0 : p.X > W - 6 && p.Y > HeadH ? 1 : p.Y > Height - 6 && p.X < W - 6 && !View.ShowHistory ? 2 : 0;
    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (pulling == 1) { MeterLook.Widths[View.Nearby ? List : Layout] = Math.Clamp(Math.Round(p.X / 5) * 5, Slim ? 180 : 300, 1200); Refresh(); }
        else if (pulling == 2)
        {
            double each = RowsAs == Thin ? Math.Max(ThinRow, RowH) : RowH; int more = (int)Math.Round((p.Y - Height) / each);
            if (more != 0)
            {
                // In a raid showing everybody the rows get taller or shorter; otherwise more or fewer of them show.
                if (View.Raid && (MeterLook.RaidAll || RowsAs == Groups)) { MeterLook.RaidRowHeight = Math.Clamp(MeterLook.RaidRowHeight + Math.Sign(more), 14, 40); Refresh(); }
                else { MeterLook.Rows = Math.Clamp(Math.Min(MeterLook.Rows, Math.Max(3, View.Rows.Count)) + more, 3, 24); Refresh(); }
            }
        }
        else { int edge = EdgeAt(p); Cursor = edge == 1 ? System.Windows.Input.Cursors.SizeWE : edge == 2 ? System.Windows.Input.Cursors.SizeNS : null; }
    }

    static Color Lighter(Color c, int by) => Color.FromRgb((byte)Math.Min(255, c.R + by), (byte)Math.Min(255, c.G + by), (byte)Math.Min(255, c.B + by));
    static string Percent(double v) => (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>The class emblem (or the skill's icon) at the start of a row.</summary>
    void RowIcon(DrawingContext d, in MeterView.Row row, double x, double y, double s)
    {
        var c = ColorOf(row);
        if (!row.Skill && row.Class != 0 && Mask(row.Class) is { } m) { d.PushOpacityMask(m); d.DrawRectangle(B(Lighter(c, 40)), null, new Rect(x, y, s, s)); d.Pop(); }
        else if (row.Skill && IconStore.Get(row.Icon) is { } img) d.DrawImage(img, new Rect(x, y, s, s));
        else Star(d, B(c), new Point(x + s / 2, y + s / 2), s * .52);
    }
    void RowSpot(Rect box, in MeterView.Row row) { long u = row.Uuid; if (row.Skill) spots.Add((box, () => SkillClicked?.Invoke((int)u))); else spots.Add((box, () => RowClicked?.Invoke(u))); }
    /// <summary>Text readable over the game with nothing behind it: a dark copy just under it.</summary>
    void Over(DrawingContext d, string s, double size, Brush b, double x, double y, double h, Typeface f = null, bool right = false, double max = 0)
    {
        var dark = B("#000000", .85);
        Put(d, s, size, dark, x + .9, y + .9, h, f, right, max); Put(d, s, size, b, x, y, h, f, right, max);
    }

    /// <summary>A short row: bar, emblem, name, deaths, DPS and maybe the share.</summary>
    void ShortRow(DrawingContext d, in MeterView.Row row, Rect box, double top, bool share, double strength, bool over)
    {
        if (row.Down) d.PushOpacity(Faint);
        var c = ColorOf(row); var ink = B(Styles.Ink); var soft = B(over ? "#E2E5EA" : Styles.Soft); double fs = Math.Min(12, box.Height * .56) * MeterLook.TextSize, wide = Math.Max(1, MeterLook.TextSize); strength = Math.Min(1, strength * MeterLook.Bar);
        void Say(string s, double size, Brush b, double x, Typeface f, bool right = false, double max = 0) { if (over) Over(d, s, size, b, x, box.Y, box.Height, f, right, max); else Put(d, s, size, b, x, box.Y, box.Height, f, right, max); }
        d.DrawRoundedRectangle(over || MeterLook.Style == 2 ? B("#121418", over ? .38 : .78) : B("#FFFFFF", .035), null, box, 4, 4);
        double fill = Math.Clamp(row.Total / top, 0, 1);
        var bar = new LinearGradientBrush(Color.FromArgb((byte)(255 * strength), c.R, c.G, c.B), Color.FromArgb((byte)(255 * strength * (over ? .75 : .4)), c.R, c.G, c.B), 0); bar.Freeze();
        if (fill > 0) d.DrawRoundedRectangle(bar, null, new Rect(box.X, box.Y, Math.Max(3, box.Width * fill), box.Height), 4, 4);
        if (row.Me) d.DrawRoundedRectangle(null, new Pen(B(Styles.Parse(Styles.Accent), .9), 1), box, 4, 4);
        double x = box.X + 4, rx = box.Right - 6;
        if (MeterLook.ShowIcon) { double s = Math.Min(16, box.Height - 5); RowIcon(d, row, x, box.Y + (box.Height - s) / 2, s); x += s + 5; }
        x += DrawVow(d, row, x, box.Y, box.Height);
        if (share) { Say(Percent(row.Share), fs - .5, soft, rx, Semi, true); rx -= 42 * wide; }
        Say(MeterLook.Short(row.Dps), fs, ink, rx, Bold, true); rx -= 48 * wide;
        if (MeterLook.ShowDeaths && row.Deaths > 0) { var red = B(over ? "#FFFFFF" : "#FF8A8A"); if (over) d.DrawRoundedRectangle(B("#B3262E", .95), null, new Rect(rx - 24, box.Y + 2, 27, box.Height - 4), 3, 3); Say(row.Deaths.ToString(), fs - 1, red, rx, Bold, true); Put(d, "\u2620", fs, red, rx - 9, box.Y, box.Height, Symbols, right: true); rx -= 24; }
        Say(row.Name == "" ? "?" : row.Name, fs, over ? Brushes.White : B(Lighter(c, 60)), x, Semi, max: Math.Max(20, rx - x - 2 - BadRoom(row))); Bad(d, row, fs, x, rx - 2, box.Y, box.Height);
        if (row.Down) d.Pop(); RowSpot(box, row);
    }

    /// <summary>The slim top line of the small arrangements: time, DPS and the buttons.</summary>
    void SlimHead(DrawingContext d, Color accent)
    {
        bool over = Layout == BarsOnly;
        void Say(string s, double size, Brush b, double x, Typeface f, bool right = false) { if (over) Over(d, s, size, b, x, 2, 18, f, right); else Put(d, s, size, b, x, 2, 18, f, right); }
        double x = 8;
        if (Folded && (View.Nearby || View.Card))
        {
            // Minimized out of a fight: no zeros, only what there is.
            Say(Version, 9.5, B(over ? "#E2E5EA" : "#8A9099"), x, Bold); x += Text(Version, 9.5, Brushes.White, Bold).Width + 8;
            if (View.Nearby) Say(View.Rows.Count + " " + T("cerca", "nearby"), 11, B(over ? "#E2E5EA" : Styles.Soft), x, Bold);
        }
        else
        {
        if (MeterLook.ShowTimer) { string t = MeterLook.Clock(View.Seconds); Say(t, 11, B(View.Live ? Styles.Ink : Styles.Soft), x, Bold); x += Text(t, 11, Brushes.White, Bold).Width + 8; }
        Say(MeterLook.Short(View.Dps), 12.5, B(accent), x, Bold); x += Text(MeterLook.Short(View.Dps), 12.5, Brushes.White, Bold).Width + 3;
        Say("DPS", 9, B(over ? "#E2E5EA" : Styles.Soft), x, Bold);
        x += 28; PullTag(d, x, PullLength(x, W - 82));
        }
        double bx = W - 6;
        foreach (var (glyph, act, isLock) in new (string, Action, bool)[] { (Folded ? "\uE922" : "\uE921", FoldClicked, false), ("\uE713", SettingsClicked, false), (MeterLook.Locked ? "\uE72E" : "\uE785", LockClicked, true), ("\uE81C", HistoryClicked, false) })
        {
            var r = new Rect(bx - 18, 2, 18, 18); if (isLock) LockSpot = r; if (glyph is "\uE921" or "\uE922") FoldSpot = r;
            bool lit = isLock && MeterLook.Locked;
            if (lit) d.DrawRoundedRectangle(B("#F2C230", .9), null, r, 4, 4);
            Put(d, glyph, 10, lit ? B("#1A1300") : B(over ? "#E2E5EA" : Styles.Soft), r.X + 4, r.Y, r.Height, Glyphs);
            if (act != null) spots.Add((r, act));
            bx -= 19;
        }
        if (View.Fight != -1 || Environment.TickCount64 < NoticeUntil)
        {
            // An earlier fight, or what the lock just did: the small line has room for one short word.
            bool note = Environment.TickCount64 < NoticeUntil;
            var bt = Text(note ? MeterLook.Locked ? T("Bloqueado", "Locked") : T("Desbloqueado", "Unlocked") : T("volver", "back"), 9.5, B("#1A1300"), Bold);
            var br = new Rect(bx - bt.Width - 10, 3, bt.Width + 8, 16);
            d.DrawRoundedRectangle(B("#F2C230"), null, br, 4, 4); d.DrawText(bt, new Point(br.X + 4, br.Y + (16 - bt.Height) / 2));
            if (!note) spots.Add((br, () => BackClicked?.Invoke()));
        }
    }

    void DrawGroups(DrawingContext d, double y)
    {
        var gs = ByGroup(); int cols = GroupColumns(gs.Count); double gap = 8, cw = (W - 12 - gap * (cols - 1)) / cols;
        double top = Math.Max(1, View.Rows.Count > 0 ? View.Rows.Max(r => r.Total) : 1), rh = RowH;
        for (int i = 0; i < gs.Count; i += cols)
        {
            var line = gs.Skip(i).Take(cols).ToList();
            for (int k = 0; k < line.Count; k++)
            {
                var (g, rows) = line[k]; double x = 6 + k * (cw + gap);
                bool mine = rows.Any(r => r.Me);
                Put(d, g == 0 ? gs.Count == 1 ? T("Grupo", "Group") : T("Sin grupo", "No group") : T($"Grupo {g}", $"Group {g}"), 10.5, B(mine ? Styles.Accent : Styles.Ink), x + 3, y, GroupTitle - 2, Bold);
                Put(d, MeterLook.Short(rows.Sum(r => r.Dps)) + "  ·  " + Percent(rows.Sum(r => r.Share)), 10.5, B(Styles.Soft), x + cw - 6, y, GroupTitle - 2, Semi, right: true);
                for (int j = 0; j < rows.Count; j++) ShortRow(d, rows[j], new Rect(x, y + GroupTitle + j * rh + 1, cw, rh - 2), top, true, .47, false);
            }
            y += GroupTitle + line.Max(g => g.Rows.Count) * rh + 6;
        }
    }

    void DrawTable(DrawingContext d, double y, int n)
    {
        var soft = B(Styles.Soft); var ink = B(Styles.Ink); double rh = RowH, fs = Math.Min(12, rh * .54) * MeterLook.TextSize;
        // Columns in the chosen order; the name takes what is left.
        double wide = Math.Max(1, MeterLook.TextSize);
        var cols = Columns(W - 150, wide, true);
        double rx = W - 10;
        for (int k = cols.Count - 1; k >= 0; k--) { Put(d, ColumnTitle(cols[k].Key), 9.5, soft, rx, y, TableHead - 2, cols[k].Key == "deaths" ? Symbols : Bold, right: true); rx -= cols[k].Width; }
        Put(d, T("Jugador", "Player"), 9.5, soft, 10, y, TableHead - 2, Bold);
        y += TableHead;
        for (int i = 0; i < n; i++)
        {
            var row = View.Rows[i + scroll]; var c = ColorOf(row); var box = new Rect(6, y, W - 12, rh); if (row.Down) d.PushOpacity(Faint);
            if (row.Me) d.DrawRectangle(B(Styles.Parse(Styles.Accent), .13), null, box);
            else if (MeterLook.Style == 2) d.DrawRectangle(B("#121418", .78), null, box);
            else if (i % 2 == 1) d.DrawRectangle(B("#FFFFFF", .025), null, box);
            d.DrawRectangle(B("#FFFFFF", .055), null, new Rect(box.X, y, box.Width, 1));
            d.DrawRectangle(B(c), null, new Rect(box.X, y + 3, 2.5, rh - 6));
            double x = box.X + 7;
            if (MeterLook.ShowRank && View.Raid) { Put(d, (i + scroll + 1).ToString(), fs - 1.5, soft, x + 13, y, rh, Semi, right: true); x += 18; }
            if (MeterLook.ShowIcon) { double s = Math.Min(16, rh - 6); RowIcon(d, row, x, y + (rh - s) / 2, s); x += s + 5; }
            x += DrawVow(d, row, x, y, rh);
            rx = W - 10;
            for (int k = cols.Count - 1; k >= 0; k--) { string key = cols[k].Key, v = Cell(key, row, true); Put(d, v, fs, v == "–" ? B("#6E737C") : key switch { "dps" => ink, "hps" => B(Lit(row, "#5BE08A")), "deaths" => B("#EE6B6B"), _ => soft }, rx, y, rh, key == "dps" ? Bold : Semi, right: true); rx -= cols[k].Width; }
            Put(d, row.Name == "" ? "?" : row.Name, fs, B(Lighter(c, 60)), x, y, rh, Semi, max: Math.Max(20, rx - x - BadRoom(row))); Bad(d, row, fs, x, rx, y, rh);
            if (row.Down) d.Pop(); RowSpot(box, row); y += rh;
        }
    }

    void DrawThin(DrawingContext d, double y, int n)
    {
        double rh = Math.Max(ThinRow, RowH), top = Math.Max(1, View.Rows.Count > 0 ? View.Rows[0].Total : 1); var soft = B(Styles.Soft); var ink = B(Styles.Ink);
        for (int i = 0; i < n; i++)
        {
            var row = View.Rows[i + scroll]; var c = ColorOf(row); var box = new Rect(6, y, W - 12, rh - 2); double th = rh - 8, x = box.X + 4, rx = box.Right - 4; if (row.Down) d.PushOpacity(Faint);
            if (MeterLook.Style == 2) d.DrawRoundedRectangle(B("#121418", .78), null, box, 4, 4);
            if (MeterLook.ShowIcon) { double s = Math.Min(16, th - 2); RowIcon(d, row, x, y + (th - s) / 2, s); x += s + 5; }
            x += DrawVow(d, row, x, y, th);
            if (MeterLook.ShowTotal) { Put(d, MeterLook.Short(row.Total), 11, soft, rx, y, th, Semi, right: true); rx -= 48; }
            if (MeterLook.ShowShare) { Put(d, Percent(row.Share), 11, soft, rx, y, th, Semi, right: true); rx -= 44; }
            Put(d, MeterLook.Short(row.Dps), 12, ink, rx, y, th, Bold, right: true); rx -= 50;
            if (MeterLook.ShowDeaths && row.Deaths > 0) { var red = B("#EE6B6B"); Put(d, row.Deaths.ToString(), 11, red, rx, y, th, Bold, right: true); Put(d, "\u2620", 12, red, rx - 9, y, th, Symbols, right: true); rx -= 26; }
            Put(d, row.Name == "" ? "?" : row.Name, 12, row.Me && !row.Down ? B(Styles.Accent) : ink, x, y, th, Semi, max: Math.Max(20, rx - x - BadRoom(row))); Bad(d, row, 12, x, rx, y, th);
            var track = new Rect(box.X + 4, y + rh - 7, box.Width - 8, 3);
            d.DrawRoundedRectangle(B("#FFFFFF", .08), null, track, 1.5, 1.5);
            d.DrawRoundedRectangle(B(c), null, new Rect(track.X, track.Y, Math.Max(3, track.Width * Math.Clamp(row.Total / top, 0, 1)), 3), 1.5, 1.5);
            if (row.Down) d.Pop(); RowSpot(box, row); y += rh;
        }
    }

    void DrawShort(DrawingContext d, double y, int n)
    {
        double rh = RowH, top = Math.Max(1, View.Rows.Count > 0 ? View.Rows[0].Total : 1); bool over = Layout == BarsOnly;
        for (int i = 0; i < n; i++, y += rh) ShortRow(d, View.Rows[i + scroll], new Rect(over ? 2 : 4, y + 1, W - (over ? 4 : 8), rh - 2), top, over, over ? .85 : .47, over);
    }

    /// <summary>Made-up raid for the previews: 20 players in 4 groups.</summary>
    public static MeterView RaidSample()
    {
        string[] names = { "Lala", "Kuro", "Nappo", "Toru", "Sora", "Mimi", "Rin", "Haru", "Yuki", "Nao", "Aki", "Ren", "Kai", "Momo", "Taro", "Hina", "Jun", "Emi", "Shin", "Uta" };
        int[] cls = { 1, 2, 11, 4, 2, 1, 11, 4, 2, 1, 11, 9, 12, 4, 9, 12, 5, 13, 5, 13 };
        var v = new MeterView { Raid = true, Boss = "Lampsis", BossLife = .62, BossKill = 140, BossEnrage = 390, BossEnrageTotal = 480, BossLifeAtEnrage = .09, Seconds = 222, Live = true, Empty = false, Ping = 42, Fps = 90, Doing = new("Kai", 12, false, 3395163, 2, 3.5, .94, -1), CastName = "Triple Light Blade Cleave" };
        double sum = 0; var dps = names.Select((_, i) => { double x = 92000 * Math.Pow(.925, i); sum += x; return x; }).ToArray();
        string[] icons = { "resonance_skill/skill_aoyi_skill_icon_100.png", "resonance_skill/skill_aoyi_skill_icon_018.png", "resonance_skill/skill_aoyi_skill_icon_026.png", "resonance_skill/skill_aoyi_skill_icon_099.png" };
        for (int i = 0; i < names.Length; i++)
            v.Rows.Add(new(i + 1, names[i], cls[i], 31000 - i * 250, i is 6 or 14 ? 1 : 0, dps[i], cls[i] is 5 or 13 ? 14200 - i * 200 : 0, dps[i] / sum, (long)(dps[i] * 222), i == 0, false, "",
                new[] { (icons[i % 4], "", i % 3 == 1 ? 24.0 + i : 0, 5 - i % 3), (icons[(i + 1) % 4], "", i % 4 == 2 ? 51.0 : 0, 4) }, i * 7 % 4 + 1, .62 - i * .015, .31 + i % 5 * .03));
        v.Dps = sum; v.Total = (long)(sum * 222);
        Extras(v, ("Toru", 2), ("Nappo", 1), ("Sora", 1));
        return v;
    }
}
