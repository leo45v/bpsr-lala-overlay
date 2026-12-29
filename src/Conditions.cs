using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What a Stormblade Iaido has that needs something to work, whether it hits or not: the Thunder Sigils each skill spends, a Thunder Cut with all of them, and the buffs that
/// come and go (the emblem's, the factor's, the raid set's, the imagines' and the curse on the enemy). Measured on recordings: the game shows how many sigils each use spent.
/// </summary>
public static class Conditions
{
    /// <summary>Spent: comes with each of those skills, with as many stacks as sigils it spent (none: it had none). Whole: comes with a Thunder Cut that had all of them.</summary>
    public const int Spent = 42201, Whole = 50042, Turn = 3050541, Charge = 3005901, Burst = 3005902, Combo = 3210181, Curse = 2200251, ComboTop = 5;
    static readonly int[] Imagine = { 2110138, 2110103 };
    public static bool Counts(int buff) => buff is Cuts.Surge or Spent or Whole or Turn or Charge or Burst or Combo or Curse || Moon.Counts(buff) || Formless.Counts(buff) || Dissonance.Counts(buff) || Array.IndexOf(Imagine, buff) >= 0;
    /// <summary>The skills whose damage goes up by 25% with each sigil, and what they hit with.</summary>
    static readonly (int Skill, int[] Hits, string Name)[] Eaters = { (Cuts.Phantom, new[] { Cuts.Phantom, Cuts.PhantomEnd }, "Phantom Slash"), (Cuts.Draco, new[] { Cuts.Draco }, "Dracoflash"), (1718, new[] { 1718 }, "Raijin Dash"), (1717, new[] { 1717 }, "Flash Strike") };

    /// <summary>A watched buff at one moment: its stacks, 0 when it went away.</summary>
    public readonly record struct Sign(float At, int Buff, short Stacks);
    /// <summary>One thing that had to be met: how many times it was, of how many, and about how much damage that took.</summary>
    public sealed record Need(string Name, string What, int Met, int Of, long Damage, (float At, string What, string Why)[] Failed);
    /// <summary>A buff that comes and goes. Share: how much of the fight it was on; Of: -1 when only that is known.</summary>
    public sealed record Up(int Buff, string Name, double Share, int Times, string Note, bool Bad);
    public sealed record Summary(Need[] Needs, Up[] Ups) { public long Damage => Needs.Sum(n => n.Damage); public Moon.Sickle[] Sickles; public Formless.Use[] Uses; public Dissonance.Kept Waves; public string Note; }

    /// <summary>Null: this fight did not keep it.</summary>
    public static Summary Sum(Sign[] signs, (float At, int Skill)[] pressed, Func<int[], long> damage, double seconds)
    {
        if (signs == null || signs.Length == 0 || pressed == null || seconds < 5) return null;
        signs = signs.OrderBy(s => s.At).ToArray(); var needs = new List<Need>(); var ups = new List<Up>();
        // The clock of the fight goes on through its pauses, which its seconds leave out: the end is the last thing seen.
        float end = Math.Max((float)seconds, Math.Max(signs[^1].At, pressed.Length == 0 ? 0 : pressed.Max(p => p.At))); double Share(double on) => Math.Clamp(on / seconds, 0, 1); double Sum(List<(float From, float To, int Most)> l) => l.Sum(s => Math.Min(s.To, end) - s.From);
        var spent = signs.Where(s => s.Buff == Spent && s.Stacks > 0).ToArray(); int top = spent.Length == 0 ? 0 : spent.Max(s => s.Stacks);
        var surge = Spans(signs, Cuts.Surge, end); string Why(float at) => surge.Count == 0 || at < surge[0].From || surge.Any(v => at >= v.From - .1f && at < v.To) ? "" : T("sin Volt Surge", "without Volt Surge");
        if (top >= 3) foreach (var (skill, hits, name) in Eaters)
        {
            var uses = pressed.Where(p => p.Skill == skill && p.At >= 0 && p.At < end - .3f).Select(p => (p.At, Had: (int)spent.Where(s => Math.Abs(s.At - p.At) < .25f).OrderBy(s => Math.Abs(s.At - p.At)).Select(s => s.Stacks).FirstOrDefault())).ToArray(); if (uses.Length == 0) continue;
            double Worth(int had) => (1 + .25 * had) / (1 + .25 * top); var few = uses.Where(u => u.Had < top).ToArray(); double whole = damage(hits) / Math.Max(.001, uses.Sum(u => Worth(u.Had)));
            needs.Add(new(name, T($"con los {top} Thunder Sigils", $"with all {top} Thunder Sigils"), uses.Length - few.Length, uses.Length, (long)few.Sum(u => whole * (1 - Worth(u.Had))), few.Select(u => (u.At, T($"{name} salió con {u.Had} de {top} sigils", $"{name} came out with {u.Had} of {top} sigils"), Why(u.At))).ToArray()));
        }
        var full = signs.Where(s => s.Buff == Whole && s.Stacks > 0).Select(s => s.At).ToArray();
        if (full.Length > 0)
        {
            var cuts = pressed.Where(p => p.Skill == Cuts.Slash && p.At >= 0 && p.At < end - .3f).Select(p => p.At).ToArray(); var not = cuts.Where(c => !full.Any(f => Math.Abs(f - c) < .25f)).ToArray();
            if (cuts.Length > 0) needs.Insert(0, new("Thunder Cut", T("con todos los sigils (+12 %)", "with all the sigils (+12%)"), cuts.Length - not.Length, cuts.Length, (long)(not.Length * .12 * damage(Cycles.All[0].Hits) / Math.Max(1, (cuts.Length - not.Length) * 1.12 + not.Length)), not.Select(c => (c, T("Thunder Cut salió sin todos los sigils", "Thunder Cut came out without all the sigils"), Why(c))).ToArray()));
        }
        // The factor's turn: it goes away when a Dracoflash or a Phantom Slash uses it.
        var turns = Spans(signs, Turn, end); var used = pressed.Where(p => p.Skill is Cuts.Draco or Cuts.Phantom).Select(p => p.At).ToArray(); var idle = turns.Where(t => t.To < end - .5f && !used.Any(u => u >= t.From - .3f && u <= t.To + .4f)).ToArray();
        if (turns.Count > 0) needs.Add(new(T("Factor X1", "Factor X1"), T("aprovechado con Dracoflash o Phantom Slash", "used by a Dracoflash or a Phantom Slash"), turns.Count - idle.Length, turns.Count, 0, idle.Select(t => (t.To, T("El factor X1 se perdió sin usarse", "The factor X1 went away unused"), "")).ToArray()));
        // The emblem's charges have to fill up before they run out.
        var burst = Spans(signs, Burst, end); var charge = Spans(signs, Charge, end);
        if (burst.Count + charge.Count > 0)
        {
            var gone = charge.Where(c => c.To < end - .5f && !burst.Any(b => Math.Abs(b.From - c.To) < .4f)).ToArray(); int done = charge.Count(c => c.To < end - .5f) - gone.Length;
            if (done + gone.Length > 0) needs.Add(new(T("Charge del emblema", "Emblem Charge"), T("se llenó y dio Burst", "filled up and gave Burst"), done, done + gone.Length, 0, gone.Select(c => (c.To, T($"Charge caducó con {c.Most}", $"Charge ran out at {c.Most}"), T("dura 8 s", "it lasts 8 s"))).ToArray()));
            ups.Add(new(Burst, T("Burst (emblema)", "Burst (emblem)"), Share(Sum(burst)), burst.Count, T("más ATK", "more ATK"), false));
        }
        var combo = signs.Where(s => s.Buff == Combo).ToArray();
        if (combo.Length > 0)
        {
            double on = 0; int falls = 0; for (int i = 0; i < combo.Length; i++) { if (combo[i].Stacks >= ComboTop) on += Math.Clamp((i + 1 < combo.Length ? combo[i + 1].At : end) - combo[i].At, 0, end); else if (combo[i].Stacks == 0 && i + 1 < combo.Length) falls++; }
            ups.Add(new(Combo, T("Wind Thunder Combo (set) a tope", "Wind Thunder Combo (set) at its top"), Share(on), falls + 1, falls == 0 ? T("nunca se cayó", "never fell") : T($"se cayó {falls} {(falls == 1 ? "vez" : "veces")}: 2 s sin pegar", $"fell {falls}×: 2 s without a hit"), Share(on) < .9));
        }
        // Each one put on the enemy lasts 10 s: it is on while the last one is that recent.
        var curse = signs.Where(s => s.Buff == Curse).Select(s => s.At).ToArray();
        if (curse.Length > 0) { double on = 0; for (int i = 0; i < curse.Length; i++) on += Math.Min(10, (i + 1 < curse.Length ? curse[i + 1] : end) - curse[i]); double share = Share(on); ups.Add(new(Curse, T("Thunder Curse en el enemigo", "Thunder Curse on the enemy"), share, 0, T("el enemigo recibe más daño", "the enemy takes more damage"), share < .8)); }
        foreach (int id in Imagine) { var on = Spans(signs, id, end); if (on.Count > 0) ups.Add(new(id, id == Imagine[0] ? "Thunderwind Power (imagine)" : "Azure Gale (imagine)", Share(Sum(on)), on.Count, T($"{on.Count} {(on.Count == 1 ? "vez" : "veces")}", $"{on.Count}×"), false)); }
        return needs.Count + ups.Count == 0 ? null : new(needs.ToArray(), ups.ToArray());
    }
    internal static List<(float From, float To, int Most)> Spans(Sign[] signs, int buff, float end)
    {
        var all = new List<(float, float, int)>(); float from = -1; int most = 0;
        // On since before the first hit: the first thing seen of it is that it went away.
        var first = signs.FirstOrDefault(s => s.Buff == buff); if (buff != Charge && first.Buff == buff && first.Stacks == 0 && first.At > 0) all.Add((0, first.At, 1));
        foreach (var s in signs) { if (s.Buff != buff) continue; if (s.Stacks > 0) { if (from < 0) { from = Math.Max(0, s.At); most = 0; } most = Math.Max(most, s.Stacks); } else if (from >= 0) { if (s.At > from) all.Add((from, s.At, most)); from = -1; } }
        if (from >= 0 && from < end) all.Add((from, end, most)); return all;
    }
}

public sealed partial class MeterDetail
{
    /// <summary>Each Ultimate Slash of the fight: when, with how many charges and what it did.</summary>
    static void UltCard(StackPanel p, DetailData d)
    {
        if (d.Ults?.Invoke() is not { Length: > 0 } casts) return; const string name = "Ultimate Slash"; var s = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(Sigils.Icon, name, 20)); head.Children.Add(Txt(name, 13, Styles.Ink, FontWeights.SemiBold));
        var times = Txt(T($"salió {casts.Length} {(casts.Length == 1 ? "vez" : "veces")}", $"came out {casts.Length}×"), 12.5, Styles.Accent, FontWeights.SemiBold); times.Margin = new Thickness(10, 0, 0, 0); times.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(times); s.Children.Add(head);
        var how = Small(T("Pega más con cada Thunder Sigil gastado justo antes, hasta 100 cargas", "It hits harder with each Thunder Sigil spent right before, up to 100 charges")); how.Margin = new Thickness(0, 3, 0, 5); s.Children.Add(how);
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        s.Children.Add(Row((Txt(T("Momento", "When"), 10.5, Styles.Soft), 0), (Right(T("Cargas", "Charges"), Styles.Soft, 10.5), 90), (Right(T("Daño", "Damage"), Styles.Soft, 10.5), 90)));
        foreach (var c in casts) { var g = Row((Txt(MeterLook.Clock(c.At), 12, Styles.Ink), 0), (Right(c.Count + (c.AtLeast ? "+" : ""), c.Count >= Sigils.Usual ? FineInk : c.AtLeast ? Styles.Ink : LossInk), 90), (Right(c.Damage > 0 ? MeterLook.Short(c.Damage) : "-", Styles.Ink), 90)); g.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(g); }
        if (casts.Any(c => c.AtLeast)) { var say = Small(T("Con «+» fueron más: hubo un Thunder Cut sin todos los sigils y el juego no dice cuántos gastó.", "With “+” there were more: a Thunder Cut came out without all the sigils, and the game does not say how many it spent.")); say.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(say); }
        p.Children.Add(CycleBox(s));
    }

    /// <summary>In the rotation: each skill that Volt Surge changes, as Thunder Cut has its own, and the buffs that come and go.</summary>
    static void ChangedCards(StackPanel p, DetailData d)
    {
        if (d.Cuts?.Invoke() is not { } x) return; var c = d.Conditions?.Invoke();
        foreach (var o in x.Others)
        {
            var s = new StackPanel(); string name = CutName(o.Skill); var gaps = o.When.Zip(o.When.Skip(1)).Select(q => (At: q.First, Long: (double)(q.Second - q.First))).ToArray();
            var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(d.Names?.SkillIcon(o.Skill) ?? "", name, 20)); head.Children.Add(Txt(name, 13, Styles.Ink, FontWeights.SemiBold));
            var times = Txt(T($"salió {o.Uses} {(o.Uses == 1 ? "vez" : "veces")}", $"came out {o.Uses}×"), 12.5, Styles.Accent, FontWeights.SemiBold); times.Margin = new Thickness(10, 0, 0, 0); times.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(times); s.Children.Add(head);
            var how = Small(o.Skill == Cuts.Phantom ? T("Para varios enemigos. Sale en lugar de Raijin Dash con Volt Surge o el factor X1, y gasta todos los Thunder Sigils", "For many enemies. It comes out instead of Raijin Dash with Volt Surge or the factor X1, and spends all the Thunder Sigils") : T("Para un objetivo. Sale en lugar de Flash Strike con Volt Surge o el factor X1, y gasta todos los Thunder Sigils", "For one target. It comes out instead of Flash Strike with Volt Surge or the factor X1, and spends all the Thunder Sigils")); how.Margin = new Thickness(0, 3, 0, 7); s.Children.Add(how);
            var g = new UniformGrid4(); void Box(string n, string v, string color) { var b = new StackPanel(); b.Children.Add(Txt(n, 10.5, Styles.Soft)); b.Children.Add(Txt(v, 15, color, FontWeights.Bold)); g.Add(b); }
            var longest = gaps.Length == 0 ? default : gaps.MaxBy(q => q.Long);
            if (gaps.Length > 0) { var sorted = gaps.Select(q => q.Long).OrderBy(q => q).ToArray(); Box(T("Ritmo normal", "Usual pace"), T($"cada {sorted[sorted.Length / 2]:0.0} s", $"every {sorted[sorted.Length / 2]:0.0} s"), Styles.Ink); Box(T("Espera más larga", "Longest wait"), $"{longest.Long:0.0} s", Styles.Ink); }
            if (c?.Needs.FirstOrDefault(n => n.Name == name) is { } full) Box(T("Con todos los sigils", "With all the sigils"), T($"{full.Met} de {full.Of}", $"{full.Met} of {full.Of}"), full.Met == full.Of ? FineInk : LossInk);
            Box(T("Incompletos", "Came short"), o.Few.Length.ToString(), o.Few.Length == 0 ? FineInk : LossInk); s.Children.Add(g);
            if (gaps.Length > 0) { var say = Small(T($"La espera más larga empezó en {MeterLook.Clock(longest.At)}.", $"The longest wait began at {MeterLook.Clock(longest.At)}.")); say.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(say); }
            p.Children.Add(CycleBox(s));
        }
        if (c == null) return; var rest = c with { Needs = c.Needs.Where(n => !x.Others.Any(o => CutName(o.Skill) == n.Name)).ToArray() }; var more = new StackPanel(); ConditionRows(more, d, rest, false); if (more.Children.Count > 0) p.Children.Add(CycleBox(more));
    }

    /// <summary>The conditions, met or not, and the buffs that come and go.</summary>
    static void ConditionRows(StackPanel s, DetailData d, Conditions.Summary x, bool moments = true)
    {
        const string soft = "#EE9B9B", good = "#5BE08A";
        TextBlock Wrap(string t, double top) { var b = Txt(t, 11, Styles.Soft); b.TextWrapping = TextWrapping.Wrap; b.Margin = new Thickness(0, top, 0, 0); return b; }
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        void Line() { if (s.Children.Count > 0) s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 10, 0, 7) }); }
        void Put(string name, string what, string mid, string midColor, string right, string rightColor)
        {
            var g = Row((Txt(name, 12, Styles.Ink, FontWeights.SemiBold), 0), (Right(mid, midColor), 90), (Right(right, rightColor), 72)); g.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(g); if (what != "") s.Children.Add(Wrap(what, 0));
        }
        if (x == null) { Line(); s.Children.Add(Wrap(T("Las condiciones (Thunder Sigils y buffs) no salen: esta pelea se guardó con una versión anterior.", "The conditions (Thunder Sigils and buffs) are not shown: this fight was saved by an earlier version."), 0)); return; }
        if (x.Needs.Length > 0)
        {
            Line(); s.Children.Add(Row((Txt(T("Condiciones", "Conditions"), 10.5, Styles.Soft), 0), (Right(T("Se cumplió", "Met"), Styles.Soft, 10.5), 90), (Right(T("Daño", "Damage"), Styles.Soft, 10.5), 72)));
            foreach (var n in x.Needs) Put(n.Name, n.What, T($"{n.Met} de {n.Of}", $"{n.Met} of {n.Of}"), n.Met == n.Of ? good : soft, n.Damage == 0 ? "-" : "− " + MeterLook.Short(n.Damage), n.Damage == 0 ? Styles.Soft : soft);
            if (moments) Moments(s, x.Needs.SelectMany(n => n.Failed).OrderBy(f => f.At).Select(f => (f.At, f.What, f.Why)), 12);
            if (moments && x.Damage > 0) s.Children.Add(Wrap(x.Note ?? T("El daño de las condiciones es aproximado y va por lo bajo: solo cuenta que cada sigil da 25 % más a esas skills.", "The damage of the conditions is approximate and on the low side: it only counts that each sigil gives those skills 25% more."), 4));
        }
        if (x.Ups.Length > 0)
        {
            Line(); s.Children.Add(Row((Txt(T("Buffs que van y vienen", "Buffs that come and go"), 10.5, Styles.Soft), 0), (Right(T("Activo", "On"), Styles.Soft, 10.5), 90)));
            foreach (var u in x.Ups) { var g = Row((Txt(u.Name, 12, Styles.Ink, FontWeights.SemiBold), 0), (Right(Pct(u.Share), u.Bad ? soft : Styles.Ink), 90)); g.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(g); s.Children.Add(Wrap(u.Note, 0)); }
        }
    }
}
