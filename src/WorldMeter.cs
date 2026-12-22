namespace LalaOverlay;

/// <summary>The damage meter's side of the world: it is only created while the meter is on.</summary>
public partial class World
{
    Meter meter;
    readonly List<Meter.Hit> hits = new();
    public static bool MeterClearsOnZone = true, SaveFights = true;

    /// <summary>Turns the meter on or off. Off, the fights and the names table are let go.</summary>
    public bool MeterOn
    {
        get { lock (gate) return meter != null; }
        set { lock (gate) { if (value && meter == null) { meter = new Meter(); var m = meter; meter.Ended = f => { if (SaveFights) { long who = me; Task.Run(() => MeterHistory.Save(m, f, who)); } }; } else if (!value) { meter = null; hits.Clear(); hits.TrimExcess(); } } }
    }

    /// <summary>Runs <paramref name="look"/> on the meter while nothing else can change it.</summary>
    public T ReadMeter<T>(Func<Meter, T> look) { lock (gate) { if (meter == null) return default; meter.Tick(Clock()); return look(meter); } }
    public void ChangeMeter(Action<Meter> change) { lock (gate) if (meter != null) change(meter); }
    public double Now => Clock();
    /// <summary>Your own imagine cooldowns are exact: the game sends them. Others' come from when they were used.</summary>
    public void ExactImagines(Meter m)
    {
        if (m.Now == null || !m.Now.People.TryGetValue(me, out var f)) return;
        foreach (var (id, c) in cooldowns)
        {
            if (!m.Imagines.ContainsKey(id)) continue;
            if (!f.Imagines.TryGetValue(id, out var im)) f.Imagines[id] = im = new Meter.Imagine { Id = id };
            double reduction = myStats.GetValueOrDefault(11760) / 10000.0, boost = myStats.GetValueOrDefault(11960) / 10000.0;
            var r = LalaOverlay.Tracking.Cooldown(c, 1, Clock(), reduction, boost, 0);
            im.Exact = true; im.Ready = Clock() + (r.Ready > 0 ? 0 : r.Left);
        }
    }

    void Measure(long u, ReadOnlySpan<byte> dm)
    {
        hits.Clear();
        int id = entities.TryGetValue(u, out var e) ? e.Id : 0;
        Meter.Read(dm, hits, u, id, IsPlayer(u));
        double t = Clock();
        foreach (var h in hits)
        {
            // Which imagine a hit belongs to: the summon that hit says it (its skill and tier), or the hit is the imagine's own skill.
            int img = 0, tier = 0;
            if (h.Source != h.Attacker && entities.TryGetValue(h.Source, out var s) && meter.Imagines.ContainsKey(s.Using)) { img = s.Using; tier = s.Remodel; }
            else if (meter.ImagineOf.TryGetValue(h.Skill, out int ii)) img = ii;
            meter.Add(h, t, scene, Who, img, tier);
        }
        if (hits.Count > 64) { hits.Clear(); hits.TrimExcess(); }
    }

    bool Who(long u, Meter.Fighter f)
    {
        if (entities.TryGetValue(u, out var e))
        {
            if (e.Label != "") f.Name = e.Label;
            if (e.ClassId != 0) f.Class = e.ClassId;
            if (e.Power != 0) f.Power = e.Power;
            if (e.Season != 0) f.Season = e.Season;
        }
        if (f.Name == "") f.Name = names.GetValueOrDefault(u, "");
        if (f.Class == 0) f.Class = classes.GetValueOrDefault(u);
        if (u == me) { f.Mate = true; if (f.Class == 0) f.Class = classId; }
        else if (me != 0 && entities.TryGetValue(me, out var p) && e != null && e.HasPosition && p.HasPosition && Math.Abs(e.X - p.X) < 90 && Math.Abs(e.Z - p.Z) < 90) f.Mate = true;
        return true;
    }

    /// <summary>The boss of the fight: its name and how much life it has left (0 to 1), if it is still around.</summary>
    public (string Name, double Life, long MaxHp) BossOf(Meter m, Meter.Fight f)
    {
        if (f.BossUuid == 0) return default;
        var tg = f.Targets[f.BossUuid];
        string name = m.MonsterName(tg.Id);
        if (entities.TryGetValue(f.BossUuid, out var e) && e.MaxHp > 0) return (name, Math.Clamp((double)e.Hp / e.MaxHp, 0, 1), e.MaxHp);
        return (name, -1, 0);
    }
}
