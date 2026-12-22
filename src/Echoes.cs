namespace LalaOverlay;

/// <summary>
/// Blows that repeat a strong hit a moment later (Wind Knight's Instant Edge Combo), and those thrown with each use of a skill: how many came out, how many did not and what that cost.
/// Measured hit by hit, like <see cref="Procs"/>. The strong hit is the last one of each use; a weaker one that comes before it is not repeated.
/// </summary>
public static class Echoes
{
    /// <summary>Strong: the skill that is repeated. Echo: the blow that repeats it. Thrown: skill and the blow that comes with each use of it.</summary>
    public sealed record Rule(int Strong, int Echo, (int Skill, int Blow)[] Thrown, int[] Alone, string HowEs, string HowEn);
    public static readonly Rule[] All =
    {
        new(1424, 149904, new[] { (1433, 149906), (1425, 149905) }, new[] { 149904, 149905, 149906, 149907, 149908, 140501, 7997, 2031104 },
            "Repite el golpe fuerte de Instant Edge medio segundo después, normalmente con el 75% de su daño. El primer golpe, el débil, no se repite",
            "Repeats Instant Edge's strong hit half a second later, usually with 75% of its damage. The first hit, the weak one, is not repeated"),
    };
    public static bool About(int skill) => All.Any(r => r.Strong == skill || r.Echo == skill || r.Thrown.Any(x => x.Skill == skill || x.Blow == skill));

    /// <summary>One blow: how many should have come, how many did not, the damage of those, and when it was.</summary>
    public readonly record struct Part(int Skill, int Should, int Missing, long Lost, float[] When);
    /// <summary>Before: the strong hits by the skill used just before (0: not known), with their damage and that of their repeats.</summary>
    public sealed record Summary(Rule Rule, int Should, int Fired, long Damage, List<Part> Parts, List<(int Skill, int Times, long Own, long Added)> Before)
    {
        public int Missing => Parts.Sum(p => p.Missing);
        public long Lost => Parts.Sum(p => p.Lost);
    }

    /// <summary>The landings of a skill: hits on several enemies in the same instant are one.</summary>
    static List<(float At, long Damage, long Most)> Landings(Meter.HitMark[] log, int skill)
    {
        var all = new List<(float At, long Damage, long Most)>();
        foreach (var h in log)
        {
            if (h.Extra || h.Skill != skill) continue;
            if (all.Count > 0 && h.At - all[^1].At < .06f) { var z = all[^1]; all[^1] = (z.At, z.Damage + h.Value, Math.Max(z.Most, h.Value)); } else all.Add((h.At, h.Value, h.Value));
        }
        return all;
    }

    public static Summary Sum(Meter.HitMark[] log, (float At, int Skill)[] pressed)
    {
        if (log.Length == 0) return null;
        float end = log[^1].At;
        foreach (var r in All)
        {
            var echoes = Landings(log, r.Echo); if (echoes.Count == 0) continue; // without the talent there is nothing to repeat
            var hits = Landings(log, r.Strong); var strong = new List<(float At, long Damage, long Echo)>(); int e = 0;
            for (int i = 0; i < hits.Count; i++)
            {
                if (i + 1 < hits.Count && hits[i + 1].At - hits[i].At is > .4f and < .8f && hits[i + 1].Most > hits[i].Most * 1.8) continue; // the weak one of a use with two
                while (e < echoes.Count && echoes[e].At < hits[i].At + .2f) e++;
                bool came = e < echoes.Count && echoes[e].At <= hits[i].At + .75f;
                if (!came && end - hits[i].At < .8f) continue; // the fight ended before it could come
                strong.Add((hits[i].At, hits[i].Damage, came ? Math.Max(1, echoes[e++].Damage) : 0));
            }
            if (strong.Count == 0) continue;
            var shares = strong.Where(x => x.Echo > 0 && x.Damage > 0).Select(x => (double)x.Echo / x.Damage).OrderBy(x => x).ToArray(); double share = shares.Length > 0 ? shares[shares.Length / 2] : .75;
            var parts = new List<Part> { new(r.Echo, strong.Count, strong.Count(x => x.Echo == 0), (long)(strong.Where(x => x.Echo == 0).Sum(x => (double)x.Damage) * share), strong.Where(x => x.Echo == 0).Select(x => x.At).ToArray()) };
            foreach (var (skill, blow) in r.Thrown)
            {
                var came = Landings(log, blow); int uses = 0; var none = new List<float>();
                foreach (var u in pressed.Where(u => u.Skill == skill && end - u.At > 1.6f)) { uses++; if (!came.Any(b => b.At >= u.At && b.At <= u.At + 1.6f)) none.Add(u.At); }
                if (uses > 0) parts.Add(new(blow, uses, none.Count, came.Count > 0 ? (long)(none.Count * came.Average(b => (double)b.Damage)) : 0, none.ToArray()));
            }
            var before = new Dictionary<int, (int N, long Own, long Added)>();
            foreach (var x in strong)
            {
                int use = Array.FindLastIndex(pressed, u => u.Skill == r.Strong && u.At <= x.At + .05f && x.At - u.At < 1.3f), prior = use > 0 ? pressed[use - 1].Skill : 0;
                var z = before.GetValueOrDefault(prior); before[prior] = (z.N + 1, z.Own + x.Damage, z.Added + x.Echo);
            }
            return new(r, strong.Count, strong.Count(x => x.Echo > 0), echoes.Sum(x => x.Damage), parts, before.Select(b => (b.Key, b.Value.N, b.Value.Own, b.Value.Added)).OrderByDescending(b => (b.Own + b.Added) / b.N).ToList());
        }
        return null;
    }
}
