using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Skills that give their own user a buff: sometimes the game takes the skill as used, spends its cooldown and the buff never comes. Each use is matched with its buff.
/// Measured on recordings: Stormflash 1 of 231, Wasteland's End 2 of 132, Volt Surge 1 of 92; Focus none of 156 and Permafrost none of 149.
/// </summary>
public static class Given
{
    const int Storm = 1731, Divine = 1737, Wrath = 2110173;
    /// <summary>After: when the buff comes, in seconds from the press. Lasts: how long it is on, at least. Atk: how much more they hit with it (0: it works through haste or crits, and depends on their talents).</summary>
    public sealed record Rule(int Skill, int Buff, float After, float Lasts, double Atk, string Name);
    public static readonly Rule[] All =
    {
        new(Storm, 43201, .32f, 10, 0, "Stormflash"),
        new(Cuts.Volt, Cuts.Surge, .26f, 12, .07, "Volt Surge"),
        new(1615, 35102, .32f, 15, .05, "Wasteland's End"),
        new(2231, 55223, .24f, 12, 0, "Focus"),
        new(1243, 27007, 0, 10, 0, "Permafrost"),
    };
    /// <summary>The buff is waited for this long after it was due.</summary>
    public const float Late = .9f;
    public static int RuleOf(int skill) => Array.FindIndex(All, r => r.Skill == skill);
    public static bool Counts(int buff) { foreach (var r in All) if (r.Buff == buff) return true; return false; }

    /// <summary>One use: which rule and whether its buff came.</summary>
    public readonly record struct Use(float At, byte Rule, bool Came);
    /// <summary>One skill in a fight: uses, those with no buff, and about how much damage that took (-1: it cannot be told).</summary>
    public sealed record Row(Rule Rule, int Uses, float[] Gone, long Damage);
    public sealed record Summary(Row[] Rows) { public int Uses => Rows.Sum(r => r.Uses); public int Gone => Rows.Sum(r => r.Gone.Length); public long Damage => Rows.Sum(r => Math.Max(0, r.Damage)); }

    /// <summary>Null: every buff came, or nothing is known. Series: the damage of each second. Scythe: what a missing Stormflash takes from those seconds.</summary>
    public static Summary Sum(Use[] uses, float[] falls, double[] series, double seconds, Func<float, float, long> scythe)
    {
        if (uses == null || uses.Length == 0) return null; float end = (float)Math.Max(seconds, series.Length); var rows = new List<Row>();
        double Done(float from, float to) { double n = 0; for (int i = Math.Max(0, (int)Math.Round(from)); i < Math.Min(series.Length, (int)Math.Round(to)); i++) n += series[i]; return n; }
        foreach (var g in uses.GroupBy(u => u.Rule))
        {
            var r = All[g.Key]; float due = r.After + Late;
            // Without a single one that came, that talent may not be there. If they fell, the game did not eat it.
            if (!g.Any(u => u.Came)) continue;
            bool Cut(float at) => falls.Any(f => f > at - .5f && f < at + due + .5f);
            var all = g.Where(u => u.Came || u.At + due < end && !Cut(u.At)).OrderBy(u => u.At).ToArray(); var gone = all.Where(u => !u.Came).Select(u => u.At).ToArray(); if (gone.Length == 0) continue;
            float To(float at) => Math.Min(at + r.After + r.Lasts, uses.Where(u => u.Came && All[u.Rule].Buff == r.Buff && u.At > at + .05f).Select(u => u.At + All[u.Rule].After).DefaultIfEmpty(end).Min());
            long damage;
            if (r.Skill == Storm) damage = gone.Sum(t => scythe(t + r.After, To(t)));
            else if (r.Atk > 0) damage = (long)gone.Sum(t => Done(t + r.After, To(t)) * r.Atk);
            else
            {
                // What they usually did in the seconds of that buff, against what they did when it did not come.
                var usual = all.Where(u => u.Came && u.At + r.After + r.Lasts <= end).Select(u => Done(u.At + r.After, u.At + r.After + r.Lasts) / r.Lasts).OrderBy(x => x).ToArray();
                damage = usual.Length < 2 ? -1 : (long)gone.Sum(t => { float a = t + r.After, b = To(t); return Math.Max(0, usual[usual.Length / 2] * (b - a) - Done(a, b)); });
            }
            rows.Add(new(r, all.Length, gone, damage));
        }
        return rows.Count == 0 ? null : new(rows.ToArray());
    }
    /// <summary>With Stormflash 2 Storm Scythes come out instead of 1, and each one charges a Divine Sickle: what the second ones would have done.</summary>
    public static long Scythes(Charges.Change[] charged, (float At, int Skill)[] landed, IEnumerable<(int Id, long Damage)> skills, float from, float to)
    {
        int came = charged.Where(c => Charges.All[c.Rule].Lands && c.Up == 0 && c.At >= from && c.At < to).Count(); if (came == 0) return 0;
        long hits = landed.Count(l => Charges.All[0].Gives.Contains(l.Skill)), did = 0, divine = 0; foreach (var s in skills) if (Charges.All[0].Gives.Contains(s.Id)) did += s.Damage; else if (s.Id is Divine or Wrath) divine += s.Damage;
        int uses = charged.Count(c => Charges.All[c.Rule].Gives.Contains(Divine) && c.Up == 0);
        return hits == 0 ? 0 : (long)(came * ((double)did / hits + (uses == 0 ? 0 : divine / (double)uses / 21)));
    }
}

public sealed partial class MeterDetail
{
    /// <summary>In the damage lost: the skills whose buff never came.</summary>
    static void GivenRows(StackPanel s, Given.Summary x)
    {
        if (x == null) return; const string soft = "#EE9B9B";
        TextBlock Wrap(string t, double top) { var b = Txt(t, 11, Styles.Soft); b.TextWrapping = TextWrapping.Wrap; b.Margin = new Thickness(0, top, 0, 0); return b; }
        TextBlock Right(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
        if (s.Children.Count > 0) s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 10, 0, 7) });
        s.Children.Add(Row((Txt(T("Buffs que el juego se comió", "Buffs the game ate"), 10.5, Styles.Soft), 0), (Right(T("Entraron", "Came"), Styles.Soft, 10.5), 90), (Right(T("Daño", "Damage"), Styles.Soft, 10.5), 80)));
        foreach (var r in x.Rows)
        {
            var l = Row((Txt(r.Rule.Name, 12, Styles.Ink, FontWeights.SemiBold), 0), (Right(T($"{r.Uses - r.Gone.Length} de {r.Uses}", $"{r.Uses - r.Gone.Length} of {r.Uses}"), soft), 90), (Right(r.Damage < 0 ? "?" : r.Damage == 0 ? "0" : "≈ −" + MeterLook.Short(r.Damage), r.Damage > 0 ? soft : Styles.Soft), 80));
            l.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(l); s.Children.Add(Wrap(string.Join("   ", r.Gone.Take(24).Select(t => MeterLook.Clock(Math.Max(0, t)))), 1));
        }
        s.Children.Add(Wrap(T("La habilidad se usó y gastó su espera, pero el buff nunca llegó. El daño es aproximado.", "The skill was used and its cooldown spent, but the buff never came. The damage is approximate."), 6));
    }
    /// <summary>The card of a class of which only that is known.</summary>
    static UIElement GivenCard(DetailData d, Loss loss)
    {
        var s = new StackPanel(); long lost = loss.Total; const string bad = "#EE6B6B"; bool told = loss.Given.Rows.Any(r => r.Damage > 0);
        var big = Txt(told ? "≈ −" + MeterLook.Short(lost) : "", 20, bad, FontWeights.Bold, TextAlignment.Right);
        s.Children.Add(Row((Txt(d.Me ? T("Daño que perdiste", "Damage you lost") : T("Daño que perdió", "Damage lost"), 14, Styles.Ink, FontWeights.SemiBold), 0), (big, 130))); GivenRows(s, loss.Given);
        return new Border { Child = s, Margin = new Thickness(0, 14, 0, 4), Padding = new Thickness(13, 11, 13, 12), CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), BorderBrush = Hex(bad, .35), Background = Hex(bad, .07) };
    }
}
