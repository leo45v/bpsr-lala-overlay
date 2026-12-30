using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>What a player did to one kind of enemy (all those with the same name count together).</summary>
public sealed class FoeShare
{
    public sealed class Part { public bool Buff; public long Damage, Hits, Crits, Lucky, Max; }
    public long Damage, Hits, Crits, Lucky, Max; public double Active; internal double Last = double.NaN;
    /// <summary>Damage in each point of the fight's graph, from the first one with a hit on it.</summary>
    public int From = -1; public readonly List<long> Per = new();
    public readonly Dictionary<int, Part> Skills = new();

    internal void Hit(double t, int sec, int skill, bool buff, long v, bool crit, bool lucky, bool extra)
    {
        Damage += v; Max = Math.Max(Max, v); if (t - Last <= 3) Active += t - Last; Last = t;
        if (!Skills.TryGetValue(skill, out var k)) Skills[skill] = k = new Part { Buff = buff };
        k.Damage += v; k.Max = Math.Max(k.Max, v);
        if (!extra) { Hits++; k.Hits++; if (crit) { Crits++; k.Crits++; } if (lucky) { Lucky++; k.Lucky++; } }
        if (sec < 3600) Put(sec, v);
    }
    internal void Put(int at, long v)
    {
        if (From < 0) From = at; if (at < From) { Per.InsertRange(0, new long[From - at]); From = at; }
        while (Per.Count <= at - From) Per.Add(0); Per[at - From] += v;
    }
    internal void Add(FoeShare o)
    {
        Damage += o.Damage; Hits += o.Hits; Crits += o.Crits; Lucky += o.Lucky; Max = Math.Max(Max, o.Max); Active += o.Active;
        for (int i = 0; i < o.Per.Count; i++) if (o.Per[i] != 0) Put(o.From + i, o.Per[i]);
        foreach (var (id, a) in o.Skills)
        {
            if (!Skills.TryGetValue(id, out var k)) Skills[id] = k = new Part { Buff = a.Buff };
            k.Damage += a.Damage; k.Hits += a.Hits; k.Crits += a.Crits; k.Lucky += a.Lucky; k.Max = Math.Max(k.Max, a.Max);
        }
    }
}

/// <summary>One kind of enemy in a fight: what it is (2 boss, 1 elite) and the damage it got.</summary>
public sealed class FoeTime
{
    public int Kind; public long Damage;
}

public static partial class MeterHistory
{
    const int Others = -1;
    /// <summary>The enemies that get lines of their own in the file; the rest go together, so a run full of small ones does not make it grow.</summary>
    static HashSet<int> FoesKept(Meter.Fight f)
    {
        if (f.FoeTimes.Count < 2) return null; long all = Math.Max(1, f.FoeTimes.Values.Sum(x => x.Damage));
        return f.FoeTimes.Where(x => x.Value.Damage > 0 && (x.Value.Kind == 2 || x.Value.Damage * 200 >= all)).OrderByDescending(x => x.Value.Kind == 2).ThenByDescending(x => x.Value.Damage).Take(14).Select(x => x.Key).ToHashSet();
    }
    static void SaveFoes(StringBuilder s, Meter.Fight f, HashSet<int> kept)
    {
        if (kept == null) return;
        foreach (var g in f.FoeTimes.GroupBy(x => kept.Contains(x.Key) ? x.Key : Others))
            s.Append("B|").Append(g.Key).Append('|').Append(g.Max(x => x.Value.Kind)).Append('|').Append(g.Sum(x => x.Value.Damage)).Append('\n');
    }
    static void SaveAgainst(StringBuilder s, Meter.Fight f, Meter.Fighter p, HashSet<int> kept)
    {
        if (kept == null || p.Damage[0] <= 0) return;
        int main = MainFoe(f, kept); // its graph is what is left of the whole one, so it is not written
        foreach (var g in p.Against.GroupBy(x => kept.Contains(x.Key) ? x.Key : Others))
        {
            var a = new FoeShare(); foreach (var x in g) a.Add(x.Value); if (a.Damage <= 0) continue;
            s.Append("A|").Append(g.Key).Append('|').Append(a.Damage).Append('|').Append(a.Hits).Append('|').Append(a.Crits).Append('|').Append(a.Lucky).Append('|').Append(a.Max).Append('|').Append(N(a.Active)).Append('|');
            // Every two seconds, like the graph of the whole fight, in thousands; the empty ones, blank.
            int from = Math.Max(0, a.From) / 2; var two = new long[a.Per.Count == 0 ? 0 : (a.From + a.Per.Count - 1) / 2 - from + 1]; for (int i = 0; i < a.Per.Count; i++) two[(a.From + i) / 2 - from] += a.Per[i];
            s.Append(from).Append('|').Append(g.Key == main ? "" : string.Join(',', two.Select(v => v < 500 ? "" : ((v + 500) / 1000).ToString(Inv)))).Append('|');
            s.Append(string.Join(',', a.Skills.Where(k => k.Value.Damage > 0).OrderByDescending(k => k.Value.Damage).Take(12).Select(k => $"{k.Key}:{(k.Value.Buff ? 1 : 0)}:{k.Value.Damage}:{k.Value.Hits}:{k.Value.Crits}:{k.Value.Lucky}:{k.Value.Max}"))).Append('\n');
        }
    }
    static int MainFoe(Meter.Fight f, HashSet<int> kept) => f.FoeTimes.Where(x => kept.Contains(x.Key)).OrderByDescending(x => x.Value.Damage).ThenBy(x => x.Key).Select(x => x.Key).FirstOrDefault();
    /// <summary>The graph of the enemy that took the most: the whole one without the others.</summary>
    static void FillMain(Meter.Fight f, List<Meter.Fighter> people)
    {
        if (f.FoeTimes.Count == 0) return; int main = MainFoe(f, f.FoeTimes.Keys.Where(k => k != Others).ToHashSet());
        foreach (var p in people)
        {
            if (!p.Against.TryGetValue(main, out var a) || a.Per.Count > 0) continue;
            a.From = 0; a.Per.AddRange(p.PerSecond);
            foreach (var (id, o) in p.Against) if (id != main) for (int i = 0; i < o.Per.Count; i++) if (o.From + i < a.Per.Count) a.Per[o.From + i] = Math.Max(0, a.Per[o.From + i] - o.Per[i]);
            for (int i = 0; i < a.Per.Count; i++) if (a.Per[i] < 1000) a.Per[i] = 0; // what rounding leaves
        }
    }
    static void ReadFoe(string[] x, Meter.Fight f, Meter.Fighter p)
    {
        long L(string s) => long.TryParse(s, out long v) ? v : 0; double D(string s) => double.TryParse(s, System.Globalization.NumberStyles.Float, Inv, out double v) ? v : 0;
        if (x[0] == "B") { if (x.Length > 3) f.FoeTimes[(int)L(x[1])] = new FoeTime { Kind = (int)L(x[2]), Damage = L(x[3]) }; return; }
        if (p == null || x.Length < 11) return;
        var a = new FoeShare { Damage = L(x[2]), Hits = L(x[3]), Crits = L(x[4]), Lucky = L(x[5]), Max = L(x[6]), Active = D(x[7]), From = (int)L(x[8]) };
        if (x[9] != "") foreach (var v in x[9].Split(',')) a.Per.Add(L(v) * 1000);
        foreach (var k in x[10].Split(',')) { var z = k.Split(':'); if (z.Length > 6) a.Skills[(int)L(z[0])] = new FoeShare.Part { Buff = z[1] == "1", Damage = L(z[2]), Hits = L(z[3]), Crits = L(z[4]), Lucky = L(z[5]), Max = L(z[6]) }; }
        p.Against[(int)L(x[1])] = a;
    }
}

public partial class App
{
    /// <summary>The enemy whose damage is on the page, by its name (null: all of them). It stays from one pull to the next.</summary>
    static string foeOn;
    sealed record FoeView(List<Meter.Fighter> People, double Seconds, string Note) { public string Name = ""; public bool Boss; }

    /// <summary>The buttons to see the damage on everything, on the boss or on one kind of enemy, and the players with only that damage. Null: all of it.</summary>
    FoeView PickFoe(StackPanel body, Meter.Fight f, List<Meter.Fighter> people, double secs, Action again)
    {
        var rows = new List<(string Name, int Kind, long Damage, Func<FoeView> See)>(); double least = 0;
        if (f.FoeTimes.Count > 0)
        {
            var names = FromMeter(m => f.FoeTimes.Keys.ToDictionary(id => id, id => m.MonsterName(id) is { Length: > 0 } n ? n : FoeNames.TryGetValue(id, out n) ? n : T("Otros", "Others")));
            foreach (var g in f.FoeTimes.GroupBy(x => names[x.Key]))
            {
                var ids = g.Select(x => x.Key).ToHashSet(); double time = Math.Clamp(TimeOn(f, ids), 1, secs);
                rows.Add((g.Key, g.Max(x => x.Value.Kind), g.Sum(x => x.Value.Damage), () => new(people.Select(p => OnlyOn(p, ids)).Where(p => p.Damage[0] > 0).OrderByDescending(p => p.Damage[0]).ToList(), time,
                    T($"DPS sobre {MeterLook.Clock(time)}: el tiempo en que el grupo le pegó a este enemigo.", $"DPS over {MeterLook.Clock(time)}: the time the group was hitting this enemy."))));
            }
            least = .001;
        }
        else
        {
            // Saved by an earlier version: only how much went to bosses, elites and the rest is known.
            foreach (int kind in new[] { 2, 0 }) // which enemies the rest were is not known: all of them together
            {
                int k0 = kind; long Of(long[] d) => k0 == 2 ? d[2] : d[0] - d[2]; long sum = people.Sum(p => Of(p.Damage)); if (sum <= 0) continue;
                double time = kind == 2 ? Math.Min(secs, f.Seconds(Meter.Bosses, f.Last)) : secs;
                rows.Add((kind == 2 ? T("Jefe", "Boss") : "Mobs", kind, sum, () => new(people.Select(p =>
                {
                    var q = Shell(p); q.Damage[0] = Of(p.Damage); foreach (var k in p.Skills.Values) if (Of(k.Damage) is > 0 and var v) { var s = new Meter.Skill { Id = k.Id, Buff = k.Buff }; s.Damage[0] = v; q.Skills[k.Id] = s; }
                    return q;
                }).Where(p => p.Damage[0] > 0).OrderByDescending(p => p.Damage[0]).ToList(), time, T("Pelea guardada con una versión anterior: solo se sabe el daño, sin gráfica ni críticos por enemigo.", "Fight saved by an earlier version: only the damage is known, without graph or crits by enemy."))));
            }
        }
        long all = Math.Max(1, rows.Sum(r => r.Damage)); rows = rows.Where(r => r.Kind == 2 || r.Damage >= all * least).OrderByDescending(r => r.Kind == 2).ThenByDescending(r => r.Damage).ToList();
        if (rows.Count < 2) return null;
        int at = rows.FindIndex(r => r.Name == foeOn);
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) };
        wrap.Children.Add(new TextBlock { Text = T("Daño a", "Damage to"), FontSize = 12, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 5) });
        void Chip(string name, string share, bool on, bool boss, string pick)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal }; s.Children.Add(Txt(name, 12, on ? Styles.Ink : Styles.Soft, on)); if (share != "") { var t = Txt(share, 11, Styles.Soft); t.Margin = new Thickness(6, 1, 0, 0); s.Children.Add(t); }
            var b = new Border { Child = s, Padding = new Thickness(10, 4, 10, 5), Margin = new Thickness(0, 0, 5, 5), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, BorderThickness = new Thickness(1),
                Background = !on ? Hex("#1A1B1F") : boss ? Tint("#D9434E", 0x40) : Hex(Styles.AccentDark), BorderBrush = boss ? Tint("#D9434E", on ? (byte)0xFF : (byte)0x80) : Hex(on ? Styles.Accent : Styles.Line) };
            b.MouseLeftButtonUp += (_, _) => { foeOn = pick; again(); }; wrap.Children.Add(b);
        }
        Chip(T("Todo", "All"), "", at < 0, false, null);
        foreach (var r in rows) Chip(r.Name, 100.0 * r.Damage / all is var pc && pc >= 1 ? $"{pc:0}%" : "<1%", at >= 0 && rows[at].Name == r.Name, r.Kind == 2, r.Name);
        body.Children.Add(wrap);
        return at < 0 ? null : rows[at].See() with { Name = rows[at].Name, Boss = rows[at].Kind == 2 };
    }
    /// <summary>The details of a player with only what they did to the enemy chosen. What is of the whole fight (rotation, buffs, deaths...) is left out: it is seen with all the damage.</summary>
    DetailData OnFoe(Meter m, Meter.Fight f, long u, FoeView v)
    {
        if (v.People.FirstOrDefault(p => p.Uuid == u) is not { } q || Details(m, u, f, which: Meter.All) is not { } d) return null;
        d.Foe = v.Name; d.FoeBoss = v.Boss; d.Seconds = v.Seconds; d.Damage = q.Damage[0]; d.Dps = d.Damage / Math.Max(1, v.Seconds); d.Share = (double)d.Damage / Math.Max(1, v.People.Sum(p => p.Damage[0]));
        d.Rank = 1 + v.People.Count(p => p.Damage[0] > d.Damage); d.Active = Math.Clamp(q.Active / Math.Max(1, v.Seconds), 0, 1); d.CanCompare = v.People.Count > 1;
        d.Hits = q.Hits; d.Crits = q.Crits; d.Lucky = q.Lucky; d.Max = q.Max; d.Both = -1; d.LuckyDamage = d.Misses = d.Kills = d.Heal = d.Deaths = 0;
        d.Skills.Clear(); d.SkillMore.Clear(); d.Strikes.Clear(); d.SkillBoth.Clear(); d.Roles.Clear(); d.Casts.Clear(); d.Falls = Array.Empty<Meter.Fall>(); d.Buffs = null;
        foreach (var k in q.Skills.Values.OrderByDescending(k => k.Damage[0])) d.Skills.Add((k.Id, m.SkillName(k.Id, k.Buff), m.SkillIcon(k.Id), k.Damage[0], 0, k.Hits, k.Crits, k.Lucky, k.Max));
        // The file keeps the strongest skills on each enemy; what is left goes in one line, so the list adds up.
        long rest = d.Damage - d.Skills.Sum(k => k.Damage); if (d.Skills.Count > 0 && rest * 1000 > d.Damage) d.Skills.Add((-1, T("Otras habilidades", "Other skills"), "", rest, 0, 0, 0, 0, 0));
        d.Log = null; d.Charged = null; d.Cycles = null; d.Cuts = null; d.Conditions = null; d.Ults = null; d.Given = null; d.Landed = null; d.Echo = null; d.Eaten = null;
        int step = Math.Max(1, f.Step); d.Series = q.PerSecond.SelectMany(x => Enumerable.Repeat((double)x / step, step)).ToArray();
        return d;
    }
    /// <summary>Test pictures: the details and the comparison with the enemy asked for, and a line that checks them against the table.</summary>
    void FoePhotos(string folder)
    {
        if (histFight == null || MeterHistory.Load(histFight) is not { } f) return; double secs = Math.Max(1, histFight.Seconds);
        var people = f.People.Values.Where(p => p.Damage[0] > 0).OrderByDescending(p => p.Damage[0]).ToList(); if (PickFoe(new StackPanel(), f, people, secs, () => { }) is not { } v) return;
        var all = FromMeter(m => v.People.Select(p => OnFoe(m, f, p.Uuid, v)).ToList()); Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, "foe.txt"), all.Zip(v.People).Select(x => $"{x.First.Name} {x.First.Damage == x.Second.Damage[0]} {x.First.Damage} skills {x.First.Skills.Sum(k => k.Damage)} graph {x.First.Series.Sum():0} dps {x.First.Dps:0} hits {x.First.Hits} {x.First.Share:0.000}"));
        foreach (int t in new[] { 0, 1, 2 }) { var d = new MeterDetail { Tab = t, ListHeight = 3000, Width = 700, CompareClicked = _ => { } }; d.Set(all[0]); SavePhoto(d, Path.Combine(folder, $"foe-{t}.png")); }
        var two = all.Take(2).ToList(); var c = new CompareView { Width = 860, Height = 700 }; c.Set(two, two.Select(d => d.Uuid).ToList(), v.People.Select(p => new Rival(p.Uuid, p.Name, p.Class, p.Damage[0], p.Uuid == -1, null)).ToList(), v.Name); SavePhoto(c, Path.Combine(folder, "foe-vs.png"));
    }
    void CompareOn(Meter.Fight f, long who, string title, FoeView v)
    {
        var all = v.People.Select(p => new Rival(p.Uuid, p.Name, p.Class, p.Damage[0], p.Uuid == -1 || p.Uuid == world.Me, m => OnFoe(m, f, p.Uuid, v))).ToList();
        if (all.Count > 1) OpenCompare(all, Picks(all, who), title == "" || title == v.Name ? v.Name : $"{title} · {T("daño a", "damage to")} {v.Name}", null);
    }
    /// <summary>Enemies the game's tables have without a name: the one it gives them in its boss guide.</summary>
    static readonly Dictionary<int, string> FoeNames = new() { [103404] = "Giant Light Spear", [103421] = "Lightbound Minion", [33962] = "Lightbound Minion", [103423] = "Lightbound Wanderer" };
    /// <summary>The seconds the group was hitting any of them; two at once count once, and a pause of more than ten seconds does not count.</summary>
    static double TimeOn(Meter.Fight f, HashSet<int> ids)
    {
        int step = Math.Max(1, f.Step), last = -1, sum = 0; var hit = new SortedSet<int>();
        foreach (var p in f.People.Values) foreach (var (id, a) in p.Against) if (ids.Contains(id)) for (int i = 0; i < a.Per.Count; i++) if (a.Per[i] > 0) hit.Add(a.From + i);
        foreach (int i in hit) { sum += last >= 0 && (i - last) * step <= 10 ? i - last : 1; last = i; }
        return sum * step;
    }
    static Meter.Fighter Shell(Meter.Fighter p) => new() { Uuid = p.Uuid, Name = p.Name, Class = p.Class, Group = p.Group, Mate = p.Mate, Own = p.Own };
    static Meter.Fighter OnlyOn(Meter.Fighter p, HashSet<int> ids)
    {
        var a = new FoeShare(); foreach (var (id, x) in p.Against) if (ids.Contains(id)) a.Add(x);
        var q = Shell(p); q.Damage[0] = a.Damage; q.Hits = a.Hits; q.Crits = a.Crits; q.Lucky = a.Lucky; q.Max = a.Max; q.Active = a.Active;
        if (a.Per.Count > 0) { q.PerSecond.AddRange(new long[a.From]); q.PerSecond.AddRange(a.Per); }
        foreach (var (id, k) in a.Skills) { var s = new Meter.Skill { Id = id, Buff = k.Buff, Hits = k.Hits, Crits = k.Crits, Lucky = k.Lucky, Max = k.Max }; s.Damage[0] = k.Damage; q.Skills[id] = s; }
        return q;
    }
}
