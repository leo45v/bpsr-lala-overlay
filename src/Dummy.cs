using System.Globalization;
using System.IO;
using System.Text;

namespace LalaOverlay;

/// <summary>
/// Training dummy tests: only the damage of one player on training dummies counts, you or whoever was chosen. A test runs for a time limit, until a damage goal,
/// or until you stop it (with no limit, it ends after the combat pause without hitting). Finished tests are saved on disk to compare them.
/// Used under the meter's lock: the world feeds the hits and the clock, the page reads and arms it.
/// </summary>
public sealed class Dummy
{
    public sealed class Test
    {
        public string Name = ""; public DateTime When = DateTime.Now; public int Goal; public double Limit; public long Target;
        /// <summary>Whose test it is: 0 and no name, yours. Died: it ended because they fell.</summary>
        public long Who; public string WhoName = ""; public int WhoClass; public bool Died; public bool Mine => Who == 0 && WhoName == "";
        public double Seconds; public long Damage, Max; public int Hits, Crits, Lucky; public bool Reached;
        public readonly Dictionary<int, SkillPart> Skills = new();
        /// <summary>Its first hit and its end, by the meter's clock (not saved).</summary>
        public double FirstAt = double.NaN, EndedAt = double.NegativeInfinity;
        public double Dps => Damage / Math.Max(1, Seconds);
        // The same test read twice from the disk is the same test.
        public override bool Equals(object o) => o is Test t && t.Name == Name && t.When.ToString("s") == When.ToString("s") && t.Damage == Damage;
        public override int GetHashCode() => When.ToString("s").GetHashCode();
    }
    public sealed class SkillPart { public string Name = ""; public long Damage, Max; public int Hits, Crits; }

    /// <summary>Where the tests are kept (tests point it elsewhere).</summary>
    public static string FileOverride;
    public static string File => FileOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "muneco.txt");
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The test of one player: it waits for their first hit, and then has its own clock.</summary>
    sealed class Run { public Test X; public bool Waits = true; public double Start, Last; public bool Struck => !Waits && (X.Hits > 0 || X.Damage > 0); }
    readonly List<Run> runs = new();
    Run First => runs.Find(r => !r.Waits);
    /// <summary>Somebody's test waits for its first hit on a dummy; one goes on.</summary>
    public bool Armed => runs.Exists(r => r.Waits);
    public bool Running => First != null;
    /// <summary>The test that goes on (the first one, with several).</summary>
    public Test Now => First?.X;
    public readonly List<Test> Done = Load();
    public int Version;

    /// <summary>Whose hits count in the test that waits or runs (0: yours). Fresh: no hit yet in any.</summary>
    public long Of => (First ?? runs.FirstOrDefault())?.X.Who ?? 0;
    public bool Fresh => !runs.Exists(r => r.Struck);
    /// <summary>Whether that player (0: you) has a test waiting or going on.</summary>
    public bool Has(long who) => runs.Exists(r => r.X.Who == who);
    public bool IsRunning(long who) => runs.Exists(r => r.X.Who == who && !r.Waits);
    public bool IsWaiting(Test x) => runs.Exists(r => ReferenceEquals(r.X, x) && r.Waits);
    public bool IsRunning(Test x) => runs.Exists(r => ReferenceEquals(r.X, x) && !r.Waits);

    /// <summary>Those tested together, in the order chosen (one, in the usual test); and the same once all have ended, when at least two did damage.</summary>
    public List<Test> Party = new(), PartyDone;

    /// <summary>Gets ready: the test starts with the first hit on a dummy, or right away.</summary>
    public void Arm(string name, int goal, double limit, long target, bool now, double t, long who = 0, string whoName = "", int whoClass = 0) => ArmAll(name, goal, limit, target, now, t, new[] { (who, whoName, whoClass) });
    /// <summary>The same for several players at once: each one's time starts with their own first hit.</summary>
    public void ArmAll(string name, int goal, double limit, long target, bool now, double t, IEnumerable<(long Who, string Name, int Class)> players)
    {
        runs.Clear(); PartyDone = null;
        foreach (var (who, whoName, whoClass) in players) runs.Add(new Run { X = new Test { Name = name, Goal = goal, Limit = limit, Target = target, Who = who, WhoName = who == 0 ? "" : Clean(whoName), WhoClass = who == 0 ? 0 : whoClass } });
        Party = runs.Select(r => r.X).ToList();
        if (now) foreach (var r in runs) Begin(r, t);
        Version++;
    }
    /// <summary>The test that waits for its first hit; and the last one that ended, with when.</summary>
    public Test Waiting => runs.Find(r => r.Waits)?.X;
    public Test Ended; public double EndedAt = double.NegativeInfinity; double clock;
    static void Begin(Run r, double t) { r.Waits = false; r.X.When = DateTime.Now; r.Start = r.Last = t; }

    /// <summary>Stops: a running test is saved, one still waiting is dropped.</summary>
    public void Stop(double t)
    {
        Party.RemoveAll(IsWaiting); runs.RemoveAll(r => r.Waits);
        foreach (var r in runs.ToArray()) Finish(r, Math.Max(r.Last, Math.Min(t, r.Last + 1)), false);
        if (Party.Count > 1 && PartyDone == null) { PartyDone = Party.ToList(); EndedAt = clock; } // stopped while only somebody who never hit was missing
        Version++;
    }

    /// <summary>A player being tested fell: their test ends there, so the time on the floor does not lower their numbers. Your own tests go on, as always.</summary>
    public void Fell(long who, double t)
    {
        if (who == 0 || !IsRunning(who)) return; Tick(t, pause);
        if (runs.Find(r => r.X.Who == who && !r.Waits) is not { } mine) return; mine.X.Died = true; Finish(mine, t, false);
    }

    public void Hit(int skill, string skillName, long value, bool crit, bool lucky, double t, bool extra = false, long who = 0)
    {
        clock = t;
        if (Running) Tick(t, pause); // a hit after the limit (or after the pause) does not count in this test
        if (runs.Find(r => r.X.Who == who) is not { } run) return;
        if (run.Waits) Begin(run, t);
        var x = run.X; run.Last = t; if (double.IsNaN(x.FirstAt)) x.FirstAt = t;
        x.Damage += value; if (!extra) { x.Hits++; if (crit) x.Crits++; if (lucky) x.Lucky++; } x.Max = Math.Max(x.Max, value);
        if (!x.Skills.TryGetValue(skill, out var s)) x.Skills[skill] = s = new SkillPart { Name = skillName };
        s.Damage += value; if (!extra) { s.Hits++; if (crit) s.Crits++; } s.Max = Math.Max(s.Max, value);
        x.Seconds = t - run.Start;
        if (x.Goal == 1 && x.Target > 0 && x.Damage >= x.Target) { x.Reached = true; Finish(run, t, true); }
        Version++;
    }

    /// <summary>Called with the clock: ends each test at its time limit, or after the pause with no limit.</summary>
    double pause = 8;
    public void Tick(double t, double pause)
    {
        this.pause = pause; clock = t; if (runs.Count == 0) return;
        foreach (var r in runs.Where(r => !r.Waits).ToArray())
            if (r.X.Goal == 0 && r.X.Limit > 0) { if (t - r.Start >= r.X.Limit) { r.X.Reached = true; Finish(r, r.Start + r.X.Limit, true); } else r.X.Seconds = t - r.Start; }
            else if (t - r.Last > pause) Finish(r, r.Last, false);
            else r.X.Seconds = t - r.Start;
    }

    void Finish(Run r, double end, bool reached)
    {
        var x = r.X; runs.Remove(r);
        x.Seconds = Math.Max(.5, end - r.Start); x.Reached |= reached;
        if (x.Damage > 0) { x.EndedAt = clock; Done.Insert(0, x); Save(); Ended = x; EndedAt = clock; } else Party.Remove(x);
        if (runs.Count == 0 && Party.Count > 1) PartyDone = Party.ToList();
        Version++;
    }

    /// <summary>The finished tests done in a stretch of the meter's clock (a fight), the best first.</summary>
    public List<Test> Within(double from, double to) => Done.Where(x => x.FirstAt >= from - .05 && x.FirstAt < to).OrderByDescending(x => x.Dps).ToList();
    /// <summary>The same for a saved fight, by the hour. Its length can be shorter than the test's: the pauses are taken out.</summary>
    public static List<Test> Within(List<Test> all, DateTime when, double seconds) => all.Where(x => x.When >= when.AddSeconds(-2) && x.When.AddSeconds(x.Seconds * .7) <= when.AddSeconds(seconds + 4)).OrderByDescending(x => x.Dps).ToList();
    /// <summary>How a fight with tests is called in a list: the name, with whose it is or how many players; and what kind of test.</summary>
    public static (string Name, string Kind) Label(List<Test> l)
    {
        if (l.Count == 0) return ("", "");
        var names = l.OrderBy(x => x.When).Select(x => x.Name).Distinct().ToList(); int players = l.Select(x => x.Who + x.WhoName).Distinct().Count(); var a = l[0];
        string name = (names.Count > 2 ? $"{names[0]} … {names[^1]}" : string.Join(", ", names)) + (players > 1 ? Language.T($" · {players} personas", $" · {players} players") : a.Mine ? "" : $" ({a.WhoName})");
        string goal = l.Any(x => x.Goal != a.Goal || x.Limit != a.Limit || x.Target != a.Target) ? "" : a.Goal == 1 ? " " + MeterLook.Short(a.Target) : a.Limit > 0 ? " " + MeterLook.Clock(a.Limit) : Language.T(" sin límite", " no limit");
        return (name, Language.T("Muñeco", "Dummy") + goal);
    }

    public void Forget(Test x) { Done.Remove(x); Save(); Version++; }

    static string Clean(string s) => (s ?? "").Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
    void Save()
    {
        try
        {
            var s = new StringBuilder();
            foreach (var x in Done.Take(200))
            {
                s.Append("T|").Append(Clean(x.Name)).Append('|').Append(x.When.ToString("s", Inv)).Append('|').Append(x.Goal).Append('|').Append(x.Limit.ToString("0.###", Inv)).Append('|').Append(x.Target)
                 .Append('|').Append(x.Seconds.ToString("0.###", Inv)).Append('|').Append(x.Damage).Append('|').Append(x.Max).Append('|').Append(x.Hits).Append('|').Append(x.Crits).Append('|').Append(x.Lucky).Append('|').Append(x.Reached ? 1 : 0);
                if (!x.Mine) s.Append('|').Append(Clean(x.WhoName)).Append('|').Append(x.WhoClass).Append('|').Append(x.Died ? 1 : 0).Append('|').Append(x.Who);
                s.Append('\n');
                foreach (var (id, k) in x.Skills.OrderByDescending(k => k.Value.Damage))
                    s.Append("S|").Append(id).Append('|').Append(Clean(k.Name)).Append('|').Append(k.Damage).Append('|').Append(k.Max).Append('|').Append(k.Hits).Append('|').Append(k.Crits).Append('\n');
            }
            Directory.CreateDirectory(Path.GetDirectoryName(File));
            System.IO.File.WriteAllText(File, s.ToString());
        }
        catch { }
    }

    static List<Test> Load()
    {
        var r = new List<Test>();
        try
        {
            if (!System.IO.File.Exists(File)) return r;
            Test x = null;
            foreach (var l in System.IO.File.ReadAllLines(File))
            {
                var q = l.Split('|');
                if (q[0] == "T" && q.Length >= 13)
                {
                    x = new Test { Name = q[1], When = DateTime.Parse(q[2], Inv), Goal = int.Parse(q[3], Inv), Limit = double.Parse(q[4], Inv), Target = long.Parse(q[5], Inv), Seconds = double.Parse(q[6], Inv),
                        Damage = long.Parse(q[7], Inv), Max = long.Parse(q[8], Inv), Hits = int.Parse(q[9], Inv), Crits = int.Parse(q[10], Inv), Lucky = int.Parse(q[11], Inv), Reached = q[12] == "1" };
                    if (q.Length >= 17) { x.WhoName = q[13]; x.WhoClass = int.Parse(q[14], Inv); x.Died = q[15] == "1"; x.Who = long.Parse(q[16], Inv); }
                    r.Add(x);
                }
                else if (q[0] == "S" && q.Length >= 7 && x != null)
                    x.Skills[int.Parse(q[1], Inv)] = new SkillPart { Name = q[2], Damage = long.Parse(q[3], Inv), Max = long.Parse(q[4], Inv), Hits = int.Parse(q[5], Inv), Crits = int.Parse(q[6], Inv) };
            }
        }
        catch { }
        return r;
    }
}
