namespace LalaOverlay;

/// <summary>
/// Blows that other hits of yours set off by chance (Twin Striker's Formless Flame Slash): which hits did it, how often, and how much it added to each skill.
/// Measured hit by hit, like <see cref="Charges"/>: the blow comes in the same instant as the hit that set it off, and its stage says how many blades it has.
/// </summary>
public static class Procs
{
    /// <summary>Stages: the blow with one blade, with two, with three. Sources: the hits that can set it off, one array for each skill you press (its first id gives the name and icon).
    /// Sure: skills that nearly always do. Twice: skills that hit twice each time they are used. Alone: other blows nobody presses, left out of the list of uses.</summary>
    public sealed record Rule(int[] Stages, int[][] Sources, int[] Sure, int[] Twice, int[] Alone, string Name, string HowEs, string HowEn);
    public static readonly Rule[] All =
    {
        new(new[] { 35107, 35108, 35109 }, new[] { new[] { 1608, 1609, 1610, 1611 }, new[] { 160102 }, new[] { 1620, 1619 }, new[] { 1612 }, new[] { 1607 }, new[] { 1605 }, new[] { 1601, 1602, 1603, 1604 } }, new[] { 1608 }, new[] { 1608, 1609, 1610, 1611 }, new[] { 160102, 2208172, 2208181, 2031103 }, "Formless Flame Slash",
            "Sale con los otros golpes y siempre es crítico: Rage Cleave lo dispara casi siempre, los demás cerca de la mitad de las veces. Trae 1, 2 o 3 golpes",
            "Set off by the other hits, always critical: Rage Cleave does it nearly always, the rest about half of the time. It brings 1, 2 or 3 hits"),
    };

    public readonly record struct Source(int Skill, int Hits, int Fired, long Own, long Added);
    /// <summary>Fired: how many times, and by stage. Blades: those that landed. Short: blades missing to complete the ones it brought.</summary>
    public sealed record Summary(Rule Rule, int Fired, int[] ByStage, int Blades, int Short, long Damage, List<Source> From, Dictionary<int, Source> BySkill, List<Half> Halves)
    {
        public int Missing => Halves.Sum(h => h.Missing);
        /// <summary>Most blows came with a hit of the rule. If not, it is another way of playing the class (Crimson has them too) and what sets them off is not known.</summary>
        public bool Known => From.Sum(f => f.Fired) * 2 >= Fired;
        /// <summary>The damage of the hits that did not come: their own, and the blows they would have set off.</summary>
        public (long Own, long Added) Lost()
        {
            double own = 0, add = 0; foreach (var h in Halves) if (h.Missing > 0 && BySkill.TryGetValue(h.Skill, out var s) && s.Hits > 0) { own += (double)h.Missing * s.Own / s.Hits; add += (double)h.Missing * s.Added / s.Hits; }
            return ((long)own, (long)add);
        }
    }
    /// <summary>A skill that hits twice: times used, and those where the second hit did not come, and when.</summary>
    public readonly record struct Half(int Skill, int Uses, int Missing, float[] When);

    sealed class Blow { public int Stage, Blades; public float At; public long Damage; }

    public static Summary Sum(Meter.HitMark[] log)
    {
        foreach (var r in All)
        {
            var blows = new List<Blow>(); int blades = 0, missing = 0;
            for (int s = 0; s < r.Stages.Length; s++)
            {
                var open = new List<Blow>();
                foreach (var h in log)
                {
                    if (h.Extra || h.Skill != r.Stages[s]) continue; blades++;
                    var b = open.Find(o => h.At - o.At <= .3f); // the rest of its blades come in the next moments
                    if (b == null) { b = new Blow { Stage = s, At = h.At }; blows.Add(b); if (s > 0) open.Add(b); }
                    b.Damage += h.Value; if (++b.Blades > s) open.Remove(b);
                }
            }
            if (blows.Count == 0) continue;
            missing = blows.Sum(b => b.Stage + 1 - b.Blades);
            var family = new Dictionary<int, int>(); for (int i = 0; i < r.Sources.Length; i++) foreach (int id in r.Sources[i]) family[id] = i;
            var hits = log.Where(h => !h.Extra && family.ContainsKey(h.Skill)).ToArray(); var used = new bool[hits.Length];
            var fired = new int[r.Sources.Length]; var added = new long[r.Sources.Length]; int start = 0;
            var bySkill = hits.GroupBy(h => h.Skill).ToDictionary(g => g.Key, g => new Source(g.Key, g.Count(), 0, g.Sum(h => (long)h.Value), 0));
            foreach (var b in blows.OrderBy(b => b.At))
            {
                while (start < hits.Length && hits[start].At < b.At - .12f) start++;
                // The hit of that instant that has not set one off yet; of two at once, the one that nearly always does.
                int best = -1; float near = 9; for (int i = start; i < hits.Length && hits[i].At <= b.At + .06f; i++)
                {
                    if (used[i]) continue; float d = Math.Abs(hits[i].At - b.At) - (Array.IndexOf(r.Sure, r.Sources[family[hits[i].Skill]][0]) >= 0 ? .01f : 0);
                    if (d < near) { near = d; best = i; }
                }
                if (best < 0) continue; used[best] = true; int f = family[hits[best].Skill]; fired[f]++; added[f] += b.Damage;
                var one = bySkill.GetValueOrDefault(hits[best].Skill); bySkill[hits[best].Skill] = one with { Fired = one.Fired + 1, Added = one.Added + b.Damage };
            }
            var from = new List<Source>();
            for (int i = 0; i < r.Sources.Length; i++) { var mine = hits.Where(h => family[h.Skill] == i).ToArray(); if (mine.Length > 0) from.Add(new(r.Sources[i][0], mine.Length, fired[i], mine.Sum(h => (long)h.Value), added[i])); }
            // Each use, its hits within a second; with several enemies at once a use has more, and counts as complete.
            var halves = new List<Half>();
            foreach (int id in r.Twice)
            {
                int uses = 0, n = 0; var half = new List<float>(); float first = -9; void Close() { if (n > 0) { uses++; if (n == 1) half.Add(first); } }
                foreach (var h in hits) { if (h.Skill != id) continue; if (h.At - first > 1) { Close(); n = 0; first = h.At; } n++; }
                Close(); if (uses > 0) halves.Add(new(id, uses, half.Count, half.ToArray()));
            }
            return new(r, blows.Count, Enumerable.Range(0, r.Stages.Length).Select(s => blows.Count(b => b.Stage == s)).ToArray(), blades, missing, blows.Sum(b => b.Damage), from.OrderByDescending(f => f.Added).ToList(), bySkill, halves);
        }
        return null;
    }
}
