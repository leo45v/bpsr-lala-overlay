using System.IO;
using System.IO.Compression;

namespace LalaOverlay;

/// <summary>
/// The damage meter: who did how much damage and healing, and what they took, fight by fight.
/// Each hit is read the same way resonance-logs-cn and ZDPS read it: the damage of the hit, or its lucky part when it comes alone;
/// a summon's hits go to whoever summoned it; hits that come twice in a row with the same number are real hits and all count.
/// It only exists while it is turned on: turned off, nothing is read and nothing is kept.
/// </summary>
public sealed class Meter
{
    /// <summary>Which damage counts: all of it, only on bosses and elites, only on bosses.</summary>
    public const int All = 0, BossesAndElites = 1, Bosses = 2;

    public sealed class Skill
    {
        public int Id; public bool Buff;
        public readonly long[] Damage = new long[3];
        public long Heal, Hits, Crits, Lucky, Max, Taken;
        /// <summary>Damage of the critical and lucky hits, the strongest critical and normal hit, the weakest hit.</summary>
        public long CritDamage, LuckyDamage, MaxCrit, MaxNormal, Min = long.MaxValue;
        /// <summary>Its strongest hits (at most 5): second of the fight, amount, critical, lucky.</summary>
        public readonly List<(double At, long Value, bool Crit, bool Lucky)> Top = new(5);
        internal void Note(double at, long v, bool crit, bool lucky)
        {
            if (crit) { CritDamage += v; MaxCrit = Math.Max(MaxCrit, v); } else MaxNormal = Math.Max(MaxNormal, v);
            if (lucky) LuckyDamage += v;
            if (v > 0) Min = Math.Min(Min, v);
            if (Top.Count < 5 || v > Top[^1].Value) { Top.Add((at, v, crit, lucky)); Top.Sort((a, b) => b.Value.CompareTo(a.Value)); if (Top.Count > 5) Top.RemoveAt(5); }
        }
    }

    public sealed class Fighter
    {
        public long Uuid; public string Name = ""; public int Class; public long Power, Season; public bool Mate;
        public readonly long[] Damage = new long[3];
        public long Heal, Hits, Crits, Lucky, LuckyDamage, Misses, Max, Kills;
        public long Taken, TakenHits, TakenMax, TakenCrits, Blocks, Shield, Deaths, Healed;
        public double First = double.NaN, Last, Active;
        public readonly Dictionary<int, Skill> Skills = new(), Wounds = new();
        public readonly List<(float T, int Skill)> Casts = new();
        /// <summary>Damage dealt in each second of the fight, for the graph.</summary>
        public readonly List<long> PerSecond = new();
        /// <summary>The imagines seen: when they were last used, their tier (0 unknown), when they are ready again and their damage.</summary>
        public readonly Dictionary<int, Imagine> Imagines = new();
        readonly Dictionary<int, double> lastOf = new();
        internal Skill Of(Dictionary<int, Skill> where, int id, bool buff) { if (!where.TryGetValue(id, out var s)) where[id] = s = new Skill { Id = id, Buff = buff }; return s; }
        /// <summary>A new use of a skill: its first hit after a short pause. Kept for the rotation.</summary>
        internal void Used(int skill, double t, double start)
        {
            if (!lastOf.TryGetValue(skill, out double last) || t - last > 1.2) { if (Casts.Count < 800) Casts.Add(((float)(t - start), skill)); }
            lastOf[skill] = t;
        }
    }

    public sealed class Imagine { public int Id, Tier = -1; public double Used = double.MinValue, LastHit = double.MinValue, Ready; public long Damage; public bool Exact; }

    public sealed class Fight
    {
        public double Start, Last; public DateTime When = DateTime.Now; public int? Scene;
        public readonly double[] From = { double.NaN, double.NaN, double.NaN }, To = new double[3];
        public readonly Dictionary<long, Fighter> People = new();
        public readonly Dictionary<long, (int Id, int Kind, long Damage)> Targets = new();
        public long BossUuid; public bool Ended; public double EndsAt = double.MaxValue; public string Saved;
        /// <summary>Seconds of pauses (more than <see cref="Pause"/> without anyone's damage, like a boss phase): they do not count, so the DPS does not fall in them.</summary>
        public double Idle;
        /// <summary>Bosses that died in this fight; the boss's life when the fight ended (0..1, -1 unknown); seconds per point of each player's <see cref="Fighter.PerSecond"/> (2 in saved fights).</summary>
        public readonly HashSet<long> Fallen = new(); public double BossLife = -1; public int Step = 1;
        public bool BossKilled => BossUuid != 0 && Fallen.Contains(BossUuid);
        /// <summary>Your last hit in this fight (NaN: none yet).</summary>
        public double LastMine = double.NaN;
        /// <summary>When the game said you left combat (no one hit after it: the fight is over 1.5 s after the last hit).</summary>
        public double OutAt = double.NegativeInfinity;
        public double Seconds(int which, double now)
        {
            double a = which == All ? Start : From[which]; if (double.IsNaN(a)) return 1;
            // Live, a few seconds without anyone's damage freeze the clock at the last hit (out of combat, a pause), so the DPS does not fall; it runs again with the next hit.
            double b = Ended || which != All ? (which == All ? Last : To[which]) : (now - Last > Freeze ? Last : Math.Max(Last, now));
            return Math.Max(1, b - a - (which == All || b >= Last ? Idle : 0));
        }
        public long Total(int which) { long s = 0; foreach (var f in People.Values) s += f.Damage[which]; return s; }
    }

    // How long without damage dealt by players before a fight is over.
    /// <summary>Seconds without damage that end a fight (set from the meter's settings).</summary>
    public static double Pause = 8;
    /// <summary>What keeps you in combat: 0 the game says so (and anyone's damage), 1 your own hits, 2 anyone's hits in the group.</summary>
    public static int CombatBy;
    /// <summary>Whether a player is you; set by the world.</summary>
    public Func<long, bool> IsMe;
    /// <summary>Seconds without damage after which the live clock stops.</summary>
    public const double Freeze = 3;
    /// <summary>While the fight's boss is still there and alive (a phase change, the boss away or untouchable), the fight waits this long instead of <see cref="Pause"/>.</summary>
    public const double BossPause = 120;
    /// <summary>Whether a monster is still around and alive; set by the world.</summary>
    public Func<long, bool> StillThere;
    /// <summary>Whether you are in combat, as the game says (it stays on through a boss phase); set by the world.</summary>
    public Func<bool> InCombat;
    /// <summary>The game says you are out of combat: the fight ends now instead of after the pause, unless others are still hitting.</summary>
    public void LeftCombat(double t) { if (Now != null && !Now.Ended) Now.OutAt = t; }
    bool Over(double t) => t > Now.EndsAt || CombatBy == 0 && Now.OutAt >= Now.Last - .05 && t - Now.Last > 1.5 || t - (CombatBy == 1 && !double.IsNaN(Now.LastMine) ? Now.LastMine : Now.Last) > (Now.BossUuid != 0 && StillThere?.Invoke(Now.BossUuid) == true ? BossPause : Pause);
    public Fight Now;
    /// <summary>Each player's imagines across fights (their cooldown does not care about fights), in the order first seen.</summary>
    public readonly Dictionary<long, Dictionary<int, Imagine>> Seen = new();

    /// <summary>A player used an imagine: the game says so in the skill the player is using, or its hits show it.</summary>
    public void Cast(long u, int imagine, int tier, double t)
    {
        if (!Imagines.ContainsKey(imagine)) return;
        if (!Seen.TryGetValue(u, out var mine)) Seen[u] = mine = new();
        if (!mine.TryGetValue(imagine, out var im)) mine[imagine] = im = new Imagine { Id = imagine };
        if (tier > 0 || tier == 0 && im.Tier < 0) im.Tier = tier;
        if (t - im.Used > 3 && !im.Exact) { im.Used = t; im.Ready = t + CooldownOf(imagine, im.Tier); Version++; }
    }
    public readonly List<Fight> Past = new();
    public int Version;
    public int KeepPast = 10; // in memory; the rest is on disk
    public Action<Fight> Ended;
    // Test only: hits identical to one 0.2 s before (what some meters throw away as copies).
    public Dictionary<(long, long, long, int), double> Audit; public long AuditSame, AuditSameDamage, AuditHits, AuditDamage;

    // Names of skills, buffs and monsters, and which monsters are bosses or elites (from ZDPS and resonance-logs-cn).
    public readonly Dictionary<int, (string Name, string Icon)> SkillNames = new();
    public readonly Dictionary<int, string> BuffNames = new();
    public readonly Dictionary<int, (int Kind, string Name)> Monsters = new();
    /// <summary>Dungeon (or place) name and difficulty by scene, for the history.</summary>
    public readonly Dictionary<int, (string Name, string Difficulty, bool Dungeon)> Scenes = new();
    public readonly Dictionary<int, (string Name, string Icon, double Cd)> Imagines = new();
    /// <summary>Gear pieces: slot (200 weapon .. 210 charm), level (GS), quality (1 white .. 6 red) and name.</summary>
    public readonly Dictionary<int, (int Slot, int Gs, int Quality, string Name, string Basic, string Advanced)> Gear = new();
    /// <summary>The ranges of each gear attribute id (plain and by school) and the names of sigils and emblem factors, for your own exact build.</summary>
    public readonly Dictionary<int, string> Libs = new(), SchoolLibs = new(), ItemNames = new();
    // Many pieces share the same stats: one copy of each text.
    readonly Dictionary<string, string> texts = new();
    string Same(string s) { if (s == "") return ""; if (texts.TryGetValue(s, out var x)) return x; texts[s] = s; return s; }

    /// <summary>A player seen nearby: who, their gear and imagines, as the game sends them. Kept across fights and zones.</summary>
    public sealed class Known { public long Uuid; public string Name = ""; public int Class; public long Power, Season, Level, SeasonLevel; public (int Slot, int Id)[] Gear = Array.Empty<(int, int)>(); public (int Id, int Tier)[] Imagines = Array.Empty<(int, int)>(); public DateTime Seen; }
    public readonly Dictionary<long, Known> Persons = new();
    public const int MostPersons = 400;

    public void Levels(long u, long level, long season) { if (Persons.TryGetValue(u, out var p)) { if (level > 0) p.Level = level; if (season > 0) p.SeasonLevel = season; } }
    public void SeePlayer(long u, string name, int cls, long power, long season, (int, int)[] gear, (int Skill, int Level, int Tier)[] skills)
    {
        if (!Persons.TryGetValue(u, out var p))
        {
            if (Persons.Count >= MostPersons) Persons.Remove(Persons.Values.MinBy(x => x.Seen).Uuid); // the one not seen for longest goes
            Persons[u] = p = new Known { Uuid = u };
        }
        if (!string.IsNullOrEmpty(name)) p.Name = name; if (cls > 0) p.Class = cls; if (power > 0) p.Power = power; if (season > 0) p.Season = season;
        if (gear is { Length: > 0 }) p.Gear = gear;
        if (skills != null)
        {
            var im = skills.Where(k => ImagineOf.TryGetValue(k.Skill, out int i) && i > 0).Select(k => (ImagineOf[k.Skill], k.Tier)).DistinctBy(x => x.Item1).ToArray();
            if (im.Length > 0) p.Imagines = im;
        }
        p.Seen = DateTime.Now;
    }

    /// <summary>A player has an imagine (from the skill list): it shows in their row before its first use, with its tier.</summary>
    public void Know(long u, int imagine, int tier)
    {
        if (!Imagines.ContainsKey(imagine)) return;
        if (!Seen.TryGetValue(u, out var mine)) Seen[u] = mine = new();
        if (!mine.TryGetValue(imagine, out var im)) mine[imagine] = im = new Imagine { Id = imagine };
        if (tier >= 0) im.Tier = tier;
    }
    /// <summary>An imagine's cooldown by tier: the same steps the game uses (T3 and T4 five sixths, T5 two thirds).</summary>
    public double CooldownOf(int imagine, int tier) { double b = Imagines.TryGetValue(imagine, out var i) ? i.Cd : 0; return tier >= 5 ? b * 2 / 3 : tier >= 3 ? b * 5 / 6 : b; }

    public Meter()
    {
        using var s = typeof(Meter).Assembly.GetManifestResourceStream("Medidor.dat");
        if (s == null) return;
        using var z = new GZipStream(s, CompressionMode.Decompress);
        using var r = new StreamReader(z);
        for (string l; (l = r.ReadLine()) != null;)
        {
            var p = l.Split('\t'); if (p.Length < 3 || !int.TryParse(p[1], out int id)) continue;
            switch (p[0])
            {
                case "K": SkillNames[id] = (p[2], p.Length > 3 ? p[3] : ""); break;
                case "B": BuffNames[id] = p[2]; break;
                case "I": if (p.Length > 4 && double.TryParse(p[4], out double c) && (c >= 30 || p[3].StartsWith("resonance_skill/"))) Imagines[id] = (p[2], p[3], c >= 30 ? c : 0); break; // a few have no clear cooldown: shown, without a countdown
                case "Z": Scenes[id] = (p[2], p.Length > 3 ? p[3] : "", p.Length > 4 && p[4] == "1"); break;
                case "M": if (p.Length > 3) Monsters[id] = (int.TryParse(p[2], out int k) ? k : 0, p[3]); break;
                case "L": Libs[id] = Same(p.Length > 2 ? p[2] : ""); break;
                case "S": SchoolLibs[id] = Same(p.Length > 2 ? p[2] : ""); break;
                case "N": ItemNames[id] = p.Length > 2 ? p[2] : ""; break;
                case "G": if (p.Length > 5 && int.TryParse(p[2], out int gp) && int.TryParse(p[3], out int gs) && int.TryParse(p[4], out int gq)) Gear[id] = (gp, gs, gq, p[5], Same(p.Length > 6 ? p[6] : ""), Same(p.Length > 7 ? p[7] : "")); break;
            }
        }
        // The hits of an imagine come with skills of their own ("Stunt! Blaze Purge (Active)"): they go by name to the imagine.
        // The "(Passive)" ones add damage but are not a use.
        var byName = new Dictionary<string, int>();
        foreach (var (iid, im) in Imagines) byName.TryAdd(im.Name, iid);
        foreach (var (sid, sk) in SkillNames)
        {
            if (sk.Name == null) continue;
            int cut = sk.Name.IndexOf(" (", StringComparison.Ordinal);
            string root = cut > 0 ? sk.Name[..cut] : sk.Name;
            if (byName.TryGetValue(root, out int iid)) ImagineOf[sid] = sk.Name.Contains("(Passive)") ? -iid : iid;
        }
        foreach (var iid in Imagines.Keys) ImagineOf[iid] = iid;
    }

    public string SkillName(int id, bool buff) => buff ? BuffNames.GetValueOrDefault(id) ?? SkillNames.GetValueOrDefault(id).Name ?? $"#{id}" : SkillNames.GetValueOrDefault(id).Name ?? BuffNames.GetValueOrDefault(id) ?? $"#{id}";
    /// <summary>Skill → the imagine it belongs to (negative: a passive of the imagine, damage only).</summary>
    public readonly Dictionary<int, int> ImagineOf = new();
    public string SkillIcon(int id) => SkillNames.GetValueOrDefault(id).Icon ?? "";
    public int KindOf(int monster) => Monsters.TryGetValue(monster, out var m) ? m.Kind : 0;
    public string MonsterName(int monster) => Monsters.TryGetValue(monster, out var m) ? m.Name : "";

    /// <summary>The fight that is going on, or a new one.</summary>
    Fight Current(double t, int? scene)
    {
        if (Now != null && !Now.Ended && (Over(t) || scene != null && Now.Scene != null && scene != Now.Scene)) End(); // another place: another fight
        if (Now == null || Now.Ended) { Now = new Fight { Start = t, Last = t, Scene = scene }; }
        return Now;
    }
    /// <summary>Closes the fight and keeps it in the list of past ones.</summary>
    public void End()
    {
        if (Now == null || Now.Ended) return;
        Now.Ended = true;
        if (Now.Total(All) > 0) { Ended?.Invoke(Now); Past.Insert(0, Now); if (Past.Count > KeepPast) Past.RemoveRange(KeepPast, Past.Count - KeepPast); }
        Version++;
    }
    public void Tick(double t) { Clock = t; Dummy.Tick(t, Pause); if (Now != null && !Now.Ended && Over(t)) End(); }
    /// <summary>The last time the meter was looked at or ticked.</summary>
    public double Clock;
    /// <summary>Training dummy tests (your own damage on dummies).</summary>
    public readonly Dummy Dummy = new();
    readonly Dictionary<int, bool> dummies = new();
    /// <summary>Whether a monster is a training dummy (by its name).</summary>
    public bool IsDummy(int monster) { if (!dummies.TryGetValue(monster, out bool d)) dummies[monster] = d = MonsterName(monster).Contains("Dummy", StringComparison.OrdinalIgnoreCase); return d; }
    public void Clear() { Now = null; Past.Clear(); Seen.Clear(); Version++; }

    /// <summary>One hit, as the game sends it inside a change of the entity hit.</summary>
    public readonly record struct Hit(long Target, int TargetId, bool TargetIsPlayer, long Attacker, long Source, int Skill, bool Buff, long Value, bool LuckyOnly,
        long HpLoss, long ShieldLoss, bool HasLoss, bool Heal, bool Crit, bool Lucky, bool Blocked, bool Miss, bool Killed);

    /// <summary>Reads the hits of one change (field 7 of the delta) for the entity <paramref name="target"/>.</summary>
    public static void Read(ReadOnlySpan<byte> d, List<Hit> into, long target, int targetId, bool targetIsPlayer)
    {
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field != 2) continue;
            long value = 0, lucky = 0, hp = 0, shield = 0, attacker = 0, summoner = 0; int skill = 0, type = 0, flags = 0, source = 0;
            bool hasValue = false, hasLucky = false, hasLoss = false, miss = false, dead = false;
            var q = new Pb(r.Payload);
            while (q.Next())
                switch (q.Field)
                {
                    case 1: source = (int)q.Num; break;
                    case 2: miss = q.Num != 0; break;
                    case 4: type = (int)q.Num; break;
                    case 5: flags = (int)q.Num; break;
                    case 6: value = q.Num; hasValue = true; break;
                    case 8: lucky = q.Num; hasLucky = true; break;
                    case 9: hp = q.Num; hasLoss = true; break;
                    case 10: shield = q.Num; hasLoss = true; break;
                    case 11: attacker = q.Num; break;
                    case 12: skill = (int)q.Num; break;
                    case 17: dead = q.Num != 0; break;
                    case 21: summoner = q.Num; break;
                }
            if (skill == 0) continue;
            long who = summoner != 0 ? summoner : attacker;
            if (who == 0) continue;
            bool luckyOnly = !(hasValue && value != 0) && hasLucky && lucky != 0;
            long amount = hasValue && value != 0 ? value : lucky;
            // A negative number is a fault of the game when the target's max HP changes in the same moment: the HP lost is the real hit.
            if (amount < 0) amount = hp > 0 ? hp : 0;
            into.Add(new(target, targetId, targetIsPlayer, who, attacker == 0 ? who : attacker, skill, source == 2, amount, luckyOnly, Math.Max(0, hp), Math.Max(0, shield), hasLoss,
                type == 2, (flags & 1) != 0, (flags & 4) != 0, (flags & 2) != 0, miss, dead));
        }
    }

    /// <summary>Counts one hit. <paramref name="who"/> gives name, class, power and whether a player is in your group.</summary>
    public void Add(in Hit h, double t, int? scene, Func<long, Fighter, bool> who, int imagine = 0, int tier = 0)
    {
        bool fromPlayer = (h.Attacker & 0xFFFF) == 640;
        if (Audit != null && fromPlayer && !h.Heal && !h.TargetIsPlayer)
        {
            AuditHits++; AuditDamage += h.Value;
            var key = (h.Target, h.Attacker, h.Value, h.Skill);
            if (Audit.TryGetValue(key, out double was) && t - was <= .2) { AuditSame++; AuditSameDamage += h.Value; }
            Audit[key] = t;
        }
        if (fromPlayer && h.Heal)
        {
            if (Now == null || Now.Ended) return; // healing alone does not start a fight
            var f = Person(Now, h.Attacker, who);
            f.Heal += h.Value; var s = f.Of(f.Skills, h.Skill, h.Buff); s.Heal += h.Value; if (!h.LuckyOnly) { s.Hits++; if (h.Crit) s.Crits++; if (h.Lucky) s.Lucky++; } s.Max = Math.Max(s.Max, h.Value);
            f.Used(h.Skill, t, Now.Start);
            if (h.TargetIsPlayer) Person(Now, h.Target, who).Healed += h.Value;
            Version++; return;
        }
        if (fromPlayer && !h.TargetIsPlayer)
        {
            var fight = Current(t, scene); if (t - fight.Last > Pause) fight.Idle += t - fight.Last; fight.Last = t;
            if (IsMe?.Invoke(h.Attacker) == true)
            {
                fight.LastMine = t;
                if ((Dummy.Armed || Dummy.Running) && IsDummy(h.TargetId)) Dummy.Hit(h.Skill, SkillName(h.Skill, h.Buff), h.Value, h.Crit, h.Lucky, t);
            }
            int kind = KindOf(h.TargetId);
            var g = Person(fight, h.Attacker, who);
            if (double.IsNaN(g.First)) g.First = t; else if (t - g.Last <= 3) g.Active += t - g.Last;
            g.Last = t;
            var s = g.Of(g.Skills, h.Skill, h.Buff);
            for (int w = 0; w < 3; w++)
            {
                if (w == BossesAndElites && kind == 0 || w == Bosses && kind != 2) continue;
                g.Damage[w] += h.Value; s.Damage[w] += h.Value;
                if (w > 0) { if (double.IsNaN(fight.From[w])) fight.From[w] = t; fight.To[w] = t; }
            }
            if (h.Miss) g.Misses++;
            if (!h.LuckyOnly) { g.Hits++; s.Hits++; if (h.Crit) { g.Crits++; s.Crits++; } if (h.Lucky) { g.Lucky++; s.Lucky++; } }
            else g.LuckyDamage += h.Value;
            s.Note(t - fight.Start, h.Value, h.Crit, h.Lucky || h.LuckyOnly);
            g.Max = Math.Max(g.Max, h.Value); s.Max = Math.Max(s.Max, h.Value);
            if (h.Killed) { g.Kills++; if (kind == 2) { fight.EndsAt = t + 1.5; fight.Fallen.Add(h.Target); } } // the boss fell: what comes after is another fight
            g.Used(h.Skill, t, fight.Start);
            int sec = (int)(t - fight.Start); if (sec < 3600) { while (g.PerSecond.Count <= sec) g.PerSecond.Add(0); g.PerSecond[sec] += h.Value; }
            bool passive = imagine < 0; imagine = Math.Abs(imagine);
            if (imagine != 0 && Imagines.ContainsKey(imagine))
            {
                if (!g.Imagines.TryGetValue(imagine, out var im)) g.Imagines[imagine] = im = new Imagine { Id = imagine };
                if (tier > 0) im.Tier = tier;
                // A new use: the first hit after a pause. Its cooldown starts then (the game sends the real one only for your own).
                if (!passive && t - im.LastHit > 1.5) Cast(h.Attacker, imagine, tier, t);
                if (!passive) im.LastHit = t; im.Damage += h.Value;
            }
            var tg = fight.Targets.GetValueOrDefault(h.Target, (h.TargetId, kind, 0));
            fight.Targets[h.Target] = (h.TargetId, kind, tg.Item3 + h.Value);
            if (kind == 2 && (fight.BossUuid == 0 || fight.Targets[h.Target].Item3 > fight.Targets.GetValueOrDefault(fight.BossUuid).Item3)) fight.BossUuid = h.Target;
            Version++; return;
        }
        if (!fromPlayer && !h.Heal && h.TargetIsPlayer)
        {
            if (Now == null || Now.Ended) return;
            var f = Person(Now, h.Target, who);
            long amount = h.HasLoss ? h.HpLoss + h.ShieldLoss : h.Value;
            f.Taken += amount; f.TakenHits++; f.TakenMax = Math.Max(f.TakenMax, amount); f.Shield += h.ShieldLoss;
            if (h.Crit) f.TakenCrits++; if (h.Blocked) f.Blocks++;
            f.Of(f.Wounds, h.Skill, h.Buff).Taken += amount;
            if (h.Killed) f.Deaths++;
            Version++;
        }
    }

    static Fighter Person(Fight f, long u, Func<long, Fighter, bool> who)
    {
        if (!f.People.TryGetValue(u, out var p)) { f.People[u] = p = new Fighter { Uuid = u }; who(u, p); }
        else if (p.Name == "" || p.Class == 0 || !p.Mate) who(u, p);
        return p;
    }
}

/// <summary>Test: the fights of a recording written as text, to check the numbers.</summary>
static class MeterReport
{
    public static string Text(Meter m)
    {
        m.End();
        var s = new System.Text.StringBuilder();
        s.AppendLine($"imagines seen for {m.Seen.Count} players: " + string.Join("; ", m.Seen.Select(kv => (m.Past.SelectMany(f => f.People.Values).FirstOrDefault(p => p.Uuid == kv.Key)?.Name ?? kv.Key.ToString()) + " = " + string.Join(", ", kv.Value.Values.Select(i => m.Imagines[i.Id].Name + (i.Tier > 0 ? $" T{i.Tier}" : ""))))));
        s.AppendLine($"player hits {m.AuditHits} ({m.AuditDamage:N0}); identical within 0.2 s: {m.AuditSame} ({m.AuditSameDamage:N0} damage)");
        foreach (var f in Enumerable.Reverse(m.Past))
        {
            double d = f.Seconds(Meter.All, f.Last); long total = f.Total(Meter.All);
            string boss = f.BossUuid != 0 ? m.MonsterName(f.Targets[f.BossUuid].Id) : "-";
            s.AppendLine($"== fight {f.Start:0.0}s, {d:0.0} s, total {total:N0}, dps {total / d:N0}, boss {boss}, scene {f.Scene}, boss-only {f.Total(Meter.Bosses):N0} over {f.Seconds(Meter.Bosses, f.Last):0.0} s");
            foreach (var p in f.People.Values.OrderByDescending(p => p.Damage[0]))
            {
                s.AppendLine($"  {p.Name,-14} c{p.Class,-2} pow {p.Power,7} mate {(p.Mate ? 1 : 0)} dmg {p.Damage[0],13:N0} dps {p.Damage[0] / d,10:N0} {(total > 0 ? 100.0 * p.Damage[0] / total : 0),5:0.0}% heal {p.Heal,11:N0} taken {p.Taken,11:N0} hits {p.Hits,5} crit {(p.Hits > 0 ? 100.0 * p.Crits / p.Hits : 0):0}% lucky {(p.Hits > 0 ? 100.0 * p.Lucky / p.Hits : 0):0}% max {p.Max:N0} active {(p.Active / d * 100):0}% deaths {p.Deaths} casts {p.Casts.Count}");
                foreach (var k in p.Skills.Values.Where(k => k.Damage[0] > 0).OrderByDescending(k => k.Damage[0]).Take(5))
                    s.AppendLine($"      {m.SkillName(k.Id, k.Buff),-30} {k.Damage[0],13:N0} hits {k.Hits} crit {(k.Hits > 0 ? 100.0 * k.Crits / k.Hits : 0):0}%{(m.SkillIcon(k.Id) != "" ? " [icon]" : "")}");
            }
        }
        return s.ToString();
    }
}
