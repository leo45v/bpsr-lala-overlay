using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What a Twin Striker Formless needs so that everything works: the three stacks of Stat Symphony, Rage Cleave as soon as it is ready, Blazing Pact on something that hits, and the buffs that
/// come and go. What each is worth was measured on recordings, comparing the same hit with and without it (its damage has no luck in it, except when it is critical).
/// </summary>
public static class Formless
{
    public const int Assault = 1607, Ascension = 1605, Axe = 1612, Upper = 1619, Soaring = 1620, Cleave = 1608, CleaveEnd = 1611, Wasteland = 1615, Meteor = 160102;
    public const int WastelandUp = 35102, Pact = 2208141, SoaringReady = 2208151, Blaze = 2208152, Finale = 2208271, SetUp = 2409131, Avatar = 2110176, Cocoon = 2110075, Level = 2208131, Combo = 2208301;
    /// <summary>Stat Symphony: one buff for each kind of skill (basic, special, expertise, ultimate), and the one that doubles them.</summary>
    public const int Basic = 3006102, Special = 3006103, Expertise = 3006104, Ultimate = 3006105, Perfect = 3006192, FourfoldNode = 3006200;
    static readonly int[] Symphony = { Basic, Special, Expertise, Ultimate };
    public static bool Counts(int buff) => buff is WastelandUp or Pact or SoaringReady or Blaze or Finale or SetUp or Avatar or Cocoon or Basic or Special or Expertise or Ultimate or Perfect or Level or Combo;
    /// <summary>The same stacks again say nothing, except of the Soaring Flame: another one while it waits is one that is lost.</summary>
    public static bool Renews(int buff) => buff != SoaringReady && Counts(buff);
    /// <summary>Whether what was pressed is of this spec.</summary>
    public static bool Is((float At, int Skill)[] pressed) => pressed != null && pressed.Any(p => p.Skill == Axe) && pressed.Any(p => p.Skill == Cleave);

    /// <summary>When Rage Cleave is ready again, from what the game says of its cooldown: how much of it has passed, several times in each one. It runs faster than the stats say
    /// (Wasteland's End, Formless), so its pace is taken from those messages: the slowest seen, that the leaps of Time Wheel Rewind do not change. Only your own is sent.</summary>
    public struct Ready
    {
        int duration, passed; double at, pace;
        public void Said(int whole, int gone, double t)
        {
            if (whole <= 0) return;
            if (gone < passed || whole != duration) pace = 0; else if (t - at > .3 && gone > passed) { double now = (gone - passed) / (t - at); pace = pace == 0 ? now : Math.Min(pace, now); }
            duration = whole; passed = gone; at = t;
        }
        /// <summary>Seconds it was ready before now; -1 when not known.</summary>
        public readonly double Waited(double t) => duration <= 0 || pace <= 0 ? -1 : Math.Max(0, t - at - Math.Max(0, duration - passed) / pace);
    }

    /// <summary>What a skill gives: its damage with that of the Formless Flame Slash it set off, the times used, those that hit nobody, and the time they took.</summary>
    public sealed record Use(int Skill, string Name, int Times, int Empty, long Damage, double Seconds);

    /// <summary>With three stacks everything hits about 13% harder (20% Oath DMG and the ATK of the third); without the node that gives the Oath DMG, only the ATK.</summary>
    const double OfSymphony = .13, OfStack = .03, OfPact = .2;
    /// <summary>What a later Rage Cleave costs, counting what was used meanwhile.</summary>
    const double OfWaiting = .7;

    /// <summary>Null: this fight did not keep it.</summary>
    public static Conditions.Summary Sum(Conditions.Sign[] signs, (float At, int Skill)[] pressed, Meter.HitMark[] log, double seconds, Talents.Seen talents)
    {
        if (signs == null || pressed == null || log == null || seconds < 5 || !signs.Any(s => Counts(s.Buff))) return null;
        // To the tenth, as fights are saved, and in one order: the same numbers now and in the history.
        static float Tenth(float at) => (float)(Math.Round(at * 10) / 10);
        log = log.Select(h => h with { At = Tenth(h.At) }).OrderBy(h => h.At).ThenBy(h => h.Skill).ThenBy(h => h.Value).ToArray(); if (Procs.Sum(log) is not { Known: true } proc) return null;
        var hits = log.Where(h => !h.Extra && (proc.BySkill.ContainsKey(h.Skill) || Array.IndexOf(proc.Rule.Stages, h.Skill) >= 0)).Select(h => (At: (double)h.At, h.Skill, Value: (long)h.Value)).OrderBy(h => h.At).ToArray(); if (hits.Length == 0) return null;
        signs = signs.Select(s => s with { At = (float)(Math.Round(s.At * 100) / 100) }).OrderBy(s => s.At).ToArray(); pressed = pressed.Where(p => p.At >= -1).Select(p => (At: Tenth(p.At), p.Skill)).OrderBy(p => p.At).ToArray();
        float end = Math.Max((float)seconds, Math.Max(signs[^1].At, pressed.Max(p => p.At))); double Share(double on) => Math.Clamp(on / seconds, 0, 1);
        var spans = new Dictionary<int, List<(float From, float To, int Most)>>(); List<(float From, float To, int Most)> On(int buff) { if (!spans.TryGetValue(buff, out var l)) spans[buff] = l = Conditions.Spans(signs, buff, end); return l; }
        bool Has(int buff, double at) => On(buff).Any(v => at >= v.From - .02 && at < v.To);
        var needs = new List<Conditions.Need>();

        // Rage Cleave: what gives the most. Only the time with something to hit counts, so neither the boss's pauses nor the ultimate do.
        var cleaves = pressed.Where(p => p.Skill == Cleave).Select(p => (double)p.At).ToArray(); long most = proc.BySkill.Where(b => b.Key is >= Cleave and <= CleaveEnd or Meteor).Sum(b => b.Value.Own + b.Value.Added);
        double Busy(double from, double to) { double busy = to - from, last = from; foreach (var h in hits) { if (h.At <= from) continue; double at = Math.Min(h.At, to); if (at - last > 1) busy -= at - last - 1; last = at; if (h.At >= to) return busy; } return busy - Math.Max(0, to - last - 1); }
        if (cleaves.Length > 3)
        {
            var turns = cleaves.Zip(cleaves.Skip(1)).Select(q => (At: q.First, Next: q.Second, Long: Busy(q.First, q.Second))).ToArray(); var sorted = turns.Select(t => t.Long).OrderBy(t => t).ToArray(); double usual = sorted[sorted.Length / 2], each = (double)most / cleaves.Length / Math.Max(1, usual) * OfWaiting;
            var known = signs.Where(s => s.Buff == Cleave && s.Stacks > 0).Select(s => (At: (double)s.At, Long: s.Stacks > 1 ? Busy(s.At - (s.Stacks - 1) / 10.0, s.At) : 0)).ToArray();
            if (known.Length > 2)
            {
                // Half a second is what the skill before it takes to end.
                var slow = known.Where(k => k.Long >= 1).ToArray();
                needs.Add(new(T("Rage Cleave a tiempo", "Rage Cleave on time"), T($"es lo que más pega: úsala en cuanto esté lista. Su ritmo fue cada {usual:0.0} s", $"it is what hits hardest: use it as soon as it is ready. Its pace was every {usual:0.0} s"), known.Length - slow.Length, known.Length, (long)slow.Sum(k => (k.Long - .5) * each), slow.Select(k => ((float)k.At, T($"Rage Cleave esperó lista {k.Long:0.0} s", $"Rage Cleave waited ready for {k.Long:0.0} s"), "")).ToArray()));
            }
            else
            {
            var late = turns.Where(t => t.Long > usual + 1).ToArray();
            needs.Add(new(T("Rage Cleave a tiempo", "Rage Cleave on time"), T($"es lo que más pega: su ritmo fue cada {usual:0.0} s", $"it is what hits hardest: its pace was every {usual:0.0} s"), turns.Length - late.Length, turns.Length, (long)late.Sum(t => (t.Long - usual) * each), late.Select(t => ((float)t.Next, T($"Rage Cleave llegó {t.Long - usual:0.0} s tarde", $"Rage Cleave came {t.Long - usual:0.0} s late"), "")).ToArray()));
            }
            var cut = cleaves.Where((c, i) => c < end - 4 && !pressed.Any(p => p.Skill == CleaveEnd && p.At > c && p.At < (i + 1 < cleaves.Length ? cleaves[i + 1] : c + 8))).ToArray(); var last = proc.BySkill.GetValueOrDefault(CleaveEnd); long blow = last.Hits > 0 ? 2 * (last.Own + last.Added) / last.Hits : 0;
            needs.Add(new(T("Rage Cleave completo", "Whole Rage Cleave"), T("con sus 4 golpes seguidos: el cuarto es el más fuerte", "with its 4 blows in a row: the fourth is the strongest"), cleaves.Length - cut.Length, cleaves.Length, cut.Length * blow, cut.Select(c => ((float)c, T("Rage Cleave se cortó antes del cuarto golpe", "Rage Cleave was cut before its fourth blow"), "")).ToArray()));
        }

        // Stat Symphony: second by second, only those with something to hit.
        if (signs.Any(s => Array.IndexOf(Symphony, s.Buff) >= 0))
        {
            int Stacks(double at) => Symphony.Count(b => Has(b, at)); bool oath = talents?.Buffs == null || !talents.Buffs.Any(b => b / 1000 == 3006) || talents.Buffs.Contains(FourfoldNode); double worth = oath ? OfSymphony : OfStack;
            double begin = hits[0].At + 3; long low = 0; foreach (var h in hits) if (h.At >= begin && Stacks(h.At) < 3) low += h.Value;
            var active = hits.Where(h => h.At >= begin).Select(h => (int)h.At).Distinct().ToArray(); int with = active.Count(s => Stacks(s + .5) >= 3);
            var gaps = new List<(double From, double To)>(); for (double t = begin; t < hits[^1].At; t += .1) if (Stacks(t) < 3) { if (gaps.Count > 0 && t - gaps[^1].To < .15) gaps[^1] = (gaps[^1].From, t); else gaps.Add((t, t)); }
            string Why(double at) { if (On(Perfect).Any(v => Math.Abs(v.To - at) < .5)) return T("se gastó Perfect Symphony: hay que rehacerlas", "Perfect Symphony was spent: they have to be built again"); return !Has(Basic, at + .1) ? T("faltó un golpe básico", "a basic attack was missing") : !Has(Special, at + .1) ? T("faltó Blazing Ascension", "Blazing Ascension was missing") : T("faltó una skill de Expertise", "an Expertise Skill was missing"); }
            if (active.Length > 0) needs.Add(new(T("Stat Symphony con 3 cargas", "Stat Symphony at 3 stacks"), (oath ? T("en segundos. Con 3 todo pega cerca de 13 % más", "in seconds. At 3 everything hits about 13% harder") : T("en segundos. Cada carga da más ATK", "in seconds. Each stack gives more ATK")) + T(": básico, especial y Expertise", ": basic, special and Expertise"), with, active.Length, (long)(low * worth), gaps.Where(g => g.To - g.From >= .9).Select(g => ((float)g.From, T($"Menos de 3 cargas durante {g.To - g.From:0.0} s", $"Under 3 stacks for {g.To - g.From:0.0} s"), Why(g.From))).ToArray()));
        }

        // Blazing Pact: for the next Expertise Skill, and only for its own hits.
        var pacts = On(Pact).Where(v => v.From < end - 3).ToArray();
        if (pacts.Length > 0)
        {
            var first = proc.BySkill.GetValueOrDefault(Cleave); double best = first.Hits > 0 ? 2.0 * first.Own / first.Hits * OfPact : 0; var bad = new List<(float At, string What, string Why)>(); double lost = 0; int known = 0;
            foreach (var v in pacts)
            {
                var next = pressed.Where(p => p.Skill is Assault or Cleave or Axe && p.At > v.From + .05f).Take(1).ToArray(); if (next.Length == 0 || next[0].At > v.To + .3f) continue; known++; var n = next[0];
                float until = pressed.Where(p => p.At > n.At + .02f).Select(p => p.At).DefaultIfEmpty(n.At + 2).First(); var own = hits.Where(h => h.Skill == n.Skill && h.At >= n.At - .1 && h.At <= Math.Min(until + .1, n.At + 2)).ToArray();
                if (n.Skill == Cleave || n.Skill == Axe && own.Length > 0) continue;
                lost += Math.Max(0, best - OfPact * own.Sum(h => h.Value)); bad.Add((n.At, n.Skill == Axe ? T("Blazing Pact se gastó en un Axe Wind cortado", "Blazing Pact went to an Axe Wind that was cut") : T("Blazing Pact se gastó en otro Blazing Assault", "Blazing Pact went to another Blazing Assault"), ""));
            }
            if (known > 0) needs.Add(new("Blazing Pact", T("en Rage Cleave o Axe Wind: +20 %, solo a su golpe", "on Rage Cleave or Axe Wind: +20%, only to its own hit"), known - bad.Count, known, (long)lost, bad.ToArray()));
        }

        // Soaring Flame: only one is kept.
        var given = signs.Where(s => s.Buff == SoaringReady).ToArray(); var over = new List<float>(); int came = 0; float since = -1;
        // One that comes in the same moment as another cannot be helped.
        foreach (var s in given) { if (s.Stacks > 0) { came++; if (since >= 0 && s.At - since >= 1) over.Add(s.At); if (since < 0 || s.At - since >= 1) since = s.At; } else since = -1; }
        if (came > 0) needs.Add(new("Soaring Flame", T("usada antes de que llegue otra: no se acumulan, y Wasteland's End regala una", "used before another comes: they do not add up, and Wasteland's End gives one"), came - over.Count, came, 0, over.Select(t => (t, T("Llegó otra Soaring Flame y ya había una", "Another Soaring Flame came with one waiting"), pressed.Any(p => p.Skill == Wasteland && Math.Abs(p.At - t) < 1) ? "Wasteland's End" : "")).ToArray()));

        var ups = new List<Conditions.Up>();
        void Up(int buff, string name, string note, double low = 0) { if (!signs.Any(s => s.Buff == buff)) return; double share = Share(On(buff).Sum(v => Math.Min(v.To, end) - v.From)); ups.Add(new(buff, name, share, On(buff).Count, note, share < low)); }
        Up(WastelandUp, "Wasteland's End", T("5 % más de daño y recargas más rápidas. Con el set de 4 vuelve casi enseguida", "5% more damage and faster cooldowns. With the 4-piece set it is back almost at once"), .85);
        Up(Blaze, "Blaze", T("10 % más de fuego y pone Burn. La renueva cada Soaring Flame", "10% more Fire DMG and adds Burn. Each Soaring Flame renews it"), .85);
        // The ones that build up count only while they are full.
        void Full(int buff, int most, string name, string note)
        {
            if (!signs.Any(s => s.Buff == buff)) return; double on = 0, from = -1; int times = 0;
            foreach (var s in signs.Where(s => s.Buff == buff)) { if (s.Stacks >= most) { if (from < 0) { from = Math.Max(0, s.At); times++; } } else if (from >= 0) { on += s.At - from; from = -1; } }
            if (from >= 0) on += end - from; ups.Add(new(buff, name, Share(on), times, note, Share(on) < .85));
        }
        Full(Level, 6, T("Formless con 6 cargas", "Formless at 6 stacks"), T("con sus talentos, cada carga da 2.5 % de Strength y 2 % de daño de Lucky Strike", "with its talents, each stack gives 2.5% Strength and 2% Lucky Strike DMG"));
        Full(Combo, 3, T("Formless Combo con 3 cargas", "Formless Combo at 3 stacks"), T("sube hasta 81 % el multiplicador de Lucky Strike. Dura 8 s sin renovarla", "raises the Lucky Strike multiplier by up to 81%. Lasts 8 s unless renewed"));
        Up(Perfect, "Perfect Symphony", T("duplica Stat Symphony 10 s y luego borra sus cargas", "doubles Stat Symphony for 10 s, then takes its stacks away"));
        var big = On(Finale).Concat(On(SetUp)).ToArray(); var called = On(Avatar).Concat(On(Cocoon)).ToArray(); int inside = called.Count(i => big.Any(b => b.From < i.To && b.To > i.From && Math.Min(b.To, i.To) - Math.Max(b.From, i.From) > 7));
        int boost = signs.Any(s => s.Buff == Finale) ? Finale : SetUp; bool both = boost == Finale && signs.Any(s => s.Buff == SetUp);
        Up(boost, T("Después del ultimate", "After the ultimate"), (both ? T("con el talento y el set, 22 % más durante 15 s", "with the talent and the set, 22% more for 15 s") : T("cerca de 10 % más durante 15 s", "about 10% more for 15 s")) + (called.Length > 0 ? T($". {inside} de {called.Length} imagines se usaron con él", $". {inside} of {called.Length} imagines were used with it") : ""));
        Up(Avatar, "Avatar of the End", T("cada golpe pega cerca de 22 % más", "each hit about 22% harder")); Up(Cocoon, "Cocoon Tech", T("cada golpe pega cerca de 30 % más", "each hit about 30% harder"));

        // What each skill gives for the time it takes.
        var uses = new List<Use>();
        void Put(int skill, string name, int[] keys, int[] own)
        {
            double time = 0; int times = 0, empty = 0;
            for (int i = 0; i < pressed.Length; i++)
            {
                if (Array.IndexOf(keys, pressed[i].Skill) < 0) continue; double at = pressed[i].At, next = i + 1 < pressed.Length ? pressed[i + 1].At : at + .5; time += Math.Clamp(next - at, 0, 1.4); if (pressed[i].Skill != skill) continue; times++;
                if (skill == Axe && !hits.Any(h => h.Skill == Axe && h.At >= at + .1 && h.At <= Math.Min(next + .1, at + 2))) empty++;
            }
            long damage = proc.BySkill.Where(b => Array.IndexOf(own, b.Key) >= 0).Sum(b => b.Value.Own + b.Value.Added); if (times > 0 && time > 0) uses.Add(new(skill, name, times, empty, damage, time));
        }
        Put(Cleave, "Rage Cleave", new[] { 1608, 1609, 1610, 1611 }, new[] { 1608, 1609, 1610, 1611, Meteor }); Put(Axe, "Axe Wind", new[] { Axe }, new[] { Axe }); Put(Assault, "Blazing Assault", new[] { Assault }, new[] { Assault }); Put(Ascension, "Blazing Ascension", new[] { Ascension }, new[] { Ascension }); Put(Soaring, "Soaring Flame", new[] { Upper, Soaring }, new[] { Upper, Soaring });
        return new(needs.ToArray(), ups.ToArray()) { Uses = uses.OrderByDescending(u => u.Damage / u.Seconds).ToArray(), Note = T("Lo que vale cada condición está medido golpe por golpe, y es aproximado. Lo que lleva un guion no quita daño por sí solo.", "What each condition is worth was measured hit by hit, and is approximate. What shows a dash takes no damage away by itself.") };
    }
}

public sealed partial class MeterDetail
{
    /// <summary>In the rotation: what each skill gives for the time it takes, and the conditions.</summary>
    static void FormlessCards(StackPanel p, DetailData d)
    {
        if (d.Conditions?.Invoke() is not { Uses: { Length: > 0 } all } c) return;
        var s = new StackPanel(); s.Children.Add(Txt(T("Lo que rinde cada skill", "What each skill gives"), 13, Styles.Ink, FontWeights.SemiBold));
        var how = Small(T("Con los Formless Flame Slash que dispara, y Rage Cleave también con sus meteoros. «Por segundo» es lo que da por el tiempo que ocupa: la de arriba va primero.", "With the Formless Flame Slash it sets off, and Rage Cleave also with its meteors. “Per second” is what it gives for the time it takes: the one on top goes first.")); how.Margin = new Thickness(0, 3, 0, 6); s.Children.Add(how);
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        s.Children.Add(Row((Txt("", 10.5, Styles.Soft), 0), (Right(T("Usos", "Uses"), Styles.Soft, 10.5), 50), (Right(T("Por uso", "Per use"), Styles.Soft, 10.5), 74), (Right(T("Por segundo", "Per second"), Styles.Soft, 10.5), 84)));
        foreach (var u in all)
        {
            var name = new StackPanel { Orientation = Orientation.Horizontal }; name.Children.Add(Icon(d.Names?.SkillIcon(u.Skill) ?? "", u.Name, 18)); name.Children.Add(Txt(u.Name, 12, Styles.Ink, FontWeights.SemiBold));
            var l = Row((name, 0), (Right(u.Times.ToString("N0"), Styles.Ink), 50), (Right(MeterLook.Short(u.Damage / u.Times), Styles.Ink), 74), (Right(MeterLook.Short((long)(u.Damage / u.Seconds)), u == all[0] ? FineInk : Styles.Ink), 84)); l.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(l);
        }
        if (all.FirstOrDefault(u => u.Skill == Formless.Axe) is { Empty: > 0 } axe) { var say = Small(T($"{axe.Empty} de los {axe.Times} Axe Wind se cortaron antes de pegar. No cuenta como daño perdido: cortado así no gasta resistencia y también suma Formless.", $"{axe.Empty} of the {axe.Times} Axe Winds were cut before hitting. It does not count as damage lost: cut like that it spends no stamina and still adds Formless.")); say.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(say); }
        p.Children.Add(CycleBox(s)); var more = new StackPanel(); ConditionRows(more, d, c, false); if (more.Children.Count > 0) p.Children.Add(CycleBox(more));
    }
}
