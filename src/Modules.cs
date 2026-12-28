using System.IO;

namespace LalaOverlay;

/// <summary>The modules of your character and the search of the best five.</summary>
public static class Modules
{
    public sealed record Effect(int Id, string Name, int Index, int[] Score);
    /// <summary>A module: its parts are effect index and points.</summary>
    public sealed record Module(long Uuid, int Config, (int Effect, int Points)[] Parts) 
    {
        public int Sum => Parts.Sum(p => p.Points);
        /// <summary>1 attack, 2 support, 3 guard.</summary>
        public int Role => Config / 100 % 10;
        /// <summary>1 rare, 2 epic, 3 legendary, 4 the special legendary (EXT).</summary>
        public int Rank => Config % 100;
        /// <summary>As the game calls it.</summary>
        public string GameName => (Rank >= 4 ? "EXT - Excellent " : Rank == 3 ? "Excellent " : Rank == 2 ? "Advanced " : "Basic ") + (Role == 1 ? "Attack" : Role == 2 ? "Support" : "Guard") + " Module";
    }
    public enum Want { None, Must, Try, Have, Ignore }
    /// <summary>What goes first in the options: the score, the points, or what is tried in the order of the list.</summary>
    public enum First { Score, Points, List }
    public sealed record Goal(int Effect, Want Want, int Level);
    public sealed record Result(Module[] Set, int Score, int Points, int[] Totals);

    public static readonly int[] Steps = { 1, 4, 8, 12, 16, 20 };
    public static int LevelOf(int points) { int l = 0; while (l < 6 && points >= Steps[l]) l++; return l; }
    public const int Worn = 5;

    static int[] link; static Effect[] effects;
    public static Effect[] Effects { get { Read(); return effects; } }
    static void Read()
    {
        if (effects != null) return;
        var l = new List<Effect>(); using var s = Pack.Open("Modulos.dat"); using var r = new StreamReader(s);
        for (string x; (x = r.ReadLine()) != null;)
        {
            var p = x.Split('\t');
            if (p[0] == "L") link = p[1].Split(',').Select(int.Parse).ToArray();
            else if (p[0] == "E") l.Add(new(int.Parse(p[1]), p[2], l.Count, p[3].Split(',').Select(int.Parse).ToArray()));
        }
        effects = l.ToArray();
    }
    public static int IndexOf(int id) => Array.FindIndex(Effects, e => e.Id == id);
    static int Link(int points) => link[Math.Min(points, link.Length - 1)];

    /// <summary>What a set gives: ability score, points in all and by effect.</summary>
    public static Result Measure(IEnumerable<Module> set)
    {
        Read(); var a = set.ToArray(); var t = new int[effects.Length]; foreach (var m in a) foreach (var (e, p) in m.Parts) t[e] += p;
        int sum = t.Sum(), score = Link(sum); for (int i = 0; i < t.Length; i++) if (LevelOf(t[i]) is > 0 and var l) score += effects[i].Score[l - 1];
        return new(a, score, sum, t);
    }
    /// <summary>Whether a set gives what was asked.</summary>
    public static bool Meets(Goal g, int[] totals) => g.Want switch { Want.Must or Want.Try => LevelOf(totals[g.Effect]) >= g.Level, Want.Have => totals[g.Effect] > 0, _ => true };

    /// <summary>Score and points of a set without what is not a priority: neither its levels nor its points count. Left: the points that go to it.</summary>
    public static (int Score, int Points, int Left) Useful(IEnumerable<Goal> goals, int[] totals)
    {
        Read(); var no = goals.Where(g => g.Want == Want.Ignore).Select(g => g.Effect).ToHashSet(); int score = 0, points = 0, left = 0;
        for (int i = 0; i < totals.Length; i++) if (no.Contains(i)) left += totals[i]; else { points += totals[i]; if (LevelOf(totals[i]) is > 0 and var l) score += effects[i].Score[l - 1]; }
        return (score + Link(points), points, left);
    }

    // What goes first weighs more than all of what goes second, and that more than the modules already worn (0 to 5):
    // by score, 1000 each and 6 a point; by points, 16000 each and 6 a score. A point missing of a must weighs more than any of it.
    const int Most = 128, Missing = 2_500_000;

    sealed class Table
    {
        public int[] E1, P1, E2, P2, E3, P3, Sum, Bonus; public long[][] V; public int[] L; public int N;
        public long Value(int[] t, int sum) { long s = L[sum]; for (int i = 0; i < V.Length; i++) s += V[i][t[i]]; return s; }
    }

    // The value of a set: its score and points without what is not a priority, less a lot for each point missing of what is a must and some for what is tried.
    // Between equals, the one with fewer changes.
    static Table Build(IReadOnlyList<Module> pool, IReadOnlyCollection<Goal> goals, HashSet<long> worn, First by)
    {
        bool byPoints = by == First.Points;
        int Unit = byPoints ? 6 : 1000, each = byPoints ? 16000 : 6, Trying = byPoints ? 5 * each : 60 * Unit;
        Read(); int n = effects.Length; var t = new Table { N = pool.Count, V = new long[n + 1][], L = new int[Most] };
        for (int p = 0; p < Most; p++) t.L[p] = Link(p) * Unit;
        // By the list: a level of one that is tried weighs more than all the levels of those under it, and the last one more than any score. A must weighs more than all of them.
        var ranks = by == First.List ? goals.Where(g => g.Want == Want.Try).Select(g => g.Effect).ToList() : new(); int last = Math.Min(ranks.Count, 10); long must = Missing; for (int r = 0; r < last; r++) must = (r == 0 ? 1L << 23 : must) * 7;
        long Rank(int effect) { int at = ranks.IndexOf(effect); if (at < 0) return 0; long w = 1L << 23; for (int r = Math.Min(at, last - 1) + 1; r < last; r++) w *= 7; return w; }
        for (int i = 0; i <= n; i++)
        {
            var v = t.V[i] = new long[Most]; if (i == n) continue; // the last one is for modules with fewer than three effects
            var g = goals.FirstOrDefault(x => x.Effect == i);
            int need = g == null ? 0 : g.Want == Want.Have ? 1 : g.Want is Want.Must or Want.Try ? Steps[g.Level - 1] : 0; long rank = g?.Want == Want.Try ? Rank(i) : 0, cost = rank > 0 ? 0 : g?.Want == Want.Try ? Trying : must;
            for (int p = 0; p < Most; p++) v[p] = (g?.Want == Want.Ignore || LevelOf(p) == 0 ? 0 : effects[i].Score[LevelOf(p) - 1] * Unit) + (g?.Want == Want.Ignore ? -p : p * each) - Math.Max(0, need - p) * cost + (rank > 0 ? Math.Min(LevelOf(p), g.Level) * rank : 0);
        }
        int[] Make(Func<Module, int> f) => pool.Select(f).ToArray();
        t.E1 = Make(m => m.Parts.Length > 0 ? m.Parts[0].Effect : n); t.P1 = Make(m => m.Parts.Length > 0 ? m.Parts[0].Points : 0);
        t.E2 = Make(m => m.Parts.Length > 1 ? m.Parts[1].Effect : n); t.P2 = Make(m => m.Parts.Length > 1 ? m.Parts[1].Points : 0);
        t.E3 = Make(m => m.Parts.Length > 2 ? m.Parts[2].Effect : n); t.P3 = Make(m => m.Parts.Length > 2 ? m.Parts[2].Points : 0);
        var no = goals.Where(g => g.Want == Want.Ignore).Select(g => g.Effect).ToHashSet();
        t.Sum = Make(m => m.Parts.Where(p => !no.Contains(p.Effect)).Sum(p => p.Points)); t.Bonus = Make(m => worn.Contains(m.Uuid) ? 1 : 0);
        return t;
    }

    /// <summary>From one set, changes one or two modules while that improves it.</summary>
    static long Climb(Table t, int[] c, int blocked, CancellationToken stop)
    {
        int k = c.Length, n = t.N; var tot = new int[t.V.Length]; int sum = 0, bonus = 0; var used = new bool[n];
        void Put(int m, int sign) { tot[t.E1[m]] += sign * t.P1[m]; tot[t.E2[m]] += sign * t.P2[m]; tot[t.E3[m]] += sign * t.P3[m]; sum += sign * t.Sum[m]; bonus += sign * t.Bonus[m]; used[m] = sign > 0; }
        // The effects of one module are all different, so each one is looked at on its own.
        long With(int m, long free) => free + t.V[t.E1[m]][tot[t.E1[m]] + t.P1[m]] - t.V[t.E1[m]][tot[t.E1[m]]] + t.V[t.E2[m]][tot[t.E2[m]] + t.P2[m]] - t.V[t.E2[m]][tot[t.E2[m]]] + t.V[t.E3[m]][tot[t.E3[m]] + t.P3[m]] - t.V[t.E3[m]][tot[t.E3[m]]] + t.L[sum + t.Sum[m]] + t.Bonus[m];
        long Free() { long s = bonus; for (int i = 0; i < t.V.Length; i++) s += t.V[i][tot[i]]; return s; } // without the link of the total
        foreach (int m in c) Put(m, 1);
        long best = Free() + t.L[sum];
        for (bool up = true; up && !stop.IsCancellationRequested;)
        {
            up = false;
            for (int i = 0; i < k; i++)
            {
                int old = c[i], take = old; Put(old, -1); long free = Free();
                for (int m = 0; m < n; m++) if (!used[m] && m != blocked) { long v = With(m, free); if (v > best) { best = v; take = m; } }
                c[i] = take; Put(take, 1); if (take != old) up = true;
            }
            if (up) continue;
            for (int i = 0; i < k && !up; i++) for (int j = i + 1; j < k && !up; j++)
            {
                int a = c[i], b = c[j], x = a, y = b; Put(a, -1); Put(b, -1);
                for (int p = 0; p < n; p++)
                {
                    if (used[p] || p == blocked) continue;
                    Put(p, 1); long free = Free();
                    for (int q = p + 1; q < n; q++) if (!used[q] && q != blocked) { long v = With(q, free); if (v > best) { best = v; x = p; y = q; } }
                    Put(p, -1);
                }
                c[i] = x; c[j] = y; Put(x, 1); Put(y, 1); if (x != a || y != b) up = true;
            }
        }
        return best;
    }

    static (long Value, int[] Set) Search(Table t, int[] seed, int blocked, int starts, CancellationToken stop)
    {
        int k = Math.Min(Worn, t.N - (blocked >= 0 ? 1 : 0)); var best = (Value: long.MinValue, Set: Array.Empty<int>()); var gate = new object();
        // Half of the processor at most, and below the game.
        int lanes = Math.Clamp(Environment.ProcessorCount / 2, 1, 6), next = -1;
        var threads = Enumerable.Range(0, lanes).Select(_ => new Thread(() =>
        {
            for (int s; (s = Interlocked.Increment(ref next)) < starts && !stop.IsCancellationRequested;)
            {
                var r = new Random(1000 + s); var c = s == 0 && seed != null ? seed.Where(m => m != blocked).ToList() : new List<int>();
                while (c.Count < k) { int m = r.Next(t.N); if (m != blocked && !c.Contains(m)) c.Add(m); }
                var a = c.ToArray(); long v = Climb(t, a, blocked, stop); Array.Sort(a);
                lock (gate) if (v > best.Value || v == best.Value && a.AsSpan().SequenceCompareTo(best.Set) < 0) best = (v, a);
            }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToList();
        threads.ForEach(x => x.Start()); threads.ForEach(x => x.Join());
        return best;
    }

    // Two sets that reach the same levels, but for the small ones, are the same option.
    static ulong Shape(int[] totals, int n) { ulong h = 14695981039346656037; for (int i = 0; i < n; i++) { int l = LevelOf(totals[i]); h = (h ^ (ulong)(l >= 3 ? l : 0)) * 1099511628211; } return h; }

    /// <summary>The best sets around some already found: changes one or two modules of each one, the best first, and keeps the best of each kind.</summary>
    static List<(long Value, int[] Set)> Around(Table t, IEnumerable<int[]> from, int want, CancellationToken stop)
    {
        int effectsN = t.V.Length - 1; var kinds = new Dictionary<ulong, (long Value, int[] Set)>(); var gate = new object(); long floor = long.MinValue;
        void Offer(long value, int[] set, int[] totals)
        {
            var key = Shape(totals, effectsN);
            lock (gate)
            {
                if (kinds.TryGetValue(key, out var has) && has.Value >= value) return;
                kinds[key] = (value, (int[])set.Clone());
                if (kinds.Count > want * 6) { foreach (var x in kinds.OrderByDescending(x => x.Value.Value).Skip(want * 2).Select(x => x.Key).ToList()) kinds.Remove(x); floor = kinds.Values.Min(x => x.Value); }
            }
        }
        int[] Totals(int[] s) { var tot = new int[t.V.Length]; foreach (int m in s) { tot[t.E1[m]] += t.P1[m]; tot[t.E2[m]] += t.P2[m]; tot[t.E3[m]] += t.P3[m]; } return tot; }
        foreach (var s in from) { var tot = Totals(s); Offer(t.Value(tot, s.Sum(m => t.Sum[m])) + s.Sum(m => t.Bonus[m]), s, tot); }
        var done = new HashSet<string>(); int lanes = Math.Clamp(Environment.ProcessorCount / 2, 1, 6);
        for (int round = 0; round < 6 && !stop.IsCancellationRequested; round++)
        {
            List<int[]> next; lock (gate) next = kinds.Values.OrderByDescending(x => x.Value).Take(want).Select(x => x.Set).Where(s => done.Add(string.Join(",", s.OrderBy(m => m)))).Take(lanes * 2).ToList();
            if (next.Count == 0) break;
            int at = -1; var threads = Enumerable.Range(0, lanes).Select(_ => new Thread(() =>
            {
                for (int w; (w = Interlocked.Increment(ref at)) < next.Count && !stop.IsCancellationRequested;)
                {
                    var c = next[w]; int k = c.Length; var tot = Totals(c); int sum = c.Sum(m => t.Sum[m]), bonus = c.Sum(m => t.Bonus[m]); var used = new HashSet<int>(c);
                    void Put(int m, int sign) { tot[t.E1[m]] += sign * t.P1[m]; tot[t.E2[m]] += sign * t.P2[m]; tot[t.E3[m]] += sign * t.P3[m]; sum += sign * t.Sum[m]; bonus += sign * t.Bonus[m]; }
                    long Free() { long s = bonus; for (int i = 0; i < t.V.Length; i++) s += t.V[i][tot[i]]; return s; }
                    long With(int m, long free) => free + t.V[t.E1[m]][tot[t.E1[m]] + t.P1[m]] - t.V[t.E1[m]][tot[t.E1[m]]] + t.V[t.E2[m]][tot[t.E2[m]] + t.P2[m]] - t.V[t.E2[m]][tot[t.E2[m]]] + t.V[t.E3[m]][tot[t.E3[m]] + t.P3[m]] - t.V[t.E3[m]][tot[t.E3[m]]] + t.L[sum + t.Sum[m]] + t.Bonus[m];
                    var set = (int[])c.Clone();
                    // Changing two covers changing one: the second may be the same one that was there.
                    for (int i = 0; i < k; i++) for (int j = i + 1; j < k; j++)
                    {
                        int x = c[i], y = c[j]; Put(x, -1); Put(y, -1);
                        for (int p = 0; p < t.N; p++)
                        {
                            if (used.Contains(p) && p != x && p != y) continue;
                            Put(p, 1); long free = Free();
                            for (int q = p + 1; q < t.N; q++)
                            {
                                long v = With(q, free); if (v <= Volatile.Read(ref floor) || used.Contains(q) && q != x && q != y) continue;
                                Put(q, 1); set[i] = p; set[j] = q; Offer(v, set, tot); Put(q, -1);
                            }
                            Put(p, -1);
                        }
                        set[i] = x; set[j] = y; Put(x, 1); Put(y, 1);
                    }
                }
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToList();
            threads.ForEach(x => x.Start()); threads.ForEach(x => x.Join());
        }
        return kinds.Values.OrderByDescending(x => x.Value).Take(want).ToList();
    }

    /// <summary>For ordering by the list: the level reached of each one that is tried, up to the one asked, from the first to the last.</summary>
    public static string Reached(IEnumerable<Goal> goals, int[] totals) => string.Concat(goals.Where(g => g.Want == Want.Try).Select(g => Math.Min(LevelOf(totals[g.Effect]), g.Level)));
    /// <summary>Points missing of what is a must.</summary>
    public static int Short(IEnumerable<Goal> goals, int[] totals) => goals.Sum(g => g.Want == Want.Must ? Math.Max(0, Steps[g.Level - 1] - totals[g.Effect]) : g.Want == Want.Have && totals[g.Effect] == 0 ? 1 : 0);
    /// <summary>The sets that best meet the goals; each one reaches other levels than the rest. In order: what comes closest to what is a must, then by score or by points as they are shown, then the other of the two and then the one with fewer changes.</summary>
    public static List<Result> Find(IReadOnlyList<Module> pool, IReadOnlyCollection<Goal> goals, IEnumerable<long> wornNow, CancellationToken stop = default, int starts = 256, int want = 300, First by = First.Score)
    {
        bool byPoints = by == First.Points, byList = by == First.List && goals.Any(g => g.Want == Want.Try); if (by == First.List && !byList) by = First.Score;
        var res = new List<Result>(); if (pool.Count == 0) return res;
        var worn = wornNow.ToHashSet(); var t = Build(pool, goals, worn, by);
        var wear = Enumerable.Range(0, pool.Count).Where(i => worn.Contains(pool[i].Uuid)).Take(Worn).ToArray();
        if (byList) wear = Search(Build(pool, goals, worn, First.Score), wear, -1, starts / 4, stop).Set; // a good place to start from
        var first = Search(t, wear, -1, starts, stop); var more = new List<int[]> { first.Set };
        if (pool.Count > Worn) foreach (int m in first.Set) more.Add(Search(t, first.Set, m, starts / 4, stop).Set);
        // The highest one that has what is a must, whatever is tried: it goes first, so it has to be there.
        int[] top = null; if (!byList && goals.Any(g => g.Want == Want.Try)) more.Add(top = Search(Build(pool, goals.Where(g => g.Want != Want.Try).ToList(), worn, by), first.Set, -1, starts, stop).Set);
        foreach (var (_, s) in Around(t, more, want, stop)) res.Add(Measure(s.Select(i => pool[i])));
        if (top != null && Measure(top.Select(i => pool[i])) is var high && !res.Any(r => r.Score == high.Score && r.Points == high.Points)) res.Add(high);
        // Those that have all that is a must; if none has it, only the closest ones.
        var full = res.Where(r => Short(goals, r.Totals) == 0).ToList(); if (full.Count > 0) res = full; else res = res.OrderBy(r => Short(goals, r.Totals)).Take(30).ToList();
        return res.OrderBy(r => Short(goals, r.Totals)).ThenByDescending(r => byList ? Reached(goals, r.Totals) : "", StringComparer.Ordinal).ThenByDescending(r => Useful(goals, r.Totals) is var u && byPoints ? u.Points : u.Score).ThenByDescending(r => Useful(goals, r.Totals) is var u && byPoints ? u.Score : u.Points).ThenBy(r => Useful(goals, r.Totals).Left).ThenBy(r => r.Set.Count(m => !worn.Contains(m.Uuid))).Take(want).ToList();
    }

    /// <summary>Test: the best value trying every set. Only for small bags.</summary>
    static long Every(Table t, Dictionary<ulong, long> kinds = null)
    {
        int n = t.N; long best = long.MinValue; var tot = new int[t.V.Length]; int sum = 0, bonus = 0;
        void Go(int from, int left)
        {
            if (left == 0) { long v = t.Value(tot, sum) + bonus; best = Math.Max(best, v); if (kinds != null) { var h = Shape(tot, t.V.Length - 1); if (!kinds.TryGetValue(h, out long had) || had < v) kinds[h] = v; } return; }
            for (int m = from; m <= n - left; m++)
            {
                tot[t.E1[m]] += t.P1[m]; tot[t.E2[m]] += t.P2[m]; tot[t.E3[m]] += t.P3[m]; sum += t.Sum[m]; bonus += t.Bonus[m];
                Go(m + 1, left - 1);
                tot[t.E1[m]] -= t.P1[m]; tot[t.E2[m]] -= t.P2[m]; tot[t.E3[m]] -= t.P3[m]; sum -= t.Sum[m]; bonus -= t.Bonus[m];
            }
        }
        Go(0, Worn); return best;
    }

    /// <summary>One line per module: uuid, item, 1 if worn, effect:points and the slot where it is worn.</summary>
    public static (List<Module> All, List<long> Worn) Load(string file) { var (all, worn, _) = LoadAll(file); return (all, worn); }
    public static (List<Module> All, List<long> Worn, Dictionary<int, long> Slots) LoadAll(string file)
    {
        var slots = new Dictionary<int, long>(); var all = new List<Module>(); var worn = new List<long>();
        foreach (var line in File.ReadAllLines(file))
        {
            var x = line.Split('\t'); if (x.Length < 4) continue; long u = long.Parse(x[0]);
            all.Add(new(u, int.Parse(x[1]), x[3].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(':')).Select(p => (IndexOf(int.Parse(p[0])), int.Parse(p[1]))).Where(p => p.Item1 >= 0).ToArray()));
            if (x[2] != "0") worn.Add(u); if (x.Length > 4 && int.TryParse(x[4], out int slot)) slots[slot] = u;
        }
        return (all, worn, slots);
    }
    public static void Save(string file, List<Module> all, List<long> worn, Dictionary<int, long> slots = null) => File.WriteAllLines(file, all.Select(m => string.Join("\t", m.Uuid, m.Config, worn.Contains(m.Uuid) ? 1 : 0, string.Join(",", m.Parts.Select(p => $"{Effects[p.Effect].Id}:{p.Points}"))) + (slots?.FirstOrDefault(x => x.Value == m.Uuid) is { Key: > 0 } s ? "\t" + s.Key : "")));

    /// <summary>Test: the options for a list, "must|try|have|no:name:level,...", before (by the whole score) and now.</summary>
    public static void TestList(string file, string list, string output)
    {
        var (all, worn) = Load(file); var goals = list.Split(',').Select(x => x.Split(':')).Select(x => new Goal(Effects.First(e => e.Name == x[1]).Index, x[0] == "must" ? Want.Must : x[0] == "try" ? Want.Try : x[0] == "have" ? Want.Have : Want.Ignore, x.Length > 2 ? int.Parse(x[2]) : 1)).ToList(); var o = new List<string>();
        foreach (var by in new[] { First.Score, First.Points, First.List }) { var clock = System.Diagnostics.Stopwatch.StartNew(); var now = Find(all, goals, worn, by: by); o.Add($"{clock.ElapsedMilliseconds} ms");
        foreach (var (name, l) in new[] { ("by whole", now.OrderByDescending(r => by == First.Points ? r.Points : r.Score).ToList()), ("now", now) }) { o.Add($"{name}, first {by}: {l.Count}"); foreach (var x in l.Take(6)) { var u = Useful(goals, x.Totals); o.Add($"  {x.Score}/{x.Points} useful {u.Score}/{u.Points} left {u.Left} reached {Reached(goals, x.Totals)} | " + string.Join(", ", x.Totals.Select((p, i) => (p, i)).Where(z => z.p > 0).OrderByDescending(z => z.p).Select(z => $"{Effects[z.i].Name} Lv{LevelOf(z.p)} ({z.p})"))); } } }
        File.WriteAllLines(output, o);
    }

    /// <summary>Test: the search against every set in small bags, and the whole bag with several requests.</summary>
    public static void Test(string file, string output)
    {
        if (file.EndsWith(".bin")) { World.SaveMine = false; var (a, w) = World.ModulesOf(File.ReadAllBytes(file)); Save(output, a, w); return; } // the character message of a recording
        var (all, worn) = Load(file); var o = new List<string>(); int E(string n) => Effects.First(e => e.Name == n).Index;
        var now = Measure(all.Where(m => worn.Contains(m.Uuid))); o.Add($"worn {now.Score} {now.Points}");
        var cases = new Dictionary<string, Goal[]>
        {
            ["score"] = Array.Empty<Goal>(),
            ["mix"] = new Goal[] { new(E("Agility Boost"), Want.Must, 6), new(E("DMG Stack"), Want.Must, 6), new(E("Elite Strike"), Want.Try, 6), new(E("Life Wave"), Want.Have, 0), new(E("Armor"), Want.Ignore, 0), new(E("Resistance"), Want.Ignore, 0), new(E("Healing Boost"), Want.Ignore, 0), new(E("Healing Enhance"), Want.Ignore, 0) },
            ["yours"] = new Goal[] { new(E("DMG Stack"), Want.Must, 6), new(E("Life Wave"), Want.Must, 6), new(E("Strength Boost"), Want.Try, 6), new(E("Elite Strike"), Want.Try, 6) },
            ["impossible"] = new Goal[] { new(E("Agility Boost"), Want.Must, 6), new(E("DMG Stack"), Want.Must, 6), new(E("Elite Strike"), Want.Must, 6), new(E("Life Wave"), Want.Must, 6) },
        };
        foreach (var by in new[] { First.Score, First.Points, First.List }) foreach (var (kind, goals) in cases)
        {
            bool byPoints = by == First.Points; string name = by.ToString().ToLowerInvariant() + " " + kind;
            int good = 0, tops = 0; const int bags = 8;
            for (int s = 0; s < bags; s++)
            {
                var r = new Random(s); var bag = all.OrderBy(_ => r.Next()).Take(34).ToList(); var t = Build(bag, goals, worn.ToHashSet(), by);
                var kinds = new Dictionary<ulong, long>(); if (Search(t, null, -1, 64, default).Value == Every(t, kinds)) good++;
                var list = Around(t, new[] { Search(t, null, -1, 64, default).Set }, 30, default).Select(x => x.Value).ToList(); var real = kinds.Values.OrderByDescending(v => v).Take(30).ToList(); tops += list.Zip(real).Count(x => x.First == x.Second);
            }
            o.Add($"{name}: {good}/{bags} small bags equal to trying every set; {tops}/{bags * 30} of the lists of 30");
            foreach (int starts in new[] { 64, 256 })
            {
                var w = System.Diagnostics.Stopwatch.StartNew(); var res = Find(all, goals, worn, default, starts, 30, by);
                o.Add($"{name} starts {starts}: {w.ElapsedMilliseconds} ms, {res.Count} options, last {res[^1].Score} {res[^1].Points}, in order {res.Zip(res.Skip(1)).Count(x => Short(goals, x.First.Totals) < Short(goals, x.Second.Totals) || Short(goals, x.First.Totals) == Short(goals, x.Second.Totals) && (byPoints ? (x.First.Points, x.First.Score) : (x.First.Score, x.First.Points)).CompareTo(byPoints ? (x.Second.Points, x.Second.Score) : (x.Second.Score, x.Second.Points)) >= 0)}/{res.Count - 1}");
                foreach (var x in res.Take(kind == "yours" ? 30 : 6)) o.Add($"  {x.Score} {x.Points} changes {x.Set.Count(m => !worn.Contains(m.Uuid))} met {string.Join("", goals.Select(g => Meets(g, x.Totals) ? "1" : "0"))} | {string.Join(", ", x.Totals.Select((p, i) => (p, i)).Where(z => z.p > 0).OrderByDescending(z => z.p).Select(z => Effects[z.i].Name + " " + z.p))}");
            }
        }
        // How many there are when asking for more.
        foreach (bool byPoints in new[] { false, true }) foreach (var (kind, goals) in cases) foreach (int want in new[] { 30, 300 })
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); var res = Find(all, goals, worn, default, 256, want, byPoints ? First.Points : First.Score); long ms = w.ElapsedMilliseconds; int least = res.Min(r => Short(goals, r.Totals));
            o.Add($"long {(byPoints ? "points" : "score")} {kind} {want}: {ms} ms, {res.Count} options, {res.Count(r => Short(goals, r.Totals) == least)} as close as the best to the must, first {res[0].Score}/{res[0].Points}, 30th {res[Math.Min(29, res.Count - 1)].Score}/{res[Math.Min(29, res.Count - 1)].Points}, last {res[^1].Score}/{res[^1].Points}; at least what is worn {res.Count(r => Short(goals, r.Totals) == least && (byPoints ? r.Points >= now.Points : r.Score >= now.Score))}; the highest without what is tried {string.Join("/", Find(all, goals.Where(g => g.Want != Want.Try).ToList(), worn, default, 256, 1, byPoints ? First.Points : First.Score).Take(1).SelectMany(h => new[] { h.Score, h.Points }))}; first three try " + string.Join(" ; ", res.Take(3).Select(r => string.Join(",", goals.Where(g => g.Want == Want.Try).Select(g => LevelOf(r.Totals[g.Effect]))))));
        }
        File.WriteAllLines(output, o);
    }
}

public partial class World
{
    List<Modules.Module> myModules; List<long> myWorn = new(); long modulesOf = -1, fullOf; int modulesTurn; DateTime modulesAt;
    readonly Dictionary<int, long> mySlots = new(); // slot -> module worn; empty if not known
    /// <summary>Whether the game has sent the whole list since Lala is open: from then on each change is followed and it is always up to date.</summary>
    public bool ModulesFollowed { get { lock (gate) return fullOf != 0 && fullOf == modulesOf; } }
    /// <summary>Test: how the list kept change by change compares with each whole one the game sends.</summary>
    public static List<string> FollowTest;
    /// <summary>When the game last sent them, whether or not they had changed.</summary>
    public DateTime ModulesAt { get { lock (gate) return modulesAt; } }
    /// <summary>Your modules, the ones you wear and a number that changes when they do. Before entering the game, the last ones seen.</summary>
    public (List<Modules.Module> All, List<long> Worn, int Turn) MyModules { get { lock (gate) { if (modulesOf != me) LoadModules(); return (myModules, myWorn, modulesTurn); } } }
    /// <summary>Test: a file to read instead of yours.</summary>
    public static string ModulesFrom;
    /// <summary>Test: the modules in a recorded character message.</summary>
    public static (List<Modules.Module>, List<long>) ModulesOf(byte[] message) { var w = new World(); var r = new Pb(message); while (r.Next()) if (r.Field == 1) w.OnMyCharacter(r.Payload); return (w.myModules ?? new(), w.myWorn); }
    static string ModulesFolder => Path.GetDirectoryName(MineFile(0));

    void LoadModules()
    {
        modulesOf = me; modulesTurn++; myModules = null; myWorn = new(); modulesAt = default; mySlots.Clear();
        try
        {
            var f = ModulesFrom ?? (me != 0 ? Path.Combine(ModulesFolder, $"mis-modulos-{me}.txt") : new DirectoryInfo(ModulesFolder).GetFiles("mis-modulos-*.txt").OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault()?.FullName);
            if (f == null || !File.Exists(f)) f = Path.Combine(AppContext.BaseDirectory, "modulos-ejemplo.txt"); // only in test copies
            if (File.Exists(f)) { var (all, worn, slots) = Modules.LoadAll(f); if (all.Count > 0) { myModules = all; myWorn = worn; foreach (var (s, u) in slots) mySlots[s] = u; modulesAt = File.GetLastWriteTime(f); } }
        }
        catch (Exception) { myModules = null; } // damaged or missing: changing maps writes it again
    }

    // ItemPackage: package 5 are the modules; each item has {1 uuid, 2 item, 21 -> 1* {1 effect, 2 points}}. Field 57 -> 1 map slot -> uuid: the ones worn.
    void ReadModules(ReadOnlySpan<byte> packages, ReadOnlySpan<byte> equipped, long owner)
    {
        var all = new List<Modules.Module>(); var worn = new List<long>(); var slots = new Dictionary<int, long>(); var r = new Pb(packages);
        while (r.Next())
        {
            if (r.Field != 1) continue;
            long key = 0; var e = new Pb(r.Payload); while (e.Next()) if (e.Field == 1) key = e.Num;
            if (key != 5) continue;
            var q = new Pb(Value(r.Payload));
            while (q.Next())
            {
                if (q.Field != 4) continue;
                var it = new Pb(Value(q.Payload)); long uuid = 0; int config = 0; ReadOnlySpan<byte> parts = default;
                while (it.Next()) { if (it.Field == 1) uuid = it.Num; else if (it.Field == 2) config = (int)it.Num; else if (it.Field == 21) parts = it.Payload; }
                if (uuid == 0 || parts.Length == 0) continue;
                var l = new List<(int, int)>(); var p = new Pb(parts);
                while (p.Next())
                {
                    if (p.Field != 1) continue;
                    int id = 0, points = 0; var x = new Pb(p.Payload); while (x.Next()) { if (x.Field == 1) id = (int)x.Num; else if (x.Field == 2) points = (int)x.Num; }
                    if (Modules.IndexOf(id) is >= 0 and var i && points is > 0 and <= 20) l.Add((i, points));
                }
                if (l.Count > 0) all.Add(new(uuid, config, l.Take(3).ToArray()));
            }
        }
        var w = new Pb(equipped);
        while (w.Next()) if (w.Field == 1) { int slot = 0; long u = 0; var x = new Pb(w.Payload); while (x.Next()) if (x.Field == 1) slot = (int)x.Num; else if (x.Field == 2) u = x.Num; if (u != 0) { worn.Add(u); slots[slot] = u; } }
        if (all.Count == 0) return;
        if (FollowTest != null && fullOf == owner && myModules != null)
        {
            static HashSet<string> Key(IEnumerable<Modules.Module> l) => l.Select(m => $"{m.Uuid}|{m.Config}|{string.Join(",", m.Parts.Order())}").ToHashSet();
            FollowTest.Add($"{myModules.Count} {all.Count} {(Key(myModules).SetEquals(Key(all)) ? "same" : "DIFFERENT")} worn {(mySlots.OrderBy(x => x.Key).SequenceEqual(slots.OrderBy(x => x.Key)) && myWorn.ToHashSet().SetEquals(worn) ? "same" : "DIFFERENT")} changes {followed}"); followed = 0;
        }
        fullOf = owner; mySlots.Clear(); foreach (var (s, u) in slots) mySlots[s] = u;
        modulesAt = DateTime.Now;
        bool same = modulesOf == owner && myModules != null && all.Count == myModules.Count && all.Select(m => m.Uuid).ToHashSet().SetEquals(myModules.Select(m => m.Uuid)) && all.Sum(m => m.Sum) == myModules.Sum(m => m.Sum);
        if (same && worn.SequenceEqual(myWorn))
        {
            SaveModules(); return;
        }
        modulesOf = owner; if (!same) myModules = all; myWorn = worn; modulesTurn++; SaveModules();
    }
    void SaveModules()
    {
        if (SaveMine) try { Directory.CreateDirectory(ModulesFolder); Modules.Save(Path.Combine(ModulesFolder, $"mis-modulos-{modulesOf}.txt"), myModules, myWorn, mySlots); File.SetLastWriteTime(Path.Combine(ModulesFolder, $"mis-modulos-{modulesOf}.txt"), modulesAt); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException) { }
    }

    // What changes in your character, as the game sends it: whole numbers of 4 bytes. A part is -2, its size, what is inside and -3.
    // A map is how many are added, removed and updated, and then each one: its key and, unless it is removed, its value.
    int followed;
    void OnMyChanges(ReadOnlySpan<byte> d)
    {
        if (me == 0) return; if (modulesOf != me) { if (!SaveMine) return; LoadModules(); } if (myModules == null) return;
        var r = new Pb(d); ReadOnlySpan<byte> b = default; while (r.Next()) if (r.Field == 1) b = r.Payload;
        bool bag = false, wear = false, put = false;
        try
        {
            int at = 0; if (Int(b, ref at) != -2) return; at += 4;
            while (Int(b, ref at) is var field && field != -3)
            {
                if (Int(b, ref at) != -2) return; // only a loose number: nothing after it can be told apart
                int size = Int(b, ref at), end = at + size; if (size < 0) return;
                if (field == 7) bag |= ChangeBag(b[at..end]); else if (field == 57) wear |= ChangeWorn(b[at..end], ref put);
                at = end + 4;
            }
        }
        catch (ArgumentOutOfRangeException) { } // another shape: the next whole list puts it right
        if (!bag && !wear) return;
        modulesTurn++; followed++; if (bag || put) SaveModules();
    }
    static int Int(ReadOnlySpan<byte> b, ref int at) { int v = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(b.Slice(at, 4)); at += 4; return v; }
    static long Long(ReadOnlySpan<byte> b, ref int at) { long v = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(b.Slice(at, 8)); at += 8; return v; }

    bool ChangeBag(ReadOnlySpan<byte> b)
    {
        int at = 0; if (Int(b, ref at) != 1) return false; int add = Int(b, ref at); if (add < 0) return false; int gone = Int(b, ref at), more = Int(b, ref at); bool any = false;
        for (int i = 0; i < add + gone + more; i++)
        {
            int key = Int(b, ref at); if (i >= add && i < add + gone) continue;
            at += 4; int size = Int(b, ref at); if (key == 5) any |= ChangeItems(b.Slice(at, size)); at += size + 4;
        }
        return any;
    }
    bool ChangeItems(ReadOnlySpan<byte> b)
    {
        int at = 0, f; while ((f = Int(b, ref at)) is > 0 and < 4) at += 4; if (f != 4) return false; // before the items, three plain numbers
        int add = Int(b, ref at); if (add < 0) return false; int gone = Int(b, ref at), more = Int(b, ref at); var l = myModules.ToList(); bool any = false;
        for (int i = 0; i < add + gone + more; i++)
        {
            long uuid = Long(b, ref at); if (i >= add && i < add + gone) { any |= l.RemoveAll(m => m.Uuid == uuid) > 0; continue; }
            at += 4; int size = Int(b, ref at); var it = b.Slice(at, size); at += size + 4;
            var had = l.FirstOrDefault(m => m.Uuid == uuid); int config = had?.Config ?? 0, p = 0;
            if (Int(it, ref p) == 1) { p += 8; if (Int(it, ref p) == 2) config = Int(it, ref p); }
            if (config == 0 || PartsIn(it) is not { } parts) continue;
            l.RemoveAll(m => m.Uuid == uuid); l.Add(new(uuid, config, parts)); any = true;
        }
        if (any) myModules = l; return any;
    }
    // The effects of a new module: field 21, a list of effect and points. What goes before has fields of other sizes, so it is looked for by its shape.
    static (int, int)[] PartsIn(ReadOnlySpan<byte> b)
    {
        for (int i = b.Length - 28; i >= 0; i--)
        {
            int at = i; if (Int(b, ref at) != 21 || Int(b, ref at) != -2) continue;
            int size = Int(b, ref at); if (Int(b, ref at) != 1 || Int(b, ref at) != -1) continue;
            int n = Int(b, ref at); if (n is < 1 or > 3 || size != 12 + 8 * n || at + 8 * n > b.Length) continue;
            var l = new (int, int)[n]; bool good = true;
            for (int k = 0; k < n; k++) { int e = Modules.IndexOf(Int(b, ref at)), points = Int(b, ref at); good &= e >= 0 && points is > 0 and <= 20; l[k] = (e, points); }
            if (good) return l;
        }
        return null;
    }
    bool ChangeWorn(ReadOnlySpan<byte> b, ref bool put)
    {
        int at = 0; if (Int(b, ref at) != 1) return false; int add = Int(b, ref at); if (add < 0) return false; int gone = Int(b, ref at), more = Int(b, ref at);
        if (mySlots.Count == 0 && myWorn.Count > 0) return false; // it is not known which slot each one was in
        for (int i = 0; i < add + gone + more; i++) { int slot = Int(b, ref at); if (i >= add && i < add + gone) { mySlots.Remove(slot); continue; } long u = Long(b, ref at); if (u == 0) mySlots.Remove(slot); else { mySlots[slot] = u; put = true; } }
        myWorn = mySlots.OrderBy(x => x.Key).Select(x => x.Value).ToList(); return true;
    }
}
