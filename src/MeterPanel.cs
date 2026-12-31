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
    public static bool On, Locked, Folded, SoloSkills, ClearOnZone = true, SaveFights = true, KeepPlayers, OneWay = true;
    public static int Targets = Meter.All, Whose = 2, Keep = 4, Between = 0, Style = 0, Rows = 10, Refresh = 2;
    public static bool ShowPower = true, ShowSeason = true, ShowDeaths = true, ShowDps = true, ShowHps = true, ShowShare = true, ShowTotal = true;
    public static bool ShowIcon = true, ShowTimer = true, ShowBoss = true, ShowFooter = true, ShowImagines = true, ShowRank = true, ShowWeapon = true, RaidAll = true, ShowVow, VowList, VowNames = true, ShowCrit, ShowLuck, ShowRecap = true, ShowPing = true, ShowFps = true, ShowAim = true, ShowCast = true, ShowBreak = true;
    /// <summary>The team's life over the game: 0 off, 1 in raids, 2 in parties too. And the alerts of the fight: a debuff on several, what killed you, a new record.</summary>
    public static int Life = 1;
    /// <summary>Who has food and serum, over the game: 0 off, 1 out of combat, 2 always.</summary>
    public static bool FoodTells; /* what each food and serum gives, under its time */ public static int Food, FoodStyle; /* 0 dark, 1 black, 2 floating: no box, only the rows */ public static double FoodBack = 1; public static readonly double[] FoodAt = { double.NaN, double.NaN, 1 };
    public static bool WarnShared = true, WarnDeath = true, WarnRecord = true;
    /// <summary>The deeper look at a fight, off until it is chosen: the debuffs on the boss, the moments of most damage and who took each mechanic.</summary>
    public static bool BossMarks, Burst, Mechanics;
    /// <summary>Whether its own window shows. Hidden, it still counts, for the history and the panels that need it.</summary>
    public static bool Shown = true;
    /// <summary>Where those two panels are (left, top, size; NaN: not placed yet).</summary>
    public static readonly double[] LifeAt = { double.NaN, double.NaN, 1 }, NoticeAt = { double.NaN, double.NaN, 1 }, VowAt = { double.NaN, double.NaN, 1 }; public static double VowGap; // 0: the one of the game
    /// <summary>The columns of a row, from left to right; each one can be moved and hidden.</summary>
    public static readonly string[] AllColumns = { "power", "season", "deaths", "dps", "hps", "crit", "luck", "share", "total" };
    public static readonly List<string> Order = new(AllColumns);
    /// <summary>The count of pulls: 0 off, 1 in raids, 2 everywhere.</summary>
    public static int Pulls = 1;
    /// <summary>How strong the bars and the background are (1: as the style has them), the size of the rows' text, and how round the corners are (-1: the style's).</summary>
    public static double Bar = 1, Back = 1, TextSize = 1, Corner = -1;
    /// <summary>How the rows are arranged (see <see cref="MeterPanel.List"/>), and in raids; each arrangement keeps its own width.</summary>
    public static int Layout, RaidLayout;
    public static readonly double[] Widths = { 420, 640, 250, 340, 480, 360 };
    public static double RaidRowHeight = 20;
    public static double Scale = 1, Opacity = 1, RowHeight = 24, Left = double.NaN, Top = double.NaN, DetailLeft = double.NaN, DetailTop = double.NaN;
    public static readonly int[] RefreshMs = { 50, 100, 250, 500, 1000 };
    /// <summary>Combat detection: what keeps you in combat (see <see cref="Meter.CombatBy"/>) and how long after the last hit.</summary>
    public static int Combat, After = 1;
    public static readonly double[] AfterSeconds = { 5, 8, 10, 20, 30, 60 };
    static void ApplyCombat() { Meter.CombatBy = Combat; Meter.OneWay = OneWay; Meter.Pause = AfterSeconds[Math.Clamp(After, 0, AfterSeconds.Length - 1)]; }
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
                    case "on": On = B(); break; case "locked": Locked = B(); break; case "folded": Folded = B(); break; case "solo": SoloSkills = B(); break; case "clear": ClearOnZone = B(); break; case "save": SaveFights = B(); break; case "players": KeepPlayers = B(); break; case "oneway": OneWay = B(); break;
                    case "targets": Targets = Math.Clamp(I(), 0, 2); break; case "whose": Whose = Math.Clamp(I(), 0, 2); break; case "keep": Keep = Math.Clamp(I(), 0, 4); break;
                    case "between": Between = Math.Clamp(I(), 0, 1); break; case "style": Style = Math.Clamp(I(), 0, 3); break; case "rows": Rows = Math.Clamp(I(), 3, 24); break; case "refresh": Refresh = Math.Clamp(I(), 0, 4); break;
                    case "power": ShowPower = B(); break; case "season": ShowSeason = B(); break; case "deaths": ShowDeaths = B(); break; case "dps": ShowDps = B(); break; case "hps": ShowHps = B(); break; case "share": ShowShare = B(); break; case "total": ShowTotal = B(); break;
                    case "icon": ShowIcon = B(); break; case "timer": ShowTimer = B(); break; case "boss": ShowBoss = B(); break; case "footer": ShowFooter = B(); break; case "imagines": ShowImagines = B(); break;
                    case "layout": Layout = Math.Clamp(I(), 0, 5); break; case "raidlayout": RaidLayout = Math.Clamp(I(), 0, 5); break; case "rank": ShowRank = B(); break; case "raidall": RaidAll = B(); break;
                    case "crit": ShowCrit = B(); break; case "luck": ShowLuck = B(); break; case "recap": ShowRecap = B(); break; case "ping": ShowPing = B(); break; case "fps": ShowFps = B(); break; case "aim": ShowAim = B(); break; case "weapon": ShowWeapon = B(); break; case "vows": ShowVow = B(); break; case "vowlist": VowList = B(); break; case "vownames": VowNames = B(); break; case "vowgap": if (D() is >= 0 and <= 120 and var vg) VowGap = vg; break; case "cast": ShowCast = B(); break; case "break": ShowBreak = B(); break;
                    case "life": Life = Math.Clamp(I(), 0, 2); break; case "shared": WarnShared = B(); break; case "death": WarnDeath = B(); break; case "record": WarnRecord = B(); break;
                    case "food": Food = Math.Clamp(I(), 0, 3); break; case "foodtells": FoodTells = v == "1"; break; case "foodstyle": FoodStyle = Math.Clamp(I(), 0, 2); break; case "foodback": if (D() is >= 0 and <= 1 and var fb) FoodBack = fb; break;
                    case "lifeat": case "noticeat": case "foodat": case "vowat": { var q = v.Split(','); var to = k == "lifeat" ? LifeAt : k == "foodat" ? FoodAt : k == "vowat" ? VowAt : NoticeAt; if (q.Length == 3 && q.All(z => double.TryParse(z, NumberStyles.Float, Inv, out _))) for (int n = 0; n < 3; n++) to[n] = double.Parse(q[n], Inv); break; }
                    case "shown": Shown = B(); break; case "marks": BossMarks = B(); break; case "burst": Burst = B(); break; case "mechanics": Mechanics = B(); break;
                    case "pulls": Pulls = Math.Clamp(I(), 0, 2); break;
                    case "order": { var q = v.Split(',').Where(AllColumns.Contains).Distinct().ToList(); if (!q.Contains("season")) q.Insert(q.IndexOf("power") + 1, "season"); /* saved before it existed: next to the ability score */ q.AddRange(AllColumns.Except(q)); Order.Clear(); Order.AddRange(q); break; }
                    case "bar": if (D() is >= .2 and <= 2 and var b1) Bar = b1; break; case "back": if (D() is >= 0 and <= 1.2 and var b2) Back = b2; break; case "text": if (D() is >= .7 and <= 1.5 and var b3) TextSize = b3; break; case "corner": if (D() is >= -1 and <= 20 and var b4) Corner = b4; break;
                    case "raidrow": if (D() is >= 14 and <= 40 and var rr) RaidRowHeight = rr; break;
                    case "widths": { var q = v.Split(','); for (int n = 1; n < Widths.Length && n < q.Length; n++) if (double.TryParse(q[n], NumberStyles.Float, Inv, out double w1) && w1 is >= 180 and <= 1400) Widths[n] = w1; break; }
                    case "scale": if (D() is >= .5 and <= 2 and var s) Scale = s; break; case "width": if (D() is >= 300 and <= 800 and var wd) Widths[0] = wd; break; case "opacity": if (D() is >= .2 and <= 1 and var o) Opacity = o; break; case "row": if (D() is >= 18 and <= 40 and var r) RowHeight = r; break;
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
        if (App.NoSaving) return;
        Version++; ApplyCombat();
        string B(bool b) => b ? "1" : "0"; string D(double d) => d.ToString("0.###", Inv);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File));
            System.IO.File.WriteAllLines(File, new[]
            {
                "on=" + B(On), "locked=" + B(Locked), "folded=" + B(Folded), "solo=" + B(SoloSkills), "clear=" + B(ClearOnZone), "save=" + B(SaveFights), "players=" + B(KeepPlayers), "oneway=" + B(OneWay), "targets=" + Targets, "whose=" + Whose, "keep=" + Keep, "between=" + Between, "style=" + Style, "rows=" + Rows, "refresh=" + Refresh, "combat=" + Combat, "after=" + After,
                "power=" + B(ShowPower), "season=" + B(ShowSeason), "deaths=" + B(ShowDeaths), "dps=" + B(ShowDps), "hps=" + B(ShowHps), "share=" + B(ShowShare), "total=" + B(ShowTotal),
                "aim=" + B(ShowAim), "weapon=" + B(ShowWeapon), "vows=" + B(ShowVow), "vowlist=" + B(VowList), "vownames=" + B(VowNames), "vowgap=" + D(VowGap), "vowat=" + string.Join(",", VowAt.Select(D)), "cast=" + B(ShowCast), "break=" + B(ShowBreak), "life=" + Life, "food=" + Food, "foodtells=" + (FoodTells ? 1 : 0), "foodstyle=" + FoodStyle, "foodback=" + D(FoodBack), "foodat=" + string.Join(",", FoodAt.Select(D)), "shared=" + B(WarnShared), "death=" + B(WarnDeath), "record=" + B(WarnRecord), "shown=" + B(Shown), "marks=" + B(BossMarks), "burst=" + B(Burst), "mechanics=" + B(Mechanics), "lifeat=" + string.Join(",", LifeAt.Select(D)), "noticeat=" + string.Join(",", NoticeAt.Select(D)),
                "icon=" + B(ShowIcon), "timer=" + B(ShowTimer), "boss=" + B(ShowBoss), "footer=" + B(ShowFooter), "imagines=" + B(ShowImagines),
                "scale=" + D(Scale), "width=" + D(Widths[0]), "widths=" + string.Join(",", Widths.Select(D)), "layout=" + Layout, "raidlayout=" + RaidLayout, "raidrow=" + D(RaidRowHeight), "rank=" + B(ShowRank), "raidall=" + B(RaidAll), "crit=" + B(ShowCrit), "luck=" + B(ShowLuck), "recap=" + B(ShowRecap), "ping=" + B(ShowPing), "fps=" + B(ShowFps), "pulls=" + Pulls, "order=" + string.Join(",", Order), "bar=" + D(Bar), "back=" + D(Back), "text=" + D(TextSize), "corner=" + D(Corner), "opacity=" + D(Opacity), "row=" + D(RowHeight), "left=" + D(Left), "top=" + D(Top), "dleft=" + D(DetailLeft), "dtop=" + D(DetailTop),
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
    public record struct Row(long Uuid, string Name, int Class, long Power, long Deaths, double Dps, double Hps, double Share, long Total, bool Me, bool Skill, string Icon, (string Icon, string Name, double Left, int Tier)[] Imagines = null, int Group = 0, double Crit = 0, double Luck = 0, int Bad = 0, bool Down = false, bool Turned = false) { public (int Level, bool More, int Quality) Weapon { get; init; } /* Season Strength, the one of the season */ public long Season { get; init; } /* the vow of the Oath Trial (0: none) */ public int Vow { get; init; } }
    /// <summary>Someone of the list has a vow.</summary>
    public bool Vowed => MeterLook.ShowVow && Rows.Any(r => Vows.Is(r.Vow));
    // A small sword, point up to the right, in a square of 16.
    internal static readonly Geometry Sword = Frozen("M14.8,1.2 L14.4,4.6 L7.2,11.8 L4.2,8.8 L11.4,1.6 Z M2.6,8.2 L3.7,7.1 L8.9,12.3 L7.8,13.4 L5.9,11.5 L3.4,14 A1.3,1.3 0 1 1 2,12.6 L4.5,10.1 Z");
    static Geometry Frozen(string path) { var g = Geometry.Parse(path); g.Freeze(); return g; }
    /// <summary>A raid team (more than one group): it has its own arrangement and shows everybody.</summary>
    public bool Raid;
    /// <summary>The share of the game's data that did not reach the app in this fight (0: all of it did, or almost).</summary>
    public double Missing;
    /// <summary>Seconds to kill the boss at the recent pace and to its enrage (-1: not known), and its life when the enrage comes (-1: not known).</summary>
    public double BossKill = -1, BossEnrage = -1, BossLifeAtEnrage = -1, BossEnrageTotal;
    /// <summary>The boss is in its enrage right now: its life glows.</summary>
    public bool BossEnraged;
    /// <summary>What the boss is doing (null: no live boss), the name of what it casts, and whether it has cast anything yet.</summary>
    public World.BossState? Doing; public string CastName = "";
    /// <summary>What your group has on the boss (left 0: it does not run out), and the skills marked as to be dodged.</summary>
    public readonly List<(string Name, string Icon, int Stacks, double Left, double Total)> Marks = new(); public readonly HashSet<int> Dodge = new();
    /// <summary>The attempt on this boss (0: not counted), and how many before it failed and ended with it dead; Won: this one did.</summary>
    public int Pull, Wipes, Kills; public bool Won;
    /// <summary>What to say when a boss fight ends: how it went and who fell to what.</summary>
    public readonly List<(string Text, string Color)> Recap = new();
    public string Boss = ""; public double BossLife = -1, Seconds, Dps, LiveDps; public bool Nearby; public long Total; public bool Live, Old, Empty = true, Card;
    public int Fight = -1; // -1 the current one, otherwise its place in the list of past fights
    public readonly List<Row> Rows = new();
    // Between fights: the card of the session.
    public int Bosses, Fights; public double BestDps, InCombat; public string MyName = ""; public int MyClass; public long MyPower, MyLevel, MySeason; public double MyGs;
    /// <summary>Ping to the game server in ms (-1: not known).</summary>
    public int Ping = -1;
    /// <summary>The game's frames per second (-1: not known).</summary>
    public int Fps = -1;
    public readonly List<(string Boss, DateTime When, double Seconds, double Dps, int Index, string Test, string Kind)> History = new();
    /// <summary>The line of the list that is being looked at, when it is a saved fight (-1: none).</summary>
    public int Lit = -1;
    public bool ShowHistory, PastOpen;
    /// <summary>How each fight of the list ended: 1 the boss died, 0 it did not (and its life), -1 no boss.</summary>
    public readonly Dictionary<int, (int Killed, double Life)> Ends = new();
    /// <summary>The training dummy test (null: none). Step: 0 waiting for the first hit, 1 going on, 2 just ended. Only your own damage.</summary>
    public DummyTest Test;
    /// <summary>With several players tested at once, one for each (empty with one).</summary>
    public readonly List<DummyTest> Tests = new();
    /// <summary>A number that changes when anything shown does.</summary>
    public int Stamp()
    {
        var h = new HashCode(); void Of<TX>(TX x) => h.Add(x);
        Of(Raid); Of(MeterLook.ShowVow); Of(Missing); Of(BossKill); Of(BossEnrage); Of(BossLifeAtEnrage); Of(BossEnrageTotal); Of(BossEnraged); Of(Doing); Of(CastName); Of(Pull); Of(Wipes); Of(Kills); Of(Won); Of(Boss); Of(BossLife); Of(Seconds); Of(Dps); Of(LiveDps); Of(Nearby); Of(Total); Of(Live); Of(Old); Of(Empty); Of(Card); Of(Fight);
        Of(Bosses); Of(Fights); Of(BestDps); Of(InCombat); Of(MyName); Of(MyClass); Of(MyPower); Of(MyLevel); Of(MySeason); Of(MyGs); Of(Ping); Of(Fps); Of(ShowHistory); Of(PastOpen); Of(Lit); Of(Test); foreach (var x in Tests) Of(x); Of(IconStore.Version);
        foreach (var x in Marks) Of(x); foreach (var x in Dodge) Of(x); foreach (var x in Recap) Of(x); foreach (var x in History) Of(x);
        foreach (var r in Rows) { Of(r with { Imagines = null }); if (r.Imagines != null) foreach (var i in r.Imagines) Of(i); }
        return h.ToHashCode();
    }
    public sealed record DummyTest(int Step, string Name, double Seconds, long Damage, double Dps, int Goal, double Limit, long Target, string Who = "", bool Away = false, bool Died = false);
}

/// <summary>
/// The meter over the game: a header with the time, DPS and damage, the boss, one row per player with a bar in its class color, and a total.
/// Drawn by hand, so it costs almost nothing to repaint many times a second.
/// </summary>
public sealed partial class MeterPanel : FrameworkElement
{
    public MeterView View = new();
    public Action<long> RowClicked; public Action<int> FightClicked; public Action MissingClicked, HistoryClicked, LockClicked, ResetClicked, SettingsClicked, Drag;
    double W => MeterLook.Widths[View.Nearby ? List : Layout];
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


    internal static SolidColorBrush B(string hex, double a = 1) { var c = Styles.Parse(hex); c.A = (byte)(255 * a); var b = new SolidColorBrush(c); b.Freeze(); return b; }
    internal static SolidColorBrush B(Color c, double a = 1) { c.A = (byte)(255 * a); var b = new SolidColorBrush(c); b.Freeze(); return b; }
    internal static ImageBrush Mask(int cls)
    {
        if (masks.TryGetValue(cls, out var m)) return m;
        try { var b = new BitmapImage(); b.BeginInit(); b.StreamSource = typeof(App).Assembly.GetManifestResourceStream($"clases.c{cls}.png"); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 48; b.EndInit(); b.Freeze(); m = new ImageBrush(b) { Stretch = Stretch.Uniform }; m.Freeze(); } catch { m = null; }
        return masks[cls] = m;
    }
    /// <summary>Stands for a class not known yet.</summary>
    static void Star(DrawingContext d, Brush b, Point c, double r)
    {
        var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(new Point(c.X, c.Y - r), true, true); for (int i = 1; i < 8; i++) { double a = i * Math.PI / 4, k = i % 2 == 0 ? r : r * .36; o.LineTo(new Point(c.X + Math.Sin(a) * k, c.Y - Math.Cos(a) * k), true, false); } }
        g.Freeze(); d.DrawGeometry(b, null, g);
    }
    public static Color ColorOf(int cls) => cls == 0 ? Styles.Parse("#FF5FD2") : App.ClassColor(cls);

    FormattedText Text(string s, double size, Brush b, Typeface f = null) => new(s ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f ?? Semi, size, b, dpi);
    void Put(DrawingContext d, string s, double size, Brush b, double x, double y, double h, Typeface f = null, bool right = false, double max = 0, bool center = false)
    {
        var t = Text(s, size, b, f); if (max > 0) { t.MaxTextWidth = max; t.Trimming = TextTrimming.CharacterEllipsis; t.MaxLineCount = 1; }
        d.DrawText(t, new Point(right ? x - t.Width : center ? x - t.Width / 2 : x, y + (h - t.Height) / 2));
    }

    int RowsShown => View.ShowHistory ? Math.Min(View.History.Count + 1, Math.Max(MeterLook.Rows, 6)) : View.Card ? 0 : Math.Min(View.Rows.Count, View.Raid && MeterLook.RaidAll ? 24 : MeterLook.Rows);
    /// <summary>Where the lock is: while locked, only that spot still takes the mouse.</summary>
    public Rect LockSpot, FoldSpot;
    /// <summary>Minimized: only one line, with the time, the DPS and the buttons.</summary>
    public bool Folded; public Action FoldClicked;
    const double FoldedH = 24;
    public long NoticeUntil;
    public Action BackClicked; public Action<int> SkillClicked;
    int drawn; long drawnAt;
    /// <summary>Draws again. When it is only the clock asking (force off) and nothing that is seen has changed, it leaves the window as it is: each repaint makes Windows put the game and the panel together again.</summary>
    public void Refresh(bool force = true)
    {
        long t = Environment.TickCount64; int now = View.Stamp();
        if (!force && now == drawn && t >= NoticeUntil + 1500 && t - drawnAt < 2000) { KeepGlide(); return; } // every two seconds anyway, for what the view does not say (a setting, a picture that arrived)
        drawn = now; drawnAt = t; StartGlide(); Width = W; Height = Measure(); InvalidateVisual(); KeepGlow();
    }
    double Measure()
    {
        if (Folded) return FoldedH;
        double h = HeadH + (MeterLook.ShowBoss && !(Layout == BarsOnly && !View.Nearby) && View.Boss != "" && !View.ShowHistory && !View.Card ? BossH + DoingH : 0);
        if (View.Test != null && !View.ShowHistory) h += TestH;
        if (View.Card) return h - 26 + 64 + (View.MyName != "" ? 54 : 0);
        h += RecapHeight + MissingH;
        h += (View.ShowHistory ? Math.Max(1, RowsShown) * 34 : RowsHeight()) + 4;
        if (MeterLook.ShowFooter && !Slim && !View.ShowHistory) h += Foot;
        return h;
    }

    double MissingH => View.Missing > 0 && !View.ShowHistory && !View.Card && !View.Nearby ? 26 : 0;
    /// <summary>Part of the data never arrived: the numbers are too low. Locked, the clicks go to the game, so there is no button.</summary>
    double DrawMissing(DrawingContext d, double y)
    {
        if (MissingH == 0) return y;
        var r = new Rect(8, y, W - 16, 22); var dark = B("#1A1300"); d.DrawRoundedRectangle(B(App.MissingColor), null, r, 4, 4);
        double end = r.Right - 8;
        if (!MeterLook.Locked)
        {
            var t = Text(T("Ver", "See"), 11, dark, Bold); var b = new Rect(r.Right - t.Width - 19, r.Y + 3, t.Width + 16, 16);
            d.DrawRoundedRectangle(null, new Pen(dark, 1), b, 4, 4); d.DrawText(t, new Point(b.X + 8, b.Y + (16 - t.Height) / 2)); end = b.X - 6;
            spots.Add((r, () => MissingClicked?.Invoke()));
        }
        Put(d, "\uE7BA", 12, dark, r.X + 7, r.Y, r.Height, Glyphs);
        Put(d, T("Faltan datos: ", "Data missing: ") + App.Percent(View.Missing), 12, dark, r.X + 25, r.Y, r.Height, Bold, max: Math.Max(30, end - r.X - 25));
        return y + 26;
    }

    double TestH => View.Tests.Count > 1 ? 26 + 19 * View.Tests.Count : 40;
    /// <summary>The dummy test over the rows: its name, the time gone out of the time it lasts (or the damage), your own DPS in it, and a bar that fills.</summary>
    /// <summary>Several players at once: a line for each, with their own time, damage and DPS; the best in green.</summary>
    void DrawTests(DrawingContext d, double y, Color accent)
    {
        var l = View.Tests; var a = l[0]; var ink = B(Styles.Ink); var soft = B(Styles.Soft); var red = B("#FF7A6B"); var good = B("#43D17A"); bool over = l.All(t => t.Step == 2);
        var r = new Rect(8, y, W - 16, TestH - 5); d.DrawRoundedRectangle(B("#121418", .8), null, r, 5, 5); d.DrawRoundedRectangle(B(accent, .12), new Pen(B(accent, .45), 1), r, 5, 5);
        string tag = T("MUÑECO", "DUMMY"), goal = a.Goal == 1 ? MeterLook.Short(a.Target) : a.Limit > 0 ? MeterLook.Clock(a.Limit) : T("sin límite", "no limit"); var tt = Text(tag, 9.5, ink, Bold); var gt = Text(goal, 11, ink, Bold);
        Put(d, tag, 9.5, over ? good : B(accent), r.X + 7, r.Y + 2, 15, Bold); Put(d, goal, 11, ink, r.Right - 7, r.Y + 2, 15, Bold, right: true); Put(d, a.Name, 11, ink, r.X + 13 + tt.Width, r.Y + 2, 15, Semi, max: Math.Max(20, r.Width - tt.Width - gt.Width - 32));
        double best = l.Max(t => t.Dps), y0 = r.Y + 19;
        foreach (var t in l)
        {
            double part = Math.Clamp(t.Step == 0 ? 0 : t.Goal == 1 && t.Target > 0 ? (double)t.Damage / t.Target : t.Limit > 0 ? t.Seconds / t.Limit : t.Step == 2 ? 1 : 0, 0, 1); var row = new Rect(r.X + 5, y0, r.Width - 10, 17);
            d.DrawRoundedRectangle(B("#FFFFFF", .05), null, row, 3, 3); if (part > 0) d.DrawRoundedRectangle(B(t.Step == 2 ? Styles.Parse("#43D17A") : accent, .22), null, new Rect(row.X, row.Y, row.Width * part, row.Height), 3, 3);
            string state = t.Died ? "☠ " + MeterLook.Clock(t.Seconds) : t.Away ? T("no se le ve", "out of sight") : t.Step == 0 ? T("esperando su golpe", "waiting for a hit") : MeterLook.Clock(t.Seconds), dps = t.Step == 0 ? "" : $"{MeterLook.Short(t.Damage)} · {MeterLook.Short(t.Dps)} DPS";
            double right = row.Right - 5; if (dps != "") { var m = Text(dps, 10.5, ink, Semi); Put(d, dps, 10.5, t.Dps >= best && best > 0 ? good : ink, right, y0, 17, Semi, right: true); right -= m.Width + 9; }
            var st = Text(state, 10.5, soft, Semi); Put(d, state, 10.5, t.Died || t.Away ? red : soft, right, y0, 17, Semi, right: true); right -= st.Width + 8;
            Put(d, t.Who == "" ? T("Tú", "You") : t.Who, 11, ink, row.X + 6, y0, 17, Semi, max: Math.Max(20, right - row.X - 6)); y0 += 19;
        }
    }

    void DrawTest(DrawingContext d, double y, Color accent)
    {
        if (View.Tests.Count > 1) { DrawTests(d, y, accent); return; }
        var t = View.Test; var ink = B(Styles.Ink); var soft = B(Styles.Soft); var on = B(t.Step == 2 ? Styles.Parse("#43D17A") : accent);
        var r = new Rect(8, y, W - 16, TestH - 5);
        d.DrawRoundedRectangle(B("#121418", .8), null, r, 5, 5); d.DrawRoundedRectangle(B(accent, .12), new Pen(B(accent, .45), 1), r, 5, 5);
        double part = t.Step == 0 ? 0 : t.Goal == 1 && t.Target > 0 ? (double)t.Damage / t.Target : t.Limit > 0 ? t.Seconds / t.Limit : t.Step == 2 ? 1 : 0; part = Math.Clamp(part, 0, 1);
        d.DrawRoundedRectangle(B("#FFFFFF", .10), null, new Rect(r.X + 6, r.Bottom - 6, r.Width - 12, 3), 1.5, 1.5);
        if (part > 0) d.DrawRoundedRectangle(on, null, new Rect(r.X + 6, r.Bottom - 6, (r.Width - 12) * part, 3), 1.5, 1.5);
        // First line: what it is and how long it goes.
        string clock = t.Step == 0 ? t.Goal == 1 ? MeterLook.Short(t.Target) : t.Limit > 0 ? MeterLook.Clock(t.Limit) : T("sin límite", "no limit")
            : t.Goal == 0 && t.Limit > 0 ? $"{MeterLook.Clock(t.Seconds)} / {MeterLook.Clock(t.Limit)}" : MeterLook.Clock(t.Seconds);
        var ct = Text(clock, 12, ink, Bold); Put(d, clock, 12, ink, r.Right - 7, r.Y + 1, 15, Bold, right: true);
        string tag = T("MUÑECO", "DUMMY"); var tt = Text(tag, 9.5, on, Bold); Put(d, tag, 9.5, on, r.X + 7, r.Y + 1, 15, Bold);
        Put(d, t.Name, 11, ink, r.X + 13 + tt.Width, r.Y + 1, 15, Semi, max: Math.Max(20, r.Width - tt.Width - ct.Width - 32));
        // Second line: what to do, or your numbers.
        if (t.Step == 0) { Put(d, t.Who == "" ? T("Golpea el muñeco para empezar", "Hit the dummy to start") : t.Away ? T($"No se ve a {t.Who}", $"{t.Who} is out of sight") : T($"Esperando a que {t.Who} golpee el muñeco", $"Waiting for {t.Who} to hit the dummy"), 10.5, t.Away ? B("#FF7A6B") : on, r.X + 7, r.Y + 14, 14, Semi, max: r.Width - 14); return; }
        string left = t.Died ? T("☠ Murió", "☠ Died") : t.Away ? T("No se le ve", "Out of sight") : t.Step == 2 ? T("Terminada", "Finished") : t.Goal == 1 ? T($"{part * 100:0}% del objetivo", $"{part * 100:0}% of the goal") : t.Limit > 0 ? T($"quedan {MeterLook.Clock(Math.Ceiling(Math.Max(0, t.Limit - t.Seconds)))}", $"{MeterLook.Clock(Math.Ceiling(Math.Max(0, t.Limit - t.Seconds)))} left") : T("en marcha", "running");
        string mine = (t.Who == "" ? T("tú", "you") : t.Who.Length > 12 ? t.Who[..11] + "…" : t.Who) + $" {MeterLook.Short(t.Damage)} · {MeterLook.Short(t.Dps)} DPS"; var mt = Text(mine, 10.5, ink, Semi);
        Put(d, mine, 10.5, ink, r.Right - 7, r.Y + 14, 14, Semi, right: true);
        if (r.Width - mt.Width - 24 > 40) Put(d, left, 10.5, t.Died || t.Away ? B("#FF7A6B") : t.Step == 2 ? on : soft, r.X + 7, r.Y + 14, 14, Semi, max: r.Width - mt.Width - 24);
    }

    /// <summary>The total of the live fight as it was drawn last (-1: it was not on screen).</summary>
    public double Shown = -1;
    protected override void OnRender(DrawingContext d)
    {
        dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        spots.Clear(); Drawn?.Invoke(); Shown = View.Fight == -1 && !View.ShowHistory && !View.Card && !View.Nearby && !View.Empty ? View.Total : -1;
        var accent = Styles.Parse(Styles.Accent);
        double h = Measure();
        int style = MeterLook.Style;
        // The four looks: Original (dark glass), Sólido (opaque, square), Flotante (no frame, rows float), Neón (dark with glowing edges).
        Brush back = style switch { 1 => B("#15171B", .97), 2 => Brushes.Transparent, 3 => B("#0B0C12", .9), _ => B("#121418", .86) };
        Pen edge = style switch { 2 => null, 3 => new Pen(B(accent, .85), 1.2), _ => new Pen(B("#FFFFFF", .08), 1) };
        if (MeterLook.Back != 1 && back is SolidColorBrush bs) { var bc = bs.Color; bc.A = (byte)Math.Clamp(bc.A * MeterLook.Back, bc.A == 0 ? 0 : 1, 255); back = B(bc, bc.A / 255.0); }
        double radius = MeterLook.Corner >= 0 ? MeterLook.Corner : style == 1 ? 3 : 8;
        if (Slim && Layout == BarsOnly) { back = Brushes.Transparent; edge = null; } // nothing behind the bars, but it still takes the mouse
        d.DrawRoundedRectangle(back, edge, new Rect(0, 0, W, h), radius, radius);

        // Header: time, DPS and damage in big numbers, the buttons on the right.
        var ink = B(Styles.Ink); var soft = B(Styles.Soft); var dim = B("#6E737C");
        if (Folded && style == 2 && Layout != BarsOnly) d.DrawRoundedRectangle(B("#121418", .82), null, new Rect(0, 0, W, h), 8, 8);
        if (Slim) { SlimHead(d, accent); if (Folded) return; goto Body; }
        if (style == 2) d.DrawRoundedRectangle(B("#121418", .82), null, new Rect(0, 0, W, Head - 2), 8, 8);
        double tagEnd = 0; double nx = Named(d, dim); // what the longer name pushes to the right
        if (MeterLook.ShowTimer && !View.Card) Put(d, (View.Live ? "" : "") + MeterLook.Clock(View.Seconds), 10.5, View.Live ? ink : soft, 40 + nx, 4, 14, Bold);
        // One after the other by what each one measures: a longer time or a longer word never lands on the next.
        double tx = MeterLook.ShowTimer && !View.Card ? 40 + nx + Text(MeterLook.Clock(View.Seconds), 10.5, soft, Bold).Width + 8 : 40 + nx;
        if (View.Live) tx = Math.Max(tx, 80 + nx); // the clock is moving: what follows stays still
        if (View.Old) { string last = T("ÚLTIMO", "LAST"); Put(d, last, 9, B("#F2C230"), tx, 4, 14, Bold); tx += Text(last, 9, soft, Bold).Width + 8; }
        tagEnd = tx; bool pull = View.Pull > 0 && !View.ShowHistory && !View.Card && !View.Nearby && View.Fight == -1;
        // Looking at an earlier fight: say so, and a click goes back to the live one.
        if (View.Fight != -1 && !View.ShowHistory)
        {
            // If a fight is going on meanwhile, in red with its DPS.
            bool live = View.LiveDps > 0;
            var bt = Text(live ? T($"● EN VIVO {MeterLook.Short(View.LiveDps)} DPS · volver", $"● LIVE {MeterLook.Short(View.LiveDps)} DPS · back") : T("ANTERIOR · volver al vivo", "EARLIER · back to live"), 9.5, live ? Brushes.White : B("#1A1300"), Bold);
            if (78 + nx + bt.Width + 14 > W - 118) bt = Text(live ? T("● volver", "● back") : T("volver", "back"), 9.5, live ? Brushes.White : B("#1A1300"), Bold); // narrow: up to the buttons
            var br = new Rect(78 + nx, 3, bt.Width + 10, 16); tagEnd = br.Right;
            d.DrawRoundedRectangle(live ? B("#E04848") : B("#F2C230"), null, br, 4, 4); d.DrawText(bt, new Point(br.X + 5, br.Y + (16 - bt.Height) / 2));
            spots.Add((br, () => BackClicked?.Invoke()));
        }
        double headEnd = 10; // where the big numbers end
        if (View.Card) { }
        else if (View.Nearby)
        {
            var cnt = Text(View.Rows.Count.ToString(), 19, B(accent), Bold); d.DrawText(cnt, new Point(10, 18));
            Put(d, T("CERCA · sin pelea · clic para ver su equipo", "NEARBY · no fight · click to see gear"), 9.5, soft, 10 + cnt.Width + 4, 24, 14, Bold); headEnd = W;
        }
        else
        {
            var big = Text(MeterLook.Short(View.Dps), 19, B(accent), Bold); d.DrawText(big, new Point(10, 18));
            double x = 10 + big.Width + 3; Put(d, "DPS", 9.5, soft, x, 24, 14, Bold); x += 26;
            var dmg = Text(MeterLook.Short(View.Total), 19, ink, Bold); d.DrawText(dmg, new Point(x, 18));
            Put(d, T("DAÑO", "DMG"), 9.5, soft, x + dmg.Width + 3, 24, 14, Bold); headEnd = x + dmg.Width + 36;
        }
        double bx = W - 8;
        foreach (var (glyph, tip, act, lit) in new (string, string, Action, bool)[] { ("\uE921", "", FoldClicked, false), ("\uE713", "", SettingsClicked, false), ("\uE72C", "", ResetClicked, false), (MeterLook.Locked ? "\uE72E" : "\uE785", "", LockClicked, MeterLook.Locked), ("\uE81C", "", HistoryClicked, View.ShowHistory || View.PastOpen) })
        {
            var r = new Rect(bx - 20, 3, 20, 18); if (glyph == "\uE921") FoldSpot = r;
            bool isLock = act == LockClicked && act != null;
            if (isLock) LockSpot = r;
            if (isLock && lit) d.DrawRoundedRectangle(B("#F2C230", .9), null, r, 4, 4);
            else if (lit) d.DrawRoundedRectangle(B(accent, .25), null, r, 4, 4);
            Put(d, glyph, 11, isLock && lit ? B("#1A1300") : lit ? B(accent) : soft, r.X + 4.5, r.Y, r.Height, Glyphs);
            if (act != null) spots.Add((r, act));
            bx -= 22;
        }
        double free = bx; // the header is empty up to here
        int shorter = -1; bool below = false, noFps = false; 
        // The ping to the game server: bars and ms, green when low.
        if (View.Ping >= 0 && MeterLook.ShowPing)
        {
            var pc = B(View.Ping < 100 ? "#43D17A" : View.Ping < 200 ? "#F2C230" : "#FF7A6B");
            var pt = Text($"{View.Ping} ms", 10, pc, Bold);
            // Where it goes: at the top; if the signs leave no room, below next to the fps; if not there either, at the top with the attempt shorter.
            double pw = Math.Max(pt.Width, Text("888 ms", 10, pc, Bold).Width) + 22, fw = View.Fps >= 0 && MeterLook.ShowFps ? Text("888 fps", 10, pc, Bold).Width + 10 : 0;
            double topLimit = bx - 4 - pw - 4, room = W - 10 - headEnd - 6;
            bool Top(int i) => (pull ? PullTag(null, tx, i) : tagEnd) <= topLimit;
            int place = Top(0) ? 0 : room >= pw + fw ? 3 : pull && Top(1) ? 1 : pull && Top(2) ? 2 : room >= pw ? 3 : -1;
            if (place is 1 or 2) shorter = place;
            if (place >= 0)
            {
                below = place == 3; double end = below ? W - 10 - (room >= pw + fw ? fw : 0) : bx - 4, px = end - pt.Width, py = below ? 21 : 3;
                d.DrawText(pt, new Point(px, py + (18 - pt.Height) / 2));
                int lit = View.Ping < 100 ? 4 : View.Ping < 200 ? 3 : View.Ping < 300 ? 2 : 1;
                for (int i = 0; i < 4; i++) { double bh = 3 + i * 2.2; d.DrawRectangle(i < lit ? pc : B("#FFFFFF", .15), null, new Rect(px - 22 + i * 4.5, py + 14 - bh, 3, bh)); }
                if (!below) free = px - 22;
                noFps = below && room < pw + fw;
            }
        }
        if (pull) PullTag(d, tx, shorter >= 0 ? shorter : PullLength(tx, free - 4));
        // The game's frames per second, before the ping; if a sign takes that place, below, at the right of the big numbers.
        if (View.Fps >= 0 && MeterLook.ShowFps && !noFps)
        {
            var ft = Text($"{View.Fps} fps", 10, B(View.Fps >= 50 ? "#43D17A" : View.Fps >= 30 ? "#F2C230" : "#FF7A6B"), Bold);
            bool sign = below || View.Fight != -1 || View.Old || View.Pull > 0; double fx = free - 8 - ft.Width;
            if (!sign && fx >= 78) d.DrawText(ft, new Point(fx, 3 + (18 - ft.Height) / 2));
            else if (W - 10 - ft.Width > headEnd + 4) d.DrawText(ft, new Point(W - 10 - ft.Width, 21 + (18 - ft.Height) / 2));
        }
        // For a moment after locking or unlocking, say what it does.
        if (Environment.TickCount64 < NoticeUntil)
        {
            var nt = Text(MeterLook.Locked ? T("Bloqueado: los clics pasan al juego", "Locked: clicks go to the game") : T("Desbloqueado", "Unlocked"), 10, B("#1A1300"), Bold);
            if (nt.Width + 14 > bx) nt = Text(MeterLook.Locked ? T("Bloqueado", "Locked") : T("Desbloqueado", "Unlocked"), 10, B("#1A1300"), Bold);
            var nr = new Rect(bx - nt.Width - 12, 3, nt.Width + 10, 18);
            d.DrawRoundedRectangle(B("#F2C230"), null, nr, 4, 4); d.DrawText(nt, new Point(nr.X + 5, nr.Y + (18 - nt.Height) / 2));
        }
    Body:
        double y = HeadH;

        if (View.Test != null && !View.ShowHistory) { DrawTest(d, View.Card && !Slim ? y - 26 : y, accent); y += TestH; }
        if (View.Card) { Card(d, y - 26, accent); return; } // no fight numbers on the card: it starts right under the top line
        if (View.ShowHistory) { History(d, y, accent); return; }

        y = DrawMissing(d, y);
        // The boss and how much life it has.
        if (MeterLook.ShowBoss && View.Boss != "" && !(Layout == BarsOnly && !View.Nearby))
        {
            var r = new Rect(8, y, W - 16, BossH - 4);
            bool hot = View.BossEnraged && View.BossLife >= 0;
            if (hot) DrawGlow(d, r); else d.DrawRoundedRectangle(B("#3A1E22", .75), null, r, 4, 4);
            if (View.BossLife >= 0 && !hot) d.DrawRoundedRectangle(B("#B3343F", .75), null, new Rect(r.X, r.Y, r.Width * View.BossLife, r.Height), 4, 4);
            double right = r.Right - 6;
            if (hot) Edged(d, (View.BossLife * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%", 16, right, r, Bold, right: true);
            if (View.BossLife >= 0) { Put(d, (View.BossLife * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%", hot ? 16 : 11, hot ? B("#FFE3E0") : ink, right, r.Y, r.Height, Bold, right: true); right -= hot ? 62 : 46; }
            // Time to kill at the recent pace; red when the enrage comes first.
            if (View.BossKill >= 0)
            {
                bool late = View.BossEnrage >= 0 && View.BossKill > View.BossEnrage;
                string kill = MeterLook.Clock(View.BossKill); var kb = late ? B("#FF8A8A") : ink;
                if (hot) Edged(d, kill, 10.5, right, r, Semi, right: true);
                Put(d, kill, 10.5, kb, right, r.Y, r.Height, Semi, right: true);
                // A plain stopwatch outline before it (the emoji looked like a colored blob).
                double cx = right - kill.Length * 6.3 - 8, cy = r.Y + r.Height / 2 + .5; var pen = new Pen(kb, 1.2);
                d.DrawEllipse(null, pen, new Point(cx, cy), 4.2, 4.2);
                d.DrawLine(pen, new Point(cx, cy), new Point(cx, cy - 2.6));
                d.DrawLine(pen, new Point(cx - 1.6, cy - 6), new Point(cx + 1.6, cy - 6));
                right = cx - 10;
            }
            if (hot) Edged(d, View.Boss, 11, r.X + 6, r, Semi, max: Math.Max(30, right - r.X - 10));
            Put(d, View.Boss, 11, ink, r.X + 6, r.Y, r.Height, Semi, max: Math.Max(30, right - r.X - 10));
            // Time left to the enrage: a white mark with a soft glow that moves left over the life bar as the time runs out
            // (life to the left of it: ahead of the enrage; to the right: behind).
            if (View.BossEnrage >= 0 && View.BossEnrageTotal > 0)
            {
                double left = Math.Clamp(View.BossEnrage / View.BossEnrageTotal, 0, 1), mx = r.X + r.Width * left;
                var white = left < .15 ? Color.FromRgb(0xFF, 0x8A, 0x8A) : Colors.White;
                var glow = new LinearGradientBrush(Color.FromArgb(0, white.R, white.G, white.B), Color.FromArgb(70, white.R, white.G, white.B), 0);
                double gw = Math.Min(9, mx - r.X);
                // Over the name or the numbers only its two tips are drawn, so the text can still be read.
                double nameEnd = r.X + 6 + Math.Min(Text(View.Boss, 11, ink, Semi).Width, Math.Max(30, right - r.X - 10));
                if (mx < nameEnd + 3 || mx > right + 1)
                {
                    foreach (bool up in new[] { true, false })
                    {
                        double y0 = up ? r.Y : r.Bottom, y1 = up ? r.Y + 3.2 : r.Bottom - 3.2; var tip = new StreamGeometry();
                        using (var g = tip.Open()) { g.BeginFigure(new Point(mx - 3.5, y0), true, true); g.LineTo(new Point(mx + 3.5, y0), true, false); g.LineTo(new Point(mx, y1), true, false); }
                        tip.Freeze(); d.DrawGeometry(new SolidColorBrush(white), null, tip);
                    }
                    gw = 0;
                }
                else
                {
                if (gw > 0) d.DrawRectangle(glow, null, new Rect(mx - gw, r.Y, gw, r.Height));
                d.DrawRoundedRectangle(new SolidColorBrush(white), null, new Rect(mx - 1.25, r.Y + 1, 2.5, r.Height - 2), 1.2, 1.2);
                }
            }
            y += BossH;
            y = DrawDoing(d, y);
        }
        y = DrawRecap(d, y);

        // The rows: a bar as long as the share of the best, in the class color.
        double rh = RowH, top = View.Rows.Count > 0 ? Math.Max(1, View.Rows[0].Total) : 1;
        int n = RowsShown;
        if (n == 0) Put(d, View.Nearby ? T("Nadie cerca todavía", "Nobody nearby yet") : View.Empty ? T("Sin combate todavía", "No fight yet") : T("Nadie cuenta con este filtro", "Nobody counts with this filter"), 11.5, soft, 12, y + 2, rh);
        // More rows than fit: the mouse wheel moves the list.
        scroll = Math.Clamp(scroll, 0, Math.Max(0, View.Rows.Count - n));
        int rowsAs = RowsAs;
        if (n > 0 && rowsAs != List)
        {
            if (rowsAs == Groups) DrawGroups(d, y); else if (rowsAs == Table) DrawTable(d, y, n); else if (rowsAs == Thin) DrawThin(d, y, n); else DrawShort(d, y, n);
        }
        else for (int i = 0; i < n; i++)
        {
            var row = View.Rows[i + scroll];
            var c = ColorOf(row);
            var box = new Rect(6, y + 1, W - 12, rh - 2); if (row.Down) d.PushOpacity(Faint);
            d.DrawRoundedRectangle(B("#FFFFFF", style == 2 ? .0 : .035), null, box, 4, 4);
            if (style == 2) d.DrawRoundedRectangle(B("#121418", .78), null, box, 4, 4);
            double fill = Math.Clamp(row.Total / top, 0, 1);
            var grad = new LinearGradientBrush(Strong(c, style == 3 ? 150 : 120), Strong(c, style == 3 ? 70 : 40), 0); grad.Freeze();
            if (fill > 0) d.DrawRoundedRectangle(grad, null, new Rect(box.X, box.Y, Math.Max(3, box.Width * fill), box.Height), 4, 4);
            if (style == 3 && fill > 0) d.DrawRectangle(B(c), null, new Rect(box.X + box.Width * fill - 2, box.Y + 2, 2, box.Height - 4));
            if (row.Me) d.DrawRoundedRectangle(null, new Pen(B(accent, .9), 1), box, 4, 4);
            double cx = box.X + 4;
            if (View.Raid && MeterLook.ShowRank && !row.Skill) { Put(d, (i + scroll + 1).ToString(), Math.Min(10.5, rh * .48), soft, cx + 13, box.Y, box.Height, Semi, right: true); cx += 18; }
            if (MeterLook.ShowIcon)
            {
                double s = rh - 8;
                if (!row.Skill && Mask(row.Class) is { } m && row.Class != 0) { d.PushOpacityMask(m); d.DrawRectangle(B(Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40))), null, new Rect(cx, box.Y + (box.Height - s) / 2, s, s)); d.Pop(); }
                else if (row.Skill && IconStore.Get(row.Icon) is { } img) d.DrawImage(img, new Rect(cx, box.Y + (box.Height - s) / 2, s, s));
                else Star(d, B(c), new Point(cx + s / 2, box.Y + box.Height / 2), s * .52);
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
                    if (IconStore.Get(im.Icon) is { } pic) { d.PushClip(new RectangleGeometry(r, 3, 3)); d.DrawImage(Lit(row, pic), r); d.Pop(); }
                    else Put(d, im.Name.Length > 0 ? im.Name[..1] : "?", s * .5, soft, r.X + s / 2, r.Y, s, Bold, center: true);
                    if (im.Left > 0)
                    {
                        d.DrawRoundedRectangle(B("#000000", .45), new Pen(B(Lit(row, "#F2C230"), .6), 1), r, 3, 3);
                        Put(d, ((int)Math.Ceiling(im.Left)).ToString(), s * .44, ink, r.X + s / 2, r.Y - s * .08, s, Bold, center: true);
                    }
                    else d.DrawRoundedRectangle(null, new Pen(B(Lit(row, "#5BE08A"), .95), 1.3), r, 3, 3);
                    if (im.Tier >= 0)
                    {
                        // Big enough to read at a glance: it sticks out of the corner.
                        var tb = new Rect(r.Right - s * .38, r.Bottom - s * .5, s * .62, s * .64);
                        d.DrawRoundedRectangle(B(Lit(row, "#F2C230")), new Pen(B("#1A1300"), 1.2), tb, 3, 3);
                        Put(d, im.Tier.ToString(), s * .58, B("#1A1300"), tb.X + tb.Width / 2, tb.Y - s * .02, tb.Height, Bold, center: true);
                    }
                }
                cx += 2 * (s + 7) + 4;
            }
            // Columns from the right, each one always in its place: total, share, healing, DPS, deaths and power.
            double rx = box.Right - 6; double fs = Math.Min(12, rh * .5) * MeterLook.TextSize, wide = Math.Max(1, MeterLook.TextSize);
            if (View.Nearby)
            {
                // Out of a fight: power and the average level of the gear.
                Put(d, row.Total > 0 ? T($"Nv. {row.Total}", $"Lv. {row.Total}") : "", fs, B(accent), rx, box.Y, box.Height, Bold, right: true); rx -= 54;
                if (row.Power > 0) Put(d, row.Power.ToString("N0", CultureInfo.InvariantCulture), fs - .5, soft, rx, box.Y, box.Height, Semi, right: true);
                else if (row.Total == 0) Put(d, T("sin datos", "no data"), fs - 1.5, dim, rx + 54, box.Y, box.Height, Semi, right: true);
                rx -= 56;
                if (MeterLook.ShowSeason && row.Season > 0 && rx - cx > 130) { Put(d, row.Season.ToString(), fs - 1.5, B(SeasonColor), rx, box.Y, box.Height, Semi, right: true); rx -= 40 * wide; }
                double armed = WeaponRoom(row, fs); if (rx - cx - armed < 40) armed = 0; // no room: the name first
                Put(d, row.Name == "" ? "?" : row.Name, fs, B(Color.FromRgb((byte)Math.Min(255, c.R + 60), (byte)Math.Min(255, c.G + 60), (byte)Math.Min(255, c.B + 60))), cx, box.Y, box.Height, Semi, max: Math.Max(20, rx - cx - 4 - armed));
                if (armed > 0)
                {
                    double wx = cx + Math.Min(Text(row.Name == "" ? "?" : row.Name, fs, ink, Semi).Width, Math.Max(20, rx - cx - 4 - armed)) + 8;
                    DrawWeapon(d, row, fs, wx, box);
                }
                long nu = row.Uuid; spots.Add((box, () => RowClicked?.Invoke(nu)));
                y += rh; continue;
            }
            cx += DrawVow(d, row, cx, box.Y, box.Height);
            // Columns in the chosen order, from the right; when it is too narrow for the name, the least needed ones are left out.
            var shown = Columns(rx - cx - 60, wide, false);
            double blank = 0;
            for (int k = shown.Count - 1; k >= 0; k--)
            {
                var (key, width) = shown[k];
                if (key == "deaths")
                {
                    if (row.Deaths > 0) { Put(d, row.Deaths.ToString(), fs - 1, B("#EE6B6B"), rx, box.Y, box.Height, Bold, right: true); Put(d, "\u2620", fs, B("#EE6B6B"), rx - 9 * wide, box.Y, box.Height, Symbols, right: true); }
                }
                else Put(d, Cell(key, row, false), key is "power" or "season" ? fs - 1.5 : fs, key switch { "season" => B(SeasonColor), "dps" => ink, "hps" => B(Lit(row, "#5BE08A")), "power" => dim, _ => soft }, rx, box.Y, box.Height, key == "dps" ? Bold : Semi, right: true);
                rx -= width;
                // What is really empty before the first column: no deaths, or what the longest number leaves of its place (not this number's, so it does not come and go).
                if (key == "deaths") blank = row.Deaths > 0 ? 0 : blank + width;
                else blank = Math.Max(0, width - Text(key is "share" or "crit" or "luck" ? "88.8%" : key == "season" ? "8888" : "88.8M", key is "power" or "season" ? fs - 1.5 : fs, ink, key == "dps" ? Bold : Semi).Width - 6);
                // With a warning next to the name, the room its neighbor does not use goes to the name.
                if (k == 0 && row.Bad > 0) { double used = key == "deaths" ? (row.Deaths > 0 ? 26 * wide : 0) : Text(Cell(key, row, false), key is "power" or "season" ? fs - 1.5 : fs, ink, Semi).Width; rx += Math.Max(0, width - used - 6); }
            }
            Put(d, row.Name == "" ? "?" : row.Name, fs, row.Skill ? ink : B(Color.FromRgb((byte)Math.Min(255, c.R + 60), (byte)Math.Min(255, c.G + 60), (byte)Math.Min(255, c.B + 60))), cx, box.Y, box.Height, Semi, max: Math.Max(20, rx - cx - 4 - BadRoom(row)));
            Bad(d, row, fs, cx, rx - 4, box.Y, box.Height);
            // In a fight the weapon only takes room nobody uses: the whole name and the warning go first.
            // Too narrow for the column of the Season Strength: it takes the place of the deaths while there are none.
            if (MeterLook.ShowSeason && row.Season > 0 && row.Deaths == 0 && row.Bad == 0 && shown.Count > 0 && shown[0].Key == "deaths" && !shown.Any(c => c.Key == "season"))
            {
                double place = rx + shown[0].Width, wide4 = Text(row.Season.ToString(), fs - 1.5, dim, Semi).Width;
                if (cx + Text(row.Name == "" ? "?" : row.Name, fs, ink, Semi).Width + wide4 + 8 <= place) { Put(d, row.Season.ToString(), fs - 1.5, B(SeasonColor), place, box.Y, box.Height, Semi, right: true); blank = place - wide4 - 4 - rx; }
            }
            if (MeterLook.ShowWeapon && !row.Skill && WeaponRoom(row, fs) is > 0 and var arms)
            {
                double after = cx + Text(row.Name == "" ? "?" : row.Name, fs, ink, Semi).Width + BadRoom(row);
                if (after + arms <= rx - 2 + (row.Bad > 0 ? 0 : blank)) DrawWeapon(d, row, fs, after + 8, box);
            }
            if (row.Down) d.Pop();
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
        if (MeterLook.ShowFooter && !Slim)
        {
            d.DrawRectangle(B("#FFFFFF", .06), null, new Rect(8, y, W - 16, 1));
            Put(d, (View.Rows.Count > RowsShown && RowsAs != Groups && !View.ShowHistory ? $"{scroll + 1}–{scroll + RowsShown} {T("de", "of")} " : "") + View.Rows.Count + " " + (View.Rows.Count > 0 && View.Rows.All(x => x.Skill) ? T("habilidades", "skills") : T("jugadores", "players")), 10.5, dim, 10, y + 1, Foot - 2, Semi);
            if (!View.Nearby)
            {
                Put(d, MeterLook.Short(View.Dps) + " DPS", 11, B(accent), W - 10, y + 1, Foot - 2, Bold, right: true);
                Put(d, MeterLook.Short(View.Total) + " " + T("DAÑO", "DMG"), 11, B("#5BE08A"), W - 78, y + 1, Foot - 2, Bold, right: true);
            }
        }
    }

    /// <summary>A player's weapon in their row: a sword and its level, in the color of its quality ("+": at least that level).</summary>
    static string WeaponText(in MeterView.Row row) => row.Weapon.Level > 0 ? row.Weapon.Level + (row.Weapon.More ? "+" : "") : "";
    double WeaponRoom(in MeterView.Row row, double fs) => WeaponText(row) is { Length: > 0 } s ? Text(s, fs - .5, Brushes.White, Bold).Width + fs + 14 : 0;
    void DrawWeapon(DrawingContext d, in MeterView.Row row, double fs, double x, Rect box)
    {
        double sw = fs + 1; var gold = B(MeterDetail.QualityColor[Math.Clamp(row.Weapon.Quality, 0, 6)]);
        d.PushTransform(new MatrixTransform(sw / 16, 0, 0, sw / 16, x, box.Y + (box.Height - sw) / 2)); d.DrawGeometry(gold, null, MeterView.Sword); d.Pop();
        Put(d, WeaponText(row), fs - .5, gold, x + sw + 3, box.Y, box.Height, Bold);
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
        // More than fit: the mouse wheel moves the list, and a thin mark at the side says where it is.
        int fit = RowsShown - 1, more = View.History.Count - fit; histScroll = Math.Clamp(histScroll, 0, Math.Max(0, more));
        if (more > 0) { double all = fit * 34 - 4, tall = Math.Max(14, all * fit / View.History.Count); d.DrawRoundedRectangle(B("#FFFFFF", .28), null, new Rect(W - 4, y + 2 + (all - tall) * histScroll / more, 2.5, tall), 1.2, 1.2); }
        foreach (var f in View.History.Skip(histScroll).Take(fit))
        {
            int i = f.Index;
            Line(f.Test != "" ? f.Test : f.Boss == "" ? T("Combate", "Fight") : f.Boss, (f.Kind != "" ? f.Kind + " · " : "") + (f.When.Date == DateTime.Today ? "" : f.When.Date == DateTime.Today.AddDays(-1) ? T("ayer ", "yesterday ") : f.When.ToString("d MMM ", CultureInfo.CurrentCulture)) + f.When.ToString("t", CultureInfo.CurrentCulture) + " · " + MeterLook.Clock(f.Seconds), MeterLook.Short(f.Dps), View.Fight == i || View.Lit == i, () => FightClicked?.Invoke(i));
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
        if (pulling != 0) { pulling = 0; ReleaseMouseCapture(); MeterLook.Save(); Resized?.Invoke(); e.Handled = true; return; }
        var p = e.GetPosition(this);
        foreach (var (box, act) in spots) if (box.Contains(p)) { act(); e.Handled = true; return; }
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this);
        int edge = EdgeAt(p);
        if (edge > 0 && !spots.Any(x => x.Box.Contains(p))) { pulling = edge; CaptureMouse(); e.Handled = true; return; }
        if (p.Y < HeadH && !spots.Any(x => x.Box.Contains(p))) { Drag?.Invoke(); e.Handled = true; }
    }
    int scroll, histScroll;
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (View.ShowHistory) { histScroll = Math.Clamp(histScroll - Math.Sign(e.Delta) * 2, 0, Math.Max(0, View.History.Count - RowsShown + 1)); InvalidateVisual(); e.Handled = true; return; }
        if (View.Rows.Count <= RowsShown) return;
        scroll = Math.Clamp(scroll - Math.Sign(e.Delta) * 2, 0, View.Rows.Count - RowsShown); InvalidateVisual(); e.Handled = true;
    }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { SettingsClicked?.Invoke(); e.Handled = true; }
    protected override Size MeasureOverride(Size s) { if (Width != W) Width = W; return new(W, Measure()); }

    /// <summary>The deeper look, in the made-up fights: only when it is on.</summary>
    static void Extras(MeterView v, params (string Name, int Bad)[] bad)
    {
        if (MeterLook.BossMarks) foreach (var (id, stacks, left, total) in new[] { (2205031, 3, 4.1, 5.0), (2200251, 1, 7.6, 10.0), (2300621, 4, 5.2, 8.0), (2110111, 1, 14.0, 20.0), (2201161, 1, 2.1, 10.0), (2110099, 1, 6.4, 8.0) }) { var (n, icon) = MarkNames.Of(id); if (icon != "") v.Marks.Add((n, icon, stacks, left, total)); }
        if (MeterLook.Mechanics) for (int i = 0; i < v.Rows.Count; i++) foreach (var (n, k) in bad) if (v.Rows[i].Name == n) v.Rows[i] = v.Rows[i] with { Bad = k };
    }
    /// <summary>Made-up data for the preview in the settings.</summary>
    public static MeterView Sample()
    {
        var v = new MeterView { Boss = "Lampsis", BossLife = .62, BossKill = 140, BossEnrage = 390, BossEnrageTotal = 480, BossLifeAtEnrage = .09, Seconds = 222, Live = true, Empty = false, Doing = new("Toru", 9, false, 3395163, 2, 3.5, .64, -1), CastName = "Triple Light Blade Cleave" };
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
        double sum = dps.Sum(); for (int i = 0; i < v.Rows.Count; i++) v.Rows[i] = v.Rows[i] with { Season = 4576 - i * 131, Vow = i switch { 0 => Vows.Haste, 1 => Vows.Luck, 2 => Vows.Crit, 3 => Vows.Mastery, 4 => Vows.Versatility, _ => 0 }, Share = dps[i] / sum, Crit = .61 - i * .04, Luck = .34 + i % 3 * .04, Weapon = (380 - i * 10, i == 2, i == 4 ? 4 : 5) };
        v.Dps = sum; v.Total = (long)(sum * 222);
        Extras(v, ("Nappo", 1), ("Kuro", 2));
        return v;
    }
}
