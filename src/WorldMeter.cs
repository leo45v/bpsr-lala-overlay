namespace LalaOverlay;

/// <summary>The damage meter's side of the world: it is only created while the meter is on.</summary>
public partial class World
{
    Meter meter;
    readonly List<Meter.Hit> hits = new();
    public static bool MeterClearsOnZone = true, SaveFights = true, SaveNow; // SaveNow: tests save right away instead of in the background

    /// <summary>Turns the meter on or off. Off, the fights and the names table are let go.</summary>
    public bool MeterOn
    {
        get { lock (gate) return meter != null; }
        set { lock (gate) { if (value && meter == null) { meter = new Meter { LifeOf = u => entities.TryGetValue(u, out var le) ? (le.Hp, le.MaxHp) : (0, 0), MonsterOf = u => entities.TryGetValue(u, out var oe) ? oe.Id : 0, LeftBy = WhoseBlow, IsMe = u => u == me && me != 0, InCombat = () => me != 0 && entities.TryGetValue(me, out var mine) && mine.Combat == true, StillThere = u => entities.TryGetValue(u, out var e) && e.Hp > 0 && (e.MaxHp == 0 || e.Hp < e.MaxHp) } /* alive and hurt: at full life it was reset (a wipe) */; var m = meter; meter.Ended = f => { f.Raid = team.Raid; Dress(m, f); foreach (var (pu, pp) in f.People) if (m.Talents.TryGetValue(pu, out var had) && LalaOverlay.Talents.Of(had.Spec)?.Class == pp.Class) pp.Talents = had; foreach (var p in f.People.Values) if (team.GroupOf(p.Uuid) is > 0 and var pg) p.Group = pg; /* who left the team before the fight was closed keeps the group they fought in */ f.BossLife = f.BossKilled ? 0 : f.BossUuid == 0 ? -1 : LifeLeft(f, entities.TryGetValue(f.BossUuid, out var be) && be.MaxHp > 0 ? Math.Clamp((double)be.Hp / be.MaxHp, 0, 1) : -1); if (SaveFights) { long who = me; if (SaveNow) MeterHistory.Save(m, f, who); else Task.Run(() => MeterHistory.Save(m, f, who)); } }; } else if (!value) { meter = null; hits.Clear(); hits.TrimExcess(); } } }
    }

    /// <summary>The level of a piece as the player has it: a weapon can be raised, which for others is only seen in how it looks (More: it may be higher).</summary>
    public (int Level, bool More) LevelOf(Meter m, long who, int slot, int id)
    {
        if (!m.Gear.TryGetValue(id, out var x)) return (0, false);
        var mine = who == Me ? MyBuild.Pieces?.FirstOrDefault(p => p.Slot == slot && p.Config == id) : null;
        if (mine != null || !MyPiece.CanRise(slot, x.Gs)) return (MyPiece.Level(slot, x.Gs, mine?.Raised ?? 0), false);
        int look = m.Persons.TryGetValue(who, out var k) ? k.WeaponLook : 0; if (look == 0 && who == Me) look = MyWorn.Look;
        int seen = MyPiece.BreaksSeen(look);
        return (MyPiece.Level(slot, x.Gs, seen), seen is 0 or 2);
    }
    /// <summary>What a player wears, as the game sent it; only for you, the last it sent when it has not said it yet since the app opened.</summary>
    public (int Slot, int Id)[] GearOf(Meter m, long u)
    {
        if (m.Persons.TryGetValue(u, out var k) && k.Gear.Length > 0) return k.Gear;
        return u != 0 && u == Me && MyWorn.Gear is { } mine ? mine : Array.Empty<(int, int)>();
    }
    /// <summary>A fight ends: what each one wore and carried stays with it, so it is still there when it is opened from the history.</summary>
    void Dress(Meter m, Meter.Fight f)
    {
        foreach (var p in f.People.Values)
        {
            var worn = GearOf(m, p.Uuid); if (worn.Length > 0) p.Worn = worn.Select(g => { var (level, more) = LevelOf(m, p.Uuid, g.Slot, g.Id); return (g.Slot, g.Id, level, more); }).ToArray();
            var has = new Dictionary<int, (int Tier, long Damage)>(); foreach (var i in p.Imagines.Values) has[i.Id] = (i.Tier, i.Damage);
            void Tier(int id, int tier) { var was = has.GetValueOrDefault(id, (-1, 0)); has[id] = (tier >= 0 ? tier : was.Tier, was.Damage); }
            if (m.Persons.TryGetValue(p.Uuid, out var k)) foreach (var (id, tier) in k.Imagines) Tier(id, tier);
            foreach (var i in m.Worn(p.Uuid)) Tier(i.Id, i.Tier);
            if (has.Count > 0) p.Carried = has.Select(x => (x.Key, x.Value.Tier, x.Value.Damage)).ToArray();
        }
    }

    /// <summary>The life a boss was left with. After a wipe it is back to full (or gone) by the time the fight is closed, so the last one seen before that counts.</summary>
    static double LifeLeft(Meter.Fight f, double now)
    {
        if (now >= 0 && now < .995) return now;
        for (int i = f.BossCurve.Count - 1; i >= 0; i--) if (f.BossCurve[i] >= 0 && f.BossCurve[i] < .995) return f.BossCurve[i];
        return now;
    }

    /// <summary>Runs <paramref name="look"/> on the meter while nothing else can change it.</summary>
    public void Received(long read, long missed) { lock (gate) meter?.Received(read, missed, Clock()); }
    public T ReadMeter<T>(Func<Meter, T> look) { lock (gate) { if (meter == null) return default; ReadTalents(); meter.Tick(Clock()); return look(meter); } }
    public void ChangeMeter(Action<Meter> change) { lock (gate) if (meter != null) change(meter); }
    public double Now => Clock();
    public static string RawGear, RawSkills;
    /// <summary>Test: tells each time the imagines a player carries change.</summary>
    public static Action<string> Swaps; readonly Dictionary<long, string> swapsWas = new(); readonly Dictionary<long, (string, string)> shownWas = new();
    /// <summary>Test: the gear and imagines read from the players around.</summary>
    public string GearReport()
    {
        var s = new System.Text.StringBuilder($"raw gear {RawGear}\nraw skills {RawSkills}\n");
        foreach (var (u, e) in entities) if (IsPlayer(u) && (e.Gear != null || e.SkillList != null))
            s.AppendLine($"player {e.Label} gear [{string.Join(" ", (e.Gear ?? Array.Empty<(int, int)>()).Select(g => $"{g.Slot}:{g.Id}"))}] skills [{string.Join(" ", (e.SkillList ?? Array.Empty<(int, int, int)>()).Select(k => $"{k.Skill}/{k.Level}/T{k.Tier}"))}]");
        return s.ToString();
    }
    /// <summary>Your own imagine cooldowns are exact: the game sends them. Others' come from when they were used.</summary>
    public void ExactImagines(Meter m)
    {
        if (me == 0) return;
        foreach (var (id, c) in cooldowns)
        {
            if (!m.Imagines.ContainsKey(id)) continue;
            if (!m.Seen.TryGetValue(me, out var mine)) m.Seen[me] = mine = new();
            if (!mine.TryGetValue(id, out var im)) mine[id] = im = new Meter.Imagine { Id = id };
            double reduction = myStats.GetValueOrDefault(11760) / 10000.0, boost = myStats.GetValueOrDefault(11960) / 10000.0;
            var r = LalaOverlay.Tracking.Cooldown(c, 1, Clock(), reduction, boost, 0);
            im.Exact = true; im.Ready = Clock() + (r.Ready > 0 ? 0 : r.Left);
        }
    }

    /// <summary>A player is using a skill: if it is an imagine, its cooldown starts now (with the tier the game sends with it).</summary>
    public static bool KeepPlayers;
    /// <summary>The player is still around (the game has not told us they left).</summary>
    public bool IsNear(long u) => entities.ContainsKey(u);
    /// <summary>Notes every player the game has around now (you too), even before their gear arrives: the gear comes only when they appear.</summary>
    public void KnowNear()
    {
        foreach (var (u, e) in entities)
            if (IsPlayer(u) && (e.Label != "" || u == me) && (!meter.Persons.TryGetValue(u, out var k) || k.Name == "" || k.Gear.Length == 0 && e.Gear != null))
                meter.SeePlayer(u, e.Label != "" ? e.Label : names.GetValueOrDefault(u, ""), u == me && e.ClassId == 0 ? classId : e.ClassId, e.Power, e.Season, e.Gear, e.SkillList);
        foreach (var (u, e) in entities) if (IsPlayer(u)) { meter.Levels(u, e.Level, e.SeasonLevel); if (e.Power > 0 && meter.Persons.TryGetValue(u, out var k) && k.Power == 0) k.Power = e.Power; }
    }

    /// <summary>Gear or skills of a player arrived: their imagines (with tier) go to the meter, and the player to the list of people seen.</summary>
    void SeePlayer(long u, Entity e)
    {
        if (e.ClassId == 0 && classId * (u == me ? 1 : 0) == 0) { e.ClassId = Meter.ClassOfSkills(e.SkillList); if (e.ClassId == 0) e.ClassId = KnownClass(u); KeepClass(u, e); } // came into view transformed: the game does not say their class
        if (Swaps != null && e.SkillList != null)
        {
            string now = string.Join("+", e.SkillList.Where(k => meter.ImagineOf.GetValueOrDefault(k.Skill) > 0).Select(k => meter.Imagines[meter.ImagineOf[k.Skill]].Name + " T" + k.Tier).Distinct());
            if (now != swapsWas.GetValueOrDefault(u)) { Swaps($"{Clock():0.0} {(u == me ? "YO " : "")}{e.Label}: {swapsWas.GetValueOrDefault(u)} -> {now} ({e.SkillList.Length} skills)"); swapsWas[u] = now; }
        }
        if (e.SkillList != null) meter.Wears(u, e.SkillList);
        if (e.SkillList != null)
            foreach (var (sk, _, tier) in e.SkillList)
                if (meter.ImagineOf.TryGetValue(sk, out int img) && img > 0) meter.Know(u, img, tier);
        if (KeepPlayers || u == me) { meter.SeePlayer(u, e.Label, e.ClassId, e.Power, e.Season, e.Gear, e.SkillList); meter.Levels(u, e.Level, e.SeasonLevel); meter.Weapon(u, e.WeaponLook); }
        if (Swaps != null && e.SkillList != null)
        {
            string on = string.Join("+", e.SkillList.Select(k => meter.ImagineOf.GetValueOrDefault(k.Skill)).Where(i => i > 0).Distinct().Order()), shown = string.Join("+", meter.Worn(u).Select(i => i.Id).Order()), before = string.Join("+", meter.Seen.GetValueOrDefault(u)?.Values.Take(2).Select(i => i.Id).Order() ?? Enumerable.Empty<int>());
            if ((on, shown) != shownWas.GetValueOrDefault(u)) { Swaps($"{(on == shown ? "BIEN" : "MAL")} {(before == on ? "igual" : "antes-mal")}"); shownWas[u] = (on, shown); }
        }
        if (u == me) KeepWorn(e);
    }

    /// <summary>Test: hits that are not counted between two seconds, to see that the report notices.</summary>
    public static (double From, double To)? DropHits;
    /// <summary>When each player last pressed a role skill that is also an imagine's, and that imagine.</summary>
    readonly Dictionary<(long, int), double> pressedTwin = new();
    /// <summary>What an imagine seems to have done came from the role skill with the same blows: the player does not carry the imagine, or pressed the role skill last. The role skill, or 0.</summary>
    int RoleInstead(long u, int imagine)
    {
        foreach (var (role, img) in Meter.RoleTwin)
        {
            if (img != imagine) continue;
            double r = pressedTwin.GetValueOrDefault((u, role), double.NegativeInfinity), i = pressedTwin.GetValueOrDefault((u, img), double.NegativeInfinity), t = Clock();
            if (i > r && t - i is >= 0 and < 30) return 0;
            var list = entities.TryGetValue(u, out var e) ? e.SkillList : null;
            if (list != null && !list.Any(x => Math.Abs(meter.ImagineOf.GetValueOrDefault(x.Item1)) == img)) return role;
            return t - r is >= 0 and < 30 ? role : 0;
        }
        return 0;
    }

    void UsedSkill(long u, Entity e)
    {
        if (Meter.RoleTwin.ContainsKey(e.Using) || Meter.RoleTwin.ContainsValue(e.Using)) pressedTwin[(u, e.Using)] = Clock();
        meter.Press(u, e.Using, Clock());
        if (u == me && e.Using == Formless.Cleave && cleaveReady.Waited(Clock()) is >= 0 and var waited) meter.Sign(u, Formless.Cleave, 1 + (int)Math.Round(Math.Min(waited, 60) * 10), Clock());
        if (meter.ImagineOf.TryGetValue(e.Using, out int img) && img > 0) meter.Cast(u, img, e.Remodel, Clock());
    }

    /// <summary>A player's gear: field 1 repeated, one piece each (1 = slot 200..210, 2 = the piece).</summary>
    /// <summary>Test: each time the game says what a player wears.</summary>
    public static System.IO.StringWriter GearLog;
    static (int, int)[] ReadGear(ReadOnlySpan<byte> v)
    {
        var list = new List<(int, int)>(11);
        try
        {
            var o = new Pb(v);
            while (o.Next())
            {
                if (o.Field != 1) continue;
                var r = new Pb(o.Payload); int slot = 0, item = 0;
                while (r.Next()) { if (r.Field == 1) slot = (int)r.Num; else if (r.Field == 2) item = (int)r.Num; }
                if (item != 0) list.Add((slot, item));
            }
        }
        catch (System.IO.InvalidDataException) { }
        return list.ToArray();
    }

    /// <summary>A player's skills with level and tier (1 = skill, 2 = level, 3 = tier): the imagines are among them.</summary>
    static (int, int, int)[] ReadSkillList(ReadOnlySpan<byte> v)
    {
        var list = new List<(int, int, int)>(24);
        try
        {
            var o = new Pb(v);
            while (o.Next())
            {
                if (o.Field != 1) continue;
                var r = new Pb(o.Payload); int skill = 0, level = 0, tier = 0;
                while (r.Next()) { if (r.Field == 1) skill = (int)r.Num; else if (r.Field == 2) level = (int)r.Num; else if (r.Field == 3) tier = (int)r.Num; }
                if (skill != 0) list.Add((skill, level, tier));
            }
        }
        catch (System.IO.InvalidDataException) { }
        return list.ToArray();
    }

    void Measure(long u, ReadOnlySpan<byte> dm)
    {
        hits.Clear();
        int id = entities.TryGetValue(u, out var e) ? e.Id : 0;
        Meter.Read(dm, hits, u, id, IsPlayer(u));
        double t = Clock();
        foreach (var told in hits)
        {
            var h = told; if (h.Skill is > 852500 and < 852900) { h = h with { Skill = meter.ImprintHit(h.Attacker, h.Skill) }; Swaps?.Invoke($"IMPRINT {h.Attacker} {told.Skill} -> {meter.SkillName(h.Skill, h.Buff)}"); }
            // Which imagine a hit belongs to: the summon that hit says it (its skill and tier), or the hit is the imagine's own skill.
            int img = 0, tier = 0;
            if (h.Source != h.Attacker && entities.TryGetValue(h.Source, out var s) && meter.Imagines.ContainsKey(s.Using)) { img = s.Using; tier = s.Remodel; }
            else if (meter.ImagineOf.TryGetValue(h.Skill, out int ii)) img = ii;
            if (img != 0 && IsPlayer(h.Attacker) && RoleInstead(h.Attacker, Math.Abs(img)) is > 0 and var role) { h = h with { Skill = role }; img = tier = 0; }
            if (DropHits is { } drop && t >= drop.From && t < drop.To) continue;
            meter.Master = master; meter.Add(h, t, scene, Who, img, tier);
        }
        if (hits.Count > 64) { hits.Clear(); hits.TrimExcess(); }
    }

    // Buffs of the players in the fight, looked at a few times a second: how long each one was on them.
    double sampledAt; readonly List<(int Id, int Stacks)> sampled = new();
    void SampleBuffs()
    {
        double t = Clock(), dt = t - sampledAt; if (dt < .25 && dt >= 0) return;
        sampledAt = t; var f = meter.Now;
        if (f == null || f.Ended || dt > 2 || dt < 0) return;
        int sec = (int)(t - f.Start);
        // The boss goes on while nobody can hit it (a change of phase): what it does is noted in the pauses too.
        if (f.BossUuid != 0 && entities.TryGetValue(f.BossUuid, out var boss)) SampleBoss(f, boss, sec);
        if (t - f.Last > Meter.Freeze) return;
        if (f.BossUuid != 0 && sec < 3600 && f.BossCurve.Count <= sec)
        {
            float life = entities.TryGetValue(f.BossUuid, out var b) && b.MaxHp > 0 ? (float)Math.Clamp((double)b.Hp / b.MaxHp, 0, 1) : -1;
            while (f.BossCurve.Count < sec) f.BossCurve.Add(-1); f.BossCurve.Add(life);
        }
        foreach (var p in f.People.Values)
        {
            if (!entities.TryGetValue(p.Uuid, out var e) || e.State == Dead) continue;
            sampled.Clear(); foreach (var (i, id) in e.Buffs) sampled.Add((id, e.Stacks.GetValueOrDefault(i, 1)));
            if (!e.Known) { p.Blind += dt; foreach (var x in FoodOf(e)) if (sampled.All(q => q.Id != x.Id)) sampled.Add((x.Id, 1)); }
            p.Look(sampled, dt);
        }
    }

    bool Who(long u, Meter.Fighter f)
    {
        if (entities.TryGetValue(u, out var e))
        {
            if (e.Label != "") f.Name = e.Label;
            f.Plays(e.ClassId, Clock());
            if (e.Power != 0) f.Power = e.Power;
            if (e.Season != 0) f.Season = e.Season;
        }
        if (f.Name == "") f.Name = names.GetValueOrDefault(u, "");
        if (f.Class == 0) f.Class = KnownClass(u);
        // What they already had on when the fight began: the game does not say it again.
        if (!f.Seeded && f.Class is (1 or 3 or 13) && e != null && meter?.Now is { Ended: false } fight)
        {
            f.Seeded = true; float at = (float)Math.Max(0, Clock() - fight.Start);
            foreach (var b in e.Buffs) if ((Moon.Counts(b.Value) || Formless.Counts(b.Value) || Dissonance.Counts(b.Value) && b.Value != Dissonance.Waves || b.Value is Conditions.Burst or Conditions.Charge) && !f.Signs.Any(s => s.Buff == b.Value)) f.Signs.Add(new(at, b.Value, (short)Math.Clamp(Math.Max(1, e.Stacks.GetValueOrDefault(b.Key)), 1, 999)));
        }
        if (team.GroupOf(u) is > 0 and var g) f.Group = g;
        if (team.Has(u)) f.Mate = true;
        if (u == me) { f.Mate = true; if (f.Class == 0) f.Class = classId; }
        else if (me != 0 && entities.TryGetValue(me, out var p) && e != null && e.HasPosition && p.HasPosition && Math.Abs(e.X - p.X) < 90 && Math.Abs(e.Z - p.Z) < 90) f.Mate = true;
        return true;
    }

    /// <summary>In enrage right now: the game said so, or its countdown ran out. Never with its life full or gone: that is another attempt, or a dead boss.</summary>
    bool IsEnraged(Entity e) => e.Hp > 0 && e.Hp < e.MaxHp * .999 && (!double.IsNaN(e.EnragedAt) || !e.SealBroken && e.EnrageAt <= Clock());
    /// <summary>The boss of the fight: its name and how much life it has left (0 to 1), if it is still around.</summary>
    /// <summary>The fight's boss: name, life (0..1, -1 unknown), max HP, and when its hard enrage comes (NaN: not known).</summary>
    public (string Name, double Life, long MaxHp, double EnrageAt, double EnrageTotal, bool Enraged) BossOf(Meter m, Meter.Fight f)
    {
        if (f.BossUuid == 0) return (null, -1, 0, double.NaN, 0, false);
        var tg = f.Targets[f.BossUuid];
        string name = m.MonsterName(tg.Id);
        if (entities.TryGetValue(f.BossUuid, out var e) && e.MaxHp > 0) return (name, Math.Clamp((double)e.Hp / e.MaxHp, 0, 1), e.MaxHp, e.EnrageAt, e.EnrageTotal, IsEnraged(e));
        return (name, -1, 0, double.NaN, 0, false);
    }
}
