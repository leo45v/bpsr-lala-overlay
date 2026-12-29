using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What a Beat Performer Dissonance needs: the soundwaves spent as soon as they are full (each Sound Blaze spends them all, up to 50, and hits for as many as it had), Center Stage, where they fill
/// up faster, and the buffs that come and go. Measured hit by hit on two recordings of 3 minutes on a dummy: a wave is worth the same whether many or few are spent at once.
/// </summary>
public static class Dissonance
{
    public const int Blaze = 2331, Lucky = 2031111, Beat = 2306, Rhapsody = 2309, RhapsodyHit = 231001, Center = 2316, Top = 50;
    /// <summary>Waves: only when it fills up. Spent: this program's own mark, with the waves each Sound Blaze spent.</summary>
    public const int Waves = 2207131, Spent = 2207132, Cheer = 2207281, Infinite = 2207301, Anthem = 55313, Twin = 2110174, Gale = 2110103, Alone = 3057541;
    public static bool Counts(int buff) => buff is Waves or Cheer or Infinite or Anthem or Twin or Gale or Alone;
    /// <summary>The pictures the game's table leaves out: those of the talent or the skill each thing comes from.</summary>
    internal static string Icon(int skill) => skill switch
    {
        Blaze => "buff/gita1312_4113308115471917756.png", RhapsodyHit => "beat_performer/skill/weapon_jt-01_kx02_-3177198704358744543.png", Lucky => "buff/gita1309_788879049657143378.png", 2207141 => "buff/gita1313_8065691184841970055.png",
        230501 => "beat_performer/skill/weapon_jt-01_kx07_6080503737517248499.png", 55311 => "beat_performer/skill/weapon_jt-01_kx01_6790195387100573474.png", 55346 => "beat_performer/skill/weapon_jt-01_ult01_-5919892973084268531.png", _ => "",
    };
    /// <summary>A Sound Blaze: when, the waves it had, how long they had been full, what spent them (0: not known) and its damage (0: it did not land).</summary>
    public sealed record Shot(float At, int Had, double Waited, int By, long Damage);
    /// <summary>A Center Stage: when, how long, its damage and what else was on.</summary>
    public sealed record Stage(float At, double Long, long Damage, double Waves, bool Twin, bool Gale, bool Infinite, bool Burst);
    public sealed record Kept(Shot[] Shots, Stage[] Stages, long Outside, double SecondsOutside, bool Alone);

    /// <summary>Full for this long is late: the usual wait is a quarter of a second, what the next blow takes to come.</summary>
    const double Late = .5; /// <summary>However fast the waves come, a Sound Blaze does not come out sooner than this.</summary>
    const double Fastest = .9;

    /// <summary>Null: it is not this spec, or this fight did not keep it.</summary>
    public static Conditions.Summary Sum(Conditions.Sign[] signs, Meter.HitMark[] log, double seconds)
    {
        if (signs == null || log == null || seconds < 5 || !signs.Any(s => s.Buff == Spent)) return null;
        // As fights are saved, and in one order: the same numbers now and in the history.
        log = log.Select(h => h with { At = (float)(Math.Round(h.At * 10) / 10) }).OrderBy(h => h.At).ThenBy(h => h.Skill).ThenBy(h => h.Value).ToArray(); if (log.Length == 0) return null;
        signs = signs.Select(s => s with { At = (float)(Math.Round(s.At * 100) / 100) }).OrderBy(s => s.At).ThenBy(s => s.Buff).ToArray();
        float end = Math.Max((float)seconds, log[^1].At); double Share(double on) => Math.Clamp(on / seconds, 0, 1);
        List<(float From, float To, int Most)> On(int buff) => Conditions.Spans(signs, buff, end);
        double Common(List<(float From, float To, int Most)> all, float from, float to) => all.Sum(v => Math.Max(0, Math.Min(v.To, to) - Math.Max(v.From, from)));

        // Waves only come with hits: with nobody to hit, waiting full loses none.
        double Busy(double from, double to) { double busy = 0, last = from; foreach (var h in log) { if (h.At <= from) continue; double at = Math.Min(h.At, to); busy += Math.Min(at - last, .5); last = at; if (h.At >= to) return busy; } return busy; }
        // Each Sound Blaze, with its own hit: it comes in the same moment or a little after.
        var shots = new List<Shot>(); var blows = log.Where(h => h.Skill == Blaze).ToList(); float full = -1, next = -1, before = -1; var fills = new List<double>();
        foreach (var s in signs)
        {
            if (s.Buff == Waves) { if (s.Stacks < Top) continue; if (full >= 0) next = s.At; else { full = s.At; if (before >= 0 && full > before) fills.Add(full - before); } continue; } // spent and full again in the same moment: that one is of the next
            if (s.Buff != Spent) continue; if (s.Stacks < Top && full >= 0 && full == s.At) { next = full; full = -1; }
            int k = blows.FindIndex(h => h.At >= s.At - .11f && h.At <= s.At + .9f); long damage = 0; if (k >= 0) { float first = blows[k].At; bool One(Meter.HitMark h) => h.At >= first && h.At <= first + .11f; damage = blows.Where(One).Sum(h => (long)h.Value); blows.RemoveAll(One); } // on several enemies it is still one
            bool beat = log.Any(h => h.Skill == Beat && Math.Abs(h.At - s.At) <= .11f), song = log.Any(h => h.Skill == RhapsodyHit && Math.Abs(h.At - s.At) <= .11f);
            shots.Add(new(s.At, s.Stacks, full >= 0 ? Busy(full, s.At) : 0, beat ? Beat : song ? Rhapsody : 0, damage)); full = next; next = -1; before = s.At;
        }
        if (shots.Count == 0) return null; fills.Sort(); double fill = Math.Max(Fastest, fills.Count > 0 ? fills[fills.Count / 2] : 1);
        var landed = shots.Where(s => s.Damage > 0).ToArray(); double wave = landed.Length == 0 ? 0 : (double)landed.Sum(s => s.Damage) / Math.Max(1, landed.Sum(s => s.Had));
        var waits = shots.Where(s => s.Waited > 0).Select(s => s.Waited).OrderBy(x => x).ToArray(); double usual = waits.Length == 0 ? 0 : Math.Min(Late, waits[waits.Length / 2]);

        var needs = new List<Conditions.Need>(); var late = shots.Where(s => s.Waited >= Late).ToArray();
        needs.Add(new(T("Ondas gastadas a tiempo", "Waves spent on time"), T("al llegar a 50, las que siguen se pierden. Las gastan Amplified Beat y Rhapsody of Flame", "at 50, the ones that follow are lost. Amplified Beat and Rhapsody of Flame spend them"), shots.Count - late.Length, shots.Count,
            (long)late.Sum(s => (s.Waited - usual) * Top / fill * wave), late.Select(s => (s.At, T($"Las ondas esperaron llenas {s.Waited:0.0} s", $"The waves waited full for {s.Waited:0.0} s"), "")).ToArray()));

        var center = On(Cheer); var called = On(Twin).Select(v => (v.From, v.To, Name: "Twin Star Duel")).Concat(On(Gale).Select(v => (v.From, v.To, Name: "Azure Gale"))).Where(v => v.From > 0).OrderBy(v => v.From).ToArray();
        // An imagine lasts 20 s and Center Stage 15: together is with most of it inside.
        if (called.Length > 0 && center.Count > 0) { var apart = called.Where(v => Common(center, v.From, v.To) < Math.Min(10, (v.To - v.From) * .5)).ToArray(); needs.Add(new(T("Imagines con Center Stage", "Imagines with Center Stage"), T("dentro pega mucho más: conviene usarlos juntos", "it hits much harder inside: better used together"), called.Length - apart.Length, called.Length, 0, apart.Select(v => (v.From, T($"{v.Name} salió casi todo fuera de Center Stage", $"{v.Name} was mostly outside Center Stage"), "")).ToArray())); }
        var burst = On(Conditions.Burst); var charge = On(Conditions.Charge);
        if (burst.Count + charge.Count > 0)
        {
            var gone = charge.Where(c => c.To < end - .5f && !burst.Any(b => Math.Abs(b.From - c.To) < .4f)).ToArray(); int done = charge.Count(c => c.To < end - .5f) - gone.Length;
            if (done + gone.Length > 0) needs.Add(new(T("Charge del emblema", "Emblem Charge"), T("se llenó y dio Burst", "filled up and gave Burst"), done, done + gone.Length, 0, gone.Select(c => (c.To, T($"Charge caducó con {c.Most}", $"Charge ran out at {c.Most}"), T("dura 8 s", "it lasts 8 s"))).ToArray()));
        }

        // The last one ends with the last hit: what is left of it after the fight is not time without damage.
        float done_ = log[^1].At; var stages = center.Where(v => v.From < done_ - 1).Select(v => (v.From, To: Math.Min(v.To, done_))).Select(v => { var mine = shots.Where(s => s.At >= v.From && s.At <= v.To).ToArray(); bool With(int buff) => Common(On(buff), v.From, v.To) >= Math.Min(5, (v.To - v.From) * .4); return new Stage(v.From, v.To - v.From, log.Where(h => h.At >= v.From && h.At < v.To).Sum(h => (long)h.Value), mine.Length == 0 ? 0 : mine.Average(s => s.Had), With(Twin), With(Gale), With(Infinite), With(Conditions.Burst)); }).ToArray();
        long outside = log.Sum(h => (long)h.Value) - stages.Sum(s => s.Damage); double without = Math.Max(0, Math.Min(seconds, done_) - stages.Sum(s => s.Long));

        var ups = new List<Conditions.Up>(); void Up(int buff, string name, string note, double low = 0) { var on = On(buff); if (on.Count > 0) { double share = Share(on.Sum(v => Math.Min(v.To, end) - v.From)); ups.Add(new(buff, name, share, on.Count, note, share < low)); } }
        double gap = 0; for (int i = 0; i < center.Count; i++) gap = Math.Max(gap, (i + 1 < center.Count ? center[i + 1].From : end) - center[i].To);
        Up(Cheer, "Center Stage", T($"15 s cada una. Lo más que estuvo sin ella: {gap:0} s", $"15 s each. The longest without it: {gap:0} s"), .6);
        // The one that builds up counts only while it is full.
        if (signs.Any(s => s.Buff == Anthem)) { double on = 0, from = -1; int times = 0; foreach (var s in signs.Where(s => s.Buff == Anthem)) { if (s.Stacks >= 3) { if (from < 0) { from = Math.Max(0, s.At); times++; } } else if (from >= 0) { on += s.At - from; from = -1; } } if (from >= 0) on += end - from; ups.Add(new(Anthem, T("Harmonic Anthem con 3 cargas", "Harmonic Anthem at 3 stacks"), Share(on), times, T("dura 15 s: se mantiene usando Harmonic Anthem", "lasts 15 s: kept by using Harmonic Anthem"), Share(on) < .8)); }
        Up(Conditions.Burst, T("Burst (emblema)", "Burst (emblem)"), T("más ATK; quedarse quieto lo alarga hasta 5 s", "more ATK; standing still holds it up to 5 s longer"), .65);
        string Times(int buff) { int n = On(buff).Count; return T($"{n} {(n == 1 ? "vez" : "veces")}", $"{n}×"); }
        Up(Infinite, "Infinite Rhapsody", Times(Infinite)); Up(Twin, "Twin Star Duel (imagine)", Times(Twin)); Up(Gale, "Azure Gale (imagine)", Times(Gale));
        return new(needs.ToArray(), ups.ToArray()) { Waves = new(shots.ToArray(), stages, outside, without, signs.Any(s => s.Buff == Alone)), Note = T("Lo que se perdió con las ondas llenas es aproximado: cuenta desde medio segundo de espera. Lo que lleva un guion no quita daño por sí solo.", "What was lost with full waves is approximate: it counts from half a second of waiting. What shows a dash takes no damage away by itself.") };
    }
}

public sealed partial class MeterDetail
{
    /// <summary>In the rotation: the Sound Blazes, every Center Stage, and the conditions.</summary>
    static void DissonanceCards(StackPanel p, DetailData d)
    {
        if (d.Conditions?.Invoke() is not { Waves: { } w } c) return;
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        StackPanel Head(int skill, string name, string more) { var h = new StackPanel { Orientation = Orientation.Horizontal }; h.Children.Add(Icon(d.Names?.SkillIcon(skill) ?? "", name, 20)); h.Children.Add(Txt(name, 13, Styles.Ink, FontWeights.SemiBold)); var t = Txt(more, 12.5, Styles.Accent, FontWeights.SemiBold); t.Margin = new Thickness(10, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; h.Children.Add(t); return h; }
        string Part(long much) => Pct((double)much / Math.Max(1, d.Damage)) + T($" de {(d.Me ? "tu" : "su")} daño", $" of {(d.Me ? "your" : "their")} damage");

        var s = new StackPanel(); long sum = w.Shots.Sum(x => x.Damage); s.Children.Add(Head(Dissonance.Blaze, "Sound Blaze", $"{w.Shots.Length} · {Part(sum)}"));
        var how = Small(T("Gasta todas las ondas de una vez y pega según cuántas había, hasta 50", "It spends every wave at once and hits for as many as there were, up to 50")); how.Margin = new Thickness(0, 3, 0, 7); s.Children.Add(how);
        var g = new UniformGrid4(); void Box(string n, string v, string color) { var b = new StackPanel(); b.Children.Add(Txt(n, 10.5, Styles.Soft)); b.Children.Add(Txt(v, 15, color, FontWeights.Bold)); g.Add(b); }
        int full = w.Shots.Count(x => x.Had >= Dissonance.Top), late = c.Needs[0].Failed.Length, landed = w.Shots.Count(x => x.Damage > 0);
        Box(T("Ondas por golpe", "Waves per hit"), $"{w.Shots.Average(x => x.Had):0}", Styles.Ink); Box(T("Con las 50", "With all 50"), T($"{full} de {w.Shots.Length}", $"{full} of {w.Shots.Length}"), Styles.Ink); Box(T("Daño por golpe", "Damage per hit"), MeterLook.Short(sum / Math.Max(1, landed)), Styles.Ink); Box(T("Gastadas tarde", "Spent late"), late.ToString(), late == 0 ? FineInk : LossInk); s.Children.Add(g);
        var gaps = w.Shots.Zip(w.Shots.Skip(1)).Select(q => (double)(q.Second.At - q.First.At)).OrderBy(x => x).ToArray(); int beat = w.Shots.Count(x => x.By == Dissonance.Beat), song = w.Shots.Count(x => x.By == Dissonance.Rhapsody);
        var by = Small((gaps.Length > 0 ? T($"Sale cada {gaps[gaps.Length / 2]:0.0} s. ", $"It comes out every {gaps[gaps.Length / 2]:0.0} s. ") : "") + T($"Las gastó Amplified Beat {beat} veces y Rhapsody of Flame {song}.", $"Amplified Beat spent them {beat} times and Rhapsody of Flame {song}.") + (w.Alone ? T(" Con el factor X1, Rhapsody of Flame sale sola durante Center Stage.", " With the factor X1, Rhapsody of Flame comes out alone during Center Stage.") : "")); by.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(by); p.Children.Add(CycleBox(s));

        if (w.Stages.Length > 0)
        {
            s = new StackPanel(); s.Children.Add(Head(Dissonance.Center, T("Cada Center Stage", "Every Center Stage"), $"{w.Stages.Length} · {Part(w.Stages.Sum(x => x.Damage))}"));
            var row = Row((Txt(T("Qué más había", "What else was on"), 10.5, Styles.Soft), 0), (Right(T("Ondas", "Waves"), Styles.Soft, 10.5), 50), (Right("DPS", Styles.Soft, 10.5), 64)); row.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(row);
            const int most = 30; long top = w.Stages.Max(x => (long)(x.Damage / Math.Max(1, x.Long)));
            void Put(string when, string what, bool any, double waves, long dps, double above)
            {
                var left = Txt(when + "   ", 12, Styles.Ink, FontWeights.SemiBold); left.TextWrapping = TextWrapping.Wrap; left.Inlines.Add(new System.Windows.Documents.Run(what) { Foreground = Hex(any ? Styles.Ink : Styles.Soft), FontWeight = FontWeights.Normal });
                var l = Row((left, 0), (Right(waves > 0 ? $"{waves:0}" : "-", Styles.Ink), 50), (Right(MeterLook.Short(dps), dps == top ? FineInk : Styles.Ink), 64)); l.Margin = new Thickness(0, above, 0, 0); s.Children.Add(l);
            }
            foreach (var x in w.Stages.Take(most)) { var had = new List<string>(); if (x.Infinite) had.Add("Infinite"); if (x.Twin) had.Add("Twin Star"); if (x.Gale) had.Add("Azure"); if (x.Burst) had.Add("Burst"); Put(MeterLook.Clock(x.At), had.Count == 0 ? T("sin nada más", "nothing else") : string.Join(" + ", had), had.Count > 0, x.Waves, (long)(x.Damage / Math.Max(1, x.Long)), 3); }
            if (w.Stages.Length > most) s.Children.Add(Small(T($"y {w.Stages.Length - most} más", $"and {w.Stages.Length - most} more")));
            if (w.SecondsOutside >= 1) { var rest = w.Shots.Where(x => !w.Stages.Any(q => x.At >= q.At && x.At <= q.At + q.Long)).ToArray(); s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 7, 0, 3) }); Put(T("Sin Center Stage", "Without Center Stage"), $"{w.SecondsOutside:0} s", false, rest.Length == 0 ? 0 : rest.Average(x => x.Had), (long)(w.Outside / w.SecondsOutside), 2); }
            p.Children.Add(CycleBox(s));
        }
        var more = new StackPanel(); ConditionRows(more, d, c, false); if (more.Children.Count > 0) p.Children.Add(CycleBox(more));
    }

    /// <summary>The Sound Blazes that spent the waves and did not land, and the conditions.</summary>
    static Loss WaveLoss(DetailData d)
    {
        if (d.Conditions?.Invoke() is not { Waves: { } w } c) return null; float end = w.Shots[^1].At;
        var all = w.Shots.Where(x => x.At < end - 1).ToArray(); if (all.Length == 0) return null; var gone = all.Where(x => x.Damage == 0).ToArray(); double wave = (double)all.Sum(x => x.Damage) / Math.Max(1, all.Where(x => x.Damage > 0).Sum(x => x.Had)); long took = (long)gone.Sum(x => x.Had * wave);
        return new(Dissonance.Blaze, "Sound Blaze", all.Length - gone.Length, all.Length, took, 0, null, new() { new(Dissonance.Blaze, all.Length, gone.Length, took, gone.Select(x => x.At).ToArray()) }, Conditions: c);
    }
}
