using System.IO;
using System.IO.Compression;
using static LalaOverlay.Language;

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
        /// <summary>Extra blows given by luck (they are not counted as hits of their own).</summary>
        public long Extra;
        /// <summary>Hits that were critical and lucky at once.</summary>
        public long Both;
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

    /// <summary>One hit of your character: second of the fight, skill, amount, and how it was. Extra: the blow luck adds to another hit.</summary>
    public readonly record struct HitMark(float At, int Skill, uint Value, byte Flags)
    {
        public bool Crit => (Flags & 1) != 0; public bool Lucky => (Flags & 2) != 0; public bool Extra => (Flags & 4) != 0; public bool Buff => (Flags & 8) != 0;
    }
    public const int MostHits = 40000, MostHitsOthers = 15000, RecentFights = 3;

    public sealed class Fighter
    {
        /// <summary>Your own character.</summary>
        public bool Own;
        /// <summary>Their talents, as last seen when the fight ended (null: not known).</summary>
        public LalaOverlay.Talents.Seen Talents;
        /// <summary>What they wore and the imagines they carried when the fight ended (null: not known, as in the fights saved before this was kept).</summary>
        public (int Slot, int Id, int Level, bool More)[] Worn; public (int Id, int Tier, long Damage)[] Carried;
        /// <summary>A dummy test was made of them: their hits are kept, whatever their class.</summary>
        public bool Tested;
        /// <summary>Each hit: of your own character, and of others only for the classes in <see cref="Charges.Knows"/>; in memory only while the fight is recent.</summary>
        public readonly List<HitMark> Log = new();
        /// <summary>The counters that make a skill of yours come out: each change.</summary>
        public readonly List<Charges.Change> Charged = new();
        /// <summary>Their class, unless they fought as another one and stopped a while ago: people change it between pulls, with the fight still open, and that must not rename what they did.</summary>
        public void Plays(int cls, double t) { if (cls > 0 && (Class == 0 || double.IsNaN(First) || t - Last <= 5)) Class = cls; }
        /// <summary>The counters of the class, each time they filled up (see <see cref="LalaOverlay.Cycles"/>): of every player.</summary>
        public readonly List<Cycles.Mark> Cycled = new(); internal (double At, int Buff, int Was, int Now) CycleStep;
        /// <summary>
        /// The one Thundrage more that an emblem factor gives an Iaido by luck. Over 0: it came; above: how many of those that did not fit then were because of it.
        /// </summary>
        public readonly List<(float At, int Over)> Extras = new(); int extraHeld; // of what they hold now, how many came that way
        internal void Luck(float at, int was, int now, bool extra)
        {
            if (Extras.Count >= 3000) return; int cap = Cycles.All[0].Cap;
            if (now < was) { extraHeld = Math.Min(extraHeld, now); return; } // a Thunder Cut spends first the ones of its own
            if (extra) { Extras.Add((at, 0)); if (was < now) extraHeld++; else Extras.Add((at, 1)); return; }
            int lost = now == cap ? was + Cycles.All[0].Gain - cap : 0; if (lost <= 0 || now - was < 2 && was != now) return;
            int due = Math.Min(lost, extraHeld); if (due > 0) Extras.Add((at, due)); extraHeld -= due;
        }
        /// <summary>Hits of the skills that come out by a counter, once for each time they landed, however many enemies they reached.</summary>
        public readonly List<(float At, int Skill)> Landed = new();
        /// <summary>The skills pressed, whether they hit or not: kept for the same players as the hits.</summary>
        public readonly List<(float At, int Skill)> Pressed = new();
        /// <summary>The buffs that tell whether a condition was met (see <see cref="Conditions"/>), each time they changed.</summary>
        public readonly List<Conditions.Sign> Signs = new(); public bool Seeded;
        /// <summary>The uses of the skills that give a buff, and whether it came (see <see cref="LalaOverlay.Given"/>): of every player.</summary>
        public readonly List<Given.Use> Given = new();
        readonly Dictionary<int, List<(double At, HashSet<long> On)>> landing = new();
        /// <summary>Another enemy reached at the same moment is the same landing; the same enemy again is a new one.</summary>
        internal void Land(int skill, long target, double at)
        {
            if (!landing.TryGetValue(skill, out var open)) landing[skill] = open = new();
            open.RemoveAll(o => at - o.At > .3);
            foreach (var o in open) if (o.On.Add(target)) return;
            open.Add((at, new() { target })); if (Landed.Count < MostHits) Landed.Add(((float)at, skill));
        }
        /// <summary>Hits that were critical and lucky at once (-1: a saved fight that did not keep it).</summary>
        public long Both;
        public long Uuid; public string Name = ""; public int Class; public long Power, Season; public bool Mate;
        public readonly long[] Damage = new long[3];
        public long Heal, Hits, Crits, Lucky, LuckyDamage, Misses, Max, Kills; /// <summary>The soundwaves a Dissonance has now.</summary>
        internal int Waves;
        /// <summary>They are dead right now.</summary>
        public bool Down;
        /// <summary>When they last fell, were last seen up and last landed a hit of their own (not what still ticks).</summary>
        public double FellAt = double.MinValue, UpAt = double.MinValue, StruckAt = double.MinValue;
        public long Taken, TakenHits, TakenMax, TakenCrits, Blocks, Shield, Deaths, Healed;
        public double First = double.NaN, Last, Active;
        public readonly Dictionary<int, Skill> Skills = new(), Wounds = new();
        public readonly List<(float T, int Skill)> Casts = new();
        /// <summary>Damage dealt in each second of the fight, for the graph.</summary>
        public readonly List<long> PerSecond = new();
        /// <summary>What they did to each kind of enemy.</summary>
        public readonly Dictionary<int, FoeShare> Against = new();
        /// <summary>Healing done and damage taken in each second.</summary>
        public readonly List<long> HealPer = new(), TakenPer = new();
        /// <summary>Seconds of the fight when this player got up again.</summary>
        public readonly List<double> Revived = new();
        /// <summary>The imagines seen: when they were last used, their tier (0 unknown), when they are ready again and their damage.</summary>
        public readonly Dictionary<int, Imagine> Imagines = new();
        /// <summary>The raid group (1 to 4, 0 unknown).</summary>
        public int Group;
        /// <summary>Why this player fell, each time: the last hits (and heals) before it.</summary>
        public readonly List<Fall> Falls = new();
        /// <summary>The last things that changed this player's life, newest last; only the last seconds are kept.</summary>
        internal readonly Queue<Blow> Recent = new();
        /// <summary>Each buff: seconds on, times it was put on, and stacks added up over time (divide by the seconds for the average).</summary>
        public readonly Dictionary<int, BuffTime> Buffs = new();
        /// <summary>Seconds this player's buffs were looked at (alive and in sight): what the share of each buff is measured against.</summary>
        public double Watched; int look;
        /// <summary>Of those, the seconds in which only changes were known, not everything that was on them (the app was opened with them already in sight).</summary>
        public double Blind;
        internal void Look(List<(int Id, int Stacks)> now, double dt)
        {
            Watched += dt; look++;
            foreach (var (id, stacks) in now)
            {
                if (!Buffs.TryGetValue(id, out var b)) { if (Buffs.Count >= 400) continue; Buffs[id] = b = new BuffTime(); }
                if (b.Look == look) { b.Stacks += stacks * dt; continue; } // the same buff twice (from two players): the time counts once
                if (b.Look != look - 1) b.Times++;
                b.Look = look; b.Seconds += dt; b.Stacks += Math.Max(1, stacks) * dt; b.Most = Math.Max(b.Most, stacks);
            }
        }
        internal Left LastLeft;
        internal void Struck(in Blow b) { Recent.Enqueue(b); while (Recent.Count > 24 || Recent.Count > 0 && b.At - Recent.Peek().At > 12) Recent.Dequeue(); }
        readonly Dictionary<int, double> lastOf = new();
        internal Skill Of(Dictionary<int, Skill> where, int id, bool buff) { if (!where.TryGetValue(id, out var s)) where[id] = s = new Skill { Id = id, Buff = buff }; return s; }
        /// <summary>A new use of a skill: its first hit after a short pause. Kept for the rotation.</summary>
        internal void Used(int skill, double t, double start)
        {
            if (IsRole(skill)) return; // told by the game when they are pressed: what they do later is not another use
            Note(skill, t, start);
        }
        internal void Note(int skill, double t, double start)
        {
            if (!lastOf.TryGetValue(skill, out double last) || t - last > 1.2) { if (Casts.Count < 2000) Casts.Add(((float)(t - start), skill)); }
            lastOf[skill] = t;
        }
    }

    /// <summary>One change in a player's life: when (second of the fight), the skill, who did it (monster id, 0 unknown), how much and the life before it (0..1, -1 unknown).</summary>
    public readonly record struct Blow(double At, int Skill, bool Buff, int By, long Amount, bool Heal, double Life);
    /// <summary>Whose the blow was: the area came out on their spot, or under the boss they held, the stack was on them, or the strike was aimed at them.</summary>
    public enum Whose { Area, UnderBoss, Stack, Aimed }
    public readonly record struct Left(string Name, Whose How);
    public sealed class Fall
    {
        public double At; public Blow[] Blows = Array.Empty<Blow>(); public Left By;
        /// <summary>What killed them is not among the blows: after the last one they were healed and still had life.</summary>
        public bool Unseen => Blows.Length > 0 && Blows[^1] is { Heal: true, Life: > .02 };
    }
    /// <summary>Killed at once by a mechanic: with most of their life left, a moment after surviving a hit just like the last one, and all they took would not kill anybody.
    /// Of 1609 saved deaths very few are: two big hits at the same moment look the same if only the last one is looked at.</summary>
    public static bool AtOnce(Fall x)
    {
        if (x.Blows.Length == 0 || x.Blows[^1] is not { Heal: false, Life: > .5 } last || x.Blows.Where(b => !b.Heal).Sum(b => b.Amount) > 150_000) return false;
        long close = x.Blows.Where(b => !b.Heal && last.At - b.At < .6).Sum(b => b.Amount);
        return x.Blows.Any(b => !b.Heal && last.At - b.At >= .6 && b.Amount >= close * .8 && b.Life >= 0 && b.Life <= last.Life + .02);
    }
    /// <summary>In <see cref="Blow.By"/>: the player did it to themselves (an effect of theirs that costs life).</summary>
    public const int Self = -1;
    public sealed class BuffTime { public double Seconds, Stacks; public int Times, Most; internal int Look = -9; }
    public sealed class Imagine { public int Id, Tier = -1; public double Used = double.MinValue, LastHit = double.MinValue, Ready; public long Damage; public bool Exact; }

    /// <summary>A debuff on the boss: when it was on, who kept it there (and how much), how long it lasts and its most stacks.</summary>
    public sealed class BossMark { public int Id, Most = 1; public double Total; public readonly List<(float From, float To)> On = new(); public readonly Dictionary<(string Name, int Class), int> By = new(); }
    public sealed class FoeSkill { public int Id, By; public bool Buff; public long Hits, Damage; public readonly List<float> Times = new(); internal double Last = double.NegativeInfinity; }
    /// <summary>Attempts on a boss in one visit: how many, how many failed and how many ended with it dead.</summary>
    public sealed class Try { public int Pulls, Wipes, Kills; public double BestLife = 1; public DateTime Last; }
    /// <summary>Attempts by place and boss.</summary>
    public readonly Dictionary<string, Try> Tries = new();
    public Try TryOf(int scene, string boss, DateTime now, bool make)
    {
        string key = scene + "|" + boss;
        if (Tries.TryGetValue(key, out var t) && (now - t.Last).TotalHours < 3) return t;
        if (!make) return null;
        return Tries[key] = new Try { Last = now };
    }
    /// <summary>Counts one attempt that ended (also used with the saved ones, when the app opens in the middle of a raid).</summary>
    public void CountTry(int scene, string boss, bool killed, double life, DateTime when)
    {
        if (boss == "") return;
        var t = TryOf(scene, boss, when, true); t.Pulls++; if (killed) t.Kills++; else t.Wipes++;
        if (life >= 0) t.BestLife = Math.Min(t.BestLife, life); if (when > t.Last) t.Last = when;
    }
    public sealed class Fight
    {
        public double Start, Last; public DateTime When = DateTime.Now; public int? Scene; public int Master;
        public readonly double[] From = { double.NaN, double.NaN, double.NaN }, To = new double[3];
        public readonly Dictionary<long, Fighter> People = new();
        public readonly Dictionary<long, (int Id, int Kind, long Damage)> Targets = new();
        /// <summary>Each kind of enemy: what it is and the damage on it.</summary>
        public readonly Dictionary<int, FoeTime> FoeTimes = new();
        /// <summary>The team was a raid (more than one group).</summary>
        public bool Raid;
        /// <summary>The boss's life (0..1) each <see cref="Step"/> seconds, -1 where it was not seen; and the skills monsters hit players with: whose, how many hits, and when each use began.</summary>
        public readonly List<float> BossCurve = new();
        public readonly Dictionary<int, FoeSkill> Foes = new();
        /// <summary>Who the boss was on and since when; its casts (when, how long, which); its break bar (0..1, 0 broken, -1 it has none) each <see cref="Step"/> seconds.</summary>
        public readonly List<(float T, string Name, int Class)> Aims = new();
        public readonly List<(float T, float Long, int Skill)> BossCasts = new();
        public readonly List<float> BreakCurve = new();
        /// <summary>What your group put on the boss, only when it is chosen (see <see cref="World.MarkBoss"/>).</summary>
        public readonly Dictionary<int, BossMark> Marks = new();
        /// <summary>For a dummy test cut out of a fight: the fight it comes from, the second it starts at and whose it is.</summary>
        public Fight Whole; public double WholeFrom; public Fighter WholeOf;
        /// <summary>What happened and when, for the report (see <see cref="Trouble"/>); the boss's life at the first hit on it, and its full life; whether the numbers got stuck on screen; why the fight was closed.</summary>
        public readonly List<(double T, string What)> Notes = new(); public double FirstLife = -1; public long BossMax; public ScreenCheck.Stuck Stuck; public double StuckAt = double.NaN; /* how busy the PC was, what failed inside the app, and the data lost in each ten seconds */ public readonly PcLoad Load = new(); public readonly List<string> Errors = new(); public readonly Dictionary<int, (long Read, long Missed)> LostIn = new(); public string Closed = ""; public double HalfAt = double.NegativeInfinity;
        public long BossUuid; public bool Ended; public double EndsAt = double.MaxValue; public string Saved;
        /// <summary>Seconds of pauses (more than <see cref="Pause"/> without anyone's damage, like a boss phase): they do not count, so the DPS does not fall in them.</summary>
        public double Idle; readonly double[] idleBefore = new double[3];
        /// <summary>The first hit on bosses (or elites): the pauses before it are not theirs.</summary>
        public void Began(int which, double t) { From[which] = t; idleBefore[which] = Idle; }
        /// <summary>Bosses that died in this fight; the boss's life when the fight ended (0..1, -1 unknown); seconds per point of each player's <see cref="Fighter.PerSecond"/> (2 in saved fights).</summary>
        /// <summary>The boss's life and the damage counted on it, every ten seconds: how much damage the game shows for each point of life changes from one raid to another.</summary>
        public readonly List<(double T, double Life, long Damage)> LifeMarks = new();
        public readonly HashSet<long> Fallen = new(); public double BossLife = -1; public int Step = 1;
        public bool BossKilled => BossUuid != 0 && Fallen.Contains(BossUuid);
        /// <summary>Your last hit in this fight (NaN: none yet).</summary>
        public double LastMine = double.NaN;
        /// <summary>When the game said you left combat (no one hit after it: the fight is over 1.5 s after the last hit).</summary>
        public double OutAt = double.NegativeInfinity;
        /// <summary>At least half of those who were fighting are down (until someone hits again); when the boss fell.</summary>
        public bool Wiped; public double FellAt = double.NegativeInfinity;
        public double Seconds(int which, double now)
        {
            double a = which == All ? Start : From[which]; if (double.IsNaN(a)) return 1;
            // Also live, up to the last hit: once the last enemy is down the time and the DPS stay as they will end, instead of the DPS falling until the fight closes and then jumping back.
            double b = which == All ? Last : To[which];
            return Math.Max(1, b - a - (which == All || b >= Last ? Idle - (which == All ? 0 : idleBefore[which]) : 0));
        }
        /// <summary>What came from the game during the fight and what was lost on the way to the app (bytes), when it began (seconds of the fight) and how many times.</summary>
        public long BytesRead, BytesMissed; public double MissedFrom; public int Gaps; public double? SavedMissing;
        /// <summary>The share of the data that is missing (0..1).</summary>
        public double Missing => SavedMissing ?? (BytesMissed == 0 ? 0 : (double)BytesMissed / (BytesRead + BytesMissed));
        /// <summary>So much is missing that the numbers are clearly too low.</summary>
        public bool Incomplete => Missing >= .03 && (SavedMissing != null || BytesMissed >= 20000);
        public long Total(int which) { long s = 0; foreach (var f in People.Values) s += f.Damage[which]; return s; }
    }

    // How long without damage dealt by players before a fight is over.
    /// <summary>Seconds without damage that end a fight (set from the meter's settings).</summary>
    public static double Pause = 8;
    /// <summary>What keeps you in combat: 0 the game says so (and anyone's damage), 1 your own hits, 2 anyone's hits in the group.</summary>
    public static int CombatBy;
    /// <summary>A player's life and full life, and which monster an entity is; set by the world.</summary>
    public Func<long, (long Hp, long Max)> LifeOf; public Func<long, int> MonsterOf; public Func<long, int, Left> LeftBy;
    /// <summary>Whether a player is you; set by the world.</summary>
    public Func<long, bool> IsMe;
    /// <summary>Seconds without damage after which the buffs are no longer counted.</summary>
    public const double Freeze = 3;
    /// <summary>While the fight's boss is still there and alive (a phase change, the boss away or untouchable), the fight waits this long instead of <see cref="Pause"/>.</summary>
    public const double BossPause = 120;
    /// <summary>Whether a monster is still around and alive; set by the world.</summary>
    public Func<long, bool> StillThere;
    /// <summary>Whether you are in combat, as the game says (it stays on through a boss phase); set by the world.</summary>
    public Func<bool> InCombat;
    /// <summary>The game says you are out of combat: the fight ends now instead of after the pause, unless others are still hitting.</summary>
    public void LeftCombat(double t) { if (Now == null || Now.Ended) return; Now.OutAt = t; Trouble.Note(Now, t, T("El juego dice que saliste de combate", "The game says you left combat")); }
    /// <summary>A fight does not end in the middle of a dummy test, however long the pause: its detail would be cut in two.</summary>
    bool Over(double t)
    {
        asked = t;
        if (Dummy.Running && !Dummy.Fresh) return false;
        if (t > Now.EndsAt) return Because(T("el jefe cayó", "the boss fell"));
        if (Opening(Now)) return t - Now.Last > OpeningPause && Because(T($"{OpeningPause:0} s sin daño, esperando al jefe", $"{OpeningPause:0} s without damage, waiting for the boss"));
        if (OnTheWay(Now)) return t - Now.Last > WayPause && Because(T($"{WayPause / 60:0} min sin daño", $"{WayPause / 60:0} min without damage"));
        // Between two phases a boss can be gone or back at full life, and the game can say you left combat: with most of the group standing, it is not over yet. Only for bosses the table does not know: with the others the attempts are told apart well already.
        bool phase = Unnamed(Now) && !Now.Wiped && (!Now.BossKilled || Now.EndsAt < double.MaxValue);
        if (!phase && CombatBy == 0 && Now.OutAt >= Now.Last - .05 && t - Now.Last > 1.5) return Because(T("el juego dijo que saliste de combate", "the game said you left combat"));
        double wait = Now.BossUuid != 0 && StillThere?.Invoke(Now.BossUuid) == true ? BossPause : phase ? PhasePause : Pause;
        return t - (CombatBy == 1 && !double.IsNaN(Now.LastMine) ? Now.LastMine : Now.Last) > Math.Max(wait, Pause) && Because(T($"{Math.Max(wait, Pause):0} s sin daño", $"{Math.Max(wait, Pause):0} s without damage"));
    }
    /// <summary>In a dungeon, everything from one boss to the next is a single fight: set from the meter's settings.</summary>
    public static bool OneWay = true;
    /// <summary>On the way to a boss of a dungeon. The game says you left combat after each group of monsters, but it is still the same fight, until the boss, another place, or half the group down.</summary>
    bool OnTheWay(Fight f) => OneWay && f.BossUuid == 0 && !f.Wiped && f.Scene is int s && Scenes.TryGetValue(s, out var place) && place.Dungeon && !World.IsRaid(s) && !EventScenes.ContainsKey(s) && !Opening(f);
    /// <summary>How long it waits for the next group; walks longer than <see cref="Walk"/> do not count in the DPS; and a boss hit this soon after its helpers is the same fight as them.</summary>
    const double WayPause = 600, Walk = 3, WithHelpers = 10;
    bool Because(string why) { Now.Closed = why; return true; }
    bool BySilence(Fight f) => f.Last > 0 && asked - f.Last >= BossPause && f.Closed != "";
    Trouble.Before before; double asked;
    /// <summary>Midnight Sun starts with three adds, and the boss comes some 15 s after the last one falls: the game says you left combat, but it is all one fight. The wait does not count in the DPS.</summary>
    static bool Opening(Fight f) => f.BossUuid == 0 && !f.Wiped && f.Targets.Values.Any(x => x.Id == 103508);
    const double OpeningPause = 45;
    bool Unnamed(Fight f) => f.BossUuid != 0 && unnamed.Contains(f.Targets[f.BossUuid].Id);
    /// <summary>How long a boss that is gone, or back at full life, is waited for, if the group did not die.</summary>
    public const double PhasePause = 60;
    /// <summary>After a pause, whether a hit is still of the same fight: on its boss (or the same one appeared again), or with the boss still there. Anything else is another fight.</summary>
    bool SameFight(Fight f, long target, int id) => !Unnamed(f) || target == f.BossUuid || id != 0 && f.Targets[f.BossUuid].Id == id || !f.Fallen.Contains(f.BossUuid) && LifeOf?.Invoke(f.BossUuid).Hp > 0;
    /// <summary>The boss of this fight that is still alive, the most hit one (0: none).</summary>
    long OtherBoss(Fight f) { long best = 0, most = -1; foreach (var (u, x) in f.Targets) if (x.Kind == 2 && x.Damage > most && !f.Fallen.Contains(u) && StillThere?.Invoke(u) == true) { best = u; most = x.Damage; } return best; }
    public Fight Now;
    /// <summary>Each player's imagines across fights (their cooldown does not care about fights), in the order first seen.</summary>
    public readonly Dictionary<long, Dictionary<int, Imagine>> Seen = new();
    // The two each player has on, from the last skill list the game sent: it comes again when they change them.
    readonly Dictionary<long, (object List, int[] Ids)> wearing = new();
    public void Wears(long u, (int Skill, int Level, int Tier)[] skills)
    {
        if (wearing.TryGetValue(u, out var w) && ReferenceEquals(w.List, skills)) return;
        var ids = skills.Select(k => ImagineOf.GetValueOrDefault(k.Skill)).Where(i => i > 0).Distinct().ToArray(); if (ids.Length > 0) { wearing[u] = (skills, ids); Version++; }
    }
    /// <summary>The imagines a player has on now, in the order first seen: the ones they took off are left out, though their cooldown is kept in case they come back.</summary>
    public List<Imagine> Worn(long u)
    {
        if (!Seen.TryGetValue(u, out var all)) return new();
        return wearing.TryGetValue(u, out var w) ? all.Values.Where(i => w.Ids.Contains(i.Id)).ToList() : all.Values.ToList();
    }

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
    /// <summary>The Master level of the dungeon you are in (0: it is not Master, or it is not known).</summary>
    public int Master;
    public readonly Dictionary<int, (string Name, string Icon, double Cd)> Imagines = new();
    /// <summary>Gear pieces: slot (200 weapon .. 210 charm), level (GS), quality (1 white .. 6 red) and name.</summary>
    public readonly Dictionary<int, (int Slot, int Gs, int Quality, string Name, string Basic, string Advanced)> Gear = new();
    /// <summary>Weapons and raid pieces give other advanced stats to each spec: piece → what each one gets ("101=Crit…|102=Haste…").</summary>
    readonly Dictionary<int, string> gearBySpec = new();
    /// <summary>The advanced stats of a piece for a spec. Empty when they depend on the spec and it is not known: saying those of another would be wrong.</summary>
    public string AdvancedOf(int piece, int spec)
    {
        if (!gearBySpec.TryGetValue(piece, out var all)) return Gear.TryGetValue(piece, out var g) ? g.Advanced : "";
        if (spec != 0) foreach (var part in all.Split('|')) { int eq = part.IndexOf('='); if (eq > 0 && part[..eq].Split(',').Contains(spec.ToString())) return Same(part[(eq + 1)..]); }
        return "";
    }
    /// <summary>The ranges of each gear attribute id (plain and by school) and the names of sigils and emblem factors, for your own exact build.</summary>
    public readonly Dictionary<int, string> Libs = new(), SchoolLibs = new(), ItemNames = new();
    // Many pieces share the same stats: one copy of each text.
    readonly Dictionary<string, string> texts = new();
    string Same(string s) { if (s == "") return ""; if (texts.TryGetValue(s, out var x)) return x; texts[s] = s; return s; }

    /// <summary>A player seen nearby: who, their gear and imagines, as the game sends them. Kept across fights and zones.</summary>
    public sealed class Known { public int WeaponLook; public long Uuid; public string Name = ""; public int Class; public long Power, Season, Level, SeasonLevel; public (int Slot, int Id)[] Gear = Array.Empty<(int, int)>(); public (int Id, int Tier)[] Imagines = Array.Empty<(int, int)>(); public DateTime Seen; }
    public readonly Dictionary<long, Known> Persons = new();
    public const int MostPersons = 400;
    /// <summary>The talents of each player the game sent them for (see <see cref="LalaOverlay.Talents"/>).</summary>
    public readonly Dictionary<long, LalaOverlay.Talents.Seen> Talents = new();
    public void KnowTalents(long u, LalaOverlay.Talents.Seen s)
    {
        if (!Talents.ContainsKey(u) && Talents.Count >= MostPersons) Talents.Remove(Talents.MinBy(x => x.Value.When).Key);
        Talents[u] = s;
    }

    public void Weapon(long u, int look) { if (look != 0 && Persons.TryGetValue(u, out var p)) p.WeaponLook = look; }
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
        using var s = Pack.Open("Medidor.dat");
        if (s == null) return;
        using var r = new StreamReader(s);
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
                case "Y": gearBySpec[id] = Same(p[2]); break;
                case "G": if (p.Length > 5 && int.TryParse(p[2], out int gp) && int.TryParse(p[3], out int gs) && int.TryParse(p[4], out int gq)) Gear[id] = (gp, gs, gq, p[5], Same(p.Length > 6 ? p[6] : ""), Same(p.Length > 7 ? p[7] : "")); break;
            }
        }
        foreach (var (id, name, icon, cd) in Newer) { SkillNames[id] = (name, icon); if (cd >= 0) Imagines[id] = (name, icon, cd); }
        foreach (var (name, icon, ids) in Imprints) for (int l = 0; l < ids.Length; l++) { string full = ids.Length == 3 ? $"{name} Lv.{l + 1} (Imprint)" : $"{name} (Imprint)"; SkillNames[ids[l]] = (full, $"imprint/{icon + l:00}.png"); BuffNames[ids[l]] = full; }
        SkillNames.TryAdd(270101, ("Rimuru - Magisteel Swordsmanship - Stage 1", Sword + "atk.png")); SkillNames.TryAdd(2031112, ("Lucky Strike (Rimuru)", Slime + "1.png"));
        // The hits of an imagine come with skills of their own ("Stunt! Blaze Purge (Active)"): they go by name to the imagine.
        // The "(Passive)" ones add damage but are not a use.
        var byName = new Dictionary<string, int>();
        foreach (var (iid, im) in Imagines) byName.TryAdd(im.Name, iid);
        // The blow Tonatiuh adds to a Divine Sickle: the tables leave it without a name.
        if (!SkillNames.ContainsKey(Moon.Wrath)) SkillNames[Moon.Wrath] = ("Light·Tonatiuh's Wrath", Imagines.TryGetValue(3988, out var dragon) ? dragon.Icon : ""); BuffNames.TryAdd(Moon.Wrath, SkillNames[Moon.Wrath].Name);
        foreach (var (sid, sk) in SkillNames)
        {
            if (sk.Name == null) continue;
            int cut = sk.Name.IndexOf(" (", StringComparison.Ordinal);
            string root = cut > 0 ? sk.Name[..cut] : sk.Name;
            if (byName.TryGetValue(root, out int iid)) ImagineOf[sid] = sk.Name.Contains("(Passive)") ? -iid : iid;
        }
        foreach (var iid in Imagines.Keys) ImagineOf[iid] = iid;
        ImagineOf[3895] = -3894; // the button that is left after Dragon Unleashed: not another use
        for (int sc = 9401; sc <= 9410; sc++) Scenes.TryAdd(sc, (EventScenes.GetValueOrDefault(sc, "Subjugation"), "", true));
    }

    // What came with the Slime crossover (24 December 2026) and the public tables do not have yet, read from the game's own files. The last number: an imagine, with its cooldown (0: no clear one, as with the other transformations).
    const string Slime = "resonance_skill/skill_aoyi_skill_icon_10", Sword = "skills/ip008x01_skill_";
    static readonly (int Id, string Name, string Icon, double Cd)[] Newer =
    {
        (3896, "Arcane! Rimuru's Form", Slime + "1.png", 0), (3893, "Arcane! Rimuru's Form", Slime + "1.png", -1), (3897, "Exit Rimuru Transformation", Slime + "1.png", -1),
        (3894, "Arcane! Dragon Unleashed", Slime + "2.png", 120), (3895, "Arcane! Dragon Unleashed", Slime + "2.png", -1),
        (2701, "Rimuru - Magisteel Swordsmanship - Stage 1", Sword + "atk.png", -1), (2702, "Rimuru - Magisteel Swordsmanship - Stage 2", Sword + "atk.png", -1), (2703, "Rimuru - Magisteel Swordsmanship - Stage 3", Sword + "atk.png", -1),
        (2704, "Rimuru - Blackflame Rush", Sword + "skill01.png", -1), (2705, "Rimuru - Body Double", Sword + "skill02.png", -1), (2706, "Rimuru - Megiddo", Sword + "ult.png", -1), (2707, "Rimuru - Solarshine Torrent", Sword + "exskill01.png", -1),
        (2708, "Body Double - Blackflame Rush", Sword + "skill01.png", -1), (2709, "Body Double - Solarshine Torrent", Sword + "exskill01.png", -1),
        (2710, "Body Double - Magisteel Swordsmanship - Stage 1", Sword + "atk.png", -1), (2711, "Body Double - Magisteel Swordsmanship - Stage 2", Sword + "atk.png", -1), (2712, "Body Double - Magisteel Swordsmanship - Stage 3", Sword + "atk.png", -1)
    };
    /// <summary>The Skill Imprints: things used from the backpack that let you do what a monster does. The public tables have no name for them; these are the game's: the name, the picture of its first level, and its numbers (one for each level, or one that does not say which).</summary>
    static readonly (string Name, int Icon, int[] Ids)[] Imprints =
    {
        ("Unyielding Wall", 1, new[] { 852700, 852701, 852702 }), ("Resolute Will", 4, new[] { 852777, 852778, 852779 }), ("Overlord's Roar", 7, new[] { 852703, 852704, 852705 }),
        ("Overlord's Roar", 7, new[] { 852706 }), ("Vitality Ward", 10, new[] { 852707, 852708, 852709 }), ("Vitality Ward", 10, new[] { 852764 }),
        ("Hyper Regeneration", 13, new[] { 852710, 852711, 852712 }), ("Infinite Stamina", 16, new[] { 852767, 852768, 852769 }), ("Infinite Stamina", 16, new[] { 852770, 852771, 852772 }),
        ("Tactical Retreat", 19, new[] { 852713, 852714, 852715 }), ("Tactical Retreat", 19, new[] { 852780, 852781, 852782 }), ("Magic Shield", 22, new[] { 852716, 852717, 852718 }),
        ("Healing Field", 25, new[] { 852719, 852720, 852721 }), ("Absolute Defensive Barrier", 28, new[] { 852722, 852723, 852724 }), ("Absolute Defensive Barrier", 28, new[] { 852725 }),
        ("Potential Unleashed", 31, new[] { 852727, 852728, 852729 }), ("Potential Release", 31, new[] { 852730, 852731, 852732 }), ("Super Purification", 34, new[] { 852783, 852784, 852785 }),
        ("Phantasm Haste", 37, new[] { 852733, 852734, 852735 }), ("Toxic Diffusion", 40, new[] { 852736, 852737, 852738 }), ("Toxic Diffusion", 40, new[] { 852739 }),
        ("Lightning Burst", 43, new[] { 852740, 852741, 852742 }), ("Lightning Burst", 43, new[] { 852743 }), ("Life Burn Arcana", 46, new[] { 852744, 852745, 852746 }),
        ("Retaliation", 49, new[] { 852747, 852786, 852787 }), ("Flame of Life", 52, new[] { 852748, 852788, 852789 }), ("Sandstone Impact", 55, new[] { 852749, 852790, 852791 }),
        ("Rapid Lightning Volley", 58, new[] { 852773, 852774, 852775 }), ("Frost Barrage", 61, new[] { 852751, 852752, 852753 }), ("Cabbage Assembly II", 64, new[] { 852755, 852792, 852793 }),
        ("Cabbage Assembly II", 64, new[] { 852756 }), ("Rapid Lightning Volley", 58, new[] { 852763 }), ("Rapid Lightning Volley", 58, new[] { 852750 }), ("Healing Field", 25, new[] { 852765 }), ("Frost Spear", 67, new[] { 852588, 852589, 852590 }), ("Frost Spear", 67, new[] { 852757 }),
        ("Frost Spear", 67, new[] { 852758 }), ("Cabbage Assembly I", 70, new[] { 852591, 852592, 852593 }), ("Cabbage Assembly I", 70, new[] { 852759 }),
        ("Rock Spike", 73, new[] { 852585, 852586, 852587 }), ("Focused Sweep", 76, new[] { 852761, 852796, 852797 })
    };
    // Some imprints hit with the same number at every level. The level comes in the effect they leave: in its number, or beside it when that is shared too.
    static readonly Dictionary<int, (string Name, int Level)> imprintOf = Imprints.SelectMany(x => x.Ids.Select((id, l) => (id, x.Name, Level: x.Ids.Length == 3 ? l + 1 : 0))).ToDictionary(x => x.id, x => (x.Name, x.Level));
    static readonly Dictionary<string, int[]> imprintLevels = Imprints.Where(x => x.Ids.Length == 3).GroupBy(x => x.Name).ToDictionary(g => g.Key, g => g.First().Ids);
    readonly Dictionary<(long Who, string Name), int> imprintUsed = new();
    /// <summary>An effect of an imprint appeared, put by <paramref name="who"/>.</summary>
    public void SawImprint(long who, int buff, int level) { if (imprintOf.TryGetValue(buff, out var x) && (x.Level > 0 ? x.Level : level) is >= 1 and <= 3 and var l) imprintUsed[(who, x.Name)] = l; }
    /// <summary>The number of an imprint's hit at the level its user has; the same number if it is not one, or the level is not known.</summary>
    public int ImprintHit(long who, int skill) => imprintOf.TryGetValue(skill, out var x) && x.Level == 0 && imprintUsed.TryGetValue((who, x.Name), out int l) && imprintLevels.TryGetValue(x.Name, out var ids) ? ids[l - 1] : skill;
    /// <summary>A class people play. The others the game gives are of a transformation (14 Lucy, 15 Natsu, 16 Rimuru): whoever is in one is still of their own class.</summary>
    public static bool IsClass(int id) => id is 1 or 2 or 3 or 4 or 5 or 9 or 11 or 12 or 13;
    /// <summary>The class of a player by the skills they carry: the one most of them are of (a few are shared or left from another class). 0: not clear.</summary>
    public static int ClassOfSkills((int Skill, int Level, int Tier)[] skills)
    {
        var top = (skills ?? Array.Empty<(int, int, int)>()).Select(k => ClassOfSkill(k.Item1)).Where(c => c > 0).GroupBy(c => c).Select(g => (Class: g.Key, Count: g.Count())).OrderByDescending(x => x.Count).Take(2).ToArray();
        return top.Length == 0 || top[0].Count < 5 || top.Length > 1 && top[1].Count == top[0].Count ? 0 : top[0].Class;
    }

    /// <summary>The class a basic or expertise skill belongs to, by its number (0: not one of those).</summary>
    public static int ClassOfSkill(int id) => id is < 1200 or > 2499 ? 0 : (id / 100) switch { 17 => 1, 12 => 2, 16 => 3, 14 => 4, 15 => 5, 19 => 9, 22 => 11, 24 => 12, 23 => 13, _ => 0 };
    public string SkillName(int id, bool buff) => buff ? BuffNames.GetValueOrDefault(id) ?? SkillNames.GetValueOrDefault(id).Name ?? EventSkill(id) ?? $"#{id}" : SkillNames.GetValueOrDefault(id).Name ?? BuffNames.GetValueOrDefault(id) ?? EventSkill(id) ?? $"#{id}";
    /// <summary>Skill → the imagine it belongs to (negative: a passive of the imagine, damage only).</summary>
    public readonly Dictionary<int, int> ImagineOf = new();
    public string SkillIcon(int id) => SkillNames.GetValueOrDefault(id).Icon is { Length: > 0 } icon ? icon : Dissonance.Icon(id);
    public int KindOf(int monster) => Monsters.TryGetValue(monster, out var m) ? m.Kind : 0;
    public string MonsterName(int monster) => Monsters.TryGetValue(monster, out var m) ? m.Name : EventBosses.TryGetValue(bySkill.GetValueOrDefault(monster, monster), out var own) ? own : unnamed.Contains(monster) ? Language.T("Jefe", "Boss") : "";
    /// <summary>The bosses of the Subjugation event, which the tables do not have yet, with the names the game shows. They pause between phases, so they are treated as the ones the table does not know.</summary>
    static readonly Dictionary<int, string> EventBosses = new() { [940111] = "Ultimate Cabbage Blaster", [940113] = "Muku Commander", [940118] = "Icefire Goblin Mage" };
    /// <summary>The bosses of the event by their skills (all but the last two figures): with another difficulty they can be another monster, and without its sheet that is all there is to know it by.</summary>
    static readonly Dictionary<int, int> SkillBosses = new() { [9401] = 940101, [9402] = 940105, [9403] = 940108, [9407] = 940118, [9408] = 940119 };
    readonly Dictionary<int, int> bySkill = new();
    /// <summary>What the skills of the event bosses do. The tables have no name for them: this is what they did in recorded fights (whom they hit, how hard and how long after the cast began).</summary>
    static string EventSkill(int id) => id switch
    {
        940104 or 940152 or 940304 or 940354 => Language.T("Golpe fuerte al tanque", "Heavy hit on the tank"), // one player, up to 1.85M, 3 s in
        940305 => Language.T("Cambio de fase: daño a todos", "Phase change: hits everyone"),
        940107 => Language.T("Empieza daño constante", "Steady damage begins"), // from then on, everybody every 5 s
        852501 or 852509 or 852515 => Language.T("Daño constante", "Steady damage"),
        940204 => Language.T("Golpe fuerte, luego daño constante", "Heavy hit, then steady damage"),
        940102 or 940202 or 940702 or 940804 => Language.T("Ataque esquivable", "Attack to dodge"), // hits hard, almost nobody
        940704 => Language.T("Daño a todos", "Hits everyone"),
        940707 or 940806 => Language.T("Fase especial", "Special phase"), // 26 to 29 s
        _ => null,
    };
    /// <summary>A boss the tables do not have.</summary>
    public bool IsEventBoss(int monster, long life) => !Monsters.ContainsKey(monster) && !NotBosses.Contains(monster) && (EventBosses.ContainsKey(monster) || life >= BossLifeFrom);
    /// <summary>Which boss of the event casts this skill (0: none of them).</summary>
    public int BossBySkill(int monster, int skill)
    {
        int who = SkillBosses.GetValueOrDefault(skill / 100); if (who == 0 || monster == who) return who;
        if (monster != 0 && !Monsters.ContainsKey(monster) && !EventBosses.ContainsKey(monster)) bySkill[monster] = who;
        return who;
    }
    /// <summary>The places of that event.</summary>
    static readonly Dictionary<int, string> EventScenes = new() { [9406] = "Subjugation: Ultimate Cabbage Blaster", [9407] = "Subjugation: Muku Commander", [9408] = "Subjugation: Icefire Goblin Mage" };
    /// <summary>Monsters the table does not have (a new event) with the life of a boss: they count as one, without its name.</summary>
    readonly HashSet<int> unnamed = new(); readonly HashSet<long> big = new(); const long BossLifeFrom = 100_000_000;
    /// <summary>The big ones on the way to Boyce (Mirror Judgment). The table has no name for them and they have the life of a boss, but they come in groups before it: strong enemies, not the boss.</summary>
    static readonly HashSet<int> NotBosses = new() { 34016, 34017, 34018, 34019 };
    int KindOf(int monster, long uuid)
    {
        if (Monsters.TryGetValue(monster, out var m)) return m.Kind;
        if (NotBosses.Contains(monster)) return 1;
        if (Now is { Ended: false, BossUuid: not 0 } && !Unnamed(Now)) return 0; // with a boss it knows, the others are its helpers
        if (EventBosses.ContainsKey(monster) || big.Contains(uuid) || LifeOf?.Invoke(uuid) is { } l && Math.Max(l.Hp, l.Max) >= BossLifeFrom) { unnamed.Add(monster); big.Add(uuid); return 2; } // once a boss, always one, however little life it has left
        return 0;
    }

    /// <summary>The fight that is going on, or a new one.</summary>
    Fight Current(double t, int? scene, long target, int id)
    {
        if (Now is { Ended: false } way && OnTheWay(way) && !Dummy.Running && t - way.Start > WithHelpers && KindOf(id, target) == 2) { Because(T("llegaste al jefe", "you got to the boss")); End(); }
        if (Now != null && !Now.Ended && (Over(t) || t - Now.Last > (Now.BossKilled ? 1.5 : Pause) && !(Dummy.Running && !Dummy.Fresh) && !SameFight(Now, target, id) || scene != null && Now.Scene != null && scene != Now.Scene)) { if (Now.Closed == "") Because(scene != null && Now.Scene != null && scene != Now.Scene ? T("cambiaste de lugar", "you changed place") : T("empezaste con otro enemigo", "you started on another enemy")); End(); } // another place: another fight
        if (Now == null || Now.Ended) { Now = new Fight { Start = t, Last = t, Scene = scene, Master = Master }; Trouble.Note(Now, t, T("Empieza la pelea: ", "The fight begins: ") + (id == 0 ? "?" : MonsterName(id))); }
        return Now;
    }
    /// <summary>Where you are became known after the fight began (the app was opened halfway through).</summary>
    public void PlaceKnown(int scene) { if (Now is { Ended: false, Scene: null }) Now.Scene = scene; }
    /// <summary>You are back in the same copy of the dungeon: whether the fight goes on (its boss was alive and the group standing).</summary>
    public bool Reentered(double t)
    {
        if (Now is not { Ended: false, BossKilled: false, Wiped: false } || Now.BossUuid == 0 && !OnTheWay(Now) || Dummy.Running) return false;
        Trouble.Note(Now, t, T("Vuelves a entrar al mismo lugar: la pelea sigue", "You are back in the same place: the fight goes on")); Version++; return true;
    }
    /// <summary>Closes the fight and keeps it in the list of past ones.</summary>
    public void End()
    {
        if (Now == null || Now.Ended) return;
        Now.Ended = true;
        if (Now.Total(All) > 0) { Ended?.Invoke(Now); double at = Math.Max(Math.Max(Clock, asked), Now.Last); Trouble.Note(Now, at, T("Lala cierra la pelea: ", "Lala closes the fight: ") + (Now.Closed == "" ? T("cambio de lugar o de prueba", "change of place or of test") : Now.Closed)); if (World.SaveFights) Trouble.Save(Now.When, Trouble.Report(this, Now, before)); Trouble.Post(this, Now, before); before = Trouble.Keep(Now, at); before.Quiet = BySilence(Now); if (Now.BossUuid != 0) CountTry(Now.Scene ?? 0, MonsterName(Now.Targets[Now.BossUuid].Id), Now.BossKilled, Now.BossLife, DateTime.Now); Past.Insert(0, Now); if (Past.Count > KeepPast) Past.RemoveRange(KeepPast, Past.Count - KeepPast); }
        // The hits of other players take memory: kept only for the last fights.
        if (Past.Count > RecentFights) foreach (var p in Past[RecentFights].People.Values) if (!p.Own && p.Log.Count + p.Charged.Count + p.Landed.Count + p.Pressed.Count > 0) { p.Log.Clear(); p.Log.TrimExcess(); p.Charged.Clear(); p.Charged.TrimExcess(); p.Landed.Clear(); p.Landed.TrimExcess(); p.Pressed.Clear(); p.Pressed.TrimExcess(); p.Signs.Clear(); p.Signs.TrimExcess(); }
        Version++;
    }
    Dummy.Test closed;
    /// <summary>The clock. A dummy test that has just ended also ends its fight (with several players, when the last one ends), so its detail is saved at once; what you hit after it is another fight.</summary>
    public void Tick(double t) { Clock = t; Dummy.Tick(t, Pause); if (!ReferenceEquals(Dummy.Ended, closed) && Dummy.Fresh) { closed = Dummy.Ended; End(); } if (Now != null && !Now.Ended && Over(t)) End(); }
    /// <summary>The last time the meter was looked at or ticked.</summary>
    public double Clock;
    /// <summary>Data that came from the game, and data known to be lost.</summary>
    public void Received(long read, long missed, double t)
    {
        if (Now is not { Ended: false } f) return;
        f.BytesRead += read; int ten = (int)(Math.Max(0, t - f.Start) / 10); var had = f.LostIn.GetValueOrDefault(ten); f.LostIn[ten] = (had.Read + read, had.Missed + Math.Max(0, missed)); if (missed <= 0) return;
        if (f.Gaps++ == 0) { f.MissedFrom = Math.Max(0, t - f.Start); Trouble.Note(f, t, T("Empiezan a faltar datos del juego", "Data of the game starts to be missing")); }
        f.BytesMissed += missed;
    }
    /// <summary>Training dummy tests (the damage of one player on dummies).</summary>
    public readonly Dummy Dummy = new();
    readonly Dictionary<int, bool> dummies = new();
    /// <summary>Whether a monster is a training dummy (by its name).</summary>
    public bool IsDummy(int monster) { if (!dummies.TryGetValue(monster, out bool d)) dummies[monster] = d = MonsterName(monster).Contains("Dummy", StringComparison.OrdinalIgnoreCase); return d; }
    public void Clear() { Now = null; Past.Clear(); Seen.Clear(); big.Clear(); Version++; }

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

    /// <summary>A player used a skill, seen before it hits.</summary>
    /// <summary>The role skills, the ones every class of a role can carry. Most of them neither hit nor heal, so they are known only by being pressed.</summary>
    public static bool IsRole(int skill) => skill is >= 3011 and <= 3014 or >= 3021 and <= 3028 or >= 3311 and <= 3314 or >= 3611 and <= 3614;
    /// <summary>Eight role skills are the skill of an imagine, and hit with its very ids: the role skill → that imagine.</summary>
    public static readonly Dictionary<int, int> RoleTwin = new() { [3021] = 3902, [3022] = 3901, [3023] = 3908, [3024] = 3943, [3025] = 3935, [3026] = 3945, [3027] = 3920, [3028] = 3951 };
    readonly List<(long Who, double At, int Skill)> rolesBefore = new();
    /// <summary>The role skills pressed before the first hit of a player (up to 5 s before the fight) are of that fight too.</summary>
    void TakeRoles(long who, Fighter p, Fight f)
    {
        if (rolesBefore.Count == 0) return;
        foreach (var x in rolesBefore) if (x.Who == who && x.At > f.Start - 5) p.Note(x.Skill, Math.Max(x.At, f.Start), f.Start);
        rolesBefore.RemoveAll(x => x.Who == who);
    }

    public void Press(long who, int skill, double t)
    {
        if (IsRole(skill))
        {
            if (Now is { Ended: false } && Now.People.TryGetValue(who, out var by)) { by.Note(skill, t, Now.Start); Version++; }
            else { rolesBefore.RemoveAll(x => t - x.At is > 30 or < 0); if (rolesBefore.Count < 200) rolesBefore.Add((who, t, skill)); }
        }
        Fighter user = null; if (Now is { Ended: false } && Now.People.TryGetValue(who, out user)) TakeOpening(who, user);
        if (LalaOverlay.Given.RuleOf(skill) is >= 0 and var rule)
        {
            int buff = LalaOverlay.Given.All[rule].Buff; bool came = cameAt.TryGetValue((who, buff), out double was) && t - was is >= 0 and < .12; // the buff can be told just before the skill
            if (user == null) { opening.RemoveAll(x => t - x.At is > 30 or < 0); if (opening.Count < 200) opening.Add((who, t, (byte)rule, came)); }
            else if (user.Given.Count < 3000) user.Given.Add(new((float)(t - Now.Start), (byte)rule, came));
        }
        if (Now == null || Now.Ended || !Now.People.TryGetValue(who, out var p) || !p.Own && !p.Tested && !Charges.Knows(p.Class) || p.Pressed.Count >= MostHitsOthers) return;
        TakeEarly(who, p, t); p.Pressed.Add(((float)(t - Now.Start), skill));
    }

    /// <summary>One of the buffs a skill gives was put on a player, or put on again: it is of the last use still waiting for it.</summary>
    public void Came(long who, int buff, double t)
    {
        if (cameAt.Count > 2000) cameAt.Clear(); cameAt[(who, buff)] = t;
        for (int i = opening.Count - 1; i >= 0; i--)
        {
            var x = opening[i]; var r = LalaOverlay.Given.All[x.Rule]; if (x.Who != who || r.Buff != buff || x.Came || t - x.At < 0 || t - x.At > r.After + LalaOverlay.Given.Late) continue;
            opening[i] = x with { Came = true }; return;
        }
        if (Now == null || Now.Ended || !Now.People.TryGetValue(who, out var p)) return; float at = (float)(t - Now.Start);
        for (int i = p.Given.Count - 1; i >= 0 && at - p.Given[i].At < 4; i--)
        {
            var u = p.Given[i]; var r = LalaOverlay.Given.All[u.Rule]; if (r.Buff != buff || u.Came || at - u.At > r.After + LalaOverlay.Given.Late) continue;
            p.Given[i] = u with { Came = true }; return;
        }
    }

    /// <summary>The uses of someone who had not hit yet: the skill that opens a fight goes a moment before the first blow.</summary>
    readonly List<(long Who, double At, byte Rule, bool Came)> opening = new(); readonly Dictionary<(long, int), double> cameAt = new();
    void TakeOpening(long who, Fighter p)
    {
        if (opening.Count == 0) return;
        foreach (var x in opening) if (x.Who == who && x.At > Now.Start - 2 && p.Given.Count < 3000) p.Given.Add(new((float)(x.At - Now.Start), x.Rule, x.Came));
        opening.RemoveAll(x => x.Who == who);
    }

    /// <summary>Sigils spent lately and the fight they were kept in (null: none, whoever spent them was not in one yet). The ones from before a fight still count for its first ultimate.</summary>
    readonly List<(long Who, double At, int Count, object In)> early = new();
    void TakeEarly(long who, Fighter p, double t)
    {
        for (int i = 0; i < early.Count; i++)
        {
            var x = early[i]; if (x.Who != who || x.In == (object)Now || x.At <= Now.Start - 21 || x.At > t) continue;
            p.Signs.Add(new((float)(x.At - Now.Start), Sigils.LastId, (short)x.Count)); early[i] = x with { In = Now };
        }
    }

    /// <summary>One of the buffs that tell whether a condition was met changed. The same stacks again are only a renewal; on an enemy, once each half a second is enough.</summary>
    public void Sign(long who, int buff, int stacks, double t)
    {
        bool sigils = buff is Conditions.Spent or Conditions.Whole && stacks > 0;
        if (Now == null || Now.Ended || !Now.People.TryGetValue(who, out var p) || p.Class is not (1 or 3 or 13) || p.Signs.Count >= MostHitsOthers) { if (sigils && (Now == null || Now.Ended || Now.People.GetValueOrDefault(who)?.Class != 1)) Lately(null); return; }
        void Lately(object fight) { early.RemoveAll(x => t - x.At > 21 || x.At > t); early.Add((who, t, buff == Conditions.Whole ? Sigils.Holds : stacks, fight)); }
        if (sigils) Lately(Now);
        float at = (float)(t - Now.Start);
        // What was spent before the first blow (the skill that opens the fight does it a moment before) counts for the ultimate too.
        TakeEarly(who, p, t);
        // The soundwaves change several times a second: only when they fill up, and how many there were when they were spent.
        if (buff == Dissonance.Waves)
        {
            if (p.Class != 13) return; int had = p.Waves; p.Waves = stacks;
            if (stacks >= Dissonance.Top && had < Dissonance.Top) p.Signs.Add(new(at, buff, (short)stacks)); else if (stacks == 0 && had > 0) p.Signs.Add(new(at, Dissonance.Spent, (short)Math.Min(had, 999)));
            return;
        }
        int i = p.Signs.FindLastIndex(s => s.Buff == buff);
        if (i >= 0 && buff == Conditions.Curse && at - p.Signs[i].At < .5f || i >= 0 && buff is Cuts.Surge or Conditions.Combo or Conditions.Charge or Conditions.Burst or Moon.Twice or Moon.Power or Moon.Wrath or Moon.Muku or Moon.StormUp or Moon.ChaosReady or Moon.Mark or Moon.Seeds or Moon.Thunder && p.Signs[i].Stacks == stacks || i >= 0 && (Formless.Renews(buff) || Dissonance.Counts(buff)) && p.Signs[i].Stacks == stacks) return;
        p.Signs.Add(new(at, buff, (short)Math.Clamp(stacks, 0, 999)));
    }

    /// <summary>One of a player's buffs changed its stacks: kept when it is a counter that makes a skill come out.</summary>
    public void Charge(long me, int buff, int was, int now, double t)
    {
        if (Now == null || Now.Ended || Charges.Read(buff, was, now) is not { } c || !Now.People.TryGetValue(me, out var p) || p.Charged.Count >= MostHits) return;
        p.Charged.Add(new((float)(t - Now.Start), c.Rule, c.Up));
    }

    /// <summary>A counter of a class changed: kept when it filled up, went away before or lost charges.</summary>
    public void Cycle(long who, int buff, int was, int now, bool gone, double t)
    {
        if (Now == null || Now.Ended || !Now.People.TryGetValue(who, out var p)) return;
        var before = p.CycleStep; p.CycleStep = (t, buff, was, now);
        if (buff == Cycles.All[0].Counter) { bool one = !gone && was > 0 && (now - was == 1 || was == now && now == Cycles.All[0].Cap); p.Luck((float)(t - Now.Start), was, now, one && before.Buff == buff && before.Now == was && before.Now > before.Was && t - before.At < .15); }
        if (Cycles.Read(buff, was, now, gone) is not { } c || p.Cycled.Count >= 3000) return;
        // What came at once fitted exactly and luck gave one more: nobody could have kept it.
        var r = Cycles.All[c.Rule]; if (c.Value == -1 && was == now && before.Buff == buff && before.Now == r.Cap && before.Was == r.Cap - r.Gain && t - before.At < .1) return;
        p.Cycled.Add(new((float)(t - Now.Start), c.Rule, c.Value));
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
            TakeRoles(h.Attacker, f, Now); f.Used(h.Skill, t, Now.Start); Put(f.HealPer, t - Now.Start, h.Value);
            if (h.TargetIsPlayer) { var hp = Person(Now, h.Target, who); hp.Healed += h.Value; if (h.Value > 0) hp.Struck(new(t - Now.Start, h.Skill, h.Buff, 0, h.Value, true, Life(h.Target))); }
            Version++; return;
        }
        if (fromPlayer && !h.TargetIsPlayer)
        {
            // The game says what a monster is only when it comes into view: if the app was opened next to the dummy, it is not known, and with a test waiting it can only be the dummy.
            long tested = IsMe?.Invoke(h.Attacker) == true && Dummy.Has(0) ? 0 : h.Attacker; bool testing = Dummy.Has(tested) && (IsDummy(h.TargetId) || h.TargetId == 0 && (h.Target & 0xFFFF) == 64);
            // Somebody else's hits may not have been kept until now: their test starts a fight of its own, so its detail is whole.
            if (testing && Dummy.Fresh && Now is { Ended: false } && (Dummy.Party.Count > 1 ? Now.People.Values.Any(p => p.Hits > 0) : tested != 0 && Now.People.TryGetValue(h.Attacker, out var before) && before.Hits > 0)) End();
            var fight = Current(t, scene, h.Target, h.TargetId); fight.Wiped = false; if (t - fight.Last > (OnTheWay(fight) ? Math.Min(Walk, Pause) : Pause)) { fight.Idle += t - fight.Last; Trouble.Note(fight, t, T($"Vuelve el daño tras {t - fight.Last:0} s sin golpes", $"Damage again after {t - fight.Last:0} s without hits")); } fight.Last = t;
            bool mine = IsMe?.Invoke(h.Attacker) == true, fell = false;
            if (mine) fight.LastMine = t;
            if (testing) Dummy.Hit(h.Skill, SkillName(h.Skill, h.Buff), h.Value, h.Crit, h.Lucky, t, h.LuckyOnly, tested);
            int kind = KindOf(h.TargetId, h.Target);
            var g = Person(fight, h.Attacker, who); if (testing && !mine) g.Tested = true;
            if (double.IsNaN(g.First)) g.First = t; else if (t - g.Last <= 3) g.Active += t - g.Last;
            g.Last = t; if (!h.Buff) g.StruckAt = t;
            var s = g.Of(g.Skills, h.Skill, h.Buff);
            for (int w = 0; w < 3; w++)
            {
                if (w == BossesAndElites && kind == 0 || w == Bosses && kind != 2) continue;
                g.Damage[w] += h.Value; s.Damage[w] += h.Value;
                if (w > 0) { if (double.IsNaN(fight.From[w])) fight.Began(w, t); fight.To[w] = t; }
            }
            if (h.Miss) g.Misses++;
            if (!h.LuckyOnly) { g.Hits++; s.Hits++; if (h.Crit) { g.Crits++; s.Crits++; } if (h.Lucky) { g.Lucky++; s.Lucky++; if (h.Crit) { g.Both++; s.Both++; } } }
            else { g.LuckyDamage += h.Value; s.Extra++; }
            if (mine) g.Own = true; bool kept = mine || g.Tested || Charges.Knows(g.Class) || g.Class == 0 && Charges.Knows(ClassOfSkill(h.Skill));
            if (kept && !h.LuckyOnly && !h.Buff && (Charges.Lands(h.Skill) || Cycles.Lands(h.Skill))) g.Land(h.Skill, h.Target, t - fight.Start);
            if (kept && g.Log.Count < (mine ? MostHits : MostHitsOthers)) g.Log.Add(new((float)(t - fight.Start), h.Skill, (uint)Math.Clamp(h.Value, 0, uint.MaxValue), (byte)((h.Crit ? 1 : 0) | (h.Lucky && !h.LuckyOnly ? 2 : 0) | (h.LuckyOnly ? 4 : 0) | (h.Buff ? 8 : 0))));
            s.Note(t - fight.Start, h.Value, h.Crit, h.Lucky || h.LuckyOnly);
            g.Max = Math.Max(g.Max, h.Value); s.Max = Math.Max(s.Max, h.Value);
            if (h.Killed) { g.Kills++; if (kind == 2) { fell = true; fight.Fallen.Add(h.Target); } if (kind > 0) Trouble.Note(fight, t, T("Cae ", "Falls: ") + MonsterName(h.TargetId)); }
            TakeRoles(h.Attacker, g, fight); g.Used(h.Skill, t, fight.Start);
            int sec = (int)(t - fight.Start); if (sec < 3600) { while (g.PerSecond.Count <= sec) g.PerSecond.Add(0); g.PerSecond[sec] += h.Value; }
            if (!fight.FoeTimes.TryGetValue(h.TargetId, out var ft)) fight.FoeTimes[h.TargetId] = ft = new FoeTime(); ft.Kind = Math.Max(ft.Kind, kind); ft.Damage += h.Value;
            if (!g.Against.TryGetValue(h.TargetId, out var on)) g.Against[h.TargetId] = on = new FoeShare(); on.Hit(t, sec, h.Skill, h.Buff, h.Value, h.Crit, h.Lucky, h.LuckyOnly);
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
            // It had fallen, but it is back for another phase (what still ticks on it right after does not count).
            if (kind == 2 && !h.Killed && fight.BossKilled && t - fight.FellAt > 1.5 && (h.Target == fight.BossUuid || h.TargetId != 0 && fight.Targets[fight.BossUuid].Id == h.TargetId)) { fight.Fallen.Remove(fight.BossUuid); fight.Fallen.Remove(h.Target); fight.BossUuid = h.Target; fight.EndsAt = double.MaxValue; }
            // Several without a name together: with one down, the next one that is hit alive is the boss now, and the wait for the first one to come back is over.
            if (kind == 2 && !h.Killed && fight.BossKilled && !fight.Fallen.Contains(h.Target) && unnamed.Contains(h.TargetId) && Unnamed(fight)) { fight.BossUuid = h.Target; fight.EndsAt = double.MaxValue; }
            if (kind == 2 && !fight.Fallen.Contains(h.Target) && (fight.BossUuid == 0 || fight.Targets[h.Target].Item3 > fight.Targets.GetValueOrDefault(fight.BossUuid).Item3)) fight.BossUuid = h.Target;
            if (h.Target == fight.BossUuid && fight.BossUuid != 0 && fight.LifeMarks.Count < 400 && (fight.LifeMarks.Count == 0 || t - fight.LifeMarks[^1].T >= 10) && Life(h.Target) is > 0 and var leftNow) fight.LifeMarks.Add((t, leftNow, fight.Targets[h.Target].Damage));
            if (fight.FirstLife < 0 && fight.BossUuid != 0) { double left = Life(fight.BossUuid); fight.FirstLife = Math.Max(0, left); fight.BossMax = LifeOf?.Invoke(fight.BossUuid).Max ?? 0; Trouble.Note(fight, t, T("Primer golpe al jefe: ", "First hit on the boss: ") + MonsterName(fight.Targets[fight.BossUuid].Id) + (left < 0 ? "" : $" ({left * 100:0.0} %)")); }
            // A boss fell: with another one still alive (two bosses together) the fight goes on with that one; if not, what comes after is another fight.
            if (fell) { long next = OtherBoss(fight); if (next != 0) { fight.BossUuid = next; fight.EndsAt = double.MaxValue; } else { if (fight.BossUuid == 0) fight.BossUuid = h.Target; fight.FellAt = t; fight.EndsAt = t + (unnamed.Contains(h.TargetId) ? PhasePause : 1.5); } } // one the table does not know may come back for another phase
            Version++; return;
        }
        if (fromPlayer && !h.Heal && h.TargetIsPlayer) // an effect of their own that costs life, once a second: without it they seem to die of nothing
        {
            if (Now == null || Now.Ended) return; long lost = h.HpLoss + h.ShieldLoss; if (lost <= 0 && !h.Killed) return;
            var f = Person(Now, h.Target, who); f.Taken += lost; f.TakenHits++; f.TakenMax = Math.Max(f.TakenMax, lost); f.Shield += h.ShieldLoss;
            var wound = f.Of(f.Wounds, h.Skill, h.Buff); wound.Taken += lost; wound.Hits++; wound.Max = Math.Max(wound.Max, lost); Put(f.TakenPer, t - Now.Start, lost);
            f.Struck(new(t - Now.Start, h.Skill, h.Buff, h.Attacker == h.Target ? Self : 0, lost, false, Life(h.Target))); f.LastLeft = default;
            if (h.Killed) Fell(h.Target, t); Version++; return;
        }
        if (!fromPlayer && !h.Heal && h.TargetIsPlayer)
        {
            if (Now == null || Now.Ended) return;
            var f = Person(Now, h.Target, who);
            long amount = h.HasLoss ? h.HpLoss + h.ShieldLoss : h.Value;
            f.Taken += amount; f.TakenHits++; f.TakenMax = Math.Max(f.TakenMax, amount); f.Shield += h.ShieldLoss;
            if (h.Crit) f.TakenCrits++; if (h.Blocked) f.Blocks++;
            var wound = f.Of(f.Wounds, h.Skill, h.Buff); wound.Taken += amount; wound.Hits++; wound.Max = Math.Max(wound.Max, amount);
            Put(f.TakenPer, t - Now.Start, amount);
            if (amount > 0 || h.Killed)
            {
                if (!Now.Foes.TryGetValue(h.Skill, out var foe)) Now.Foes[h.Skill] = foe = new FoeSkill { Id = h.Skill, Buff = h.Buff, By = MonsterOf?.Invoke(h.Attacker) ?? 0 };
                foe.Hits++; foe.Damage += amount; if (t - foe.Last > 1 && foe.Times.Count < 1500) foe.Times.Add((float)(t - Now.Start)); foe.Last = t;
            }
            if (amount > 0 || h.Killed) f.Struck(new(t - Now.Start, h.Skill, h.Buff, MonsterOf?.Invoke(h.Attacker) is int by and > 0 ? by : MonsterOf?.Invoke(h.Source) ?? 0, amount, false, Life(h.Target)));
            if (amount > 0 || h.Killed) f.LastLeft = LeftBy?.Invoke(h.Source, h.Skill) ?? default; // of the last blow only: that is the one that kills
            if (h.Killed) Fell(h.Target, t);
            Version++;
        }
    }
    static void Put(List<long> list, double at, long v) { int s = (int)at; if (s < 0 || s >= 3600) return; while (list.Count <= s) list.Add(0); list[s] += v; }
    /// <summary>A player got up again.</summary>
    public void Rose(long u, double t) { if (Now != null && !Now.Ended && Now.People.TryGetValue(u, out var f) && f.Revived.Count < 60) f.Revived.Add(t - Now.Start); if (Now != null && Now.People.TryGetValue(u, out var up)) up.Down = false; }
    double Life(long u) => LifeOf?.Invoke(u) is { Max: > 0 } l ? Math.Clamp((double)l.Hp / l.Max, 0, 1) : -1;

    /// <summary>A player fell: the hit said so, or the game shows them down (some mechanics kill without a hit). The same fall counts once.</summary>
    public void Fell(long u, double t)
    {
        if (Now == null || Now.Ended || !Now.People.TryGetValue(u, out var f)) return;
        f.Down = true; f.FellAt = t; int fighting = 0, down = 0; foreach (var p in Now.People.Values) if (p.Hits > 0 && (p.Own || p.Mate)) { fighting++; if (p.Down) down++; } if (down * 2 >= fighting && !Now.Wiped) { Now.Wiped = true; if (t - Now.HalfAt > 60) { Now.HalfAt = t; Trouble.Note(Now, t, T($"Cayó la mitad del grupo ({down} de {fighting})", $"Half of the group is down ({down} of {fighting})")); } }
        double at = t - Now.Start;
        if (f.Falls.Count > 0 && at - f.Falls[^1].At < 3) return;
        f.Deaths++;
        if (f.Falls.Count < 30) f.Falls.Add(new Fall { At = at, Blows = f.Recent.ToArray(), By = f.Recent.Any(b => !b.Heal) ? f.LastLeft : default });
        f.LastLeft = default; f.Recent.Clear(); Dummy.Fell(u, t); Version++;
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
                foreach (var x in p.Falls) s.AppendLine($"      FELL {x.At:0.0}s: " + string.Join(" > ", x.Blows.Select(b => $"{b.At:0.0} {(b.Heal ? "+" : "-")}{b.Amount} {m.SkillName(b.Skill, b.Buff)}{(b.By > 0 ? " by " + m.MonsterName(b.By) : "")} [{b.Life * 100:0}%]")));
                s.AppendLine($"      group {p.Group} watched {p.Watched:0.0}s buffs " + string.Join(" ", p.Buffs.OrderByDescending(b => b.Value.Seconds).Take(12).Select(b => $"{b.Key}:{(p.Watched > 0 ? 100 * b.Value.Seconds / p.Watched : 0):0}%x{b.Value.Times}")));
                foreach (var k in p.Skills.Values.Where(k => k.Damage[0] > 0).OrderByDescending(k => k.Damage[0]).Take(5))
                    s.AppendLine($"      {m.SkillName(k.Id, k.Buff),-30} {k.Damage[0],13:N0} hits {k.Hits} crit {(k.Hits > 0 ? 100.0 * k.Crits / k.Hits : 0):0}%{(m.SkillIcon(k.Id) != "" ? " [icon]" : "")}");
            }
        }
        return s.ToString();
    }
}
