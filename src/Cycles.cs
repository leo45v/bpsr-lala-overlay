using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What each class fills up over and over (a counter that, when full, gives a skill) and the stacks it has to keep high. The game sends these counters, of every
/// player in sight. The rules are measured on recorded raids with at least two samples each: a class without rules shows nothing. A new one is one more line here.
/// </summary>
public static class Cycles
{
    /// <summary>Counter: the buff that counts. Full: how many it needs (0: it takes in all it can until it goes off). Spends: it goes down by Full and goes on, instead of going away.
    /// Cap and Gain: what it can hold and what it usually gets at once, to know what did not fit. Ready: the buff that says the skill is waiting. Gives: what comes out.
    /// Top: the most it can take in, when it is one that takes in all it can.
    /// Hits: skills whose landings are counted, to know which came out short.</summary>
    public sealed record Rule(int Class, int Counter, int Full, bool Spends, int Cap, int Gain, int Ready, int Gives, int[] Hits, string Name, string HowEs, string HowEn, int Top = 0);
    static readonly int[] None = Array.Empty<int>();
    public static readonly Rule[] All =
    {
        new(1, 2200122, 5, true, 8, 4, 0, 155101, new[] { 155101, 155102 }, "Thunder Cut", "Con 5 de Thundrage, Iaido Slash sale como Thunder Cut y las gasta. Caben 8: lo que pasa de ahí sobra", "With 5 Thundrage, Iaido Slash comes out as Thunder Cut and spends them. It holds 8: anything above is left over"),
        new(3, 2208651, 7, false, 0, 0, 0, 1623, None, "Great Crimson Lotus", "Una carga por cada golpe de Wildfire Dance. Con 7 se convierte en Great Crimson Lotus", "One charge for each hit of Wildfire Dance. At 7 it turns into Great Crimson Lotus"),
        new(5, 2202402, 6, false, 0, 0, 0, 2202311, None, "Nourishing Seed", "Se llena curando, sobre todo con Nourish y Regen Pulse. Con 6 sale una semilla que cura", "Filled by healing, mostly Nourish and Regen Pulse. At 6 a healing seed comes out"),
        new(5, 2202251, 10, false, 0, 0, 2202252, 150101, None, "Stag Charge", "Se llena con las semillas que se activan. Con 10 queda listo", "Filled by the seeds that go off. Ready at 10"),
        new(9, 2201491, 10, false, 0, 0, 0, 2201493, None, "Recovery", "Se llena pegando. Con 10 su próximo golpe fuerte también le cura", "Filled by hitting. At 10 the next strong hit also heals them"),
        new(11, 55232, 0, false, 0, 0, 0, 55231, None, "Blast Shot", "La flecha junta los golpes que das mientras está puesta y luego explota: con más golpes, más daño", "The arrow takes in the hits you land while it is on and then blows up: more hits, more damage"),
        new(13, 2207131, 0, false, 0, 0, 0, 2331, None, "Sound Blaze", "Tu daño junta ondas, hasta 50. Al gastar pasión salen todas juntas en una bola de fuego: con más ondas, pega más fuerte", "Your damage gathers waves, up to 50. Spending passion throws them all as one fireball: more waves, a harder hit", 50),
        new(13, 2207243, 10, false, 0, 0, 2207241, 2332, None, "Passion Fury", "Se llena sobre todo con Healing Beat, de 2 en 2. Con 10 queda listo", "Filled mostly by Healing Beat, 2 at a time. Ready at 10"),
    };
    /// <summary>Stacks worth keeping at the top. Name: null, the game's own.</summary>
    public sealed record Keep(int Class, int Buff, int Most, string Name);
    public static readonly Keep[] Kept =
    {
        new(1, 2200221, 10, "Thunder Power"), new(2, 27006, 10, "Frostbeam +"), new(2, 2204111, 6, "Cold Wind Convergence"), new(2, 2204441, 10, "Frost Lance Crit"), new(2, 2204221, 5, "Trickle"),
        new(4, 2205271, 5, "Divine Concealment"), new(5, 2202561, 5, "Pulse Echo"), new(9, 2201331, 10, "Earthfort Spec"), new(11, 2203541, 15, "Focused Concentration"), new(11, 2203231, 4, "Focused Shot"),
        new(11, 2203071, 5, "Direwolf's Hunger"), new(12, 2206542, 10, "Bold Fearless"), new(12, 2206381, 5, "Reckon Shield"),
    };

    /// <summary>Value above 0: it filled up (with that much); 0: it went away before; below 0: charges that did not fit.</summary>
    public readonly record struct Mark(float At, byte Rule, short Value);
    public static bool Counts(int buff) { foreach (var r in All) if (r.Counter == buff) return true; return false; }
    public static bool Lands(int skill) { foreach (var r in All) if (Array.IndexOf(r.Hits, skill) >= 0) return true; return skill is Cuts.Draco or Cuts.Phantom or Cuts.PhantomEnd; }
    /// <summary>What a change of a counter means, or null. Gone: the buff went away.</summary>
    public static (byte Rule, short Value)? Read(int buff, int was, int now, bool gone)
    {
        for (byte i = 0; i < All.Length; i++)
        {
            var r = All[i]; if (r.Counter != buff) continue;
            if (gone) return was <= 0 ? null : r.Full == 0 || (r.Spends ? was == r.Full : was >= r.Full) ? (i, (short)Math.Min(was, 9999)) : (i, (short)0);
            if (r.Spends && was - now == r.Full) return (i, (short)r.Full);
            // At the top: one that was already there, or that got less than what comes at once, lost the rest. One more is a normal single charge.
            if (r.Cap > 0 && now == r.Cap && was > 0) { int got = now - was; if (got == 0) return (i, -1); if (got > 1 && got < r.Gain) return (i, (short)(got - r.Gain)); }
            return null;
        }
        return null;
    }

    /// <summary>Times it filled up, those that went away before, the charges lost, the usual pace and the longest wait (and when), what it took in (only when it has no top)
    /// and, for those with landings: the usual hits of each and those missing.</summary>
    public sealed record Summary(Rule Rule, int Times, int Cut, int Lost, double Pace, double Longest, float LongestAt, double Average, int Best, int AtTop, int Each, int Short, int Missing);
    public static List<Summary> Sum(Mark[] marks, (float At, int Skill)[] landed)
    {
        var all = new List<Summary>();
        for (byte n = 0; n < All.Length; n++)
        {
            var r = All[n]; var mine = marks.Where(m => m.Rule == n).OrderBy(m => m.At).ToArray(); var full = mine.Where(m => m.Value > 0).ToArray(); if (full.Length < 2) continue;
            var gaps = full.Skip(1).Select((m, i) => (Gap: m.At - full[i].At, full[i].At)).ToArray(); var sorted = gaps.Select(g => g.Gap).OrderBy(g => g).ToArray(); var worst = gaps.MaxBy(g => g.Gap);
            int each = 0, few = 0, missing = 0;
            if (r.Hits.Length > 0 && landed != null)
            {
                int hits = landed.Count(l => Array.IndexOf(r.Hits, l.Skill) >= 0); var got = Got(full, landed, r);
                if (hits > 0) { each = Usual(got); Even(got, each); few = got.Count(g => g < each); missing = got.Sum(g => Math.Max(0, each - g)); }
            }
            all.Add(new(r, full.Length, mine.Count(m => m.Value == 0), -mine.Where(m => m.Value < 0).Sum(m => m.Value), sorted[sorted.Length / 2], worst.Gap, worst.At, full.Average(m => (double)m.Value), full.Max(m => m.Value), r.Top == 0 ? 0 : full.Count(m => m.Value >= r.Top), each, few, missing));
        }
        return all;
    }

    /// <summary>The blows that came after each time it was spent. The last one can be cut by the end of the fight: it does not count.</summary>
    static List<int> Got(Mark[] full, (float At, int Skill)[] landed, Rule r)
    {
        var hits = landed.Where(l => Array.IndexOf(r.Hits, l.Skill) >= 0).Select(l => l.At).OrderBy(t => t).ToArray(); var got = new List<int>();
        for (int i = 0; i < full.Length; i++) { float from = full[i].At + .02f, to = Math.Min(i + 1 < full.Length ? full[i + 1].At + .02f : float.MaxValue, from + 3); got.Add(hits.Count(t => t >= from && t < to)); }
        if (got.Count > 1) got.RemoveAt(got.Count - 1);
        return got;
    }
    static int Usual(List<int> got) => got.Where(g => g > 0).GroupBy(g => g).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).Select(g => g.Key).FirstOrDefault();
    /// <summary>The first blows can arrive just before the counter goes down: what one has too many belongs to the next one.</summary>
    static void Even(List<int> got, int each) { for (int i = 0; i + 1 < got.Count; i++) if (got[i] > each && got[i + 1] < each) { int move = Math.Min(got[i] - each, each - got[i + 1]); got[i] -= move; got[i + 1] += move; } }
    /// <summary>When it was spent and fewer blows than usual came.</summary>
    internal static (float At, int Came)[] ShortAt(Mark[] marks, (float At, int Skill)[] landed, Rule r, int each) { var full = marks.Where(m => m.Value > 0).ToArray(); var got = Got(full, landed, r); Even(got, each); return got.Select((g, i) => (g, full[i].At)).Where(x => x.g < each).Select(x => (x.At, x.g)).ToArray(); }
}

public sealed partial class MeterDetail
{
    const string FineInk = "#5BE08A", LossInk = "#EE9B9B";
    /// <summary>The counters of the class and the stacks to keep up: the start of the rotation.</summary>
    static void CycleCards(StackPanel p, DetailData d)
    {
        if (d.Cycles?.Invoke() is { Count: > 0 } all) foreach (var c in all) if (c.Rule.Gives != Dissonance.Blaze || d.Conditions?.Invoke()?.Waves == null) p.Children.Add(CycleCard(c, d));
        UltCard(p, d); ChangedCards(p, d); MoonCards(p, d); FormlessCards(p, d); DissonanceCards(p, d);
        if (KeepCard(d) is { } k) p.Children.Add(k);
    }
    static Border CycleBox(UIElement e) => new() { Child = e, Background = Hex("#FFFFFF", .035), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 0, 0, 8) };
    static TextBlock Small(string t) => new() { Text = t, FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap };

    static UIElement CycleCard(Cycles.Summary c, DetailData d)
    {
        var s = new StackPanel(); var r = c.Rule; bool takes = r.Full == 0; var own = r.Hits.Length > 0 ? d.Cuts?.Invoke() : null;
        var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(d.Names?.SkillIcon(r.Gives) ?? "", r.Name, 20)); head.Children.Add(Txt(r.Name, 13, Styles.Ink, FontWeights.SemiBold));
        var times = Txt(r.Top > 0 ? T($"salió {c.Times} veces", $"came out {c.Times}×") : takes ? T($"explotó {c.Times} veces", $"blew up {c.Times}×") : T($"se llenó {c.Times} veces", $"filled up {c.Times}×"), 12.5, Styles.Accent, FontWeights.SemiBold);
        times.Margin = new Thickness(10, 0, 0, 0); times.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(times); s.Children.Add(head);
        var how = Small(T(r.HowEs, r.HowEn)); how.Margin = new Thickness(0, 3, 0, 7); s.Children.Add(how);
        var g = new UniformGrid4();
        void Box(string name, string value, string color) { var b = new StackPanel(); b.Children.Add(Txt(name, 10.5, Styles.Soft)); b.Children.Add(Txt(value, 15, color, FontWeights.Bold)); g.Add(b); }
        Box(T("Ritmo normal", "Usual pace"), T($"cada {c.Pace:0.0} s", $"every {c.Pace:0.0} s"), Styles.Ink);
        Box(T("Espera más larga", "Longest wait"), T($"{c.Longest:0.0} s", $"{c.Longest:0.0} s"), Styles.Ink);
        if (r.Top > 0) { double full = (double)c.AtTop / c.Times; Box(T("Ondas por bola", "Waves per ball"), T($"{c.Average:0} de {r.Top}", $"{c.Average:0} of {r.Top}"), Styles.Ink); Box(T($"Con las {r.Top}", $"With all {r.Top}"), Pct(full), full >= .85 ? FineInk : Styles.Ink); }
        else if (takes) { Box(T("Golpes por flecha", "Hits per arrow"), $"{c.Average:0}", Styles.Ink); Box(T("La mejor", "The best"), $"{c.Best}", FineInk); }
        if (r.Cap > 0) Box(T("Thundrage de más", "Thundrage over"), (own?.Lost ?? c.Lost).ToString("N0"), (own?.Lost ?? c.Lost) == 0 ? FineInk : "#FFD479");
        if (c.Each > 0) Box(T("Incompletos", "Came short"), c.Short == 0 ? "0" : $"{c.Short} · {Pct((double)c.Short / c.Times)}", c.Short == 0 ? FineInk : LossInk);
        if (r.Ready != 0 && d.Buffs?.Buffs.GetValueOrDefault(r.Ready) is { Times: > 0 } w) Box(T("Tarda en usarlo", "Time to use it"), $"{w.Seconds / w.Times:0.0} s", Styles.Ink);
        s.Children.Add(g);
        // Volt Surge stops the cycle by itself: that wait is neither the boss nor a mistake.
        bool volt = own != null && own.Waits.Any(w => w.Volt && Math.Abs(w.At - c.LongestAt) < .15);
        var say = new List<string> { volt ? T($"La espera más larga empezó en {MeterLook.Clock(c.LongestAt)}: usó Volt Surge, es normal.", $"The longest wait began at {MeterLook.Clock(c.LongestAt)}: Volt Surge was used, it is normal.") : T($"La espera más larga empezó en {MeterLook.Clock(c.LongestAt)}: puede ser una mecánica o una pausa del jefe.", $"The longest wait began at {MeterLook.Clock(c.LongestAt)}: it can be a mechanic or a pause of the boss.") };
        if (own is { Lost: > 0 }) say.Insert(0, T("Le sobró Thundrage por el orden de sus skills, no es daño perdido. El detalle está en Habilidades, en el botón «Daño perdido».", "Thundrage was left over because of the order of the skills, it is not damage lost. See Skills, the “Damage lost” button."));
        if (c.Missing > 0)
        {
            long lost = Worth(c, d);
            say.Insert(0, T($"Cada uno trae {c.Each} golpes. Faltaron {c.Missing}, unos {MeterLook.Short(lost)} de daño: el jefe se movió, o el juego se comió el golpe.", $"Each one brings {c.Each} hits. {c.Missing} were missing, about {MeterLook.Short(lost)} of damage: the boss moved, or the game ate the hit."));
        }
        var more = Small(string.Join(" ", say)); more.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(more);
        return CycleBox(s);
    }

    /// <summary>What the hits that did not come would have done, as the average of those that did.</summary>
    static long Worth(Cycles.Summary c, DetailData d)
    {
        var mine = d.Skills.Where(k => c.Rule.Hits.Contains(k.Id)).ToList(); long hits = mine.Sum(k => k.Hits); return hits == 0 ? 0 : (long)((double)c.Missing * mine.Sum(k => k.Damage) / hits);
    }
    /// <summary>The same for the whole class; null: no counter of it says how many hits there should be.</summary>
    internal static long? CycleLoss(DetailData d) { var all = d.Cycles?.Invoke().Where(c => c.Each > 0).ToList(); return all is { Count: > 0 } ? all.Sum(c => Worth(c, d)) : null; }

    static UIElement KeepCard(DetailData d)
    {
        if (d.Buffs is not { Watched: > 5 } b) return null;
        var rows = Cycles.Kept.Where(k => k.Class == d.Class && b.Buffs.TryGetValue(k.Buff, out var x) && x.Seconds > 1).Select(k => (Keep: k, Time: b.Buffs[k.Buff])).OrderByDescending(x => x.Time.Seconds).ToList(); if (rows.Count == 0) return null;
        var s = new StackPanel(); s.Children.Add(Txt(T("Cargas que conviene mantener", "Stacks worth keeping up"), 13, Styles.Ink, FontWeights.SemiBold));
        s.Children.Add(Row((Txt("", 10.5, Styles.Soft), 0), (Txt(T("Activo", "Active"), 10.5, Styles.Soft, al: TextAlignment.Right), 70), (Txt(T("Media", "Average"), 10.5, Styles.Soft, al: TextAlignment.Right), 90)));
        foreach (var (k, t) in rows)
        {
            double share = Math.Clamp(t.Seconds / b.Watched, 0, 1), avg = Math.Min(k.Most, t.Stacks / t.Seconds);
            var l = Row((Txt(k.Buff == 27006 ? T("Más daño de Frostbeam", "Frostbeam damage up") : k.Name, 12, Styles.Ink), 0), (Txt(Pct(share), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 70), (Txt(T($"{avg:0.0} de {k.Most}", $"{avg:0.0} of {k.Most}"), 12, avg >= k.Most * .85 ? FineInk : Styles.Soft, al: TextAlignment.Right), 90));
            l.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(l);
        }
        return CycleBox(s);
    }
}
