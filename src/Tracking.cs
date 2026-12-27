using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What you track, per class: bars, each with the buffs and skills you put on it and its own look, and the alerts for them.
/// The bars of the class you are playing are the ones shown. Turned off, nothing is read or kept.
/// </summary>
public static class Tracking
{
    /// <summary>A buff ('B') or a skill ('S') on a bar, with the moments to warn about it.</summary>
    public class Item
    {
        public char Kind; public int Id; public string Name = "", Icon = ""; public int Charges = 1, WarnBefore; public bool OnGain, OnLoss, OnReady;
        public bool IsSkill => Kind == 'S';
        /// <summary>The name you gave it ("": none), and the one to show.</summary>
        public string Alias = ""; public string Shown => Alias != "" ? Alias : Name;
        /// <summary>The sigils counter has nothing to lose: there, the same mark says that the ultimate's time shows too.</summary>
        public bool ShowsUlt { get => Id == Sigils.Id && OnLoss; set => OnLoss = value; }
        /// <summary>The counter of sigils also says when they run out (it does unless it was turned off).</summary>
        public bool Guides { get => Id == Sigils.Id && WarnBefore != -1; set => WarnBefore = value ? 0 : -1; }
        public bool SaysLoss => OnLoss && Id != Sigils.Id;
    }
    /// <summary>A bar: its items, what it shows (0 cooldowns, 1 buffs, 2 both, 3 buffs of the party), its look and where it sits.</summary>
    public class Bar
    {
        public string Name = "Barra 1"; public int Tracks = 2; public bool Bars, Round, Vertical, HideOnCooldown, Visible = true;
        public double Size = 40, Spacing = 4, Opacity = 1, Left = double.NaN, Top = double.NaN, Zoom = 1;
        /// <summary>Party bars: only this player ("": everyone around).</summary>
        public string Only = "";
        public List<Item> Items = new();
    }

    /// <summary>A set of bars of a class; a class may have several and uses one.</summary>
    public class Preset { public string Name = "Preajuste 1"; public List<Bar> Bars = new() { new Bar() }; }
    public class Profile { public List<Preset> Presets = new() { new Preset() }; public int Active; public Preset Now => Presets[Math.Clamp(Active, 0, Presets.Count - 1)]; }

    public static bool On;
    /// <summary>What you put on the enemy and have to keep there: on a bar, it also shows when it is missing.</summary>
    public static readonly HashSet<int> OnEnemy = new() { 2200251 }; // Thunder Curse
    /// <summary>One of those on a bar: its stacks (0 if it is missing) and the time left.</summary>
    public static TrackPanel.Cell EnemyCell(Item it, int stacks, double left, double total) => stacks <= 0
        ? new(it.Icon, it.Shown, "0", "", 0, true, true, false, false)
        : new(it.Icon, it.Shown, stacks.ToString(), left >= 0 ? Seconds(Math.Max(0, left)) : "", left >= 0 && total > 0 ? Math.Clamp(left / total, 0, 1) : 1, it.WarnBefore > 0 && left >= 0 && left <= it.WarnBefore, false, false, false);
    /// <summary>When the bars show: 0 always; 1 in fights; 2 in fights and while a skill comes back.</summary>
    public static int During;
    /// <summary>The class played last, for the bars while the game has not said it yet.</summary>
    public static int LastClass;
    public static readonly Dictionary<int, Profile> Profiles = new();
    public static int Version;
    static readonly string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "rastreo.txt");
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The profile of a class, with one preset of one empty bar the first time.</summary>
    public static Profile ProfileOf(int cls) { if (!Profiles.TryGetValue(cls, out var l)) Profiles[cls] = l = new(); return l; }
    /// <summary>The bars of the preset a class uses.</summary>
    public static List<Bar> Of(int cls)
    {
        var own = ProfileOf(cls).Now.Bars;
        // After them, the ones of General: they show with any class.
        return Profiles.TryGetValue(General, out var all) && all.Now.Bars.Any(b => b.Items.Count > 0) ? own.Concat(all.Now.Bars.Where(b => b.Items.Count > 0)).ToList() : own;
    }
    /// <summary>In place of a class: the bars for all of them.</summary>
    public const int General = 100;

    // Lines: "on", "during", "last", then P;class;active, Q;name for each preset, R;... for each bar of it and I;... for each item (the name last, it may have ';').
    public static void Load()
    {
        try
        {
            Profiles.Clear();
            Profile prof = null; List<Bar> bars = null; Bar bar = null;
            double D(string s, double d) => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : d;
            foreach (var l in File.ReadAllLines(File_))
            {
                var p = l.Split(';');
                switch (p[0])
                {
                    case "on": On = p.Length > 1 && p[1] == "1"; break;
                    case "during": During = p.Length > 1 && p[1] == "1" ? 1 : 0; break;
                    case "last" when p.Length > 1 && int.TryParse(p[1], out int lc): LastClass = lc; break;
                    case "P" when p.Length > 2 && int.TryParse(p[1], out int c): Profiles[c] = prof = new() { Active = int.TryParse(p[2], out int ac) ? ac : 0 }; prof.Presets.Clear(); bars = null; bar = null; break;
                    case "Q" when prof != null: var pr = new Preset { Name = l.Split(';', 2)[1] }; pr.Bars.Clear(); prof.Presets.Add(pr); bars = pr.Bars; bar = null; break;
                    case "R" when bars != null && p.Length >= 14:
                        var q = l.Split(';', 14);
                        bars.Add(bar = new Bar { Tracks = (int)D(q[1], 2), Bars = q[2] == "1", Round = q[3] == "1", Vertical = q[4] == "1", HideOnCooldown = q[5] == "1", Visible = q[6] != "0", Size = Math.Clamp(D(q[7], 40), 20, 80), Spacing = Math.Clamp(D(q[8], 4), 0, 24), Opacity = Math.Clamp(D(q[9], 1), .2, 1), Left = D(q[10], double.NaN), Top = D(q[11], double.NaN), Zoom = Math.Clamp(D(q[12], 1), .5, 2.5), Name = q[13] });
                        break;
                    case "O" when bar != null && p.Length > 1: bar.Only = l.Split(';', 2)[1]; break;
                    case "K" when bar?.Items.Count > 0: bar.Items[^1].Alias = l.Split(';', 2)[^1].Trim(); break;
                    case "I" when bar != null && p.Length >= 10:
                        var r = l.Split(';', 10);
                        if (int.TryParse(r[2], out int id)) bar.Items.Add(new Item { Kind = r[1] == "S" ? 'S' : 'B', Id = id, Charges = (int)D(r[3], 1), WarnBefore = (int)D(r[4], 0), OnGain = r[5] == "1", OnLoss = r[6] == "1", OnReady = r[7] == "1", Icon = r[8], Name = r[9] });
                        break;
                }
            }
        }
        catch { }
        foreach (var it in Profiles.Values.SelectMany(p => p.Presets).SelectMany(p => p.Bars).SelectMany(b => b.Items))
            if (it.Id == Sigils.Id) it.Name = Sigils.Name; else if (it.Id == Sigils.LastId) it.Name = Sigils.LastName; // in the language of now
        foreach (var prof in Profiles.Values) { if (prof.Presets.Count == 0) prof.Presets.Add(new()); foreach (var pr in prof.Presets) if (pr.Bars.Count == 0) pr.Bars.Add(new()); }
    }
    public static void Save()
    {
        Version++;
        string F(double v) => v.ToString(Inv);
        var o = new List<string> { "on;" + (On ? 1 : 0), "during;" + During, "last;" + LastClass };
        foreach (var (c, prof) in Profiles)
        {
            if (prof.Presets.Count == 1 && prof.Presets[0].Bars.Count == 1 && prof.Presets[0].Bars[0].Items.Count == 0 && double.IsNaN(prof.Presets[0].Bars[0].Left)) continue; // an untouched class
            o.Add($"P;{c};{prof.Active}");
            foreach (var pr in prof.Presets)
            {
            o.Add("Q;" + pr.Name);
            foreach (var b in pr.Bars)
            {
                o.Add($"R;{b.Tracks};{(b.Bars ? 1 : 0)};{(b.Round ? 1 : 0)};{(b.Vertical ? 1 : 0)};{(b.HideOnCooldown ? 1 : 0)};{(b.Visible ? 1 : 0)};{F(b.Size)};{F(b.Spacing)};{F(b.Opacity)};{F(b.Left)};{F(b.Top)};{F(b.Zoom)};{b.Name}");
                if (b.Only != "") o.Add("O;" + b.Only);
                foreach (var i in b.Items) o.Add($"I;{i.Kind};{i.Id};{i.Charges};{i.WarnBefore};{(i.OnGain ? 1 : 0)};{(i.OnLoss ? 1 : 0)};{(i.OnReady ? 1 : 0)};{i.Icon};{i.Name}" + (i.Alias != "" ? "\nK;" + i.Alias : ""));
            }
            }
        }
        try { Directory.CreateDirectory(Path.GetDirectoryName(File_)); File.WriteAllLines(File_, o); } catch { }
    }

    /// <summary>
    /// How a skill stands now: charges ready and seconds to the next one. The game sends the cooldown without your reductions
    /// and how much of it has passed; "Skill CD Reduction" shortens it and "CD Boost" makes it run faster.
    /// </summary>
    public static (int Ready, double Left, double Each) Cooldown(World.Cooldown c, int charges, double now, double reduction, double boost, double flat)
    {
        int cap = c.Kind == 1 && charges > 1 ? charges : 1;
        if (c.Duration <= 0) return (cap, 0, 0); // no cooldown, or one that only the game's next message can end
        double scale = Math.Clamp((1 - reduction) * (1 - Math.Max(0, flat) / c.Duration), .05, 1), each = c.Duration * scale, speed = 1 + Math.Max(0, boost);
        double progress = Math.Min(cap * each, c.Passed * scale + Math.Max(0, now - c.At) * 1000 * speed);
        int have = Math.Min(cap, (int)(progress / each));
        return have >= cap ? (cap, 0, each / speed / 1000) : (have, ((have + 1) * each - progress) / speed / 1000, each / speed / 1000);
    }

    /// <summary>
    /// Skills that have one more charge only with a talent or an emblem factor. The game's table gives the most they can have, not what each one has:
    /// without it a full Volt Surge comes with 45 s passed, one charge, and not 90.
    /// </summary>
    static readonly Dictionary<int, (int Alone, int With)> MoreCharges = new() { [1730] = (1, 3050460), [1616] = (1, 2208550), [2420] = (1, 3054510) };
    /// <summary>How many charges a skill has now. What the game says has passed of its cooldown is never more than it can hold: with more than expected, that counts.</summary>
    public static int ChargesNow(int skill, int most, Func<int, bool> has, World.Cooldown c)
    {
        if (!MoreCharges.TryGetValue(skill, out var m)) return most;
        int n = m.Alone + (has(m.With) ? 1 : 0);
        return c.Kind == 1 && c.Duration > 0 ? Math.Clamp((c.Passed + c.Duration - 1) / c.Duration, n, m.Alone + 1) : n;
    }

    public static string Seconds(double s) => s >= 60 ? $"{(int)s / 60}:{(int)s % 60:00}" : s >= 10 ? $"{Math.Ceiling(s):0}" : $"{Math.Ceiling(s * 10) / 10:0.0}";
}

/// <summary>
/// The names and icons of buffs and skills (from resonance-logs-cn). Only loaded while the tracking page is open, then let go.
/// </summary>
public sealed class Catalog
{
    public record Entry(char Kind, int Id, string Name, string Icon, int Class, int From, int Buff);
    public readonly List<Entry> Buffs = new(), Skills = new();
    public readonly Dictionary<int, string> BuffNames = new();
    public readonly Dictionary<int, string> BuffIcons = new();
    public readonly Dictionary<int, int> Charges = new();
    public readonly Dictionary<int, List<int>> Suggested = new();

    public static Catalog Read()
    {
        var c = new Catalog();
        using var s = typeof(Catalog).Assembly.GetManifestResourceStream("Rastreo.dat");
        if (s == null) return c;
        using var z = new GZipStream(s, CompressionMode.Decompress);
        using var r = new StreamReader(z);
        for (string l; (l = r.ReadLine()) != null;)
        {
            var p = l.Split('\t');
            int N(int i) => i < p.Length && int.TryParse(p[i], out int v) ? v : 0;
            switch (p[0])
            {
                case "B": c.Buffs.Add(new('B', N(1), p[2], p[3], 0, 0, 0)); c.BuffNames[N(1)] = p[2]; if (p[3] != "") c.BuffIcons[N(1)] = p[3]; break;
                case "S": c.Skills.Add(new('S', N(2), p[3], p[4], N(1), 0, 0)); break;
                case "V": c.Skills.Add(new('V', N(2), p[3], p[4], N(1), N(5), N(6))); break;
                case "F": c.Skills.Add(new('F', N(1), p[2], p[3], 0, 0, 0)); break;
                case "D": c.Skills.Add(new('D', N(1), p[2], p[3], 0, 0, 0)); break;
                case "C": c.Charges[N(1)] = N(2); break;
                case "K": (c.Suggested.TryGetValue(N(1), out var k) ? k : c.Suggested[N(1)] = new()).Add(N(2)); break;
            }
        }
        c.Buffs.Add(new('B', Sigils.Id, Sigils.Name, Sigils.Icon, 0, 0, 0)); c.BuffNames[Sigils.Id] = Sigils.Name; c.BuffIcons[Sigils.Id] = Sigils.Icon;
        c.Buffs.Add(new('B', Sigils.LastId, Sigils.LastName, Sigils.LastIcon, 0, 0, 0)); c.BuffNames[Sigils.LastId] = Sigils.LastName; c.BuffIcons[Sigils.LastId] = Sigils.LastIcon;
        if (c.Suggested.TryGetValue(1, out var storm) && !storm.Contains(2200251)) storm.Insert(0, 2200251); // Thunder Curse, on the enemy
        if (storm != null && !storm.Contains(Sigils.Id)) storm.InsertRange(0, new[] { Sigils.Id, Sigils.LastId });
        return c;
    }
}

/// <summary>
/// Icons, kept on disk after the first download and in memory only small and only those in use.
/// They come from this project's repository, one at a time, when a buff or skill that needs them is picked.
/// </summary>
public static class IconStore
{
    public static string Origin = "https://raw.githubusercontent.com/leo45v/bpsr-lala-overlay/main/iconos/";
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "iconos");
    static readonly Dictionary<string, ImageSource> kept = new();
    static readonly HashSet<string> asked = new();
    static HttpClient web;
    public static int Version;

    public static ImageSource Get(string icon)
    {
        if (string.IsNullOrEmpty(icon) || icon.Contains("..")) return null;
        if (kept.TryGetValue(icon, out var x)) return x;
        var file = Path.Combine(Folder, icon.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(file) && Path.Combine(AppContext.BaseDirectory, "iconos", icon.Replace('/', Path.DirectorySeparatorChar)) is var near && File.Exists(near)) file = near; // beside the program
        if (File.Exists(file))
        {
            try
            {
                var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 64; b.UriSource = new Uri(file); b.EndInit(); b.Freeze();
                return kept[icon] = b;
            }
            catch { return kept[icon] = null; }
        }
        if (asked.Add(icon)) _ = Download(icon, file);
        return null;
    }
    static async Task Download(string icon, string file)
    {
        try
        {
            web ??= new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var bytes = Directory.Exists(Origin) ? await File.ReadAllBytesAsync(Path.Combine(Origin, icon)) : await web.GetByteArrayAsync(Origin + string.Join("/", icon.Split('/').Select(Uri.EscapeDataString)));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            await File.WriteAllBytesAsync(file + ".new", bytes); File.Move(file + ".new", file, true); // whole or not at all: half written it would be taken as broken
            Version++;
        }
        catch { await Task.Delay(60000); asked.Remove(icon); } // no internet: asked for again in a minute
    }
    /// <summary>Lets go of the icons in memory (they stay on disk).</summary>
    public static void Release() { kept.Clear(); asked.Clear(); web?.Dispose(); web = null; }
}

/// <summary>
/// A bar over the game, drawn as it was set up: icons (square or round, in a row or a column) or bars with the name.
/// Buffs show only while you have them, with their time and stacks; skills always, dark while they come back.
/// </summary>
public class TrackPanel : FrameworkElement
{
    /// <summary>Fill: for a skill the part of the cooldown still to go; for a buff the part of its time left.</summary>
    public record Cell(string Icon, string Name, string Corner, string Below, double Fill, bool Warn, bool Dim, bool Ready, bool Skill, string Who = null, Color? WhoColor = null, string Main = null, string Tone = null, bool Wide = false);
    static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static SolidColorBrush B(byte a, byte r, byte g, byte b) { var s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    static readonly Brush Back = B(0xB8, 0x10, 0x12, 0x16), Shade = B(0xB0, 0, 0, 0), Ink = B(255, 255, 255, 255), Red = B(255, 255, 96, 88), Gold = B(255, 255, 209, 72), Green = B(255, 110, 231, 160), Gray = B(255, 60, 63, 70),
        Track = B(0xE0, 0x1A, 0x1C, 0x21), BuffFill = B(0xF0, 0x2F, 0x7D, 0x5B), CdFill = B(0xF0, 0x4A, 0x4D, 0x55), ReadyFill = B(0xF0, 0x2F, 0x7D, 0x5B), WarnFill = B(0xF0, 0x9C, 0x3A, 0x30);
    static readonly Pen Outline = new(B(235, 8, 10, 16), 3) { LineJoin = PenLineJoin.Round }, Edge = new(B(0xFF, 0x2E, 0x30, 0x36), 1);
    List<Cell> cells = new(); string drawn = "";
    public Tracking.Bar Style = new();
    public TrackPanel() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); Width = Height = 40; }

    double S => Style.Size;
    bool Below => !Style.Bars && cells.Any(c => !c.Skill);
    /// <summary>Party bars in icons: one line per player, the name and then their buffs.</summary>
    bool Rows => Style.Tracks == 3 && !Style.Bars;
    /// <summary>A cell with more to say under its icon takes more room.</summary>
    double Room(Cell c) => c.Wide && !Style.Bars ? 1.75 : 1;
    double Room(IEnumerable<Cell> l) => l.Sum(Room);
    double NameWidth => S * 3.4;
    /// <summary>Redraws only if something that is seen changed (a second less, a stack more).</summary>
    public void Set(List<Cell> c, bool force = false)
    {
        var st = Style;
        string key = string.Join("|", c.Select(x => $"{x.Icon}{x.Corner}{x.Main}{x.Below}{(int)(x.Fill * 60)}{x.Warn}{x.Dim}{x.Ready}{x.Tone}")) + $"{st.Size}{st.Spacing}{st.Bars}{st.Round}{st.Vertical}" + IconStore.Version + (c.Any(w => w.Warn) ? Environment.TickCount64 / 250 % 2 : 0);
        if (key == drawn && !force) return;
        drawn = key; cells = c;
        int n = Math.Max(1, c.Count); double gap = st.Spacing;
        if (Rows)
        {
            var groups = c.GroupBy(x => x.Who).ToList(); int most = groups.Count == 0 ? 1 : groups.Max(g => g.Count()); double wideRow = groups.Count == 0 ? 1 : groups.Max(Room);
            double ch = S + S * .42; Width = NameWidth + wideRow * S + (most - 1) * gap + 8; Height = groups.Count * ch + (groups.Count - 1) * gap + 8;
        }
        else if (st.Bars) { Width = S * 6.2 + 8; Height = n * S + (n - 1) * gap + 8; }
        else
        {
            double cw = S, ch = S + (Below ? S * .42 : 0);
            if (st.Vertical) { Width = (c.Count == 0 ? 1 : c.Max(Room)) * cw + 8; Height = n * ch + (n - 1) * gap + 8; } else { Width = Math.Max(1, Room(c)) * cw + (n - 1) * gap + 8; Height = ch + 8; }
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        if (cells.Count == 0) return;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip, s = S, gap = Style.Spacing, x = 4, y = 4;
        bool blink = Environment.TickCount64 / 250 % 2 == 0, below = Below;
        if (!Style.Bars) d.DrawRoundedRectangle(Back, null, new Rect(0, 0, Width, Height), 6, 6);
        string who = null; bool firstRow = true;
        foreach (var c in cells)
        {
            if (Rows && c.Who != who)
            {
                // A new player: down a line, their name on the left.
                if (!firstRow) y += s + s * .42 + gap;
                firstRow = false; who = c.Who; x = 4 + NameWidth;
                var nt = new FormattedText(c.Who ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Math.Max(10, s * .32), c.WhoColor is { } wc ? new SolidColorBrush(wc) : Ink, dpi) { MaxTextWidth = NameWidth - 8, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
                d.DrawText(nt, new Point(6, y + (s - nt.Height) / 2));
            }
            double side = (Style.Vertical && !Rows ? cells.Max(Room) - 1 : Room(c) - 1) * s / 2; x += side;
            var tone = c.Tone == null ? null : MeterDetail.Hex(c.Tone);
            var box = new Rect(x, y, s, s);
            Geometry clip = Style.Round ? new EllipseGeometry(box) : new RectangleGeometry(box, s * .12, s * .12);
            d.PushClip(clip);
            var img = IconStore.Get(c.Icon);
            if (img != null) d.DrawImage(img, box);
            else
            {
                d.DrawRectangle(Gray, null, box);
                if (c.Below == "" || !c.Skill || c.Ready || Style.Bars)
                {
                    var t = new FormattedText(Short(c.Name), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, s * .3, Ink, dpi);
                    d.DrawText(t, new Point(x + (s - t.Width) / 2, y + (s - t.Height) / 2));
                }
            }
            if (c.Dim) d.DrawRectangle(Shade, null, box);
            if (c.Skill && c.Fill > 0 && c.Fill < 1 && !Style.Bars) d.DrawRectangle(Shade, null, new Rect(x, y, s, s * c.Fill));
            d.Pop();
            var edge = c.Warn ? (blink ? Red : null) : c.Ready && (c.Skill || c.Main != null) ? Green : null;
            if (tone != null)
            {
                // The moment to use it shines.
                if (c.Ready) foreach (double wide in new[] { 11.0, 7 }) d.DrawGeometry(null, new Pen(MeterDetail.Hex(c.Tone, .28), wide), clip);
                edge = tone;
            }
            if (edge != null) d.DrawGeometry(null, new Pen(edge, 2.5), clip);
            if (Style.Bars)
            {
                // The bar beside the icon: a buff empties as its time runs out; a skill fills while it comes back.
                var r = new Rect(x + s + 4, y, s * 5.2 - 4, s);
                d.DrawRoundedRectangle(Track, Edge, r, 4, 4);
                double part = c.Skill ? (c.Ready ? 1 : 1 - c.Fill) : c.Fill <= 0 ? 1 : c.Fill;
                if (part > 0) d.DrawRoundedRectangle(tone != null ? MeterDetail.Hex(c.Tone, .5) : c.Warn ? WarnFill : c.Skill ? (c.Ready ? ReadyFill : CdFill) : c.Ready ? ReadyFill : BuffFill, null, new Rect(r.X, r.Y, r.Width * Math.Clamp(part, 0, 1), r.Height), 4, 4);
                var right = (c.Below + (c.Corner != "" ? (c.Below != "" ? "  " : "") + "×" + c.Corner : "")).Trim();
                double size = Math.Max(10, s * .34);
                var rt = new FormattedText(right, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, c.Warn ? Red : Ink, dpi);
                var nt = new FormattedText(c.Name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, Ink, dpi) { MaxTextWidth = Math.Max(10, r.Width - rt.Width - 20), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
                d.DrawText(nt, new Point(r.X + 8, r.Y + (s - nt.Height) / 2));
                if (right != "") d.DrawText(rt, new Point(r.Right - 8 - rt.Width, r.Y + (s - rt.Height) / 2));
                y += s + gap;
                continue;
            }
            if (c.Main != null) Label(d, c.Main, x + s / 2, y + s * .2, s * (c.Main.Length > 3 ? .36 : c.Main.Length > 2 ? .42 : .5), c.Tone is null or Sigils.Gray ? (c.Ready ? Green : Ink) : tone, false, dpi);
            if (c.Corner != "") Label(d, c.Corner, x + s - 2, y + s - s * .36, s * .3, Gold, true, dpi);
            if (c.Below != "") Label(d, c.Below, x + s / 2, c.Skill && !c.Ready ? y + (s - s * .4) / 2 : y + s, s * .36, c.Warn ? Red : tone ?? Ink, false, dpi);
            x -= side; if (Rows) { x += s + side * 2 + gap; continue; }
            double step = (Style.Vertical ? s + (below ? s * .42 : 0) : s + side * 2) + gap;
            if (Style.Vertical) y += step; else x += step;
        }
    }
    static string Short(string n) => string.Concat(n.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    void Label(DrawingContext d, string s, double x, double y, double size, Brush c, bool right, double dpi)
    {
        var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, c, dpi);
        var g = t.BuildGeometry(new Point(right ? x - t.Width : x - t.Width / 2, y));
        d.DrawGeometry(null, Outline, g); d.DrawGeometry(c, null, g);
    }

    /// <summary>Made-up values for the items of a bar, to see it in the settings and while placing it.</summary>
    public static List<Cell> Sample(Tracking.Bar b)
    {
        if (b.Tracks == 3)
        {
            var buffs = b.Items.Where(i => !i.IsSkill).Take(6).ToList();
            var who = b.Only != "" ? new[] { (b.Only, "#7BC21A") } : new[] { ("Lala", "#7BC21A"), ("Nappo", "#8E63CF"), ("Kuro", "#D1A21C") };
            var l = new List<Cell>();
            for (int p = 0; p < who.Length; p++)
                for (int i = 0; i < Math.Max(1, buffs.Count - p); i++)
                {
                    var x = buffs.Count > 0 ? buffs[i] : null; string nm = x?.Shown ?? "Buff"; if (x?.Id == Sigils.LastId) { l.Add(Sigils.LastCell(x, new(0, false, 10, 0, 86 - p * 10), b.Bars, who[p].Item1, (Color)ColorConverter.ConvertFromString(who[p].Item2))); continue; } if (x?.Id == Sigils.Id) { l.Add(Sigils.Cell(x, Sigils.Example(p), x.ShowsUlt ? 25 + p * 18 : 0, true, b.Bars, who[p].Item1, (Color)ColorConverter.ConvertFromString(who[p].Item2))); continue; }
                    l.Add(new(x?.Icon ?? "", b.Bars ? $"{who[p].Item1} · {nm}" : nm, "", $"{9 + p * 4 + i * 3}", .3 + .2 * ((p + i) % 3), false, false, false, false, who[p].Item1, (Color)ColorConverter.ConvertFromString(who[p].Item2)));
                }
            return l;
        }
        if (b.Items.Count == 0) return new() { new("", "Buff", "3", "12", .6, false, false, false, false), new("", "Skill", "", "7", .4, false, true, false, true), new("", "Skill", "", "", 0, false, false, true, true) };
        return b.Items.Take(12).Select((x, i) => x.Id == Sigils.LastId ? Sigils.LastCell(x, new(0, false, 10, 0, 86), b.Bars) : x.Id == Sigils.Id && !x.IsSkill ? Sigils.Cell(x, Sigils.Example(0), x.ShowsUlt ? 25 : 0, false, b.Bars) : x.IsSkill
            ? new Cell(x.Icon, x.Shown, x.Charges > 1 ? "1" : "", i % 3 == 1 ? $"{5 + i}" : "", i % 3 == 1 ? .5 : 0, false, i % 3 == 1, i % 3 != 1, true)
            : new Cell(x.Icon, x.Shown, i == 0 ? "2" : "", x.WarnBefore > 0 && i % 2 == 1 ? "4.2" : $"{12 + i * 7}", .3 + .6 * ((i * 37 % 10) / 10.0), x.WarnBefore > 0 && i % 2 == 1, false, false, false)).ToList();
    }
}

/// <summary>Short alerts over the game, a few seconds each: a buff gained or lost, one about to end, a skill ready.</summary>
public class TrackAlerts : FrameworkElement
{
    static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static readonly Pen Outline = new(new SolidColorBrush(Color.FromArgb(235, 8, 10, 16)), 4) { LineJoin = PenLineJoin.Round };
    readonly List<(string Text, Brush Color, double Until)> lines = new();
    public bool Sample;
    public TrackAlerts() { Width = 420; Height = 3 * 34 + 6; }
    public bool Any => lines.Count > 0;
    public void Add(string text, Brush color, double now)
    {
        lines.RemoveAll(l => l.Text == text);
        lines.Add((text, color, now + 3)); if (lines.Count > 3) lines.RemoveAt(0); InvalidateVisual();
    }
    public void Tick(double now) { if (lines.RemoveAll(l => l.Until < now) > 0) InvalidateVisual(); }
    public void ShowSample(bool on)
    {
        if (on == Sample) return; Sample = on; lines.Clear();
        if (on) { lines.Add((T("Ganaste Overdrive", "Gained Overdrive"), Brushes.White, double.MaxValue)); lines.Add((T("Haste Up se acaba · 5 s", "Haste Up ends · 5 s"), Brushes.Orange, double.MaxValue)); lines.Add((T("Moonstrike lista", "Moonstrike ready"), Brushes.LightGreen, double.MaxValue)); }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d)
    {
        double y = 2, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (var (text, color, _) in lines)
        {
            var t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 22, color, dpi) { MaxTextWidth = Width - 8, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            var g = t.BuildGeometry(new Point((Width - t.Width) / 2, y));
            d.DrawGeometry(null, Outline, g); d.DrawGeometry(color, null, g);
            y += 34;
        }
    }
}
