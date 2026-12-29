using System.Windows.Threading;

namespace LalaOverlay;

/// <summary>
/// The numbers and bars of the live meter move to each new reading little by little instead of jumping to it:
/// the fight is read a few times a second (twice in the light mode), and in between only what moves is drawn again.
/// </summary>
public sealed partial class MeterPanel
{
    /// <summary>On for the meter over the game; the pictures and previews show their numbers as they are.</summary>
    public bool Glides;
    /// <summary>Milliseconds between two drawings while something moves.</summary>
    public int GlideEvery = 40;
    readonly record struct Mark(double Dps, double Hps, double Share, double Total);
    readonly Dictionary<long, Mark> from = new(), goal = new(), seen = new();
    Mark headFrom, headGoal, headSeen; double lifeFrom, lifeGoal, lifeSeen = -1;
    long glideAt, readAt; double glideFor; bool glideReady; int glideFight; DispatcherTimer glideClock;

    /// <summary>A fight whose numbers can move: not the list, the card, or the players nearby. By skill, only the numbers at the top move.</summary>
    bool CanGlide => Glides && !View.ShowHistory && !View.Card && !View.Nearby && !View.Empty && View.Fight == -1;
    static Mark Of(MeterView.Row r) => new(r.Dps, r.Hps, r.Share, r.Total);
    static double Mix(double a, double b, double k) => a + (b - a) * k;
    static Mark Mix(Mark a, Mark b, double k) => new(Mix(a.Dps, b.Dps, k), Mix(a.Hps, b.Hps, k), Mix(a.Share, b.Share, k), Mix(a.Total, b.Total, k));

    /// <summary>A new reading: from what is on screen now to its numbers, in the time until the next one.</summary>
    void StartGlide()
    {
        long t = Environment.TickCount64;
        if (!CanGlide) { StopGlide(); glideReady = false; return; }
        // Up to where the numbers should be by now, even if nothing was drawn since the last reading: when it is read more often than it is drawn (a raid, a busy PC) they would never leave the place where they were.
        if (glideReady) Advance(Math.Min(1, (t - glideAt) / glideFor));
        var head = new Mark(View.Dps, 0, 0, View.Total);
        // The first reading, another fight (the damage goes down) or a long time without one: straight to the numbers.
        bool jump = !glideReady || View.Total < headGoal.Total || t - readAt > 3000 || glideFight != View.Fight;
        glideFor = Math.Clamp((t - readAt) * 1.15, 200, 1200); readAt = t; glideReady = true; glideFight = View.Fight;
        from.Clear(); goal.Clear();
        foreach (var r in View.Rows) { if (r.Skill) continue; var g = Of(r); goal[r.Uuid] = g; from[r.Uuid] = !jump && seen.TryGetValue(r.Uuid, out var s) ? s : g; }
        headFrom = jump ? head : headSeen; headGoal = head;
        lifeGoal = View.BossLife; lifeFrom = jump || lifeSeen < 0 || lifeGoal < 0 || lifeGoal > lifeSeen ? lifeGoal : lifeSeen;
        glideAt = t; Place(jump ? 1 : 0);
        if (jump) { StopGlide(); return; }
        if (glideClock == null) { glideClock = new DispatcherTimer(DispatcherPriority.Render); glideClock.Tick += (_, _) => Glide(); }
        // Setting the interval starts the wait again: only when it changes, or with quick readings its turn would never come.
        if (glideClock.Interval.TotalMilliseconds != GlideEvery) glideClock.Interval = TimeSpan.FromMilliseconds(GlideEvery); if (!glideClock.IsEnabled) glideClock.Start();
    }
    void Advance(double k)
    {
        foreach (var (u, g) in goal) seen[u] = k >= 1 ? g : Mix(from[u], g, k);
        headSeen = k >= 1 ? headGoal : Mix(headFrom, headGoal, k); lifeSeen = k >= 1 || lifeGoal < 0 ? lifeGoal : Mix(lifeFrom, lifeGoal, k);
    }
    void StopGlide() => glideClock?.Stop();
    void Glide()
    {
        double k = (Environment.TickCount64 - glideAt) / glideFor;
        if (!CanGlide || !IsVisible) { StopGlide(); return; }
        Place(Math.Min(1, k)); InvalidateVisual();
        if (k >= 1) StopGlide();
    }
    /// <summary>The same reading asked again while the numbers move: they stay where they were going.</summary>
    void KeepGlide() { if (glideClock is { IsEnabled: true } && CanGlide) Place(Math.Min(1, (Environment.TickCount64 - glideAt) / glideFor)); }

    /// <summary>Puts in the view the numbers of this moment (k: 0 at the start, 1 at the reading), the rows in the order of what they show.</summary>
    void Place(double k)
    {
        seen.Clear(); bool order = true;
        for (int i = 0; i < View.Rows.Count; i++)
        {
            var r = View.Rows[i]; if (r.Skill || !goal.TryGetValue(r.Uuid, out var g)) continue;
            var m = k >= 1 ? g : Mix(from[r.Uuid], g, k); seen[r.Uuid] = m;
            View.Rows[i] = r with { Dps = m.Dps, Hps = m.Hps, Share = m.Share, Total = (long)m.Total };
            if (i > 0 && View.Rows[i].Total > View.Rows[i - 1].Total) order = false;
        }
        if (!order) { var l = View.Rows.OrderByDescending(r => r.Total).ToList(); View.Rows.Clear(); View.Rows.AddRange(l); }
        headSeen = k >= 1 ? headGoal : Mix(headFrom, headGoal, k); View.Dps = headSeen.Dps; View.Total = (long)headSeen.Total;
        lifeSeen = k >= 1 || lifeGoal < 0 ? lifeGoal : Mix(lifeFrom, lifeGoal, k); View.BossLife = lifeSeen;
    }

    /// <summary>Test: a made-up fight for some seconds, read every so often; writes the DPS drawn at each moment and the processor time used.</summary>
    public static void TestGlide(string file, int every, int draw, bool glides, bool raid)
    {
        var app = new System.Windows.Application(); var p = new MeterPanel { Glides = glides, GlideEvery = draw, View = raid ? RaidSample() : Sample() };
        double sec = 60, total = 60 * 2.6e7; var rnd = new Random(7); var own = p.View.Rows.Select(r => r.Dps).ToArray(); double sum = own.Sum(); var mine = own.Select(x => x / sum * total).ToArray();
        MeterView Next()
        {
            var v = raid ? RaidSample() : Sample(); sec += every / 1000.0; v.Fight = -1; v.Seconds = sec; v.Live = true;
            for (int i = 0; i < mine.Length; i++) mine[i] += own[i] / sum * 2.6e7 * every / 1000.0 * rnd.NextDouble() * 2;
            double all = mine.Sum(); var l = v.Rows.Select((r, i) => r with { Uuid = i + 1, Dps = mine[i] / sec, Total = (long)mine[i], Share = mine[i] / all }).OrderByDescending(r => r.Total).ToList();
            v.Rows.Clear(); v.Rows.AddRange(l); v.Total = (long)all; v.Dps = all / sec; v.BossLife = Math.Max(0, 1 - all / 1.2e10); return v;
        }
        var w = new Overlay(p, "glide test", () => { }) { Left = System.Windows.SystemParameters.VirtualScreenLeft + System.Windows.SystemParameters.VirtualScreenWidth - 2, Top = System.Windows.SystemParameters.VirtualScreenTop + System.Windows.SystemParameters.VirtualScreenHeight - 2 };
        var check = new ScreenCheck(); ScreenCheck.Stuck stuck = null; var lines = new List<string>(); var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(every) }; int n = 0; TimeSpan cpu = default; long at = 0; int draws = 0, wrong = 0; double last = 0, behind = 0;
        clock.Tick += (_, _) =>
        {
            var next = Next(); stuck = check.Look(clock, next.Total, p.Shown, Environment.TickCount64, stuck); p.View = next; double real = p.View.Total; p.Refresh(false); if (p.View.Total > real) wrong++; if (n > 0) behind = Math.Max(behind, real - p.View.Total);
            if (++n == 3000 / every) { cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; at = Environment.TickCount64; draws = 0; }
            if (n == 15000 / every)
            {
                double ms = (System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds, span = Environment.TickCount64 - at;
                lines.Insert(0, $"read every {every} ms, draw every {draw} ms, glides {glides}, raid {raid}: {draws / span * 1000:0.0} drawings/s, {ms / span * 100:0.00} % of one core, {wrong} ahead of the reading, at most {behind / 2.6e7:0.00} s of damage behind, stuck: {(stuck == null ? "no" : $"{stuck.Seconds:0.0} s, {MeterLook.Short(stuck.Shown)} of {MeterLook.Short(stuck.Counted)}")}"); System.IO.File.WriteAllLines(file, lines); app.Shutdown();
            }
        };
        p.Drawn = () => { draws++; if (p.View.Total < last) wrong++; last = p.View.Total; lines.Add($"{Environment.TickCount64 - at}\t{MeterLook.Short(p.View.Dps)}\t{MeterLook.Short(p.View.Total)}\t{string.Join(' ', p.View.Rows.Take(3).Select(r => MeterLook.Short(r.Dps)))}"); };
        w.Show(); clock.Start(); app.Run();
    }
    /// <summary>Test: each time it is drawn.</summary>
    Action Drawn;
}
