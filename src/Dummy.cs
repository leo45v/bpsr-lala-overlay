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

    /// <summary>Waiting for the first hit on a dummy.</summary>
    public bool Armed;
    public bool Running => Now != null;
    public Test Now;
    double start, last;
    public readonly List<Test> Done = Load();
    public int Version;

    /// <summary>Whose hits count in the test that waits or runs (0: yours). Fresh: it has no hit yet.</summary>
    public long Of => (Now ?? pending)?.Who ?? 0;
    public bool Fresh => Now == null || Now.Hits == 0 && Now.Damage == 0;

    /// <summary>Gets ready: the test starts with the first hit on a dummy, or right away.</summary>
    public void Arm(string name, int goal, double limit, long target, bool now, double t, long who = 0, string whoName = "", int whoClass = 0)
    {
        Armed = true; var x = new Test { Name = name, Goal = goal, Limit = limit, Target = target, Who = who, WhoName = who == 0 ? "" : Clean(whoName), WhoClass = who == 0 ? 0 : whoClass };
        Now = null; pending = x;
        if (now) Begin(t);
        Version++;
    }
    Test pending;
    /// <summary>The test that waits for its first hit; and the last one that ended, with when.</summary>
    public Test Waiting => Armed ? pending : null;
    public Test Ended; public double EndedAt = double.NegativeInfinity; double clock;
    void Begin(double t) { Now = pending ?? new Test(); Now.When = DateTime.Now; pending = null; Armed = false; start = last = t; }

    /// <summary>Stops: a running test is saved, one still waiting is dropped.</summary>
    public void Stop(double t) { if (Now != null) Finish(Math.Max(last, Math.Min(t, last + 1)), false); Armed = false; pending = null; Version++; }

    /// <summary>The player being tested fell: the test ends there, so the time on the floor does not lower their numbers. Your own tests go on, as always.</summary>
    public void Fell(long who, double t) { if (Now == null || Now.Who == 0 || Now.Who != who) return; Tick(t, pause); if (Now == null) return; Now.Died = true; Finish(t, false); }

    public void Hit(int skill, string skillName, long value, bool crit, bool lucky, double t, bool extra = false)
    {
        clock = t;
        if (Now != null) Tick(t, pause); // a hit after the limit (or after the pause) does not count in this test
        if (Now == null) { if (!Armed) return; Begin(t); }
        var x = Now; last = t;
        x.Damage += value; if (!extra) { x.Hits++; if (crit) x.Crits++; if (lucky) x.Lucky++; } x.Max = Math.Max(x.Max, value);
        if (!x.Skills.TryGetValue(skill, out var s)) x.Skills[skill] = s = new SkillPart { Name = skillName };
        s.Damage += value; if (!extra) { s.Hits++; if (crit) s.Crits++; } s.Max = Math.Max(s.Max, value);
        x.Seconds = t - start;
        if (x.Goal == 1 && x.Target > 0 && x.Damage >= x.Target) { x.Reached = true; Finish(t, true); }
        Version++;
    }

    /// <summary>Called with the clock: ends the test at its time limit, or after the pause with no limit.</summary>
    double pause = 8;
    public void Tick(double t, double pause)
    {
        this.pause = pause; clock = t;
        if (Now == null) return;
        if (Now.Goal == 0 && Now.Limit > 0) { if (t - start >= Now.Limit) { Now.Reached = true; Finish(start + Now.Limit, true); } else Now.Seconds = t - start; }
        else if (t - last > pause) Finish(last, false);
        else Now.Seconds = t - start;
    }

    void Finish(double end, bool reached)
    {
        var x = Now; Now = null;
        x.Seconds = Math.Max(.5, end - start); x.Reached |= reached;
        if (x.Damage > 0) { Done.Insert(0, x); Save(); Ended = x; EndedAt = clock; }
        Version++;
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
