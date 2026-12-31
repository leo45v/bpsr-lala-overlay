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
        public char Kind; public int Id; public string Name = ""; public int Charges = 1; /// <summary>Red with these seconds left (0: never); SayBefore also says it with words.</summary>
        public int WarnBefore; public bool OnGain, OnLoss, OnReady, SayBefore;
        public bool IsSkill => Kind == 'S';
        /// <summary>The icon to show: the one you chose (<see cref="Own"/>, "": none) or the one the game gives it.</summary>
        public string Icon { get => Own != "" ? Own : Given; set => Given = value; } public string Own = "", Given = "";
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
        /// <summary>Icons in each line before starting another (0: all in one), the time over the icon and not below it, and a missing buff keeps its place, dimmed.</summary>
        public int Columns; public bool Inside, Keep, Rings, NoTime; /* how an icon shows that it runs out: TrackPanel.EndingNames */ public int Ending;
        /// <summary>What is behind: its color and how solid (0 to 100; -1: as always, dark behind icons and nothing behind bars).</summary>
        public string Back = Dark; public int Solid = -1; public const string Dark = "#101216";
        public int Behind => Solid >= 0 ? Solid : Bars ? 0 : 72;
        public double Size = 40, Spacing = 4, Opacity = 1, Left = double.NaN, Top = double.NaN, Zoom = 1;
        /// <summary>Party bars: only this player ("": everyone around).</summary>
        public string Only = "";
        public List<Item> Items = new();
    }

    /// <summary>A set of bars of a class; a class may have several and uses one.</summary>
    public class Preset { /// <summary>The spec it is for; 0: any.</summary>
        public int Spec; public string Name = "Preajuste 1"; public List<Bar> Bars = new() { new Bar() }; }
    public class Profile { public List<Preset> Presets = new() { new Preset() }; public int Active; public Preset Now => Presets[Math.Clamp(Active, 0, Presets.Count - 1)];
        /// <summary>The preset used in the game with a spec: the chosen one if it is for it, or the first that is, or the first for any. Null: none for this spec. Spec 0: not known yet, the chosen one.</summary>
        public Preset Playing(int spec) => spec == 0 || Now.Spec == spec ? Now : Presets.FirstOrDefault(p => p.Spec == spec) ?? (Now.Spec == 0 ? Now : Presets.FirstOrDefault(p => p.Spec == 0)); }

    public static bool On;
    /// <summary>What you put on the enemy and have to keep there: on a bar, it also shows when it is missing.</summary>
    public static readonly HashSet<int> OnEnemy = new() { 2200251, 2208051 }; // Thunder Curse, Crimson Flame Pursuit
    /// <summary>One of those on a bar: its stacks (0 if it is missing) and the time left.</summary>
    public static TrackPanel.Cell EnemyCell(Item it, int stacks, double left, double total) => stacks <= 0
        ? new(it.Icon, it.Shown, "0", "", 0, true, true, false, false)
        : new(it.Icon, it.Shown, stacks.ToString(), left >= 0 ? Seconds(Math.Max(0, left)) : "", left >= 0 && total > 0 ? Math.Clamp(left / total, 0, 1) : 1, it.WarnBefore > 0 && left >= 0 && left <= it.WarnBefore, false, false, false, Left: left, Total: total, Last: it.WarnBefore);
    /// <summary>When the bars show: 0 always; 1 in fights; 2 in fights and while a skill comes back.</summary>
    public static int During;
    /// <summary>The class played last, for the bars while the game has not said it yet.</summary>
    public static int LastClass;
    public static readonly Dictionary<int, Profile> Profiles = new();
    public static int Version;
    static string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "rastreo.txt");
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The profile of a class, with one preset of one empty bar the first time.</summary>
    public static Profile ProfileOf(int cls) { if (!Profiles.TryGetValue(cls, out var l)) Profiles[cls] = l = new(); return l; }
    /// <summary>The bars of the preset a class uses.</summary>
    public static List<Bar> Of(int cls, int spec)
    {
        var own = ProfileOf(cls).Playing(spec)?.Bars ?? None;
        // After them, the ones of General: they show with any class.
        return Profiles.TryGetValue(General, out var all) && all.Now.Bars.Any(b => b.Items.Count > 0) ? own.Concat(all.Now.Bars.Where(b => b.Items.Count > 0)).ToList() : own;
    }
    /// <summary>In place of a class: the bars for all of them.</summary>
    public const int General = 100;
    static readonly List<Bar> None = new();
    /// <summary>The spec last played with each class, for while the game has not said it yet.</summary>
    public static readonly Dictionary<int, int> LastSpec = new();

    // Lines: "on", "during", "last", then P;class;active, Q;name for each preset, R;... for each bar of it and I;... for each item (the name last, it may have ';').
    public static void Load(string[] from = null)
    {
        try
        {
            Profiles.Clear(); LastSpec.Clear();
            Profile prof = null; List<Bar> bars = null; Bar bar = null;
            double D(string s, double d) => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : d;
            foreach (var l in from ?? File.ReadAllLines(File_))
            {
                var p = l.Split(';');
                switch (p[0])
                {
                    case "on": On = p.Length > 1 && p[1] == "1"; break;
                    case "during": During = p.Length > 1 && int.TryParse(p[1], out int du) && du is 1 or 2 ? du : 0; break;
                    case "last" when p.Length > 1 && int.TryParse(p[1], out int lc): LastClass = lc; break;
                    case "P" when p.Length > 2 && int.TryParse(p[1], out int c): Profiles[c] = prof = new() { Active = int.TryParse(p[2], out int ac) ? ac : 0 }; prof.Presets.Clear(); bars = null; bar = null; break;
                    case "Q" when prof != null: var pr = new Preset { Name = l.Split(';', 2)[1] }; pr.Bars.Clear(); prof.Presets.Add(pr); bars = pr.Bars; bar = null; break;
                    case "U" when prof?.Presets.Count > 0 && p.Length > 1: prof.Presets[^1].Spec = int.TryParse(p[1], out int us) ? us : 0; break;
                    case "W" when p.Length > 2 && int.TryParse(p[1], out int wc) && int.TryParse(p[2], out int wsp): LastSpec[wc] = wsp; break;
                    default: if (bars != null) ReadBar(l, bars, ref bar); break;
                }
            }
        }
        catch { }
        NameOwn();
        foreach (var prof in Profiles.Values) { if (prof.Presets.Count == 0) prof.Presets.Add(new()); foreach (var pr in prof.Presets) if (pr.Bars.Count == 0) pr.Bars.Add(new()); }
    }
    /// <summary>The names that this program gives, in the language of now; the ones written by the person stay.</summary>
    public static void NameOwn()
    {
        foreach (var pr in Profiles.Values.SelectMany(p => p.Presets)) { pr.Name = Language.Saved(pr.Name); foreach (var b in pr.Bars) { b.Name = Language.Saved(b.Name); foreach (var i in b.Items) i.Alias = Language.Saved(i.Alias); } }
        foreach (var it in Profiles.Values.SelectMany(p => p.Presets).SelectMany(p => p.Bars).SelectMany(b => b.Items))
            if (it.Id == Sigils.Id) it.Name = Sigils.Name; else if (it.Id == Sigils.LastId) it.Name = Sigils.LastName; else if (MoonBars.Ours(it.Id)) it.Name = MoonBars.Name(it.Id); // in the language of now
            else if (!it.IsSkill && (Catalog.Clearer.TryGetValue(it.Id, out var better) || Catalog.Wind.TryGetValue(it.Id, out better) || Catalog.Storm.TryGetValue(it.Id, out better) || Catalog.Beat.TryGetValue(it.Id, out better))) { it.Name = better.Name; if (better.Icon != "") it.Icon = better.Icon; }
    }
    /// <summary>One line of a bar: R starts one; the others say more of the last.</summary>
    internal static void ReadBar(string l, List<Bar> bars, ref Bar bar)
    {
        static double D(string s, double d) => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : d;
        var p = l.Split(';');
        switch (p[0])
        {
            case "R" when p.Length >= 14:
                var q = l.Split(';', 14);
                bars.Add(bar = new Bar { Tracks = (int)D(q[1], 2), Bars = q[2] == "1", Round = q[3] == "1", Vertical = q[4] == "1", HideOnCooldown = q[5] == "1", Visible = q[6] != "0", Size = Math.Clamp(D(q[7], 40), 20, 80), Spacing = Math.Clamp(D(q[8], 4), 0, 24), Opacity = Math.Clamp(D(q[9], 1), .2, 1), Left = D(q[10], double.NaN), Top = D(q[11], double.NaN), Zoom = Math.Clamp(D(q[12], 1), .5, 2.5), Name = q[13] });
                break;
            case "X" when bar != null && p.Length >= 6: bar.Columns = Math.Clamp((int)D(p[1], 0), 0, 18); bar.Inside = p[2] == "1"; bar.Keep = p[3] == "1"; bar.Back = Stats.ValidColor(p[4]) ?? Bar.Dark; bar.Solid = Math.Clamp((int)D(p[5], -1), -1, 100); bar.Ending = p.Length > 6 ? Math.Clamp((int)D(p[6], 0), 0, 5) : 0; bar.Rings = p.Length > 7 && p[7] == "1"; bar.NoTime = p.Length > 8 && p[8] == "1"; break;
            case "O" when bar != null && p.Length > 1: bar.Only = l.Split(';', 2)[1]; break;
            case "J" when bar?.Items.Count > 0: bar.Items[^1].SayBefore = false; break;
            case "K" when bar?.Items.Count > 0: bar.Items[^1].Alias = l.Split(';', 2)[^1].Trim(); break;
            case "G" when bar?.Items.Count > 0: string own = l.Split(';', 2)[^1].Trim(); bar.Items[^1].Own = IconStore.Fine(own) && (!IconStore.IsMine(own) || IconStore.Kept(own)) ? own : ""; break;
            case "I" when bar != null && p.Length >= 8:
                var r = l.Split(';', 10);
                if (int.TryParse(r[2], out int id)) bar.Items.Add(new Item { Kind = r[1] == "S" ? 'S' : 'B', Id = id, Charges = (int)D(r[3], 1), WarnBefore = (int)D(r[4], 0), OnGain = r[5] == "1", OnLoss = r[6] == "1", OnReady = r[7] == "1", SayBefore = D(r[4], 0) > 0, Icon = r.Length > 8 ? r[8] : "", Name = r.Length > 9 ? r[9] : "" });
                break;
        }
    }
    /// <summary>A bar as lines of the file.</summary>
    internal static List<string> Lines(Bar b)
    {
        string F(double v) => v.ToString(Inv); var o = new List<string>();
        o.Add($"R;{b.Tracks};{(b.Bars ? 1 : 0)};{(b.Round ? 1 : 0)};{(b.Vertical ? 1 : 0)};{(b.HideOnCooldown ? 1 : 0)};{(b.Visible ? 1 : 0)};{F(b.Size)};{F(b.Spacing)};{F(b.Opacity)};{F(b.Left)};{F(b.Top)};{F(b.Zoom)};{b.Name}");
        if (b.Rings || b.NoTime || b.Ending > 0 || b.Columns > 0 || b.Inside || b.Keep || b.Solid >= 0 || b.Back != Bar.Dark) o.Add($"X;{b.Columns};{(b.Inside ? 1 : 0)};{(b.Keep ? 1 : 0)};{b.Back};{b.Solid};{b.Ending};{(b.Rings ? 1 : 0)};{(b.NoTime ? 1 : 0)}");
        if (b.Only != "") o.Add("O;" + b.Only);
        foreach (var i in b.Items) { o.Add($"I;{i.Kind};{i.Id};{i.Charges};{i.WarnBefore};{(i.OnGain ? 1 : 0)};{(i.OnLoss ? 1 : 0)};{(i.OnReady ? 1 : 0)};{i.Given};{i.Name}"); if (i.Alias != "") o.Add("K;" + i.Alias); if (i.Own != "") o.Add("G;" + i.Own); if (i.WarnBefore > 0 && !i.SayBefore) o.Add("J;0"); }
        return o;
    }
    /// <summary>What there is on every bar of every class.</summary>
    public static IEnumerable<Item> Everything() => Profiles.Values.SelectMany(p => p.Presets).SelectMany(p => p.Bars).SelectMany(b => b.Items);
    public static void Save()
    {
        Version++; if (App.NoSaving) return;
        try { Directory.CreateDirectory(Path.GetDirectoryName(File_)); File.WriteAllLines(File_, All()); } catch { }
    }
    /// <summary>Everything, as the lines of the file.</summary>
    public static List<string> All()
    {
        var o = new List<string> { "on;" + (On ? 1 : 0), "during;" + During, "last;" + LastClass };
        foreach (var (c, sp) in LastSpec) o.Add($"W;{c};{sp}");
        foreach (var (c, prof) in Profiles)
        {
            if (prof.Presets.Count == 1 && prof.Presets[0].Bars.Count == 1 && prof.Presets[0].Bars[0].Items.Count == 0 && double.IsNaN(prof.Presets[0].Bars[0].Left)) continue; // an untouched class
            o.Add($"P;{c};{prof.Active}");
            foreach (var pr in prof.Presets)
            {
            o.Add("Q;" + pr.Name); if (pr.Spec != 0) o.Add("U;" + pr.Spec);
            foreach (var b in pr.Bars) o.AddRange(Lines(b));
            }
        }
        return o;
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

    /// <summary>Moves an item before or after another; where it ended, or -1 if nothing changed.</summary>
    public static int Move(List<Item> items, int was, int onto, bool after)
    {
        if (was < 0 || was >= items.Count || onto < 0 || onto >= items.Count) return -1;
        int to = onto + (after ? 1 : 0); if (to > was) to--; if (to == was) return -1;
        var it = items[was]; items.RemoveAt(was); items.Insert(to, it); return to;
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
    /// <summary>Is this one of the pictures in these lists or in the emblems.</summary>
    public bool HasPicture(string icon) => pictures.Count > 0 && pictures.Contains(icon) || Fill().Contains(icon);
    readonly HashSet<string> pictures = new();
    HashSet<string> Fill() { if (pictures.Count == 0) { foreach (var e in Buffs) pictures.Add(e.Icon); foreach (var e in Skills) pictures.Add(e.Icon); foreach (var e in Emblems.All) { pictures.Add(e.Icon); foreach (var n in e.Nodes) pictures.Add(n.Icon); } pictures.Remove(""); } return pictures; }
    public readonly Dictionary<int, int> Charges = new();
    public readonly Dictionary<int, List<int>> Suggested = new();

    /// <summary>Twin Striker buffs whose name or icon in the game's data is missing or says nothing; the ones on a bar already saved take them too.</summary>
    internal static readonly Dictionary<int, (string Name, string Icon)> Clearer = new()
    {
        [2208051] = ("Crimson Flame Pursuit", "buff/shuangfu304_-4752409059908344481.png"),
        [3006102] = ("Symphony Basic", "skills/weapon_sf-01_kx03.png"),
        [3006103] = ("Symphony Special", "skills/weapon_sf-01_tg01_1.png"),
        [3006104] = ("Symphony Expertise", "skills/weapon_sf-01_kx02_1.png"),
        [3006105] = ("Symphony Ultimate", "skills/weapon_sf-01_ult_01.png"),
        [3006192] = ("Perfect Symphony", "emblem/s2talent01_08.png"),
        [35102] = ("Wasteland's End", "flame_berserker/skill/weapon_sf-01_kx06.png"),
        [2110075] = ("Phantom Arachnocrab", ""), [2110176] = ("Erosion Bloom Afterimage", ""), [2302421] = ("Life Wave", ""),
        [2208151] = ("Soaring Flame ready", ""), [2208152] = ("Blaze", ""), [2208271] = ("Wasteland Finale", ""),
        [2409131] = ("Raid set (2 pieces)", "buff/common_icon03_8900073195624449876.png"),
        [2208131] = ("Formless levels", ""), [2208301] = ("Formless Combo", ""), [2208172] = ("Burn", ""), [2300621] = ("DMG Stack", ""),
    };

    /// <summary>The same for Wind Knight (Skyward), measured on a recorded fight: the first is there from Sharp Impact until the Instant Edge that takes it, which hits about three times as hard with the Singularity Factor at its most.</summary>
    internal static readonly Dictionary<int, (string Name, string Icon)> Wind = new()
    {
        [3051571] = ("Instant Edge boosted", "wind_knight/skill/weapon_cq-01_kx05_-4769613798753072914.png"),
        [2205261] = ("Tempestrike", "buff/talent_passive_icon_general_dps_sharpenergyre03_725438515333581216.png"), [2205271] = ("Divine Concealment", "buff/talent_passive_icon_sup_control01_1788478368704197986.png"),
        [3002412] = ("Phantom Arrow (cooldown)", "skills/s2talent03_01.png"),
        [3002541] = ("Final DMG up (Phantom Arrow)", "skills/s2talent03_01sel.png"),
        [3210181] = ("Wind Thunder Combo", ""),
    };

    /// <summary>The same for Stormblade Moonstrike: the two imagines carry their own picture, and not the one that several buffs share.</summary>
    internal static readonly Dictionary<int, (string Name, string Icon)> Storm = new()
    {
        [2110173] = ("Tonatiuh", "resonance_skill/skill_aoyi_skill_icon_087.png"), [2110095] = ("Muku Chief", "resonance_skill/skill_aoyi_skill_icon_005.png"),
        [3210251] = ("Tonatiuh's Power", ""), [2401271] = ("Doubled Divine Sickle", ""), [43201] = ("Stormflash", "stormblade/skill/weapon_tdl-01_kx08_1310086718716380591.png"),
    };

    /// <summary>The same for Beat Performer.</summary>
    internal static readonly Dictionary<int, (string Name, string Icon)> Beat = new()
    {
        [2207131] = ("Sound Waves", ""), [2207281] = ("Center Stage", ""), [55313] = ("Harmonic Anthem", ""), [2110174] = ("Twin Star Duel", ""),
    };

    public static Catalog Read()
    {
        var c = new Catalog();
        using var s = Pack.Open("Rastreo.dat");
        if (s == null) return c;
        using var r = new StreamReader(s);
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
        foreach (var (id, (name, icon)) in Clearer.Concat(Wind).Concat(Storm).Concat(Beat))
        {
            int at = c.Buffs.FindIndex(b => b.Id == id);
            if (at < 0) c.Buffs.Add(new('B', id, name, icon, 0, 0, 0)); else c.Buffs[at] = c.Buffs[at] with { Name = name, Icon = icon != "" ? icon : c.Buffs[at].Icon };
            c.BuffNames[id] = name; if (icon != "") c.BuffIcons[id] = icon;
        }
        c.Buffs.Add(new('B', Sigils.Id, Sigils.Name, Sigils.Icon, 0, 0, 0)); c.BuffNames[Sigils.Id] = Sigils.Name; c.BuffIcons[Sigils.Id] = Sigils.Icon;
        c.Buffs.Add(new('B', Sigils.LastId, Sigils.LastName, Sigils.LastIcon, 0, 0, 0)); c.BuffNames[Sigils.LastId] = Sigils.LastName; c.BuffIcons[Sigils.LastId] = Sigils.LastIcon;
        // The ultimate of Formless, that the list of skills does not have.
        if (!c.Skills.Any(x => x.Id == 1618)) c.Skills.Insert(Math.Max(0, c.Skills.FindIndex(x => x.Class == 3)), new('S', 1618, "Wasteland Finale (ultimate)", "skills/weapon_sf-01_ult_01.png", 3, 0, 0));
        if (!c.Suggested.TryGetValue(3, out var twin)) c.Suggested[3] = twin = new();
        twin.RemoveAll(Clearer.ContainsKey); twin.InsertRange(0, Clearer.Keys);
        if (!c.Suggested.TryGetValue(4, out var wind)) c.Suggested[4] = wind = new();
        wind.RemoveAll(x => Wind.ContainsKey(x) || x == 510072); wind.InsertRange(0, Wind.Keys); // 510072 is a mark of the game, never on a player
        if (c.Suggested.TryGetValue(1, out var storm) && !storm.Contains(2200251)) storm.Insert(0, 2200251); // Thunder Curse, on the enemy
        foreach (int id in MoonBars.Ids) { c.Buffs.Add(new('B', id, MoonBars.Name(id), MoonBars.Icon(id), 0, 0, 0)); c.BuffNames[id] = MoonBars.Name(id); c.BuffIcons[id] = MoonBars.Icon(id); }
        if (storm != null) storm.InsertRange(0, MoonBars.Ids);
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
    internal static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "iconos");
    static readonly Dictionary<string, ImageSource> kept = new();
    static readonly HashSet<string> asked = new();
    static HttpClient web; static readonly System.Threading.SemaphoreSlim door = new(6); // a page full of icons does not ask for all of them at once
    public static int Version;

    // ---- The pictures of the person: small copies in a folder of their own, by what they hold. ----
    const string Own = "mios/"; const int Side = 128;
    public static bool IsMine(string icon) => icon != null && icon.StartsWith(Own, StringComparison.Ordinal);
    /// <summary>Is it a path like the ones used here, that cannot leave the folder.</summary>
    public static bool Fine(string icon) => !string.IsNullOrEmpty(icon) && icon.Length < 160 && icon.Contains('/') && icon[0] != '/' && !icon.Contains("..") && icon.EndsWith(".png", StringComparison.Ordinal) && icon.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '/' or '.');
    public static bool Kept(string icon) => Fine(icon) && File.Exists(Path.Combine(Folder, icon));
    /// <summary>Those pictures, the last one first.</summary>
    public static List<string> Mine() { try { var d = new DirectoryInfo(Path.Combine(Folder, Own)); return !d.Exists ? new() : d.GetFiles("*.png").OrderByDescending(f => f.LastWriteTimeUtc).Select(f => Own + f.Name).Where(Fine).ToList(); } catch { return new(); } }
    public static void Forget(string icon) { if (!IsMine(icon) || !Fine(icon)) return; try { File.Delete(Path.Combine(Folder, icon)); } catch { } kept.Remove(icon); Version++; }
    /// <summary>Keeps a small square copy of a picture and gives its name here; or null, and why not.</summary>
    public static (string Icon, string Why) Bring(string file)
    {
        string bad = T("No se pudo leer esa imagen. Prueba con un PNG o JPG.", "That picture could not be read. Try a PNG or JPG.");
        try
        {
            if (new FileInfo(file).Length > 30_000_000) return (null, T("Esa imagen pesa demasiado (más de 30 MB).", "That picture is too heavy (over 30 MB)."));
            var bytes = File.ReadAllBytes(file); BitmapSource pic;
            var dec = BitmapDecoder.Create(new MemoryStream(bytes), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None); pic = dec.Frames.OrderByDescending(f => f.PixelWidth).First();
            int w = pic.PixelWidth, h = pic.PixelHeight; if (w < 1 || h < 1 || Math.Max(w, h) > 30000 || Math.Max(w, h) > 40 * Math.Min(w, h)) return (null, bad);
            if (Math.Min(w, h) > 512) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (w < h) b.DecodePixelWidth = 256; else b.DecodePixelHeight = 256; b.StreamSource = new MemoryStream(bytes); b.EndInit(); pic = b; w = pic.PixelWidth; h = pic.PixelHeight; } // a photo is read small, not whole
            // One with a clear background goes in whole; the others fill the square from their middle.
            var flat = new FormatConvertedBitmap(pic, PixelFormats.Bgra32, null, 0); var corner = new byte[4]; bool clear = true; foreach (var (x, y) in new[] { (0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1) }) { flat.CopyPixels(new Int32Rect(x, y, 1, 1), corner, 4, 0); clear &= corner[3] < 20; }
            double k = clear ? Math.Min((double)Side / w, (double)Side / h) : Math.Max((double)Side / w, (double)Side / h); var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var d = v.RenderOpen()) d.DrawImage(flat, new Rect((Side - w * k) / 2, (Side - h * k) / 2, w * k, h * k));
            var r = new RenderTargetBitmap(Side, Side, 96, 96, PixelFormats.Pbgra32); r.Render(v); var dots = new byte[Side * Side * 4]; r.CopyPixels(dots, Side * 4, 0); if (dots.All(x => x == 0)) return (null, bad); /* nothing to see: a file that is cut */ var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(r)); using var m = new MemoryStream(); enc.Save(m); var small = m.ToArray();
            string icon = Own + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(small))[..20] + ".png", to = Path.Combine(Folder, icon); if (File.Exists(to)) return (icon, null);
            Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllBytes(to + ".new", small); File.Move(to + ".new", to, true); kept.Remove(icon); return (icon, null);
        }
        catch (Exception x) when (x is UnauthorizedAccessException or DirectoryNotFoundException or FileNotFoundException) { return (null, T("Windows no dejó abrir o guardar esa imagen.", "Windows did not let that picture be opened or saved.")); }
        catch { return (null, bad); }
    }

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
        if (IsMine(icon)) return null; // it is nowhere else
        if (asked.Add(icon)) _ = Download(icon, file);
        return null;
    }
    static async Task Download(string icon, string file)
    {
        await door.WaitAsync(); bool held = true;
        try
        {
            if (!asked.Contains(icon)) return; // the page was closed meanwhile
            web ??= new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var bytes = Directory.Exists(Origin) ? await File.ReadAllBytesAsync(Path.Combine(Origin, icon)) : await web.GetByteArrayAsync(Origin + string.Join("/", icon.Split('/').Select(Uri.EscapeDataString)));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            await File.WriteAllBytesAsync(file + ".new", bytes); File.Move(file + ".new", file, true); // whole or not at all: half written it would be taken as broken
            Version++;
        }
        catch { door.Release(); held = false; await Task.Delay(60000); asked.Remove(icon); } // no internet: asked for again in a minute
        finally { if (held) door.Release(); }
    }
    /// <summary>Lets go of the icons in memory (they stay on disk).</summary>
    public static void Release() { kept.Clear(); asked.Clear(); web?.Dispose(); web = null; }
}

/// <summary>
/// A bar over the game, drawn as it was set up: icons (square or round, in a row or a column) or bars with the name.
/// Buffs show only while you have them, with their time and stacks; skills always, dark while they come back.
/// </summary>
public partial class TrackPanel : FrameworkElement
{
    /// <summary>Fill: for a skill the part of the cooldown still to go; for a buff the part of its time left.</summary>
    public record Cell(string Icon, string Name, string Corner, string Below, double Fill, bool Warn, bool Dim, bool Ready, bool Skill, string Who = null, Color? WhoColor = null, double Left = -1, double Total = 0, int Last = 0, string Main = null, string Tone = null, bool Wide = false);
    static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static SolidColorBrush B(byte a, byte r, byte g, byte b) { var s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    static readonly Brush Shade = B(0xB0, 0, 0, 0), Ink = B(255, 255, 255, 255), Red = B(255, 255, 96, 88), Gold = B(255, 255, 209, 72), Green = B(255, 110, 231, 160), Gray = B(255, 60, 63, 70), Faded = B(255, 150, 154, 163),
        Track = B(0xE0, 0x1A, 0x1C, 0x21), BuffFill = B(0xF0, 0x2F, 0x7D, 0x5B), CdFill = B(0xF0, 0x4A, 0x4D, 0x55), ReadyFill = B(0xF0, 0x2F, 0x7D, 0x5B), WarnFill = B(0xF0, 0x9C, 0x3A, 0x30);
    static readonly Pen Outline = new(B(235, 8, 10, 16), 3) { LineJoin = PenLineJoin.Round }, Edge = new(B(0xFF, 0x2E, 0x30, 0x36), 1);
    List<Cell> cells = new(); string drawn = "";
    public Tracking.Bar Style = new();
    public TrackPanel() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); Width = Height = 40; }

    double S => Style.Size;
    bool Below => !Style.Bars && !Style.Inside && (Style.Rings ? !Style.NoTime : cells.Any(c => !c.Skill));
    /// <summary>Party bars in icons: one line per player, the name and then their buffs.</summary>
    bool Rows => Style.Tracks == 3 && !Style.Bars;
    /// <summary>A cell with more to say under its icon takes more room.</summary>
    double Room(Cell c) => c.Wide && !Style.Bars && !Style.Inside ? 1.75 : 1;
    double Room(IEnumerable<Cell> l) => l.Sum(Room);
    double NameWidth => S * 3.4;
    /// <summary>Room under each icon for its time, and how many icons go in a line.</summary>
    double Under => Style.Inside || Style.Rings && Style.NoTime ? 0 : S * .42;
    int PerLine => Style.Columns > 0 ? Style.Columns : int.MaxValue;
    /// <summary>Redraws only if something that is seen changed (a second less, a stack more).</summary>
    public void Set(List<Cell> c, bool force = false)
    {
        var st = Style;
        string key = string.Join("|", c.Select(x => $"{x.Icon}{x.Corner}{x.Main}{x.Below}{(int)(x.Fill * (st.Ending == 0 && !st.Rings ? 60 : 180))}{x.Warn}{x.Dim}{x.Ready}{x.Tone}")) + $"{st.Size}{st.Spacing}{st.Bars}{st.Round}{st.Vertical}{st.Columns}{st.Inside}{st.Back}{st.Behind}e{st.Ending}{st.Rings}{st.NoTime}" + IconStore.Version + (c.Any(w => w.Warn) ? st.Ending == 0 && !st.Rings ? Environment.TickCount64 / 250 % 2 : Time() / 30 : 0);
        cells = c; setAt = Time(); // the time goes on from here until the next one
        if (key == drawn && !force) return;
        drawn = key;
        int n = Math.Max(1, c.Count); double gap = st.Spacing;
        if (Rows)
        {
            var groups = c.GroupBy(x => x.Who).ToList(); int most = groups.Count == 0 ? 1 : groups.Max(g => g.Count()); double wideRow = groups.Count == 0 ? 1 : groups.Max(Room);
            double ch = S + Under; Width = NameWidth + wideRow * S + (most - 1) * gap + 8; Height = groups.Count * ch + (groups.Count - 1) * gap + 8;
        }
        else if (st.Bars) { Width = S * 6.2 + 8; Height = n * S + (n - 1) * gap + 8; }
        else
        {
            double cw = S, ch = S + (Below ? S * .42 : 0);
            int line = Math.Min(n, PerLine), lines = (n + line - 1) / line, wide = st.Vertical ? lines : line, tall = st.Vertical ? line : lines;
            double across = c.Count == 0 ? 1 : st.Vertical ? wide * c.Max(Room) : c.Chunk(line).Max(Room);
            Width = across * cw + (wide - 1) * gap + 8; Height = tall * ch + (tall - 1) * gap + 8;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        if (cells.Count == 0) return;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip, s = S, gap = Style.Spacing, x = 4, y = 4;
        bool blink = Environment.TickCount64 / 250 % 2 == 0, below = Below;
        if (Style.Behind > 0) d.DrawRoundedRectangle(MeterDetail.Hex(Style.Back, Style.Behind / 100.0), null, new Rect(0, 0, Width, Height), 6, 6);
        string who = null; bool firstRow = true; int placed = 0;
        foreach (var given in cells)
        {
            var c = Now(given);
            if (Rows && c.Who != who)
            {
                // A new player: down a line, their name on the left.
                if (!firstRow) y += s + Under + gap;
                firstRow = false; who = c.Who; x = 4 + NameWidth;
                var nt = new FormattedText(c.Who ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Math.Max(10, s * .32), c.WhoColor is { } wc ? new SolidColorBrush(wc) : Ink, dpi) { MaxTextWidth = NameWidth - 8, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
                d.DrawText(nt, new Point(6, y + (s - nt.Height) / 2));
            }
            double side = (Style.Vertical && !Rows ? cells.Max(Room) - 1 : Room(c) - 1) * s / 2; x += side;
            var tone = c.Tone == null ? null : MeterDetail.Hex(c.Tone);
            var box = new Rect(x, y, s, s);
            if (Style.Rings && !Style.Bars)
            {
                DrawRing(d, box, c, dpi); x -= side; if (Rows) { x += s + side * 2 + gap; continue; }
                double wide = s + side * 2 + gap, high = s + (below ? s * .42 : 0) + gap; placed++;
                if (Style.Vertical) { y += high; if (placed % PerLine == 0) { y = 4; x += wide; } } else { x += wide; if (placed % PerLine == 0) { x = 4; y += high; } }
                continue;
            }
            Geometry clip = Style.Round ? new EllipseGeometry(box) : new RectangleGeometry(box, s * .12, s * .12);
            bool fades = Fades(c), beats = fades && c.Warn && Style.Ending == Beat;
            if (beats) { double k = 1 + Math.Min(.1, 3.5 / s) * Knock(); d.PushTransform(new ScaleTransform(k, k, x + s / 2, y + s / 2)); }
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
            if (fades) EndInside(d, box, c);
            d.Pop();
            if (fades) EndAround(d, box, clip, c);
            bool lacks = Lacks(c); if (lacks) Glow(d, clip, s, Hot, Wave(1100));
            var edge = fades || lacks ? null : c.Warn ? (blink ? Red : null) : c.Ready && (c.Skill || c.Main != null) ? Green : null;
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
                // One that is not on you is an empty bar, not a full one; what is missing on the enemy stays full, in red.
                bool off = c.Dim && !c.Warn && !c.Skill; double part = c.Skill ? (c.Ready ? 1 : 1 - c.Fill) : off ? 0 : c.Fill <= 0 && c.Total <= 0 ? 1 : c.Fill;
                if (part > 0) d.DrawRoundedRectangle(tone != null ? MeterDetail.Hex(c.Tone, .5) : c.Warn ? WarnFill : c.Skill ? (c.Ready ? ReadyFill : CdFill) : c.Ready ? ReadyFill : BuffFill, null, new Rect(r.X, r.Y, r.Width * Math.Clamp(part, 0, 1), r.Height), 4, 4);
                var right = (c.Below + (c.Corner != "" ? (c.Below != "" ? "  " : "") + "×" + c.Corner : "")).Trim();
                double size = Math.Max(10, s * .34);
                var rt = new FormattedText(right, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, c.Warn ? Red : Ink, dpi);
                var nt = new FormattedText(c.Name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, off ? Faded : Ink, dpi) { MaxTextWidth = Math.Max(10, r.Width - rt.Width - 20), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
                d.DrawText(nt, new Point(r.X + 8, r.Y + (s - nt.Height) / 2));
                if (right != "") d.DrawText(rt, new Point(r.Right - 8 - rt.Width, r.Y + (s - rt.Height) / 2));
                y += s + gap;
                continue;
            }
            if (c.Main != null) Label(d, c.Main, x + s / 2, y + s * (Style.Inside && c.Below != "" ? .4 : .2), s * (c.Main.Length > 3 ? .36 : c.Main.Length > 2 ? .42 : .5), c.Tone is null or Sigils.Gray ? (c.Ready ? Green : Ink) : tone, false, dpi);
            if (c.Corner != "") Label(d, c.Corner, x + s - 2, y + s - s * .36, s * .3, Gold, true, dpi);
            if (c.Below != "" && Style.Inside) Label(d, c.Below, x + s / 2, y + s * (c.Corner != "" || c.Main != null ? .04 : .2), s * (c.Tone != null ? Math.Min(.28, 1.6 / c.Below.Length) : c.Main != null ? .28 : c.Below.Length > 3 ? .34 : .42), c.Warn && !(fades && Style.Ending is (Beat or Fire)) ? Red : tone ?? Ink, false, dpi);
            else if (c.Below != "") Label(d, c.Below, x + s / 2, c.Skill && !c.Ready ? y + (s - s * .4) / 2 : y + s, s * .36, c.Warn ? Red : tone ?? Ink, false, dpi);
            if (beats) d.Pop();
            x -= side; if (Rows) { x += s + side * 2 + gap; continue; }
            double across = s + side * 2 + gap, down = s + (below ? s * .42 : 0) + gap; placed++;
            if (Style.Vertical) { y += down; if (placed % PerLine == 0) { y = 4; x += across; } }
            else { x += across; if (placed % PerLine == 0) { x = 4; y += down; } }
        }
    }
    static string Short(string n) => string.Concat(n.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    void Label(DrawingContext d, string s, double x, double y, double size, Brush c, bool right, double dpi)
    {
        // The shapes of the numbers are kept: with the time moving many times a second, making them again is what costs most.
        if (!shapes.TryGetValue((s, size, dpi), out var k))
        {
            var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, Ink, dpi); var made = t.BuildGeometry(new Point()); made.Freeze();
            if (shapes.Count > 600) shapes.Clear(); shapes[(s, size, dpi)] = k = (made, t.Width);
        }
        d.PushTransform(new TranslateTransform(right ? x - k.Width : x - k.Width / 2, y));
        d.DrawGeometry(null, Outline, k.Shape); d.DrawGeometry(c, null, k.Shape); d.Pop();
    }
    static readonly Dictionary<(string, double, double), (Geometry Shape, double Width)> shapes = new();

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
        return b.Items.Take(18).Select((x, i) => MoonBars.Ours(x.Id) && !x.IsSkill ? MoonBars.Cell(x, MoonBars.Example, b) : x.Id == Sigils.LastId ? Sigils.LastCell(x, new(0, false, 10, 0, 86), b.Bars) : x.Id == Sigils.Id && !x.IsSkill ? Sigils.Cell(x, Sigils.Example(0), x.ShowsUlt ? 25 : 0, false, b.Bars) : x.Id == TrackPanel.ArrowsBack ? TrackPanel.Arrows(x, 8, 4, 10) : x.IsSkill
            ? new Cell(x.Icon, x.Shown, x.Charges > 1 ? "1" : "", i % 3 == 1 ? $"{5 + i}" : "", i % 3 == 1 ? .5 : 0, false, i % 3 == 1, i % 3 != 1, true)
            : new Cell(x.Icon, x.Shown, i == 0 ? "2" : "", x.WarnBefore > 0 && i % 2 == 1 ? "4.2" : $"{12 + i * 7}", .3 + .6 * ((i * 37 % 10) / 10.0), x.WarnBefore > 0 && i % 2 == 1, false, false, false, Left: b.Rings ? 1 : -1)).Select((c, i) => TrackPanel.Toned(c, b.Items[i], b)).ToList();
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
