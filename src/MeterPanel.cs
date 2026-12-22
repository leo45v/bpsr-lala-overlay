using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>How the damage meter looks and counts. Saved in medidor.txt.</summary>
public static class MeterLook
{
    public static bool On, Locked, SoloSkills, ClearOnZone = true, SaveFights = true, KeepPlayers;
    public static int Targets = Meter.All, Whose = 2, Keep = 4, Between = 0, Style = 0, Rows = 10, Refresh = 2;
    public static bool ShowPower = true, ShowDeaths = true, ShowDps = true, ShowHps = true, ShowShare = true, ShowTotal = true;
    public static bool ShowIcon = true, ShowTimer = true, ShowBoss = true, ShowFooter = true, ShowImagines = true;
    public static double Width = 420, Scale = 1, Opacity = 1, RowHeight = 24, Left = double.NaN, Top = double.NaN, DetailLeft = double.NaN, DetailTop = double.NaN;
    public static readonly int[] RefreshMs = { 50, 100, 250, 500, 1000 };
    /// <summary>Combat detection: what keeps you in combat (see <see cref="Meter.CombatBy"/>) and how long after the last hit.</summary>
    public static int Combat, After = 1;
    public static readonly double[] AfterSeconds = { 5, 8, 10, 20, 30, 60 };
    static void ApplyCombat() { Meter.CombatBy = Combat; Meter.Pause = AfterSeconds[Math.Clamp(After, 0, AfterSeconds.Length - 1)]; }
    public static readonly double[] KeepSeconds = { 10, 30, 60, 120, double.MaxValue };
    public static int Version;

    static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "medidor.txt");
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Load()
    {
        try
        {
            if (!System.IO.File.Exists(File)) return;
            foreach (var l in System.IO.File.ReadAllLines(File))
            {
                int i = l.IndexOf('='); if (i <= 0) continue;
                string k = l[..i], v = l[(i + 1)..];
                bool B() => v == "1"; int I() => int.TryParse(v, out int x) ? x : 0; double D() => double.TryParse(v, NumberStyles.Float, Inv, out double x) ? x : double.NaN;
                switch (k)
                {
                    case "on": On = B(); break; case "locked": Locked = B(); break; case "solo": SoloSkills = B(); break; case "clear": ClearOnZone = B(); break; case "save": SaveFights = B(); break; case "players": KeepPlayers = B(); break;
                    case "targets": Targets = Math.Clamp(I(), 0, 2); break; case "whose": Whose = Math.Clamp(I(), 0, 2); break; case "keep": Keep = Math.Clamp(I(), 0, 4); break;
                    case "between": Between = Math.Clamp(I(), 0, 1); break; case "style": Style = Math.Clamp(I(), 0, 3); break; case "rows": Rows = Math.Clamp(I(), 3, 24); break; case "refresh": Refresh = Math.Clamp(I(), 0, 4); break;
                    case "power": ShowPower = B(); break; case "deaths": ShowDeaths = B(); break; case "dps": ShowDps = B(); break; case "hps": ShowHps = B(); break; case "share": ShowShare = B(); break; case "total": ShowTotal = B(); break;
                    case "icon": ShowIcon = B(); break; case "timer": ShowTimer = B(); break; case "boss": ShowBoss = B(); break; case "footer": ShowFooter = B(); break; case "imagines": ShowImagines = B(); break;
                    case "scale": if (D() is >= .5 and <= 2 and var s) Scale = s; break; case "width": if (D() is >= 300 and <= 800 and var wd) Width = wd; break; case "opacity": if (D() is >= .2 and <= 1 and var o) Opacity = o; break; case "row": if (D() is >= 18 and <= 40 and var r) RowHeight = r; break;
                    case "combat": Combat = Math.Clamp(I(), 0, 2); break; case "after": After = Math.Clamp(I(), 0, 5); break;
                    case "left": Left = D(); break; case "top": Top = D(); break; case "dleft": DetailLeft = D(); break; case "dtop": DetailTop = D(); break;
                }
            }
        }
        catch { }
        finally { ApplyCombat(); }
    }
    public static void Save()
    {
        Version++; ApplyCombat();
        string B(bool b) => b ? "1" : "0"; string D(double d) => d.ToString("0.###", Inv);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File));
            System.IO.File.WriteAllLines(File, new[]
            {
                "on=" + B(On), "locked=" + B(Locked), "solo=" + B(SoloSkills), "clear=" + B(ClearOnZone), "save=" + B(SaveFights), "players=" + B(KeepPlayers), "targets=" + Targets, "whose=" + Whose, "keep=" + Keep, "between=" + Between, "style=" + Style, "rows=" + Rows, "refresh=" + Refresh, "combat=" + Combat, "after=" + After,
                "power=" + B(ShowPower), "deaths=" + B(ShowDeaths), "dps=" + B(ShowDps), "hps=" + B(ShowHps), "share=" + B(ShowShare), "total=" + B(ShowTotal),
                "icon=" + B(ShowIcon), "timer=" + B(ShowTimer), "boss=" + B(ShowBoss), "footer=" + B(ShowFooter), "imagines=" + B(ShowImagines),
                "scale=" + D(Scale), "width=" + D(Width), "opacity=" + D(Opacity), "row=" + D(RowHeight), "left=" + D(Left), "top=" + D(Top), "dleft=" + D(DetailLeft), "dtop=" + D(DetailTop),
            });
        }
        catch { }
    }

    /// <summary>Numbers the way game meters show them: 1.04M, 46.25K.</summary>
    public static string Short(double v)
    {
        double a = Math.Abs(v);
        return a >= 1e9 ? (v / 1e9).ToString(a >= 1e11 ? "0" : a >= 1e10 ? "0.0" : "0.00", Inv) + "B"
            : a >= 1e6 ? (v / 1e6).ToString(a >= 1e8 ? "0" : a >= 1e7 ? "0.0" : "0.00", Inv) + "M"
            : a >= 1e3 ? (v / 1e3).ToString(a >= 1e5 ? "0" : a >= 1e4 ? "0.0" : "0.00", Inv) + "K"
            : v.ToString("0", Inv);
    }
    public static string Clock(double s) => s >= 3600 ? $"{(int)s / 3600}:{(int)s / 60 % 60:00}:{(int)s % 60:00}" : $"{(int)s / 60}:{(int)s % 60:00}";
}

/// <summary>What the meter shows at one moment, copied out of the fight so it can be drawn without holding anything.</summary>
public sealed class MeterView
{
    public record struct Row(long Uuid, string Name, int Class, long Power, long Deaths, double Dps, double Hps, double Share, long Total, bool Me, bool Skill, string Icon, (string Icon, string Name, double Left, int Tier)[] Imagines = null);
    /// <summary>Seconds to kill the boss at the recent pace and to its enrage (-1: not known), and its life when the enrage comes (-1: not known).</summary>
    public double BossKill = -1, BossEnrage = -1, BossLifeAtEnrage = -1, BossEnrageTotal;
    public string Boss = ""; public double BossLife = -1, Seconds, Dps, LiveDps; public bool Nearby; public long Total; public bool Live, Old, Empty = true, Card;
    public int Fight = -1; // -1 the current one, otherwise its place in the list of past fights
    public readonly List<Row> Rows = new();
    // Between fights: the card of the session.
    public int Bosses, Fights; public double BestDps, InCombat; public string MyName = ""; public int MyClass; public long MyPower, MyLevel, MySeason; public double MyGs;
    /// <summary>Ping to the game server in ms (-1: not known).</summary>
    public int Ping = -1;
    public readonly List<(string Boss, DateTime When, double Seconds, double Dps, int Index)> History = new();
    public bool ShowHistory;
}

/// <summary>
/// The meter over the game: a header with the time, DPS and damage, the boss, one row per player with a bar in its class color, and a total.
/// Drawn by hand, so it costs almost nothing to repaint many times a second.
/// </summary>
public sealed class MeterPanel : FrameworkElement
{
    public MeterView View = new();
    public Action<long> RowClicked; public Action<int> FightClicked; public Action HistoryClicked, LockClicked, ResetClicked, SettingsClicked, Drag;
    static double W => MeterLook.Width;
    const double Head = 46, BossH = 22, Foot = 22;
    static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
        Semi = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
        Normal = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
        Glyphs = new(new FontFamily("Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
        Symbols = new(new FontFamily("Segoe UI Symbol"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    static readonly Dictionary<int, ImageBrush> masks = new();
    readonly List<(Rect Box, Action Do)> spots = new();
    double dpi = 1;

    public MeterPanel() { Width = W; ClipToBounds = false; }


    static SolidColorBrush B(string hex, double a = 1) { var c = Styles.Parse(hex); c.A = (byte)(255 * a); var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static SolidColorBrush B(Color c, double a = 1) { c.A = (byte)(255 * a); var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static ImageBrush Mask(int cls)
    {
        if (masks.TryGetValue(cls, out var m)) return m;
        try { var b = new BitmapImage(); b.BeginInit(); b.StreamSource = typeof(App).Assembly.GetManifestResourceStream($"clases.c{cls}.png"); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 48; b.EndInit(); b.Freeze(); m = new ImageBrush(b) { Stretch = Stretch.Uniform }; m.Freeze(); } catch { m = null; }
        return masks[cls] = m;
    }
    public static Color ColorOf(int cls) => cls == 0 ? Styles.Parse("#9AA3AE") : App.ClassColor(cls);

    FormattedText Text(string s, double size, Brush b, Typeface f = null) => new(s ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f ?? Semi, size, b, dpi);
    void Put(DrawingContext d, string s, double size, Brush b, double x, double y, double h, Typeface f = null, bool right = false, double max = 0, bool center = false)
    {
        var t = Text(s, size, b, f); if (max > 0) { t.MaxTextWidth = max; t.Trimming = TextTrimming.CharacterEllipsis; t.MaxLineCount = 1; }
        d.DrawText(t, new Point(right ? x - t.Width : center ? x - t.Width / 2 : x, y + (h - t.Height) / 2));
    }

    int RowsShown => View.ShowHistory ? Math.Min(View.History.Count + 1, Math.Max(MeterLook.Rows, 6)) : View.Card ? 0 : Math.Min(View.Rows.Count, MeterLook.Rows);
    /// <summary>Where the lock is: while locked, only that spot still takes the mouse.</summary>
    public Rect LockSpot;
    public long NoticeUntil;
    public Action BackClicked; public Action<int> SkillClicked;
    public void Refresh() { Width = W; Height = Measure(); InvalidateVisual(); }
    double Measure()
    {
        double h = Head + (MeterLook.ShowBoss && View.Boss != "" && !View.ShowHistory && !View.Card ? BossH : 0);
        if (View.Card) return h - 26 + 64 + (View.MyName != "" ? 54 : 0);
        h += Math.Max(1, RowsShown) * (View.ShowHistory ? 34 : MeterLook.RowHeight) + 4;
        if (MeterLook.ShowFooter && !View.ShowHistory) h += Foot;
        return h;
    }

    protected override void OnRender(DrawingContext d)
    {
        dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        spots.Clear();
        var accent = Styles.Parse(Styles.Accent);
        double h = Measure();
        int style = MeterLook.Style;
        // The four looks: Original (dark glass), Sólido (opaque, square), Flotante (no frame, rows float), Neón (dark with glowing edges).
        Brush back = style switch { 1 => B("#15171B", .97), 2 => Brushes.Transparent, 3 => B("#0B0C12", .9), _ => B("#121418", .86) };
        Pen edge = style switch { 2 => null, 3 => new Pen(B(accent, .85), 1.2), _ => new Pen(B("#FFFFFF", .08), 1) };
        double radius = style == 1 ? 3 : 8;
        d.DrawRoundedRectangle(back, edge, new Rect(0, 0, W, h), radius, radius);

        // Header: time, DPS and damage in big numbers, the buttons on the right.
        var ink = B(Styles.Ink); var soft = B(Styles.Soft); var dim = B("#6E737C");
        if (style == 2) d.DrawRoundedRectangle(B("#121418", .82), null, new Rect(0, 0, W, Head - 2), 8, 8);
        Put(d, "LALA", 9.5, dim, 10, 4, 14, Bold);
        if (MeterLook.ShowTimer && !View.Card) Put(d, (View.Live ? "" : "") + MeterLook.Clock(View.Seconds), 10.5, View.Live ? ink : soft, 40, 4, 14, Bold);
        if (View.Old) Put(d, T("ÚLTIMO", "LAST"), 9, B("#F2C230"), 80, 4, 14, Bold);
        // Looking at an earlier fight: say so, and a click goes back to the live one.
        if (View.Fight != -1 && !View.ShowHistory)
        {
            // If a fight is going on meanwhile, in red with its DPS.
            bool live = View.LiveDps > 0;
            var bt = Text(live ? T($"● EN VIVO {MeterLook.Short(View.LiveDps)} DPS · volver", $"● LIVE {MeterLook.Short(View.LiveDps)} DPS · back") : T("ANTERIOR · volver al vivo", "EARLIER · back to live"), 9.5, live ? Brushes.White : B("#1A1300"), Bold);
            var br = new Rect(78, 3, bt.Width + 10, 16);
            d.DrawRoundedRectangle(live ? B("#E04848") : B("#F2C230"), null, br, 4, 4); d.DrawText(bt, new Point(br.X + 5, br.Y + (16 - bt.Height) / 2));
            spots.Add((br, () => BackClicked?.Invoke()));
        }
        if (View.Card) { }
        else if (View.Nearby)
        {
            var cnt = Text(View.Rows.Count.ToString(), 19, B(accent), Bold); d.DrawText(cnt, new Point(10, 18));
            Put(d, T("CERCA · sin pelea · clic para ver su equipo", "NEARBY · no fight · click to see gear"), 9.5, soft, 10 + cnt.Width + 4, 24, 14, Bold);
        }
        else
        {
            var big = Text(MeterLook.Short(View.Dps), 19, B(accent), Bold); d.DrawText(big, new Point(10, 18));
            double x = 10 + big.Width + 3; Put(d, "DPS", 9.5, soft, x, 24, 14, Bold); x += 26;
            var dmg = Text(MeterLook.Short(View.Total), 19, ink, Bold); d.DrawText(dmg, new Point(x, 18));
            Put(d, T("DAÑO", "DMG"), 9.5, soft, x + dmg.Width + 3, 24, 14, Bold);
        }
        double bx = W - 8;
        foreach (var (glyph, tip, act, lit) in new (string, string, Action, bool)[] { ("\uE713", "", SettingsClicked, false), ("\uE72C", "", ResetClicked, false), (MeterLook.Locked ? "\uE72E" : "\uE785", "", LockClicked, MeterLook.Locked), ("\uE81C", "", HistoryClicked, View.ShowHistory) })
        {
            var r = new Rect(bx - 20, 3, 20, 18);
            bool isLock = act == LockClicked && act != null;
            if (isLock) LockSpot = r;
            if (isLock && lit) d.DrawRoundedRectangle(B("#F2C230", .9), null, r, 4, 4);
            else if (lit) d.DrawRoundedRectangle(B(accent, .25), null, r, 4, 4);
            Put(d, glyph, 11, isLock && lit ? B("#1A1300") : lit ? B(accent) : soft, r.X + 4.5, r.Y, r.Height, Glyphs);
            if (act != null) spots.Add((r, act));
            bx -= 22;
        }
        // The ping to the game server: bars and ms, green when low.
        if (View.Ping >= 0)
        {
            var pc = B(View.Ping < 100 ? "#43D17A" : View.Ping < 200 ? "#F2C230" : "#FF7A6B");
            var pt = Text($"{View.Ping} ms", 10, pc, Bold); double px = bx - 4 - pt.Width;
            d.DrawText(pt, new Point(px, 3 + (18 - pt.Height) / 2));
            int lit = View.Ping < 100 ? 4 : View.Ping < 200 ? 3 : View.Ping < 300 ? 2 : 1;
            for (int i = 0; i < 4; i++) { double bh = 3 + i * 2.2; d.DrawRectangle(i < lit ? pc : B("#FFFFFF", .15), null, new Rect(px - 22 + i * 4.5, 17 - bh, 3, bh)); }
        }
        // For a moment after locking or unlocking, say what it does.
        if (Environment.TickCount64 < NoticeUntil)
        {
            var nt = Text(MeterLook.Locked ? T("Bloqueado: los clics pasan al juego", "Locked: clicks go to the game") : T("Desbloqueado", "Unlocked"), 10, B("#1A1300"), Bold);
            var nr = new Rect(bx - nt.Width - 12, 3, nt.Width + 10, 18);
            d.DrawRoundedRectangle(B("#F2C230"), null, nr, 4, 4); d.DrawText(nt, new Point(nr.X + 5, nr.Y + (18 - nt.Height) / 2));
        }
        double y = Head;

        if (View.Card) { Card(d, y - 26, accent); return; } // no fight numbers on the card: it starts right under the top line
        if (View.ShowHistory) { History(d, y, accent); return; }

        // The boss and how much life it has.
        if (MeterLook.ShowBoss && View.Boss != "")
        {
            var r = new Rect(8, y, W - 16, BossH - 4);
            d.DrawRoundedRectangle(B("#3A1E22", .75), null, r, 4, 4);
            if (View.BossLife >= 0) d.DrawRoundedRectangle(B("#B3343F", .75), null, new Rect(r.X, r.Y, r.Width * View.BossLife, r.Height), 4, 4);
            // Time left to the enrage: a white mark with a soft glow that moves left over the life bar as the time runs out
            // (life to the left of it: ahead of the enrage; to the right: behind).
            if (View.BossEnrage >= 0 && View.BossEnrageTotal > 0)
            {
                double left = Math.Clamp(View.BossEnrage / View.BossEnrageTotal, 0, 1), mx = r.X + r.Width * left;
                var white = left < .15 ? Color.FromRgb(0xFF, 0x8A, 0x8A) : Colors.White;
                var glow = new LinearGradientBrush(Color.FromArgb(0, white.R, white.G, white.B), Color.FromArgb(70, white.R, white.G, white.B), 0);
                double gw = Math.Min(9, mx - r.X);
                if (gw > 0) d.DrawRectangle(glow, null, new Rect(mx - gw, r.Y, gw, r.Height));
                d.DrawRoundedRectangle(new SolidColorBrush(white), null, new Rect(mx - 1.25, r.Y + 1, 2.5, r.Height - 2), 1.2, 1.2);
            }
            double right = r.Right - 6;
            if (View.BossLife >= 0) { Put(d, (View.BossLife * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%", 11, ink, right, r.Y, r.Height, Bold, right: true); right -= 46; }
            // Time to kill at the recent pace; red when the enrage comes first.
            if (View.BossKill >= 0)
            {
                bool late = View.BossEnrage >= 0 && View.BossKill > View.BossEnrage;
                string kill = MeterLook.Clock(View.BossKill); var kb = late ? B("#FF8A8A") : ink;
                Put(d, kill, 10.5, kb, right, r.Y, r.Height, Semi, right: true);
                // A plain stopwatch outline before it (the emoji looked like a colored blob).
                double cx = right - kill.Length * 6.3 - 8, cy = r.Y + r.Height / 2 + .5; var pen = new Pen(kb, 1.2);
                d.DrawEllipse(null, pen, new Point(cx, cy), 4.2, 4.2);
                d.DrawLine(pen, new Point(cx, cy), new Point(cx, cy - 2.6));
                d.DrawLine(pen, new Point(cx - 1.6, cy - 6), new Point(cx + 1.6, cy - 6));
                right = cx - 10;
            }
            Put(d, View.Boss, 11, ink, r.X + 6, r.Y, r.Height, Semi, max: Math.Max(30, right - r.X - 10));
            y += BossH;
        }

        // The rows: a bar as long as the share of the best, in the class color.
        double rh = MeterLook.RowHeight, top = View.Rows.Count > 0 ? Math.Max(1, View.Rows[0].Total) : 1;
        int n = RowsShown;
        if (n == 0) Put(d, View.Nearby ? T("Nadie cerca todavía", "Nobody nearby yet") : View.Empty ? T("Sin combate todavía", "No fight yet") : T("Nadie cuenta con este filtro", "Nobody counts with this filter"), 11.5, soft, 12, y + 2, rh);
        // More rows than fit: the mouse wheel moves the list.
        scroll = Math.Clamp(scroll, 0, Math.Max(0, View.Rows.Count - n));
        for (int i = 0; i < n; i++)
        {
            var row = View.Rows[i + scroll];
            var c = ColorOf(row.Class);
            var box = new Rect(6, y + 1, W - 12, rh - 2);
            d.DrawRoundedRectangle(B("#FFFFFF", style == 2 ? .0 : .035), null, box, 4, 4);
            if (style == 2) d.DrawRoundedRectangle(B("#121418", .78), null, box, 4, 4);
            double fill = Math.Clamp(row.Total / top, 0, 1);
            var grad = new LinearGradientBrush(Color.FromArgb((byte)(style == 3 ? 150 : 120), c.R, c.G, c.B), Color.FromArgb((byte)(style == 3 ? 70 : 40), c.R, c.G, c.B), 0); grad.Freeze();
            if (fill > 0) d.DrawRoundedRectangle(grad, null, new Rect(box.X, box.Y, Math.Max(3, box.Width * fill), box.Height), 4, 4);
            if (style == 3 && fill > 0) d.DrawRectangle(B(c), null, new Rect(box.X + box.Width * fill - 2, box.Y + 2, 2, box.Height - 4));
            if (row.Me) d.DrawRoundedRectangle(null, new Pen(B(accent, .9), 1), box, 4, 4);
            double cx = box.X + 4;
            if (MeterLook.ShowIcon)
            {
                double s = rh - 8;
                if (!row.Skill && Mask(row.Class) is { } m && row.Class != 0) { d.PushOpacityMask(m); d.DrawRectangle(B(Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40))), null, new Rect(cx, box.Y + (box.Height - s) / 2, s, s)); d.Pop(); }
                else if (row.Skill && IconStore.Get(row.Icon) is { } img) d.DrawImage(img, new Rect(cx, box.Y + (box.Height - s) / 2, s, s));
                else d.DrawEllipse(B(c, .8), null, new Point(cx + s / 2, box.Y + box.Height / 2), s / 3, s / 3);
                cx += s + 5;
            }
            // The imagines, always in two fixed places right after the class, so they line up from row to row (DPS Dayo style):
            // the tier as a number in the corner, dark with the seconds left while they come back, a green edge when ready.
            if (MeterLook.ShowImagines && !View.Rows.All(x => x.Skill))
            {
                double s = rh - 6;
                for (int k = 0; k < 2; k++)
                {
                    var r = new Rect(cx + k * (s + 7), box.Y + 3, s, s);
                    if (row.Imagines == null || k >= row.Imagines.Length) { d.DrawRoundedRectangle(B("#FFFFFF", .04), new Pen(B("#FFFFFF", .08), 1), r, 3, 3); continue; }
                    var im = row.Imagines[k];
                    d.DrawRoundedRectangle(B("#000000", .5), null, r, 3, 3);
                    if (IconStore.Get(im.Icon) is { } pic) { d.PushClip(new RectangleGeometry(r, 3, 3)); d.DrawImage(pic, r); d.Pop(); }
                    else Put(d, im.Name.Length > 0 ? im.Name[..1] : "?", s * .5, soft, r.X + s / 2, r.Y, s, Bold, center: true);
                    if (im.Left > 0)
                    {
                        d.DrawRoundedRectangle(B("#000000", .45), new Pen(B("#F2C230", .6), 1), r, 3, 3);
                        Put(d, ((int)Math.Ceiling(im.Left)).ToString(), s * .44, ink, r.X + s / 2, r.Y - s * .08, s, Bold, center: true);
                    }
                    else d.DrawRoundedRectangle(null, new Pen(B("#5BE08A", .95), 1.3), r, 3, 3);
                    if (im.Tier >= 0)
                    {
                        // Big enough to read at a glance: it sticks out of the corner.
                        var tb = new Rect(r.Right - s * .38, r.Bottom - s * .5, s * .62, s * .64);
                        d.DrawRoundedRectangle(B("#F2C230"), new Pen(B("#1A1300"), 1.2), tb, 3, 3);
                        Put(d, im.Tier.ToString(), s * .58, B("#1A1300"), tb.X + tb.Width / 2, tb.Y - s * .02, tb.Height, Bold, center: true);
                    }
                }
                cx += 2 * (s + 7) + 4;
            }
            // Columns from the right, each one always in its place: total, share, healing, DPS, deaths and power.
            double rx = box.Right - 6; double fs = Math.Min(12, rh * .5);
            void Col(bool show, string s, Brush b, double width, Typeface f = null) { if (!show) return; Put(d, s, fs, b, rx, box.Y, box.Height, f ?? Semi, right: true); rx -= width; }
            if (View.Nearby)
            {
                // Out of a fight: power and the average level of the gear.
                Put(d, row.Total > 0 ? T($"Nv. {row.Total}", $"Lv. {row.Total}") : "", fs, B(accent), rx, box.Y, box.Height, Bold, right: true); rx -= 54;
                if (row.Power > 0) Put(d, row.Power.ToString("N0", CultureInfo.InvariantCulture), fs - .5, soft, rx, box.Y, box.Height, Semi, right: true);
                else if (row.Total == 0) Put(d, T("sin datos", "no data"), fs - 1.5, dim, rx + 54, box.Y, box.Height, Semi, right: true);
                rx -= 56;
                Put(d, row.Name == "" ? "?" : row.Name, fs, B(Color.FromRgb((byte)Math.Min(255, c.R + 60), (byte)Math.Min(255, c.G + 60), (byte)Math.Min(255, c.B + 60))), cx, box.Y, box.Height, Semi, max: Math.Max(20, rx - cx - 4));
                long nu = row.Uuid; spots.Add((box, () => RowClicked?.Invoke(nu)));
                y += rh; continue;
            }
            Col(MeterLook.ShowTotal, MeterLook.Short(row.Total), soft, 46);
            Col(MeterLook.ShowShare, (row.Share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%", soft, 42);
            Col(MeterLook.ShowHps, row.Hps >= 1000 ? MeterLook.Short(row.Hps) : "", B("#5BE08A"), 42);
            Col(MeterLook.ShowDps, MeterLook.Short(row.Dps), ink, 52, Bold);
            if (MeterLook.ShowDeaths)
            {
                if (row.Deaths > 0) { Put(d, "\u2620", fs, B("#EE6B6B"), rx - 24, box.Y, box.Height, Symbols); Put(d, row.Deaths.ToString(), fs - 1, B("#EE6B6B"), rx - 10, box.Y, box.Height, Bold); }
                rx -= 28;
            }
            // Power only when the name still has room: in a narrow meter the name matters more.
            if (MeterLook.ShowPower && rx - 40 - cx >= 64) { if (row.Power > 0) Put(d, MeterLook.Short(row.Power), fs - 1.5, dim, rx, box.Y, box.Height, Semi, right: true); rx -= 40; }
            Put(d, row.Name == "" ? "?" : row.Name, fs, row.Skill ? ink : B(Color.FromRgb((byte)Math.Min(255, c.R + 60), (byte)Math.Min(255, c.G + 60), (byte)Math.Min(255, c.B + 60))), cx, box.Y, box.Height, Semi, max: Math.Max(20, rx - cx - 4));
            long u = row.Uuid; if (!row.Skill) spots.Add((box, () => RowClicked?.Invoke(u))); else spots.Add((box, () => SkillClicked?.Invoke((int)u)));
            if (i == n - 1 && View.Rows.Count > n)
            {
                // Where the list is: a thin bar on the edge, like the rest of the app.
                double all = n * rh, start = y + rh - all, len = Math.Max(14, all * n / View.Rows.Count), at = start + (all - len) * scroll / Math.Max(1, View.Rows.Count - n);
                d.DrawRoundedRectangle(B("#FFFFFF", .05), null, new Rect(W - 4, start + 2, 2.5, all - 4), 1.25, 1.25);
                d.DrawRoundedRectangle(B("#FFFFFF", .32), null, new Rect(W - 4, at + 2, 2.5, len - 4), 1.25, 1.25);
            }
            y += rh;
        }
        y = h - (MeterLook.ShowFooter ? Foot : 0);
        if (MeterLook.ShowFooter)
        {
            d.DrawRectangle(B("#FFFFFF", .06), null, new Rect(8, y, W - 16, 1));
            Put(d, (View.Rows.Count > RowsShown && !View.ShowHistory ? $"{scroll + 1}–{scroll + RowsShown} {T("de", "of")} " : "") + View.Rows.Count + " " + (View.Rows.Count > 0 && View.Rows.All(x => x.Skill) ? T("habilidades", "skills") : T("jugadores", "players")), 10.5, dim, 10, y + 1, Foot - 2, Semi);
            if (!View.Nearby)
            {
                Put(d, MeterLook.Short(View.Dps) + " DPS", 11, B(accent), W - 10, y + 1, Foot - 2, Bold, right: true);
                Put(d, MeterLook.Short(View.Total) + " " + T("DAÑO", "DMG"), 11, B("#5BE08A"), W - 78, y + 1, Foot - 2, Bold, right: true);
            }
        }
    }

    void History(DrawingContext d, double y, Color accent)
    {
        var ink = B(Styles.Ink); var soft = B(Styles.Soft);
        void Line(string title, string sub, string dps, bool lit, Action act)
        {
            var r = new Rect(6, y + 2, W - 12, 30);
            d.DrawRoundedRectangle(lit ? B(accent, .18) : B("#FFFFFF", .04), lit ? new Pen(B(accent, .7), 1) : null, r, 5, 5);
            Put(d, title, 12, ink, r.X + 8, r.Y + 1, 16, Semi, max: r.Width - 90);
            Put(d, sub, 10, soft, r.X + 8, r.Y + 14, 15, Normal);
            Put(d, dps, 12, B(accent), r.Right - 8, r.Y, r.Height, Bold, right: true);
            spots.Add((r, act)); y += 34;
        }
        Line(T("Combate actual", "Current fight"), T("en vivo", "live"), "", View.Fight == -1, () => FightClicked?.Invoke(-1));
        foreach (var f in View.History.Take(RowsShown - 1))
        {
            int i = f.Index;
            Line(f.Boss == "" ? T("Combate", "Fight") : f.Boss, f.When.ToString("t", CultureInfo.CurrentCulture) + " · " + MeterLook.Clock(f.Seconds), MeterLook.Short(f.Dps), View.Fight == i, () => FightClicked?.Invoke(i));
        }
    }

    void Card(DrawingContext d, double y, Color accent)
    {
        var ink = B(Styles.Ink); var soft = B(Styles.Soft);
        // Who you are: class, name, level, ability score and gear level.
        if (View.MyName != "")
        {
            var cc = ColorOf(View.MyClass); double s = 38;
            if (Mask(View.MyClass) is { } mk && View.MyClass != 0) { d.PushOpacityMask(mk); d.DrawRectangle(B(cc), null, new Rect(12, y + 6, s, s)); d.Pop(); }
            var nm = Text(View.MyName, 15, ink, Bold); var pill = new Rect(58, y + 4, nm.Width + 18, 24);
            d.DrawRoundedRectangle(B("#0E1014", .9), new Pen(B("#D7DBE2", .85), 1.6), pill, 7, 7); d.DrawText(nm, new Point(pill.X + 9, pill.Y + (pill.Height - nm.Height) / 2));
            string sub = (View.MyLevel > 0 ? T($"Nv. {View.MyLevel}", $"Lv. {View.MyLevel}") : "") + (View.MySeason > 0 ? $" · +{View.MySeason}" : "");
            if (sub != "") Put(d, sub, 10.5, soft, 60, y + 30, 16, Semi);
            if (View.MyPower > 0) Put(d, "◈ " + MeterLook.Short(View.MyPower), 15, ink, W - 12, y + 4, 24, Bold, right: true);
            if (View.MyGs > 0) Put(d, $"GS {View.MyGs:N0}", 10.5, soft, W - 12, y + 28, 16, Semi, right: true);
            y += 54;
        }
        double cw = (W - 16) / 4;
        var stats = new[] { (T("JEFES", "BOSSES"), View.Bosses.ToString()), (T("COMBATES", "FIGHTS"), View.Fights.ToString()), (T("MEJOR DPS", "BEST DPS"), MeterLook.Short(View.BestDps)), (T("EN COMBATE", "IN COMBAT"), MeterLook.Clock(View.InCombat)) };
        for (int i = 0; i < 4; i++)
        {
            var r = new Rect(8 + i * cw, y + 6, cw - 4, 50);
            d.DrawRoundedRectangle(B("#FFFFFF", .04), null, r, 6, 6);
            Put(d, stats[i].Item1, 9, soft, r.X + 7, r.Y + 6, 14, Bold);
            Put(d, stats[i].Item2, 15, i == 2 ? B(accent) : ink, r.X + 7, r.Y + 22, 22, Bold);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this);
        foreach (var (box, act) in spots) if (box.Contains(p)) { act(); e.Handled = true; return; }
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this);
        if (p.Y < Head && !spots.Any(x => x.Box.Contains(p))) { Drag?.Invoke(); e.Handled = true; }
    }
    int scroll;
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (View.ShowHistory || View.Rows.Count <= RowsShown) return;
        scroll = Math.Clamp(scroll - Math.Sign(e.Delta) * 2, 0, View.Rows.Count - RowsShown); InvalidateVisual(); e.Handled = true;
    }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { SettingsClicked?.Invoke(); e.Handled = true; }
    protected override Size MeasureOverride(Size s) { if (Width != W) Width = W; return new(W, Measure()); }

    /// <summary>Made-up data for the preview in the settings.</summary>
    public static MeterView Sample()
    {
        var v = new MeterView { Boss = "Lampsis", BossLife = .62, BossKill = 140, BossEnrage = 390, BossEnrageTotal = 480, BossLifeAtEnrage = .09, Seconds = 222, Live = true, Empty = false };
        var people = new (string, int, long, long, double)[] { ("Lala", 1, 31250, 0, 0), ("Nappo", 11, 29800, 1, 0), ("Kuro", 2, 28900, 0, 0), ("Mimi", 5, 27100, 0, 9800), ("Toru", 9, 30500, 2, 0), ("Sora", 13, 26400, 0, 4100) };
        double[] dps = { 61300, 55800, 49100, 21800, 18200, 12500 };
        for (int i = 0; i < people.Length; i++) v.Rows.Add(new(i, people[i].Item1, people[i].Item2, people[i].Item3, people[i].Item4, dps[i], people[i].Item5, 0, (long)(dps[i] * 222), i == 0, false, "", i switch
        {
            0 => new[] { ("resonance_skill/skill_aoyi_skill_icon_100.png", "Blaze Purge", 0.0, 5), ("resonance_skill/skill_aoyi_skill_icon_018.png", "Blazing Axe", 47.0, 5) },
            1 => new[] { ("resonance_skill/skill_aoyi_skill_icon_026.png", "Super Critical", 12.0, 4) },
            2 => new[] { ("resonance_skill/skill_aoyi_skill_icon_099.png", "Frostwind", 0.0, 3), ("resonance_skill/skill_aoyi_skill_icon_100.png", "Blaze Purge", 88.0, 0) },
            3 => new[] { ("dutyskill/skill_aoyi_skill_icon_017.png", "Flame Roar", 0.0, 5) },
            _ => null,
        }));
        double sum = dps.Sum(); for (int i = 0; i < v.Rows.Count; i++) v.Rows[i] = v.Rows[i] with { Share = dps[i] / sum };
        v.Dps = sum; v.Total = (long)(sum * 222);
        return v;
    }
}
