using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What a Stormblade Iaido lost: blows of the skills that need something to come out (Thunder Cut, Dracoflash and Phantom Slash) that did not land, charges over the 8 it holds and the waits between Thunder Cuts.
/// Measured hit by hit on several players: every Dracoflash gives 4 Thundrage (now and then one more) and 3 blows, every Thunder Cut takes 5. Phantom Slash, the one for many enemies, has 3 blows and a last one, on each enemy.
/// </summary>
public static class Cuts
{
    public const int Draco = 1735, Volt = 1730, Surge = 43101, Slash = 1745, Phantom = 1736, PhantomEnd = 179904; const double Stopped = 3; const int Each = 3, Cap = 8, Takes = 5;

    /// <summary>
    /// What changes the reading and depends on what each one has: Might, Dracoflash holds Volt Surge 1.2 s longer; Rise, Dracoflash gives 4 Thundrage and not 1;
    /// Follow, an emblem factor by which a Dracoflash comes out after each Thunder Cut, even without Volt Surge; Wave, another by which each Thunder Cut has one blow more. Null: not known. Tree: their talents were read.
    /// </summary>
    public sealed record Kit(bool? Might, bool? Rise, bool? Follow, bool? Wave, bool Tree)
    {
        const int MightNode = 2200430, MightSeen = 2200431, RiseNode = 2200490, FollowNode = 3050540, FollowSeen = 3050541, WaveNode = 3050470;
        public double Holds => Might == false ? 0 : 1.2; public int Gives => Rise == false ? 1 : 4;
        /// <summary>What was seen on them in the fight goes before the tree, which may be from another moment. Not seeing it proves nothing: short buffs are not always kept.</summary>
        public static Kit Of(ICollection<int> seen, Talents.Seen tree, DateTime? fight)
        {
            if (tree != null && (Talents.Of(tree.Spec)?.Name != "Iaido" || fight is { } f && Talents.Another(tree, f))) tree = null;
            bool? Has(int node) => tree == null ? null : Array.IndexOf(tree.Buffs, node) >= 0;
            bool? Gem(int factor) => tree == null || !tree.Buffs.Any(b => Talents.Factor(b) != null) ? null : Array.IndexOf(tree.Buffs, factor) >= 0;
            return new(seen.Contains(MightSeen) ? true : Has(MightNode), Has(RiseNode), seen.Contains(FollowSeen) ? true : Gem(FollowNode), Gem(WaveNode), tree != null);
        }
    }

    /// <summary>Charges lost at one moment: how many, how many it already had (0: not known), and whether Volt Surge came right after.</summary>
    /// <remarks>ByLuck: how many of them were because of the emblem factor that gives one more by luck. Left: the seconds Volt Surge still had (NaN: not known). Kept: it was about to end and that Dracoflash held it, so nothing better could be done.</remarks>
    public readonly record struct Over(float At, int Lost, int Had, bool BeforeVolt, double Left, bool Kept, int ByLuck = 0);
    /// <summary>A wait between two Thunder Cuts much longer than usual. Volt: Volt Surge was used meanwhile.</summary>
    public readonly record struct Wait(float At, double Extra, bool Volt, Reason Why, double Long, double Still, int[] Used);
    /// <summary>What was going on. Unknown: nothing in the fight tells. Quiet: hardly anybody in the group was hitting. Idle: nothing was used for a while. Busy: other skills were.</summary>
    public enum Reason { Unknown, Died, Quiet, Idle, Busy }
    /// <summary>One use whose blows did not all come out.</summary>
    public readonly record struct Miss(float At, int Skill, int Came, int Of, Reason Why);
    /// <summary>A skill that only comes out when Volt Surge, or a factor of the emblem, changes another into it: its uses, the blows each one has and those missing (End: of them, last ones, which hit harder).</summary>
    public sealed record Changed(int Skill, int Uses, int Each, int Missing, int End, (float At, int Came)[] Few, float[] When);
    public sealed record Summary(Cycles.Summary Cut, float[] CutWhen, Changed[] Others, int[] Used, Over[] Overs, Wait[] Waits, Miss[] Misses, Kit Has, int Extras)
    {
        public int Dracos => Others.FirstOrDefault(o => o.Skill == Draco)?.Uses ?? 0; public int DracoMissing => Others.FirstOrDefault(o => o.Skill == Draco)?.Missing ?? 0;
        public float[] DracoWhen => Others.FirstOrDefault(o => o.Skill == Draco)?.Few.Select(f => f.At).ToArray() ?? Array.Empty<float>();
        /// <summary>Those that could have been used; the ones that kept Volt Surge going are apart.</summary>
        public int Lost => Overs.Where(o => !o.Kept).Sum(o => o.Lost); public int Kept => Overs.Where(o => o.Kept).Sum(o => o.Lost);
        /// <summary>Whole Thunder Cuts the lost charges would have paid for.</summary>
        public double CutsLost => (double)Lost / Takes;
    }

    /// <summary>Null: not an Iaido, or too little to say anything.</summary>
    public static Summary Sum(Cycles.Mark[] marks, (float At, int Skill)[] landed, (float At, int Skill)[] pressed, float[] falls = null, double[] others = null, Kit has = null, (float At, int Over)[] extras = null)
    {
        has ??= new(null, null, null, null, false);
        int rule = Array.FindIndex(Cycles.All, r => r.Hits.Length > 0); if (Cycles.Sum(marks, landed).FirstOrDefault(c => c.Rule == Cycles.All[rule]) is not { Each: > 0 } cut) return null;
        var mine = marks.Where(m => m.Rule == rule).OrderBy(m => m.At).ToArray(); var full = mine.Where(m => m.Value > 0).ToArray(); var volts = pressed.Where(c => c.Skill == Volt).Select(c => c.At).ToArray();
        if (has.Rise == false && mine.Any(m => m.Value < -1)) has = has with { Rise = null }; // more than one was left over at once: it did give more than 1, whatever the tree says
        // The blows between one use and the next. Saved fights from before did not keep them.
        Changed Count(int skill, int end)
        {
            var blows = landed.Where(l => l.Skill == skill).Select(l => l.At).ToArray(); if (blows.Length == 0) return null; var ends = landed.Where(l => l.Skill == end).Select(l => l.At).ToArray(); int each = end == 0 ? Each : Each + 1;
            var at = pressed.Where(c => c.Skill == skill && c.At > -.05f).Select(c => c.At).OrderBy(t => t).ToArray(); float last = landed.Max(l => l.At); int uses = 0, gone = 0; var few = new List<(float, int)>(); double whole = end == 0 ? 1 : 1.8;
            for (int i = 0; i < at.Length; i++)
            {
                if (at[i] + whole >= last) continue; // one at the very end can be cut by it
                float from = at[i] + .1f, to = Math.Min(i + 1 < at.Length ? at[i + 1] + .1f : float.MaxValue, from + 2.5f); int came = Math.Min(Each, blows.Count(t => t >= from && t < to)), z = end == 0 ? 0 : Math.Min(1, ends.Count(t => t >= from && t < to));
                uses++; if (came + z < each) { few.Add((at[i], came + z)); if (end != 0) gone += 1 - z; }
            }
            return new(skill, uses, each, few.Sum(f => each - f.Item2), gone, few.ToArray(), at);
        }
        var changed = new[] { Count(Draco, 0), Count(Phantom, PhantomEnd) }.Where(c => c is { Uses: > 0 }).ToArray();
        // Volt Surge lasts 12 s from a moment after it is used, and each Dracoflash or Phantom Slash adds 1.2 s to who has that talent.
        var held = new List<(float At, double Left)>(); double until = double.NaN;
        foreach (var c in pressed.OrderBy(c => c.At)) if (c.Skill == Volt) until = c.At + 12.4; else if (c.Skill is Draco or Phantom) { if (until < c.At - .4) until = double.NaN; held.Add((c.At, until - c.At)); until += has.Holds; } // they only come out with it: past its end, the count was wrong
        // A Thunder Cut takes about a second: with less than that left, throwing it first would have let Volt Surge end.
        Over Spill(float at, int lost, int most)
        {
            var use = held.Where(h => Math.Abs(h.At - at) < .4).Select(h => (double?)h.Left).FirstOrDefault(); double left = use ?? double.NaN; bool soon = volts.Any(v => v > at - .1 && v < at + 1.9);
            return new(at, lost, most > 1 ? Cap - has.Gives + most : 0, soon, left, has.Holds > 0 && use != null && (double.IsNaN(left) ? soon : left < has.Holds), extras == null ? 0 : Math.Min(lost, extras.Where(e => Math.Abs(e.At - at) < .15).Sum(e => e.Over)));
        }
        var overs = mine.Where(m => m.Value < 0).GroupBy(m => MathF.Round(m.At, 1)).Select(g => Spill(g.First().At, -g.Sum(m => m.Value), -g.Min(m => m.Value))).ToArray();
        double usual = others == null ? 0 : others.Where(v => v > 0).DefaultIfEmpty(0).Average();
        bool Fell(double from, double to) => falls != null && falls.Any(f => f > from - 1 && f < to + .5);
        bool Quiet(double from, double to) { if (usual <= 0) return false; int a = Math.Max(0, (int)from), b = Math.Min(others.Length - 1, (int)to); return b >= a && others[a..(b + 1)].Average() < usual * .2; }
        // One that took over 1.5 times the usual.
        Wait Look(float at, double gap)
        {
            double end = at + gap; var used = pressed.Where(c => c.At > at && c.At < end).OrderBy(c => c.At).ToArray(); double still = 0, last = at; foreach (var c in used) { still = Math.Max(still, c.At - last); last = c.At; } still = Math.Max(still, end - last);
            var rest = used.Select(c => c.Skill).Where(k => k is not (Draco or Phantom or Slash)).Distinct().ToArray();
            return new(at, gap - cut.Pace, volts.Any(v => v > at && v < end), Fell(at, end) ? Reason.Died : Quiet(at + 1, end) ? Reason.Quiet : still > Stopped ? Reason.Idle : rest.Length > 0 ? Reason.Busy : Reason.Unknown, gap, still, rest);
        }
        var waits = full.Zip(full.Skip(1)).Select(p => (p.First.At, Gap: (double)(p.Second.At - p.First.At))).Where(p => p.Gap > cut.Pace * 1.5).Select(p => Look(p.At, p.Gap)).ToArray();
        var shorts = Cycles.ShortAt(mine, landed, Cycles.All[rule], cut.Each); Reason Why(float at) => Fell(at, at + 2) ? Reason.Died : Quiet(at, at + 1) ? Reason.Quiet : waits.Any(w => w.Why == Reason.Idle && at > w.At - .1 && at < w.At + 2) ? Reason.Idle : Reason.Unknown;
        var misses = shorts.Select(x => new Miss(x.At, Cycles.All[rule].Gives, x.Came, cut.Each, Why(x.At))).Concat(changed.SelectMany(c => c.Few.Select(x => new Miss(x.At, c.Skill, x.Came, c.Each, Why(x.At))))).OrderBy(m => m.At).ToArray();
        return new(cut, shorts.Select(x => x.At).ToArray(), changed, pressed.Where(c => c.Skill is Draco or Phantom).GroupBy(c => c.Skill).OrderByDescending(g => g.Count()).Select(g => g.Key).ToArray(), overs, waits, misses, has, extras?.Count(e => e.Over == 0) ?? 0);
    }
}

public sealed partial class MeterDetail
{
    /// <summary>The damage of the blows that did not come out. The charges are not in it: they are about the rotation, not something the game took.</summary>
    static Loss CutLoss(DetailData d)
    {
        if (d.Cuts?.Invoke() is not { } x) return null;
        (long Damage, long Hits) Of(params int[] ids) { var k = d.Skills.Where(s => ids.Contains(s.Id)).ToList(); return (k.Sum(s => s.Damage), k.Sum(s => s.Hits)); }
        var c = Of(x.Cut.Rule.Hits); if (c.Hits == 0) return null; long cut = (long)((double)x.Cut.Missing * c.Damage / c.Hits);
        var all = new List<(Gone Row, long Did)> { (new(x.Cut.Rule.Gives, (long)x.Cut.Times * x.Cut.Each, x.Cut.Missing, cut, x.CutWhen), c.Damage) };
        foreach (var o in x.Others)
        {
            // One blow on several enemies is one blow, and it is worth what it did to all of them.
            double One(int id) { var k = Of(id); long n = o.Skill == Cuts.Phantom ? d.Landed?.GetValueOrDefault(id) ?? 0 : 0; return k.Damage / (double)Math.Max(1, n > 0 ? n : k.Hits); }
            long lost = (long)((o.Missing - o.End) * One(o.Skill) + (o.End > 0 ? o.End * One(Cuts.PhantomEnd) : 0)), did = Of(o.Skill == Cuts.Phantom ? new[] { Cuts.Phantom, Cuts.PhantomEnd } : new[] { o.Skill }).Damage;
            all.Add((new(o.Skill, (long)o.Uses * o.Each, o.Missing, lost, o.Few.Select(f => f.At).ToArray()), did));
        }
        var conditions = d.Conditions?.Invoke();
        var rows = all.OrderByDescending(r => r.Did).Select(r => r.Row).ToList(); long should = rows.Sum(r => r.Should), gone = rows.Sum(r => r.Missing);
        return new(rows[0].Skill, string.Join(" + ", rows.Select(r => CutName(r.Skill))), should - gone, should, rows.Sum(r => r.Damage), conditions?.Damage ?? 0, null, rows, null, x, conditions);
    }
    static string CutName(int skill) => skill switch { Cuts.Draco => "Dracoflash", Cuts.Phantom => "Phantom Slash", _ => "Thunder Cut" };

    static UIElement CutCard(DetailData d, Loss loss)
    {
        const string bad = "#EE6B6B", soft = "#EE9B9B", good = "#5BE08A"; var x = loss.Cuts; long lost = loss.Total; bool clean = lost == 0; double gain = (double)lost / d.Damage; string name = x.Cut.Rule.Name; var unseen = x.Used.Where(k => x.Others.All(o => o.Skill != k) && d.Skills.Any(q => q.Id == k && q.Hits > 0)).ToArray();
        TextBlock Wrap(string t, double top = 3) { var b = Txt(t, 11, Styles.Soft); b.TextWrapping = TextWrapping.Wrap; b.Margin = new Thickness(0, top, 0, 0); return b; }
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        var s = new StackPanel();
        var head = new Grid(); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new StackPanel { Orientation = Orientation.Horizontal }; title.Children.Add(Icon(d.Names?.SkillIcon(loss.Skill) ?? "", CutName(loss.Skill), 26)); var names = new StackPanel();
        names.Children.Add(Txt(clean && unseen.Length > 0 ? T("Sin pérdidas en lo que se pudo contar", "Nothing lost in what could be counted") : clean ? d.Me ? T("No perdiste daño", "No damage lost") : T("No perdió daño", "No damage lost") : d.Me ? T("Daño que perdiste", "Damage you lost") : T("Daño que perdió", "Damage lost"), 14, Styles.Ink, FontWeights.SemiBold));
        names.Children.Add(Txt(clean && unseen.Length > 0 ? T("Falta una skill: mira abajo", "One skill is missing: see below") : clean ? T("Salieron todos sus golpes", "Every blow came out") : loss.More == 0 ? T("Golpes que faltaron", "Missing blows") : loss.Hits == 0 ? T("Condiciones que no se cumplieron", "Conditions that were not met") : T("Golpes que faltaron y condiciones que fallaron", "Missing blows and conditions not met"), 11, Styles.Soft)); title.Children.Add(names); head.Children.Add(title);
        var big = Txt(clean ? "0" : "− " + MeterLook.Short(lost), 22, clean ? good : bad, FontWeights.Bold, TextAlignment.Right); big.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(big, 1); head.Children.Add(big); s.Children.Add(head);
        if (!clean) s.Children.Add(Wrap(T($"{(d.Me ? "Tu" : "Su")} DPS fue {MeterLook.Short(d.Dps)}. Sin perder nada, hasta {MeterLook.Short((long)(d.Dps * (1 + gain)))} (+{Pct1(gain)}).", $"{(d.Me ? "Your" : "Their")} DPS was {MeterLook.Short(d.Dps)}. Losing nothing, up to {MeterLook.Short((long)(d.Dps * (1 + gain)))} (+{Pct1(gain)})."), 6));
        void Line() => s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 10, 0, 7) });
        void Three(string what, string mid, string gone, long damage, string midColor = null) { var l = Row((Txt(what, 12, Styles.Ink, FontWeights.SemiBold), 0), (Right(mid, midColor ?? Styles.Soft), 104), (Right(gone, gone == "0" ? good : soft), 64), (Right(damage == 0 ? "-" : "− " + MeterLook.Short(damage), damage == 0 ? Styles.Soft : soft), 72)); l.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(l); }
        Line(); s.Children.Add(Row((Txt(T("Golpes", "Blows"), 10.5, Styles.Soft), 0), (Right(T("Salieron", "Came out"), Styles.Soft, 10.5), 104), (Right(T("Faltaron", "Missing"), Styles.Soft, 10.5), 64), (Right(T("Daño", "Damage"), Styles.Soft, 10.5), 72)));
        foreach (var r in loss.Rows) Three(CutName(r.Skill), T($"{r.Should - r.Missing:N0} de {r.Should:N0}", $"{r.Should - r.Missing:N0} of {r.Should:N0}"), r.Missing.ToString("N0"), r.Damage);
        foreach (int k in unseen) s.Children.Add(Wrap(T($"{CutName(k)} no sale: esta pelea se guardó con una versión anterior.", $"{CutName(k)} is not shown: this fight was saved by an earlier version."), 5));
        s.Children.Add(Wrap(T("Aquí van solo las que necesitan algo para salir: Thunder Cut, 5 de Thundrage; Dracoflash y Phantom Slash, Volt Surge o el factor X1 del emblema.", "Only those that need something to come out are here: Thunder Cut, 5 Thundrage; Dracoflash and Phantom Slash, Volt Surge or the emblem factor X1.") + (x.Others.Any(o => o.Skill == Cuts.Phantom) ? T(" Un golpe de Phantom Slash a varios enemigos cuenta como uno.", " One blow of Phantom Slash on several enemies counts as one.") : ""), 6));
        if (loss.Hits == 0) { if (unseen.Length == 0) s.Children.Add(Wrap(T("El juego le dio todos sus golpes completos.", "The game gave every blow whole."), 5)); }
        else
        {
            string Why(Cuts.Reason w) => w == Cuts.Reason.Died ? T("murió", "died") : w == Cuts.Reason.Quiet ? T("casi nadie del grupo pegaba: quizá el jefe no se podía golpear", "hardly anybody in the group was hitting: maybe the boss could not be hit") : w == Cuts.Reason.Idle ? T("justo cuando dejó de pegar", "right when the hitting stopped") : "";
            Moments(s, x.Misses.Select(m => (m.At, T($"{CutName(m.Skill)}: {(m.Came == 0 ? "no salió ningún golpe" : m.Came == 1 ? $"salió 1 de {m.Of}" : $"salieron {m.Came} de {m.Of}")}", $"{CutName(m.Skill)}: {(m.Came == 0 ? "no blow came out" : $"{m.Came} of {m.Of} came out")}"), Why(m.Why))), 10);
            if (x.Misses.Any(m => m.Why == LalaOverlay.Cuts.Reason.Unknown)) s.Children.Add(Wrap(T("Donde no pone motivo: el enemigo se movió o ya había caído, o el juego se comió el golpe. No se puede saber cuál.", "Where no reason is given: the enemy moved or was already down, or the game ate the hit. There is no way to tell which."), 4));
        }
        GivenRows(s, loss.Given); ConditionRows(s, d, loss.Conditions); CutRotation(s, d, x);
        string edge = clean ? good : bad;
        return new Border { Child = s, Margin = new Thickness(0, 14, 0, 4), Padding = new Thickness(13, 11, 13, 12), CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), BorderBrush = Hex(edge, .35), Background = new LinearGradientBrush(((SolidColorBrush)Hex(edge, .13)).Color, ((SolidColorBrush)Hex(edge, .03)).Color, 0) };
    }
    /// <summary>What an Iaido could use better: the charges that did not fit, what they were worth, the pauses and Volt Surge. Nothing here was taken by the game.</summary>
    static void CutRotation(StackPanel s, DetailData d, Cuts.Summary x)
    {
        const string soft = "#EE9B9B", good = "#5BE08A", warm = "#FFD479"; string name = x.Cut.Rule.Name; int over = x.Lost; string big = x.Used.Length == 0 ? "Dracoflash" : string.Join(T(" o ", " or "), x.Used.Select(CutName));
        TextBlock Wrap(string t, double top = 3) { var b = Txt(t, 11, Styles.Soft); b.TextWrapping = TextWrapping.Wrap; b.Margin = new Thickness(0, top, 0, 0); return b; }
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        void Line() => s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 10, 0, 7) });
        void Head(string what, string value, string color) => s.Children.Add(Row((Txt(what, 12, Styles.Ink, FontWeights.SemiBold), 0), (Right(value, color), 210)));
        // The most the Thundrage over the top could give: the Thunder Cuts they were enough for.
        long cuts = d.Skills.Where(k => x.Cut.Rule.Hits.Contains(k.Id)).Sum(k => k.Damage); long one = cuts / Math.Max(1, x.Cut.Times); double more = x.CutsLost * cuts / Math.Max(1, x.Cut.Times) / Math.Max(1, d.Seconds);
        Line();
        string Had(Cuts.Over o) => (o.Had > 0 ? T($"ya tenía {o.Had}: ", $"already had {o.Had}: ") : "") + T(o.Lost == 1 ? "sobró 1" : $"sobraron {o.Lost}", $"{o.Lost} left over");
        // What they have that the reading depends on.
        var has = new List<string>(); if (x.Has.Might == true) has.Add(T($"Thunder Might (cada {big} alarga Volt Surge 1.2 s)", $"Thunder Might (every {big} holds Volt Surge 1.2 s longer)")); if (x.Has.Rise == true) has.Add(T($"Thundrage ({big} da 4)", $"Thundrage ({big} gives 4)")); if (x.Has.Follow == true) has.Add(T($"Singularity Factor X1 (sale un {big} tras cada Thunder Cut)", $"Singularity Factor X1 (a {big} comes out after each Thunder Cut)")); if (x.Has.Wave == true) has.Add(T("Inspiration Factor X2 (un golpe más en cada Thunder Cut)", "Inspiration Factor X2 (one blow more in each Thunder Cut)"));
        var lacks = new List<string>(); if (x.Has.Might == false) lacks.Add(T($"Thunder Might ({big} no alarga Volt Surge)", $"Thunder Might ({big} does not hold Volt Surge)")); if (x.Has.Rise == false) lacks.Add(T($"Thundrage ({big} da 1)", $"Thundrage ({big} gives 1)"));
        if (has.Count + lacks.Count > 0) s.Children.Add(Wrap(T("Analizado con lo que lleva: ", "Read with what they have: ") + (has.Count > 0 ? string.Join(", ", has) : T("nada de lo que cambia la cuenta", "nothing that changes it")) + "." + (lacks.Count > 0 ? T(" No lleva: ", " Not taken: ") + string.Join(", ", lacks) + "." : ""), 0));
        if (!x.Has.Tree) s.Children.Add(Wrap(T("No llegaron sus talentos de esta pelea: lo demás se cuenta como en un Iaido normal.", "Their talents for this fight did not arrive: the rest is counted as for a usual Iaido."), 1));
        if (over == 0) { Head(T("Orden de sus skills", "Order of the skills"), T("Bien", "Good"), good); if (x.Kept == 0) s.Children.Add(Wrap(T("Su Thundrage nunca se pasó del tope de 8.", "Thundrage never went over its top of 8."))); }
        else
        {
            Head(T($"Thundrage de más: {over}", $"Thundrage left over: {over}"), T($"podía ganar hasta +{MeterLook.Short((long)more)} DPS", $"up to +{MeterLook.Short((long)more)} DPS to gain"), warm);
            s.Children.Add(Wrap(T($"No es daño perdido, es el orden de sus skills. {big} da {x.Has.Gives} de Thundrage y solo caben 8: con {9 - x.Has.Gives} o más, sobra. Cada 5 son un {name} (unos {MeterLook.Short(one)}).", $"It is not damage lost, it is the order of the skills. {big} gives {x.Has.Gives} Thundrage and only 8 fit: with {9 - x.Has.Gives} or more, some is left over. Every 5 are one {name} (about {MeterLook.Short(one)}).")));
            Moments(s, x.Overs.Where(o => !o.Kept).Select(o => (o.At, Had(o), double.IsNaN(o.Left) ? "" : T($"a Volt Surge le quedaban {Math.Max(0, o.Left):0.0} s", $"Volt Surge had {Math.Max(0, o.Left):0.0} s left"))), 8);
            s.Children.Add(Wrap(T($"Qué hacer: soltar un {name} antes de ese {big}.", $"What to do: throw a {name} before that {big}."), 4));
        }
        if (x.Kept > 0)
        {
            s.Children.Add(Wrap(T($"Dejó pasar {x.Kept} de Thundrage a propósito, y está bien: Volt Surge se acababa y ese {big} lo alargó 1.2 s. Con un {name} antes, se le habría cortado.", $"Let {x.Kept} Thundrage go on purpose, and that is right: Volt Surge was ending and that {big} held it 1.2 s longer. With a {name} first, it would have run out."), over > 0 ? 6 : 3));
            Moments(s, x.Overs.Where(o => o.Kept).Select(o => (o.At, double.IsNaN(o.Left) ? T("Volt Surge se acababa", "Volt Surge was ending") : T($"a Volt Surge le quedaban {Math.Max(0, o.Left):0.0} s", $"Volt Surge had {Math.Max(0, o.Left):0.0} s left"), Had(o))), 8);
        }
        // The emblem factor that gives one more by luck: it is what most often makes some not fit.
        if (x.Extras >= 3)
        {
            int all = x.Overs.Sum(o => o.Lost), luck = x.Overs.Sum(o => o.ByLuck); Line();
            Head(T("Factor X4 del emblema", "Emblem factor X4"), all == 0 ? T($"dio {x.Extras} de Thundrage", $"gave {x.Extras} Thundrage") : T($"{luck} de los {all} que sobraron", $"{luck} of the {all} left over"), Styles.Ink);
            s.Children.Add(Wrap(T($"Lleva Stormblade Inspiration Factor X4: al ganar Thundrage, a veces da 1 más. Le salió {x.Extras} veces.", $"They have Stormblade Inspiration Factor X4: when gaining Thundrage, it sometimes gives 1 more. It came {x.Extras} times.") + (all == 0 ? T(" Ninguno le sobró.", " None was left over.") : luck == 0 ? T(" Lo que sobró no fue por él.", " What was left over was not because of it.") : luck == all ? T(" Todo lo que sobró fue por él: es suerte, no un error.", " All that was left over was because of it: it is luck, not a mistake.") : T($" Sin él, solo habrían sobrado {all - luck}. Es suerte, no un error.", $" Without it, only {all - luck} would have been left over. It is luck, not a mistake."))));
            Moments(s, x.Overs.Where(o => o.ByLuck > 0).Select(o => (o.At, o.ByLuck == o.Lost ? T(o.Lost == 1 ? "el que sobró fue por el factor" : $"los {o.Lost} que sobraron fueron por el factor", o.Lost == 1 ? "the one left over was because of it" : $"the {o.Lost} left over were because of it") : T($"{o.ByLuck} de {o.Lost} por el factor", $"{o.ByLuck} of {o.Lost} because of it"), T($"sin él, sobraban {o.Lost - o.ByLuck}", $"without it, {o.Lost - o.ByLuck} left over"))), 8);
        }
        // The waits: not added to the damage, they can be the boss.
        Line(); var alone = x.Waits.Where(w => !w.Volt).ToArray(); int with = x.Waits.Length - alone.Length; double sec = alone.Sum(w => w.Extra);
        Head(alone.Length == 0 ? T("Pausas", "Pauses") : T($"Pausas: {alone.Length}", $"Pauses: {alone.Length}"), alone.Length == 0 ? "0" : T($"{sec:0.0} s sin {name}", $"{sec:0.0} s without {name}"), alone.Length == 0 ? good : soft);
        s.Children.Add(Wrap(T($"Lo normal es un {name} cada {x.Cut.Pace:0.0} s.{(alone.Length == 0 ? " Nunca se detuvo de más." : $" En esas pausas cabían unos {sec / x.Cut.Pace:0} más; no se suman al daño perdido.")}", $"The usual is one {name} every {x.Cut.Pace:0.0} s.{(alone.Length == 0 ? " Never stopped for longer." : $" About {sec / x.Cut.Pace:0} more fitted in those pauses; they are not added to the damage lost.")}")));
        string Doing(Cuts.Wait w)
        {
            string used = string.Join(", ", w.Used.Select(k => d.Names?.SkillName(k, false) ?? "").Where(n => n != "" && n[0] != '#').Select(n => n.Split(" - ")[0]).Distinct().Take(3));
            return w.Why switch { Cuts.Reason.Died => T("murió", "died"), Cuts.Reason.Quiet => T("casi nadie del grupo pegaba: quizá el jefe no se podía golpear", "hardly anybody in the group was hitting: maybe the boss could not be hit"), Cuts.Reason.Idle => T($"estuvo {w.Still:0.0} s sin usar nada", $"used nothing for {w.Still:0.0} s"), _ => used != "" ? T($"usó {used}", $"used {used}") : T("no se ve el motivo", "the reason is not seen") };
        }
        Moments(s, alone.Select(w => (w.At, T($"{w.Long:0.0} s", $"{w.Long:0.0} s"), Doing(w))), 10);
        if (with > 0) s.Children.Add(Wrap(T(with == 1 ? "Otra pausa fue por usar Volt Surge: es normal y no cuenta." : $"Otras {with} pausas fueron por usar Volt Surge: es normal y no cuentan.", with == 1 ? "Another pause was for Volt Surge: it is normal and does not count." : $"Another {with} pauses were for Volt Surge: it is normal and they do not count.")));
        if (d.Buffs is { Watched: > 5 } b && b.Buffs.TryGetValue(Cuts.Surge, out var inf) && inf.Seconds > 1)
        {
            double share = Math.Clamp(inf.Seconds / b.Watched, 0, 1); Line();
            Head(T("Volt Surge activo", "Volt Surge up"), Pct(share), share >= .95 ? good : share < .8 && x.Has.Holds > 0 ? soft : Styles.Ink);
            s.Children.Add(Wrap((share >= .95 ? T("Lo mantuvo casi siempre.", "Kept up nearly all the time.") : T($"Estuvo {b.Watched * (1 - share):0} s sin él. {(x.Has.Follow == true ? $"Ahí solo sale {big} después de un Thunder Cut." : $"Ahí salen menos {big}.")}", $"Without it for {b.Watched * (1 - share):0} s. {(x.Has.Follow == true ? $"Then a {big} only comes out after a Thunder Cut." : $"Fewer {big} come out then.")}")) + (x.Has.Holds > 0 ? T($" Da 10 % más de ATK y llena los Thunder Sigils. Dura 12 s y cada {big} lo alarga 1.2 s.", $" It gives 10% more ATK and fills the Thunder Sigils. It lasts 12 s and every {big} adds 1.2 s.") : T(" Da 10 % más de ATK y llena los Thunder Sigils. Dura 12 s y, sin Thunder Might, no se puede alargar.", " It gives 10% more ATK and fills the Thunder Sigils. It lasts 12 s and, without Thunder Might, it cannot be held longer."))));
        }
    }
    /// <summary>One line for each moment: when, what happened and why.</summary>
    static void Moments(StackPanel s, IEnumerable<(float At, string What, string Why)> all, int most)
    {
        var l = all.ToList();
        foreach (var (at, what, why) in l.Take(most))
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(Txt(MeterLook.Clock(at), 11, Styles.Ink, FontWeights.SemiBold));
            var b = Txt(what, 11, Styles.Ink); b.TextWrapping = TextWrapping.Wrap; if (why != "") b.Inlines.Add(new System.Windows.Documents.Run("  ·  " + why) { Foreground = Hex(Styles.Soft) }); Grid.SetColumn(b, 1); g.Children.Add(b); s.Children.Add(g);
        }
        if (l.Count > most) { var b = Txt(T($"y {l.Count - most} más", $"and {l.Count - most} more"), 11, Styles.Soft); b.Margin = new Thickness(40, 3, 0, 0); s.Children.Add(b); }
    }
    static string Pct1(double v) => (v * 100).ToString("0.0") + "%";
}
