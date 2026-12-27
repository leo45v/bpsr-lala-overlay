namespace LalaOverlay;

/// <summary>
/// A training dummy test as a fight of its own: the stretch of the saved (or still open) fight in which it was done, rebuilt from the hits one by one.
/// The test itself only keeps its totals, so nothing is saved twice.
/// </summary>
public static class TestFight
{
    /// <summary>Cuts the test out of a fight; null when that fight does not have it. Me: your id in that fight (-1 in a saved one). In a saved fight the others are only known by name.</summary>
    public static Meter.Fight Cut(Meter.Fight f, long me, Dummy.Test x)
    {
        if (x.Mine) return Cut(f, f.People.GetValueOrDefault(me), x);
        if (f.Saved == null) return Cut(f, f.People.GetValueOrDefault(x.Who), x);
        return f.People.Values.Where(p => p.Uuid != me && (p.Name == x.WhoName || p.Name == "")).Select(p => Cut(f, p, x)).FirstOrDefault(c => c != null);
    }
    static Meter.Fight Cut(Meter.Fight f, Meter.Fighter p, Dummy.Test x)
    {
        if (p == null || p.Log.Count == 0) return null;
        double about = (x.When - f.When).TotalSeconds; if (about < -2 || about > p.Log.Max(h => h.At) + 2) return null; // the pauses are in the hits' times, not in the fight's length
        // The clock times are kept to the second: the exact start is the hit from which the damage adds up to the test's.
        var log = p.Log.OrderBy(h => h.At).ToArray(); int from = -1, to = 0; long off = long.MaxValue;
        for (int i = 0; i < log.Length && log[i].At <= about + 2; i++)
        {
            if (log[i].At < about - 2) continue;
            long sum = 0;
            for (int j = i; j < log.Length && log[j].At <= log[i].At + x.Seconds + .15; j++) { sum += log[j].Value; if (Math.Abs(sum - x.Damage) < off) { off = Math.Abs(sum - x.Damage); from = i; to = j; } }
        }
        if (from < 0 || off > x.Damage * .02) return null; // the fight was cut in two, or there were other enemies: better nothing than something else
        var kept = Exact(log, x) ?? log[from..(to + 1)];
        return Build(f, p, kept, kept[0].At, x.Seconds, x.When);
    }

    /// <summary>The players that can be put next to a test: those whose hits were kept and who hit in its same seconds.</summary>
    public static IEnumerable<Meter.Fighter> Others(Meter.Fight cut) => cut.Whole == null ? Array.Empty<Meter.Fighter>()
        : cut.Whole.People.Values.Where(p => p != cut.WholeOf && p.Log.Any(h => h.At >= cut.WholeFrom && h.At <= cut.WholeFrom + cut.Last));
    /// <summary>The same seconds of a test, for another player of its fight; null when they did not hit in them.</summary>
    public static Meter.Fight Beside(Meter.Fight cut, Meter.Fighter p)
    {
        var kept = p.Log.Where(h => h.At >= cut.WholeFrom && h.At <= cut.WholeFrom + cut.Last).OrderBy(h => h.At).ToArray();
        return kept.Length == 0 ? null : Build(cut.Whole, p, kept, cut.WholeFrom, cut.Last, cut.When);
    }

    static Meter.Fight Build(Meter.Fight f, Meter.Fighter p, Meter.HitMark[] kept, double start, double seconds, DateTime when)
    {
        double last = double.NaN;
        var r = new Meter.Fight { Start = 0, Last = seconds, Ended = true, When = when, Step = 1, Saved = "", Whole = f, WholeFrom = start, WholeOf = p };
        var me = new Meter.Fighter { Uuid = -1, Name = p.Name, Class = p.Class, Power = p.Power, Season = p.Season };
        foreach (var hit in kept)
        {
            var h = hit with { At = (float)(hit.At - start) }; var s = me.Of(me.Skills, h.Skill, h.Buff); long v = h.Value;
            me.Log.Add(h); me.Damage[0] += v; s.Damage[0] += v; me.Max = Math.Max(me.Max, v); s.Max = Math.Max(s.Max, v); s.Note(h.At, v, h.Crit, h.Lucky || h.Extra);
            if (h.Extra) { me.LuckyDamage += v; s.Extra++; }
            else { me.Hits++; s.Hits++; if (h.Crit) { me.Crits++; s.Crits++; } if (h.Lucky) { me.Lucky++; s.Lucky++; } if (h.Crit && h.Lucky) { me.Both++; s.Both++; } }
            if (!double.IsNaN(last) && h.At - last <= 3) me.Active += h.At - last; last = h.At;
            while (me.PerSecond.Count <= (int)h.At) me.PerSecond.Add(0); me.PerSecond[(int)h.At] += v;
        }
        double end = Math.Max(seconds, last);
        me.Casts.AddRange(p.Casts.Where(c => c.T >= start - .3 && c.T <= start + end).Select(c => ((float)Math.Max(0, c.T - start), c.Skill)));
        me.Charged.AddRange(p.Charged.Where(c => c.At >= start - .3 && c.At <= start + end).Select(c => c with { At = (float)(c.At - start) }));
        me.Cycled.AddRange(p.Cycled.Where(c => c.At >= start - .3 && c.At <= start + end).Select(c => c with { At = (float)(c.At - start) }));
        me.Extras.AddRange(p.Extras.Where(c => c.At >= start - .3 && c.At <= start + end).Select(c => ((float)(c.At - start), c.Over)));
        me.Signs.AddRange(p.Signs.Where(c => c.At >= start - .3 && c.At <= start + end).Select(c => c with { At = (float)(c.At - start) }));
        me.Landed.AddRange(p.Landed.Where(c => c.At >= start - .05 && c.At <= start + seconds + .05).Select(c => ((float)(c.At - start), c.Skill)));
        me.Given.AddRange(p.Given.Where(c => c.At >= start - .3 && c.At <= start + end).Select(c => c with { At = (float)(c.At - start) }));
        me.Pressed.AddRange(p.Pressed.Where(c => c.At >= start - 1.5 && c.At <= start + end).Select(c => ((float)(c.At - start), c.Skill)));
        foreach (var d in p.Falls.Where(d => d.At >= start && d.At <= start + seconds + .05)) { me.Deaths++; me.Falls.Add(new Meter.Fall { At = d.At - start, Blows = d.Blows.Select(b => b with { At = b.At - start }).ToArray() }); }
        r.People[-1] = me; return r;
    }

    /// <summary>The hits of the test when they add up to exactly its damage and hits. The time limit can fall among hits of the same instant: then, those that complete it.</summary>
    static Meter.HitMark[] Exact(Meter.HitMark[] log, Dummy.Test x)
    {
        for (int i = 0; i < log.Length; i++)
        {
            if (i > 0 && log[i].At == log[i - 1].At) continue; // a test starts with the first hit of an instant
            long left = x.Damage; int hits = x.Hits; float end = (float)(log[i].At + x.Seconds);
            for (int j = i; j < log.Length && log[j].At <= end + .15f; )
            {
                int k = j; long sum = 0; int count = 0; while (k < log.Length && log[k].At == log[j].At) { sum += log[k].Value; if (!log[k].Extra) count++; k++; }
                if (sum <= left && count <= hits) { left -= sum; hits -= count; j = k; if (left == 0 && hits == 0) return log[i..k]; if (log[j - 1].At < end - .25f) continue; }
                else if (log[j].At < end - .25f && x.Limit > 0 && x.Goal == 0) break;
                else
                {
                    int n = k - j; if (n > 16) break;
                    for (int set = 1; set < 1 << n; set++)
                    {
                        long s = 0; int c = 0; for (int b = 0; b < n; b++) if ((set >> b & 1) != 0) { s += log[j + b].Value; if (!log[j + b].Extra) c++; }
                        if (s == left && c == hits) { int at = j, which = set; return log[i..j].Concat(Enumerable.Range(0, n).Where(b => (which >> b & 1) != 0).Select(b => log[at + b])).ToArray(); }
                    }
                    break;
                }
            }
        }
        return null;
    }

    /// <summary>Looks for the test among the saved fights of its day (and the day before: it could start before midnight).</summary>
    public static Meter.Fight Find(Dummy.Test x)
    {
        foreach (var e in MeterHistory.List(3000).Where(e => x.When >= e.When.AddSeconds(-2) && x.When <= e.When.AddSeconds(e.Seconds + 3600) && x.When.Date <= e.When.Date.AddDays(1)))
            if (MeterHistory.Load(e) is { } f && Cut(f, -1, x) is { } cut) return cut;
        return null;
    }
}
