using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What a Stormblade Moonstrike has that needs something to work: each Divine Sickle with all it should have on, the Chaos Breaker each Stormflash gives, the Moonstrikes that reach somebody,
/// and the buffs that come and go. What each condition is worth was measured by comparing Divine Sickles on the same enemy where only that one changed (its damage has no luck in it).
/// </summary>
public static class Moon
{
    public const int Divine = 1737, Wrath = 2110173, Moonstrike = 1715, Chaos = 1738, Storm = 1731, Volt = 1730, Cut = 1724, Cleave = 1742;
    public const int Twice = 2401271, Power = 3210251, Muku = 2110095, StormUp = 43201, ChaosReady = 2200641, Mark = 2200171, Seeds = 2200184, Thunder = 2200221, PowerTop = 8, ThunderTop = 10;
    public static bool Counts(int buff) => buff is Twice or Power or Wrath or Muku or StormUp or ChaosReady or Mark or Seeds or Thunder;
    /// <summary>Whether what was pressed is of this spec.</summary>
    public static bool Is((float At, int Skill)[] pressed) => pressed != null && pressed.Any(p => p.Skill is Cut or Divine);

    /// <summary>One Divine Sickle: its damage with that of Wrath, what it had on, and about how much it left behind.</summary>
    public sealed record Sickle(float At, long Damage, bool Twice, int Power, bool Wrath, bool Muku, bool Burst, bool Volt, bool Storm, int Curse, long Lost);

    /// <summary>Null: this fight did not keep it.</summary>
    public static Conditions.Summary Sum(Conditions.Sign[] signs, (float At, int Skill)[] pressed, Meter.HitMark[] log, double seconds)
    {
        if (signs == null || pressed == null || log == null || seconds < 5 || !signs.Any(s => Counts(s.Buff))) return null;
        signs = signs.OrderBy(s => s.At).ToArray(); pressed = pressed.OrderBy(p => p.At).ToArray();
        float end = Math.Max((float)seconds, Math.Max(signs[^1].At, pressed.Length == 0 ? 0 : pressed.Max(p => p.At))); double Share(double on) => Math.Clamp(on / seconds, 0, 1);
        var spans = new Dictionary<int, List<(float From, float To, int Most)>>(); List<(float From, float To, int Most)> On(int buff) { if (!spans.TryGetValue(buff, out var l)) spans[buff] = l = Conditions.Spans(signs, buff, end); return l; }
        bool Has(int buff, float at) => On(buff).Any(v => at >= v.From - .02f && at < v.To);
        // The stacks it had just before: the hit itself takes them away.
        int Stacks(int buff, float at) { int n = 0; foreach (var s in signs) { if (s.At > at - .02f) break; if (s.Buff == buff && (s.Stacks > 0 || at - s.At > .4f)) n = s.Stacks; } return n; }
        bool emblem = signs.Any(s => s.Buff is Conditions.Burst or Conditions.Charge);

        // Its hits come in the second after the press; those of the next one are the next one's.
        var used = pressed.Where(p => p.Skill == Divine && p.At >= 0).Select(p => p.At).ToArray(); var all = new List<Sickle>();
        for (int i = 0; i < used.Length; i++)
        {
            float from = used[i] - .1f, to = Math.Min(used[i] + 2, i + 1 < used.Length ? used[i + 1] - .1f : float.MaxValue); long own = 0, wrath = 0; float at = -1, last = -1;
            foreach (var h in log) { if (h.At < from || h.At >= to || h.Extra) continue; if (h.Skill == Divine) { own += h.Value; if (at < 0) at = h.At; last = h.At; } else if (h.Skill == Wrath) wrath += h.Value; }
            if (own == 0) continue;
            // Twice: the second blow comes some 70 ms after the first; on several enemies at once, each blow is one instant. Stacks from before the fight are not known: then they count as there.
            int curse = signs.FirstOrDefault(s => s.Buff == Conditions.Curse) is { Stacks: > 1 } first && first.At > at ? 4 : 0; foreach (var s in signs) if (s.Buff == Conditions.Curse && s.At <= at && at - s.At < 10) curse = s.Stacks;
            var x = new Sickle(at, own + wrath, last - at > .035f || Has(Twice, at), Math.Min(PowerTop, signs.Any(s => s.Buff == Power && s.At < at) ? Stacks(Power, at) : PowerTop), wrath > 0, Has(Muku, at), !emblem || Has(Conditions.Burst, at), Has(Cuts.Surge, at), Has(StormUp, at), Math.Min(4, curse), 0);
            all.Add(x with { Lost = (long)(x.Damage * (Whole(x) - 1)) });
        }
        var needs = new List<Conditions.Need>(); string T1(string n) => T($"Divine salió {n}", $"Divine came out {n}");
        void Put(string name, string what, Func<Sickle, bool> met, Func<Sickle, double> worth, Func<Sickle, string> say)
        {
            var no = all.Where(d => !met(d)).ToArray(); needs.Add(new(name, what, all.Count - no.Length, all.Count, (long)no.Sum(d => d.Damage * (worth(d) - 1)), no.Select(d => (d.At, say(d), "")).ToArray()));
        }
        if (all.Count > 0)
        {
            if (signs.Any(s => s.Buff == Twice)) Put(T("Divine doble (factor X3)", "Double Divine (factor X3)"), T("cada Stormflash hace que los 2 siguientes peguen dos veces", "each Stormflash makes the next 2 hit twice"), d => d.Twice, _ => 2, _ => T1(T("sin pegar doble", "without hitting twice")));
            if (signs.Any(s => s.Buff == Power)) Put(T("Divine con las 8 cargas de Tonatiuh", "Divine with the 8 stacks of Tonatiuh"), T("se gana una con cada habilidad; cada una da 2 % más", "one for each skill used; each gives 2% more"), d => d.Power >= PowerTop, d => (1 + OfPower * PowerTop) / (1 + OfPower * d.Power), d => T1(T($"con {d.Power} de 8 cargas", $"with {d.Power} of 8 stacks")));
            if (emblem) Put(T("Divine con Burst (emblema)", "Divine with Burst (emblem)"), T("pega un 20 % más", "it hits 20% harder"), d => d.Burst, _ => OfBurst, _ => T1(T("sin Burst", "without Burst")));
            if (signs.Any(s => s.Buff == Conditions.Curse)) Put(T("Divine con Thunder Curse en 4", "Divine with Thunder Curse at 4"), T("cada carga da 2 % más", "each stack gives 2% more"), d => d.Curse >= 4, d => 1.08 / (1 + .02 * d.Curse), d => T1(T($"con {d.Curse} de 4", $"with {d.Curse} of 4")));
            Put(T("Divine con Stormflash", "Divine with Stormflash"), T("pega un 5 % más", "it hits 5% harder"), d => d.Storm, _ => OfStorm, _ => T1(T("sin Stormflash", "without Stormflash")));
        }
        // Chaos Breaker: one with each Stormflash; the next Stormflash does not add another.
        var given = On(ChaosReady); var thrown = pressed.Where(p => p.Skill == Chaos).Select(p => p.At).ToArray(); var past = new List<float>(); int could = 0;
        foreach (float s in pressed.Where(p => p.Skill == Storm && p.At >= 0).Select(p => p.At))
        {
            float next = pressed.Where(p => p.Skill == Storm && p.At > s + 1).Select(p => p.At).DefaultIfEmpty(end).First(); if (next >= end && end - s < 12) continue; // no time for it
            could++; if (!thrown.Any(c => c >= s && c <= next + .2f)) past.Add(s);
        }
        if (given.Count > 0 && could > 0) needs.Add(new("Chaos Breaker", T("sale uno con cada Stormflash y duplica las cargas 12 s", "one with each Stormflash; it doubles the charges for 12 s"), could - past.Count, could, 0, past.Select(t => (t, T("El Chaos Breaker de ese Stormflash no se usó", "The Chaos Breaker of that Stormflash was not used"), "")).ToArray()));
        // Moonstrike: with nobody in reach it does not bring Stormflash forward either.
        var moons = pressed.Where(p => p.Skill == Moonstrike && p.At >= 0 && p.At < end - 1).Select(p => p.At).ToArray(); var air = moons.Where(m => !log.Any(h => h.Skill == Moonstrike && h.At >= m - .05f && h.At < m + 1.5f)).ToArray();
        if (moons.Length > 0) { long each = log.Where(h => h.Skill == Moonstrike && !h.Extra).Sum(h => (long)h.Value) / Math.Max(1, moons.Length - air.Length); needs.Add(new("Moonstrike", T("que pegó: con el set, cada golpe adelanta Stormflash 0,7 s", "that landed: with the set, each hit brings Stormflash 0.7 s closer"), moons.Length - air.Length, moons.Length, each * air.Length, air.Select(t => (t, T("Moonstrike no le pegó a nadie", "Moonstrike hit nobody"), "")).ToArray())); }

        var ups = new List<Conditions.Up>(); double Time(int buff, int least = 1) => least <= 1 ? On(buff).Sum(v => Math.Min(v.To, end) - v.From) : At(signs, buff, least, end);
        void Up(int buff, string name, string note, double low = 0, int least = 1) { if (!signs.Any(s => s.Buff == buff)) return; double share = Share(Time(buff, least)); ups.Add(new(buff, name, share, On(buff).Count, note, share < low)); }
        int inside = all.Count(d => d.Wrath), muku = all.Count(d => d.Muku), volt = all.Count(d => d.Volt); string Of(int n) => T($"{n} de {all.Count} Divine", $"{n} of {all.Count} Divines");
        Up(StormUp, "Stormflash", T("con él salen 2 Storm Scythe en vez de 1: es lo que más Divine da", "with it 2 Storm Scythes come out instead of 1: it is what gives most Divines"), .7);
        Up(Wrath, "Tonatiuh", T($"{Of(inside)} dentro. Cada uno pega un 80 % más", $"{Of(inside)} inside. Each one hits 80% harder"));
        Up(Muku, "Muku Chief", T($"{Of(muku)} dentro. Cada uno pega un 18 % más", $"{Of(muku)} inside. Each one hits 18% harder"));
        if (emblem) Up(Conditions.Burst, T("Burst (emblema)", "Burst (emblem)"), T("más ATK; quedarse quieto lo alarga hasta 5 s", "more ATK; standing still holds it up to 5 s longer"), .65);
        Up(Cuts.Surge, "Volt Surge", T($"{Of(volt)} dentro. Más ATK (7 %) y llena los Thunder Sigils", $"{Of(volt)} inside. More ATK (7%) and fills the Thunder Sigils"));
        Up(Seeds, T("Cargas dobles de Chaos Breaker", "Double charges of Chaos Breaker"), T("Storm Scythe se llena más rápido", "Storm Scythe fills up faster"));
        Up(Thunder, T("Thunder Power en 10", "Thunder Power at 10"), T("+28 de daño de trueno por carga; cae si no pegas en 10 s", "+28 Thunder DMG a stack; it falls after 10 s without a hit"), .85, ThunderTop);
        Up(Mark, "Breath of Mark", T("lo pone Moonstrike 15 s: más Thunderstrike, y con el set, Lucky Strike más fuerte", "Moonstrike gives it for 15 s: more Thunderstrikes and, with the set, stronger Lucky Strikes"), .9);
        return needs.Count + ups.Count == 0 ? null : new(needs.ToArray(), ups.ToArray()) { Sickles = all.ToArray(), Note = T("Lo que vale cada condición está medido golpe por golpe. Cada una se cuenta por separado: si a un Divine le faltaron dos, perdió algo más que la suma.", "What each condition is worth was measured hit by hit. Each is counted on its own: a Divine that lacked two lost a little more than their sum.") };
    }
    const double OfPower = .022, OfBurst = 1.2, OfStorm = 1.05;
    /// <summary>How much more it would have been with what can always be had: all but the imagines and Volt Surge, that are not always there.</summary>
    static double Whole(Sickle d) => (d.Twice ? 1 : 2) * ((1 + OfPower * PowerTop) / (1 + OfPower * d.Power)) * (d.Burst ? 1 : OfBurst) * (1.08 / (1 + .02 * d.Curse)) * (d.Storm ? 1 : OfStorm);
    /// <summary>Seconds a buff had at least so many stacks.</summary>
    static double At(Conditions.Sign[] signs, int buff, int least, float end)
    {
        double on = 0; var l = signs.Where(s => s.Buff == buff).ToArray(); for (int i = 0; i < l.Length; i++) if (l[i].Stacks >= least) on += Math.Max(0, Math.Min(end, i + 1 < l.Length ? l[i + 1].At : end) - Math.Max(0, l[i].At)); return on;
    }
}

public sealed partial class MeterDetail
{
    /// <summary>In the rotation: every Divine Sickle, with what it had and what it lacked.</summary>
    static void MoonCards(StackPanel p, DetailData d)
    {
        if (d.Cuts != null || d.Conditions?.Invoke() is not { Sickles: { Length: > 0 } all } c) return;
        var s = new StackPanel(); var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(d.Names?.SkillIcon(Moon.Divine) ?? "", "Divine Sickle", 20)); head.Children.Add(Txt(T("Cada Divine Sickle", "Every Divine Sickle"), 13, Styles.Ink, FontWeights.SemiBold));
        long sum = all.Sum(x => x.Damage); var share = Txt(T($"{all.Length} · {Pct((double)sum / Math.Max(1, d.Damage))} de {(d.Me ? "tu" : "su")} daño", $"{all.Length} · {Pct((double)sum / Math.Max(1, d.Damage))} of {(d.Me ? "your" : "their")} damage"), 12.5, Styles.Accent, FontWeights.SemiBold); share.Margin = new Thickness(10, 0, 0, 0); share.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(share); s.Children.Add(head);
        var how = Small(T("El daño lleva sumado el de Tonatiuh. «Le faltó» no cuenta Tonatiuh, Muku ni Volt Surge: no se pueden tener siempre.", "The damage includes that of Tonatiuh. “Lacked” leaves out Tonatiuh, Muku and Volt Surge: they cannot always be there.")); how.Margin = new Thickness(0, 3, 0, 6); s.Children.Add(how);
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        s.Children.Add(Row((Txt(T("Tenía", "Had"), 10.5, Styles.Soft), 0), (Right(T("Le faltó", "Lacked"), Styles.Soft, 10.5), 190), (Right(T("Daño", "Damage"), Styles.Soft, 10.5), 64)));
        const int most = 40;
        foreach (var x in all.Take(most))
        {
            var had = new List<string>(); if (x.Wrath) had.Add("Tonatiuh"); if (x.Muku) had.Add("Muku"); if (x.Volt) had.Add("Volt Surge");
            var no = new List<string>(); if (!x.Twice) no.Add(T("doble", "double")); if (!x.Burst) no.Add("Burst"); if (!x.Storm) no.Add("Stormflash"); if (x.Power < Moon.PowerTop) no.Add(Moon.PowerTop - x.Power == 1 ? T("1 carga", "1 stack") : T($"{Moon.PowerTop - x.Power} cargas", $"{Moon.PowerTop - x.Power} stacks")); if (x.Curse < 4) no.Add("Thunder Curse");
            var left = Txt(MeterLook.Clock(x.At) + "   ", 12, Styles.Ink, FontWeights.SemiBold); left.Inlines.Add(new System.Windows.Documents.Run(had.Count == 0 ? T("sin imagines", "no imagines") : string.Join(" + ", had)) { Foreground = Hex(had.Count == 0 ? Styles.Soft : Styles.Ink), FontWeight = FontWeights.Normal });
            var lack = Right(no.Count == 0 ? T("nada", "nothing") : string.Join(", ", no), no.Count == 0 ? FineInk : LossInk, 11.5); lack.TextWrapping = TextWrapping.Wrap;
            var l = Row((left, 0), (lack, 190), (Right(MeterLook.Short(x.Damage), Styles.Ink), 64)); l.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(l);
        }
        if (all.Length > most) s.Children.Add(Small(T($"y {all.Length - most} más", $"and {all.Length - most} more")));
        p.Children.Add(CycleBox(s)); var more = new StackPanel(); ConditionRows(more, d, c, false); if (more.Children.Count > 0) p.Children.Add(CycleBox(more));
    }
}
