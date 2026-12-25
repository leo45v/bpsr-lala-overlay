namespace LalaOverlay;

/// <summary>What the boss is doing now: who it is on, what it casts, its break bar. And the life and debuffs of your team.</summary>
public partial class World
{
    /// <summary>The boss now. Aim: who it is on ("" nobody); Cast: the skill (0 none), since when and how long it usually takes (0 not known yet); Break: 0..1 (-1 it has none), Broken: seconds since it broke (-1 it is not).</summary>
    public record struct BossState(string Aim, int AimClass, bool AimMe, int Cast, double CastAge, double CastLong, double Break, double Broken);

    // How long each boss skill takes to cast: the usual ones measured beforehand, the rest learned as they are seen (the game only says when a cast begins and ends).
    const string KnownCasts = "940101:2.1 940102:5.5 940104:3.8 940107:6.0 940201:3.9 940202:6.7 940203:3.1 940204:3.8 940205:3.0 940206:3.0 940301:3.2 940302:6.6 940303:2.6 940304:4.7 940305:6.1 940306:4.6 940307:4.7 940701:3.6 940702:10.1 940703:4.1 940704:4.4 940705:4.0 940801:1.9 940802:3.0 940803:7.4 940804:6.0 940805:7.4 10350001:5.0 10350007:1.9 10350023:6.1 10350025:3.3 10350028:7.0 10350030:3.5 10350032:4.0 10360001:5.5 10360002:3.9 10360003:5.3 10360004:4.4 10360005:4.0 10360010:7.7 140101:3.9 140102:10.6 140105:3.3 140109:2.2 140113:2.0 140122:10.0 140129:1.1 140133:4.0 140138:2.9 140139:2.7 140140:1.2 140141:4.0 140143:1.5 140192:2.4 140195:4.0 140196:7.6 140198:7.0 170101:6.8 170106:2.0 170107:4.2 170201:6.4 170203:2.6 170206:3.5 170212:3.0 3340101:3.6 3340102:6.3 3340103:2.5 3340105:4.0 3340106:4.7 3340108:18.6 3340120:15.9 3340121:1.1 3340122:8.2 3340124:8.4 3340130:14.8 3395101:2.0 3395103:3.4 3395104:3.4 3395105:3.1 3395106:2.8 3395119:3.7 3395161:2.0 3395163:3.5 3395164:4.7 3395166:2.3 3395170:3.2 3395173:2.0 3395174:4.5 3395175:4.1 3395176:2.2 3395177:15.8 3395178:5.5 3395179:2.5";
    readonly Dictionary<int, List<float>> castTimes = new();
    void LearnCasts(string text)
    {
        foreach (var x in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = x.Split(':');
            if (p.Length == 2 && int.TryParse(p[0], out int id) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) && s is > .2f and < 30) castTimes[id] = new() { s };
        }
    }
    /// <summary>The cast times learned, as text, to keep them between sessions.</summary>
    public string CastTimes
    {
        get { lock (gate) { if (castTimes.Count == 0) LearnCasts(KnownCasts); return string.Join(' ', castTimes.OrderBy(c => c.Key).Select(c => $"{c.Key}:{Usual(c.Value).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}")); } }
        set { lock (gate) { LearnCasts(KnownCasts); LearnCasts(value ?? ""); } }
    }
    static float Usual(List<float> v) => v.OrderBy(x => x).ElementAt(v.Count / 2);

    /// <summary>A monster starts a cast (or ends it: 0).</summary>
    void Casting(Entity e, int skill)
    {
        double t = Clock(), took = t - e.CastAt;
        if (e.Casting != 0 && took is > .3 and < 20)
        {
            if (castTimes.Count == 0) LearnCasts(KnownCasts);
            if (!castTimes.TryGetValue(e.Casting, out var l)) castTimes[e.Casting] = l = new();
            l.Add((float)took); if (l.Count > 5) l.RemoveAt(0);
            var f = meter?.Now;
            if (f != null && !f.Ended && f.BossUuid != 0 && entities.TryGetValue(f.BossUuid, out var b) && b == e && t > f.Start && f.BossCasts.Count < 3000)
                f.BossCasts.Add(((float)Math.Max(0, e.CastAt - f.Start), (float)Math.Min(took, t - f.Start), e.Casting));
        }
        e.Casting = skill; e.CastAt = t; if (skill != 0) e.HasCast = true;
    }
    void Breaking(Entity e, long now)
    {
        if (now <= 0 && e.Break > 0) e.BrokenAt = Clock();
        e.Break = Math.Max(0, now);
    }
    static double BreakShare(Entity e) => e.BreakMax > 0 && e.Break >= 0 ? Math.Clamp((double)e.Break / e.BreakMax, 0, 1) : -1;

    (string Name, int Class) NameOf(long u) => u == 0 || !IsPlayer(u) ? ("", 0) : (entities.TryGetValue(u, out var e) && e.Label != "" ? e.Label : names.GetValueOrDefault(u, "?"), e?.ClassId > 0 ? e.ClassId : classes.GetValueOrDefault(u, u == me ? classId : 0));

    /// <summary>The boss of the fight going on (null: none, or out of sight).</summary>
    public BossState? BossDoing(Meter.Fight f)
    {
        if (f == null || f.Ended || f.BossUuid == 0 || !entities.TryGetValue(f.BossUuid, out var e) || e.MaxHp <= 0 || e.Hp <= 0) return null;
        double t = Clock(), age = t - e.CastAt; var (aim, cls) = NameOf(e.Aim); bool casting = e.Casting != 0 && age < 25;
        return new(aim, cls, e.Aim == me && me != 0, casting ? e.Casting : 0, age, casting && castTimes.TryGetValue(e.Casting, out var l) && l.Count > 0 ? Usual(l) : 0, BreakShare(e), e.BreakMax > 0 && e.Break == 0 && e.BrokenAt > 0 ? t - e.BrokenAt : -1);
    }

    /// <summary>Notes for the history who the boss is on and its break bar; called a few times a second.</summary>
    void SampleBoss(Meter.Fight f, Entity b, int sec)
    {
        SampleMarks(f, b);
        if (sec < 3600) { while (f.BreakCurve.Count < sec) f.BreakCurve.Add(f.BreakCurve.Count > 0 ? f.BreakCurve[^1] : -1); if (f.BreakCurve.Count == sec) f.BreakCurve.Add((float)BreakShare(b)); else if (b.BreakMax > 0 && b.Break == 0) f.BreakCurve[^1] = 0; }
        var (n, c) = NameOf(b.Aim);
        if (f.Aims.Count < 3000 && (f.Aims.Count == 0 ? n != "" : f.Aims[^1].Name != n)) f.Aims.Add(((float)(Clock() - f.Start), n, c));
    }

    /// <summary>One of your team: life 0..1 (-1 far away, not known), whether they are down or have the boss on them, and the debuffs of the fight on them.</summary>
    public record struct Mate(long Uuid, string Name, int Class, int Group, double Life, bool Down, bool Aimed, bool Me, List<(int Id, int Stacks)> Harm);
    static Dictionary<int, (string Name, string Icon)> harms;
    /// <summary>The debuffs that dungeons and raids put on players (not those of classes), by their red icons in the game.</summary>
    static Dictionary<int, (string Name, string Icon)> Harms => harms ??= ReadHarms();
    static Dictionary<int, (string Name, string Icon)> ReadHarms()
    {
        var c = Catalog.Read();
        return c.BuffIcons.Where(b => b.Key is 881613 || b.Key is >= 100000 and < 1000000 && (b.Value.Contains("/debuff_icon") || b.Value.Contains("abnormal_red") || b.Value.Contains("/buff_red"))).ToDictionary(b => b.Key, b => (c.BuffNames.GetValueOrDefault(b.Key, "").Split(" (")[0].Split(" _")[0], b.Value));
    }
    public static (string Name, string Icon) HarmOf(int id) => Harms.GetValueOrDefault(id, ("", ""));

    /// <summary>Your team (you too) by group; empty when you are alone.</summary>
    public List<Mate> TeamLife()
    {
        var list = new List<Mate>(); var harm = Harms;
        lock (gate)
        {
            if (team.Count < 2 || me == 0) return list;
            long aim = meter?.Now is { Ended: false, BossUuid: not 0 } f && entities.TryGetValue(f.BossUuid, out var b) && b.Hp > 0 ? b.Aim : 0;
            foreach (long u in team.Uuids)
            {
                var (n, c) = NameOf(u); entities.TryGetValue(u, out var e);
                List<(int, int)> on = null;
                if (e != null) foreach (var (i, id) in e.Buffs) if (harm.ContainsKey(id)) { on ??= new(); int s = e.Stacks.GetValueOrDefault(i, 1), at = on.FindIndex(x => x.Item1 == id); if (at < 0) on.Add((id, s)); else on[at] = (id, Math.Max(s, on[at].Item2)); }
                list.Add(new(u, n, c, Math.Max(1, team.GroupOf(u)), e == null || e.MaxHp <= 0 ? -1 : Math.Clamp((double)e.Hp / e.MaxHp, 0, 1), e?.State == Dead, u == aim, u == me, on));
            }
        }
        return list.OrderBy(m => m.Group).ThenBy(m => m.Uuid).ToList();
    }
}
