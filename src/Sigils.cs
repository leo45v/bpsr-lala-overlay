using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The Thunder Sigils a Stormblade Iaido spent lately, which is what the Ultimate Slash hits with: 150% ATK for each one of the past 10 s (20 s with the factor X2); the game's text gives a most, but the real number is shown.
/// The game says how many each Dracoflash, Phantom Slash, Flash Strike and Raijin Dash spent, and when a Thunder Cut had all of them; how many one that was not full spent, it does not say.
/// It is the same for any player in sight.
/// </summary>
public static class Sigils
{
    /// <summary>Its number on a bar: not a buff of the game.</summary>
    public const int Id = 900000101, Most = 100, Usual = 80;
    public const string Icon = "stormblade/skill/weapon_tdl-01_ult_3879339252261768906.png";
    public const int Ult = 1728, PlainUlt = 1713, EndNode = 2200360, LongFactor = 3050550, Holds = 10, UltBack = 60;
    public static string Name => T("Cargas de la ulti (Iaido)", "Ultimate charges (Iaido)");
    /// <summary>Found by any of its names, in either language.</summary>
    const string Words = "cargas de la ulti (iaido) ultimate charges (iaido) ultimate slash thunder sigils stacks oblivion combo";
    /// <summary>Another one for a bar: how many the last ultimate had.</summary>
    public const int LastId = 900000102; public const string LastIcon = "buff/talent_passive_icon_dps_comboconversion_8610329451014759470.png";
    public static string LastName => T("Cargas usadas en la última ulti (Iaido)", "Charges used in the last ultimate (Iaido)");
    public static bool Ours(int id) => id is Id or LastId;
    public static TrackPanel.Cell LastCell(Tracking.Item it, Now s, bool bars, string who = null, System.Windows.Media.Color? color = null)
    {
        string name = bars && who != null ? $"{who} · {it.Shown}" : it.Shown, text = s.Used < 0 ? "–" : s.Used + (s.UsedMore ? "+" : "");
        return bars ? new(it.Icon, name, "", text, Math.Clamp(s.Used / (double)Most, .001, 1), false, false, false, false, who, color) : new(it.Icon, name, "", "", 0, false, s.Used < 0, false, false, who, color, Main: text);
    }

    /// <summary>An ultimate of a fight: the charges it had and what it did.</summary>
    public sealed record Cast(float At, int Count, bool AtLeast, long Damage, long Best);
    /// <summary>The charges behind a hit of the ultimate, for its big one (the small ones before it do not use them). Null: not one of those.</summary>
    public static string Behind(Cast[] casts, int skill, double at, long value)
    {
        if (skill != Ult || casts == null) return null; var c = casts.LastOrDefault(x => at >= x.At - .11); if (c == null || at >= c.At + Lands || value * 10 < c.Best) return null;
        string n = c.Count + (c.AtLeast ? "+" : ""); return T($"{n} CARGAS", $"{n} CHARGES");
    }
    const int Lands = 8;
    /// <summary>The ultimates of a fight, from what the meter keeps of it: also for the ones saved before this was shown.</summary>
    public static Cast[] Casts(Conditions.Sign[] signs, (float At, int Skill)[] pressed, Meter.HitMark[] log, int seen) =>
        pressed.Where(p => p.Skill == Ult).Select(p => p.At).OrderBy(at => at).Select(at =>
        {
            var hits = log.Where(h => h.Skill == Ult && h.At >= at - .11f && h.At < at + Lands).ToArray();
            // With the factor X2 it is several big blows one after another, and it counts 20 s: the blows say it even when the factor was not seen.
            var big = hits.Length == 0 ? hits : hits.Where(h => (long)h.Value * 10 >= hits.Max(x => (long)x.Value)).ToArray();
            int window = seen; if (big.Length > 2 && big.Max(h => h.At) - big.Min(h => h.At) > .12f) window = 20;
            var near = signs.Where(s => s.At <= at + .11f && at - s.At <= window && s.Stacks > 0).ToArray(); var full = near.Where(s => s.Buff == Conditions.Whole).Select(s => s.At).ToArray();
            bool more = pressed.Any(p => p.Skill == Cuts.Slash && p.At <= at && at - p.At <= window && !full.Any(f => Math.Abs(f - p.At) < .5f));
            return new Cast(at, near.Where(s => s.Buff is Conditions.Spent or LastId).Sum(s => (int)s.Stacks) + full.Length * Holds, more, hits.Sum(h => (long)h.Value), hits.Length == 0 ? 0 : hits.Max(h => (long)h.Value));
        }).ToArray();
    public static bool Found(string q) => q.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => Words.Contains(w, StringComparison.OrdinalIgnoreCase));

    /// <summary>Count: spent in the window. Atleast: a Thunder Cut that was not full is in it, so there are some more. UltAt: when the ultimate was last used (NaN: not seen).</summary>
    public readonly record struct Now(int Count, bool AtLeast, int Window, double UltAt, int Used = -1, bool UsedMore = false, double Left = double.NaN, int Then = 0, int Peak = 0)
    {
        public string Text => Count + (AtLeast ? "+" : "");
    }

    public sealed class Track
    {
        readonly List<(double At, int Count, bool Cut)> spent = new(); public double UltAt = double.NaN; int used = -1; bool usedMore;
        /// <summary>The ultimate: what it had is kept until the next one.</summary>
        public void Used(double at, int window) { UltAt = at; Blows = 0; var n = At(at, window); (used, usedMore) = (n.Count, n.AtLeast); }
        /// <summary>Its blows said that it counts more seconds than it was thought.</summary>
        public void Recount(int window) { var n = At(UltAt, window); (used, usedMore) = (n.Count, n.AtLeast); }
        /// <summary>The blows seen of the last one: 1 the big one, 2 the ones that follow it with the factor X2.</summary>
        public int Blows;
        void Add(double at, int count, bool cut) { spent.RemoveAll(s => at - s.At > 46 || s.At > at + 1); spent.Add((at, count, cut)); }
        public void Spend(double at, int count) { if (count > 0) Add(at, Math.Min(count, 20), false); }
        /// <summary>A Thunder Cut: how much it spent comes right after, if it had all of them.</summary>
        public void Cut(double at) => Add(at, 0, true);
        public void Whole(double at, int all)
        {
            int k = spent.FindLastIndex(s => s.Cut); if (k >= 0 && at - spent[k].At < .5) { spent[k] = (spent[k].At, all, true); return; }
            Add(at, all, true);
        }
        public Now At(double now, int window)
        {
            int n = 0; bool more = false; foreach (var s in spent) if (now - s.At <= window && s.At <= now + .5) { n += s.Count; more |= s.Cut && s.Count == 0; }
            // What is next to run out, what will be left a little after it if nothing else is spent, and the most there was in this while.
            double first = double.NaN; foreach (var s in spent) if (s.Count > 0 && now - s.At <= window && s.At <= now + .5 && !(s.At >= first)) first = s.At;
            int then = 0, peak = n; foreach (var s in spent) if (s.At > first + Ahead && s.At <= now + .5) then += s.Count;
            foreach (var p in spent)
            {
                if (now - p.At > window || p.At > now) continue;
                int had = 0; foreach (var s in spent) if (s.At <= p.At && p.At - s.At <= window) had += s.Count;
                peak = Math.Max(peak, had);
            }
            return new(n, more, window, UltAt, used, usedMore, Math.Max(0, first + window - now), then, peak);
        }
    }

    /// <summary>The guide: seconds after the first loss that it looks at (what the big blow takes to land, and a little more), and from how many seconds before it is the moment.</summary>
    public const double Ahead = 3, Soon = 6;
    public const string Gray = "#AAB0BA", Green = "#6EE7A0", Yellow = "#FFD148", Orange = "#FF9A3C", Red = "#FF6058";
    /// <summary>When to use the ultimate. Gray: gathering, or it is not back; green: enough, with time to spare; yellow: now, before they run out; orange: some were lost, still good; red: too many were.</summary>
    public static string Tone(Now s, int enough, double back)
    {
        if (back > 0 || s.Count == 0 || enough <= 1 || s.Peak < enough) return Gray;
        double kept = s.Count / (double)s.Peak;
        return kept < .7 ? Red : kept < .85 ? Orange : s.Left > Soon ? Green : Yellow;
    }
    /// <summary>Made-up ones, to see each color in the settings.</summary>
    public static Now Example(int k) => ((k + FirstExample) % 5) switch { 0 => new(380, false, 20, 0, -1, false, 5, 292, 380), 1 => new(330, false, 20, 0, -1, false, 9, 242, 330), 2 => new(54, false, 20, 0, -1, false, 16, 6, 54), 3 => new(314, false, 20, 0, -1, false, .4, 226, 380), _ => new(226, false, 20, 0, -1, false, .2, 138, 380) };
    public static int FirstExample;

    /// <summary>"5s→292": the next ones run out in 5 s, and a little later 292 are left if nothing else is spent.</summary>
    public static string Guide(Now s) => s.Count == 0 || double.IsNaN(s.Left) ? "" : (s.Left >= 1.95 ? $"{Math.Round(s.Left):0}" : s.Left.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) + $"s→{s.Then}";

    /// <summary>How it looks on a bar. Back: seconds until the ultimate is back (0: ready or not known); about: only a guess, the game does not send other players' cooldowns.</summary>
    public static TrackPanel.Cell Cell(Tracking.Item it, Now s, double back, bool about, bool bars, string who = null, System.Windows.Media.Color? color = null)
    {
        string wait = back > 0 && it.ShowsUlt ? (about ? "~" : "") + Tracking.Seconds(back) : "";
        if (it.Guides)
        {
            string tone = Tone(s, it.Charges, back), guide = Guide(s), shortly = it.Alias != "" ? it.Alias : T("Cargas", "Charges"), named = !bars ? it.Shown : who != null ? $"{who} · {shortly}" : shortly; bool now = tone == Yellow;
            double full = s.Peak == 0 ? 0 : Math.Min(s.Count / (double)s.Peak, double.IsNaN(s.Left) ? 0 : 1 - s.Left / s.Window);
            return bars ? new(it.Icon, named, "", (wait == "" ? "" : wait + "   ") + s.Text + (guide == "" ? "" : "   " + guide), Math.Clamp(full, .001, 1), false, false, now, false, who, color, Tone: tone)
                : new(it.Icon, named, wait, guide, 0, false, s.Count == 0, now, false, who, color, Main: s.Text, Tone: tone, Wide: true);
        }
        bool enough = it.Charges > 1 && s.Count >= it.Charges && back <= 0; string name = bars && who != null ? $"{who} · {it.Shown}" : it.Shown;
        return bars ? new(it.Icon, name, "", (wait == "" ? "" : wait + "   ") + s.Text, Math.Clamp(s.Count / (double)Most, .001, 1), false, false, enough, false, who, color)
            : new(it.Icon, name, "", wait, 0, false, s.Count == 0, enough, false, who, color, Main: s.Text);
    }
}

public partial class World
{
    readonly Dictionary<long, Sigils.Track> sigils = new();
    bool appearing;
    void NoteSigils(Entity e, int buff, int stacks)
    {
        if (buff != Conditions.Spent && buff != Conditions.Whole || appearing) return; // what was already on when they came into sight is not a new use
        if (!sigils.TryGetValue(e.Uuid, out var t)) sigils[e.Uuid] = t = new();
        if (buff == Conditions.Spent) t.Spend(Clock(), stacks); else t.Whole(Clock(), e.SigilRoom is > 0 and <= 20 ? e.SigilRoom : Sigils.Holds);
    }
    void NoteSigilUse(long u, int skill)
    {
        if (skill is Sigils.Ult or Sigils.PlainUlt) { if (!sigils.TryGetValue(u, out var t)) sigils[u] = t = new(); if (skill == Sigils.Ult && t.Blows == 1) longUlt[u] = false; if (skill == Sigils.Ult) t.Used(Clock(), entities.TryGetValue(u, out var e) ? WindowOf(e) : 10); else t.UltAt = Clock(); }
        else if (skill == Cuts.Slash && sigils.TryGetValue(u, out var c)) c.Cut(Clock());
    }
    /// <summary>Who has the factor X2. The game says it only when it is put on or when they come into sight, so the blows of the ultimate tell it too; kept for the next time.</summary>
    readonly Dictionary<long, bool> longUlt = new();
    int WindowOf(Entity e) => longUlt.GetValueOrDefault(e.Uuid) ? 20 : 10;
    /// <summary>Came into sight with all their talents: then what is not there, they do not have.</summary>
    void SeenWhole(Entity e) { if (!e.Buffs.ContainsValue(Sigils.LongFactor) && longUlt.ContainsKey(e.Uuid) && e.Buffs.Values.Count(b => b < 3000000 && Talents.Counts(b)) >= 12) longUlt[e.Uuid] = false; }
    void NoteUltHits(ReadOnlySpan<byte> d)
    {
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field != 2) continue; long by = 0; int skill = 0, part = 0; var q = new Pb(r.Payload);
            while (q.Next()) if (q.Field == 11) by = q.Num; else if (q.Field == 12) skill = (int)q.Num; else if (q.Field == 15) part = (int)q.Num;
            if (skill == Moon.Divine && by == me && by != 0) NoteMoonHit(); if (skill != Sigils.Ult || part is not (8 or 11) || !sigils.TryGetValue(by, out var t)) continue;
            if (part == 8 && t.Blows == 0) t.Blows = 1;
            if (part == 11 && t.Blows < 2) { t.Blows = 2; if (!longUlt.GetValueOrDefault(by)) { longUlt[by] = true; t.Recount(20); } }
        }
    }
    Sigils.Now SigilsOf(Entity e) => (sigils.GetValueOrDefault(e.Uuid) ?? new()).At(Clock(), WindowOf(e));
    public Sigils.Now MySigils() { lock (gate) return me != 0 && entities.TryGetValue(me, out var p) ? SigilsOf(p) : new(0, false, 10, double.NaN); }
    /// <summary>The players around who play with them.</summary>
    public void PartySigils(List<(string Who, int Class, Sigils.Now Now)> into)
    {
        into.Clear();
        lock (gate)
        {
            entities.TryGetValue(me, out var p);
            foreach (var e in Around(p)) if (e.State != Dead && (sigils.ContainsKey(e.Uuid) || e.Nodes != null && e.Nodes.ContainsKey(Sigils.EndNode))) into.Add((e.Label, e.ClassId, SigilsOf(e)));
        }
    }
    /// <summary>The players around, to choose one to follow.</summary>
    public List<(string Name, int Class)> PlayersNear()
    {
        lock (gate) return Around(entities.GetValueOrDefault(me)).Where(e => !string.IsNullOrEmpty(e.Label)).Select(e => (e.Label, e.ClassId)).Distinct().OrderBy(x => x.Label, StringComparer.OrdinalIgnoreCase).ToList();
    }
    /// <summary>Tests: everyone's.</summary>
    public string SigilsNow() { lock (gate) return string.Join(" ", sigils.Keys.Where(entities.ContainsKey).Select(u => { var s = SigilsOf(entities[u]); return $"{entities[u].Label}:{s.Text}/{s.Window}s {Sigils.Guide(s)} max {s.Peak} {Sigils.Tone(s, 80, Clock() - s.UltAt < Sigils.UltBack ? 1 : 0)}" + (double.IsNaN(s.UltAt) ? "" : $"(ult {Clock() - s.UltAt:0.0} s ago with {s.Used})"); })); }
}
