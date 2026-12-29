namespace LalaOverlay;

/// <summary>
/// Skills that come out when a hidden counter fills up, and what filled it. The game sends the counter (a buff with stacks) exactly; here it is matched with
/// your own hits. The rules are measured hit by hit, not guessed: a class without rules shows nothing. A new one is one more line in <see cref="All"/>.
/// </summary>
public static class Charges
{
    /// <summary>Counter: the buff that counts. Spends: how much it goes down each time it comes out (0: it goes away and Ready appears). LuckyOnly: only lucky hits of the sources fill it.
    /// Before and Later: the hit that gives a charge comes from this long before it to this long after it, in seconds. Lands: each time it comes out, its Gives hit, once or twice.</summary>
    public sealed record Rule(int Counter, int Spends, int Ready, bool LuckyOnly, int[] Sources, int[] Gives, float Before, float Later, string Name, string HowEs, string HowEn, bool Lands = false);
    public static readonly Rule[] All =
    {
        new(2200182, 10, 0, true, new[] { 1724, 1725, 1726, 1742 }, new[] { 1740, 1741 }, .3f, .15f, "Storm Scythe", "Se llena con golpes con suerte y sale al llegar a 10", "Filled by lucky hits, comes out at 10", true),
        new(2200602, 0, 2200601, false, new[] { 1740, 1741 }, new[] { 1737 }, .05f, .55f, "Divine Sickle", "Una carga por cada golpe que lanza Storm Scythe, llegue o no: 2 con Stormflash, 1 sin él. Con 21 queda listo", "One charge for each hit Storm Scythe throws, landed or not: 2 with Stormflash, 1 without. Ready at 21"),
    };
    /// <summary>How many hits it threw: each one gives a charge to the skill it feeds (the one that completes it shows as getting ready). Between one and two each time it comes out.</summary>
    public static long Thrown(Summary c, List<Summary> all)
    {
        var next = all.FirstOrDefault(x => x.Rule != c.Rule && x.Rule.Sources.SequenceEqual(c.Rule.Gives));
        return next == null ? c.Times : Math.Clamp((long)next.Total + next.Times, c.Times, 2L * c.Times);
    }
    /// <summary>Times it got ready while the one before was still unused: only one is kept, so that one is lost.</summary>
    public static int Wasted(float[] ready, IEnumerable<float> used)
    {
        var u = used.OrderBy(t => t).ToArray(); int lost = 0;
        for (int i = 1; i < ready.Length; i++) if (!u.Any(t => t >= ready[i - 1] - .15f && t <= ready[i] + .15f)) lost++;
        return lost;
    }
    /// <summary>Whether a change is the first sign of one of those skills coming out: itself, or the charge it gives.</summary>
    public static bool Shows(Change c) => All[c.Rule].Lands ? c.Up == 0 : All.Any(r => r.Lands && r.Gives.SequenceEqual(All[c.Rule].Sources));
    public static bool Lands(int skill) { foreach (var r in All) if (r.Lands && Array.IndexOf(r.Gives, skill) >= 0) return true; return false; }
    /// <summary>One change of a counter: second of the fight, which rule, and how much it went up (0: it came out, or got ready).</summary>
    public readonly record struct Change(float At, byte Rule, byte Up);
    /// <summary>How many times it came out, the charges by skill (with the hits that gave them; skill 0: not known) and after which skill it came out.</summary>
    public sealed record Summary(Rule Rule, int Times, int Total, List<(int Skill, int Charges, int Hits)> From, List<(int Skill, int Times)> After, float[] At);

    /// <summary>Whether a buff is one of those counters.</summary>
    public static bool Counts(int buff) { foreach (var r in All) if (buff == r.Counter || r.Ready != 0 && buff == r.Ready) return true; return false; }
    /// <summary>The classes there is something to say about: their hits are kept for other players too.</summary>
    public static bool Knows(int cls) => cls is 1 or 3 or 4 or 13;
    /// <summary>The change a buff means, or null: called with each change of a player's counters.</summary>
    public static (byte Rule, byte Up)? Read(int buff, int was, int now)
    {
        for (byte i = 0; i < All.Length; i++)
        {
            var r = All[i];
            if (buff == r.Counter) return now > was ? (i, (byte)Math.Min(now - was, 255)) : r.Spends > 0 && was - now == r.Spends ? (i, (byte)0) : null;
            if (r.Ready != 0 && buff == r.Ready && was == 0) return (i, (byte)0);
        }
        return null;
    }

    /// <summary>When the ones thrown did not land: each time it came out gives a charge to the next skill for every one thrown, and those that land are seen. One time for each missing.</summary>
    public static float[] Eaten(Change[] changes, (float At, int Skill)[] landed, float[] at)
    {
        int first = Array.FindIndex(All, r => r.Lands), next = first < 0 ? -1 : Array.FindIndex(All, x => x != All[first] && x.Sources.SequenceEqual(All[first].Gives)); if (next < 0) return Array.Empty<float>();
        var given = changes.Where(c => c.Rule == next).ToArray(); var gone = new List<float>();
        for (int i = 0; i < at.Length; i++)
        {
            float from = at[i] - .12f, to = i + 1 < at.Length ? at[i + 1] - .12f : float.MaxValue;
            int thrown = given.Where(c => c.At >= from && c.At < to).Sum(c => Math.Max(1, (int)c.Up)), hit = landed.Count(l => l.At >= from && l.At < to);
            for (int k = hit; k < thrown; k++) gone.Add(at[i]);
            for (int k = thrown; k < hit && gone.Count > 0 && at[i] - gone[^1] < 3; k++) gone.RemoveAt(gone.Count - 1); // one that landed late, after the next came out
        }
        return gone.ToArray();
    }

    public static List<Summary> Sum(Change[] changes, Meter.HitMark[] log)
    {
        var all = new List<Summary>();
        for (byte n = 0; n < All.Length; n++)
        {
            var r = All[n]; var mine = changes.Where(c => c.Rule == n).ToList(); if (mine.Count == 0) continue;
            var hits = log.Where(h => !h.Extra && !h.Buff && Array.IndexOf(r.Sources, h.Skill) >= 0).ToArray(); var used = new bool[hits.Length];
            var from = new Dictionary<int, (int Charges, int Hits)>(); var after = new Dictionary<int, int>(); int times = 0, total = 0, start = 0;
            foreach (var c in mine)
            {
                while (start < hits.Length && hits[start].At < c.At - r.Before) start++;
                if (c.Up == 0)
                {
                    times++; int last = 0; for (int i = Math.Max(0, start - 1); i < hits.Length && hits[i].At <= c.At + .05f; i++) last = hits[i].Skill;
                    if (r.Spends > 0) after[last] = after.GetValueOrDefault(last) + 1; continue;
                }
                // The nearest hit that could give it and has not given one yet; for a counter that spends, several enemies hit at once still give one each.
                int best = -1; for (int i = start; i < hits.Length && hits[i].At <= c.At + r.Later; i++) if (!used[i] && (!r.LuckyOnly || hits[i].Lucky) && (best < 0 || Math.Abs(hits[i].At - c.At) < Math.Abs(hits[best].At - c.At))) best = i;
                int skill = 0; if (best >= 0) { used[best] = true; skill = hits[best].Skill; }
                var x = from.GetValueOrDefault(skill); from[skill] = (x.Charges + c.Up, x.Hits + 1); total += c.Up;
            }
            var at = mine.Where(c => c.Up == 0).Select(c => c.At).ToList();
            // Opened with the counter already up, the first times it came out are not seen; the charges they gave to the next skill are.
            int next = r.Lands ? Array.FindIndex(All, x => x != r && x.Sources.SequenceEqual(r.Gives)) : -1;
            if (next >= 0)
                foreach (float t in changes.Where(c => c.Rule == next).Select(c => c.At).Distinct().ToArray())
                    if (!at.Any(a => Math.Abs(a - t) <= .15f)) { at.Add(t); times++; after[0] = after.GetValueOrDefault(0) + 1; }
            all.Add(new(r, times, total, from.Select(x => (x.Key, x.Value.Charges, x.Value.Hits)).OrderByDescending(x => x.Key != 0).ThenByDescending(x => x.Charges).ToList(), after.Select(x => (x.Key, x.Value)).OrderByDescending(x => x.Value).ToList(), at.OrderBy(t => t).ToArray()));
        }
        return all;
    }
}
