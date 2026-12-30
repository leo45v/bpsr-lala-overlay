using System.IO;
using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The foods, serums and feasts of the game: what each one gives and how long it lasts.</summary>
public static class Food
{
    /// <summary>Kind: F food, S serum, X feasts and other extras.</summary>
    public sealed record Item(int Id, char Kind, int Seconds, string En, string Es)
    {
        public string Gives => T(Es, En);
        /// <summary>The same in few letters, for the panel: "ATK +355 · Élites +10%".</summary>
        static string Elites(string s, string word) => System.Text.RegularExpressions.Regex.Replace(s, ", ([+-][\\d.]+%) (de daño|damage).*", $" · {word} $1");
        public string Short => T(
            Elites(Es, "Élites").Replace("Ataque físico", "ATK").Replace("Ataque mágico", "MATK").Replace("Resistencia de ", "Res. ").Replace("Fuerza de ", "").Replace("Potencia ", "Pot. ").Replace(" de vida por segundo", " vida/s") is var s ? char.ToUpperInvariant(s[0]) + s[1..] : "",
            Elites(En, "Elites").Replace(" Strength", Kind == 'S' ? "" : " Strength").Replace(" Resistance", " Res.").Replace(" HP per second", " HP/s"));
    }
    public const string FoodIcon = "buff/buff_food_up_-2204692683451143968.png", SerumIcon = "buff/buff_agentia_up_5235727564720852572.png";
    static Dictionary<int, Item> all;
    static Dictionary<int, Item> All => all ??= Read();
    static Dictionary<int, Item> Read()
    {
        var d = new Dictionary<int, Item>(); using var s = Pack.Open("Comida.dat"); if (s == null) return d;
        using var r = new StreamReader(s);
        for (string l; (l = r.ReadLine()) != null;) { var p = l.Split('\t'); if (p.Length > 4) d[int.Parse(p[0])] = new(int.Parse(p[0]), p[1][0], int.Parse(p[2]), p[3], p[4]); }
        return d;
    }
    public static Item Of(int id) => id is >= 2010000 and < 2034000 or 965208 ? All.GetValueOrDefault(id) : null;

    /// <summary>Nothing of a kind was seen, but most of the fight what they had on was not known: the app was opened with them already in sight.</summary>
    public static bool Unknown(Meter.Fighter p) => p.Watched <= 0 || p.Blind > p.Watched * .5;
    /// <summary>What a player had in a fight, by kind: the ones used and which part of the time (0..1) they were on.</summary>
    public static (List<Item> Items, double Share) In(Meter.Fighter p, char kind)
    {
        var l = new List<(Item I, double S)>(); foreach (var (id, b) in p.Buffs) if (Of(id) is { } i && i.Kind == kind) l.Add((i, b.Seconds));
        return (l.OrderByDescending(x => x.S).Select(x => x.I).ToList(), p.Watched <= 0 ? 0 : Math.Clamp(l.Sum(x => x.S) / p.Watched, 0, 1));
    }
}

public partial class World
{
    /// <summary>One food or serum on someone: which, and when it ends in our clock.</summary>
    public readonly record struct Eaten(int Id, double Ends);
    /// <summary>Someone of the team (or around): what they have on. Seen: all on them is known (not only what is remembered). Near: in sight.</summary>
    public record struct Eater(long Uuid, string Name, int Class, int Group, bool Me, bool Seen, bool Near, Eaten Food, Eaten Serum, Eaten Extra)
    {
        /// <summary>Whether it is known that they have none: all on them is known, or what they had ended in sight (a new one would have been told).</summary>
        public bool FoodKnown, SerumKnown;
    }

    // The smallest gap seen between the game's clock and ours: how long ago something was eaten comes from it.
    double foodGap = double.NaN;
    void NoteFood(Entity e, long instance, int id, long created, int duration)
    {
        if (created > 0) { double gap = Clock() * 1000 - created; if (double.IsNaN(foodGap) || gap < foodGap) foodGap = gap; }
        if (Food.Of(id) is { } f)
        {
            int lasts = duration > 0 ? duration : f.Seconds * 1000;
            // Eating more of the same makes it last longer, but when they come back into sight the game tells the first length again: the longest one told goes on.
            if (created > 0 && eatenLonger.TryGetValue((e.Uuid, instance), out var b) && b.Created == created && b.Duration > lasts) lasts = b.Duration;
            (e.Eaten ??= new())[instance] = (id, created, lasts, Clock());
        }
        else e.Eaten?.Remove(instance);
    }
    readonly Dictionary<(long Who, long Instance), (long Created, int Duration)> eatenLonger = new();
    /// <summary>The game changed one that was on: how long it lasts (field 2) or since when (field 3).</summary>
    void LongerFood(Entity e, long instance, int field, long value)
    {
        if (e.Eaten == null || !e.Eaten.TryGetValue(instance, out var ate)) return;
        ate = field == 2 ? ate with { Duration = (int)value } : ate with { Created = value };
        e.Eaten[instance] = ate; if (ate.Created > 0) eatenLonger[(e.Uuid, instance)] = (ate.Created, ate.Duration);
    }
    /// <summary>In sight and not taken away although its time is over: they ate more of it before this app could see it, so it is counted one portion longer.</summary>
    void StillOn(Entity e)
    {
        if (!e.Known || e.Eaten == null) return;
        foreach (var (i, v) in e.Eaten.ToList())
        {
            if (Food.Of(v.Id) is not { Seconds: > 60 } f || v.Created <= 0 || double.IsNaN(foodGap)) continue;
            int lasts = v.Duration; double on = Clock() * 1000 - v.Created - foodGap; while (on > lasts + 5000 && lasts < 7_200_000) lasts += f.Seconds * 1000;
            if (lasts != v.Duration) e.Eaten[i] = v with { Duration = lasts };
        }
    }
    double FoodEnds((int Id, long Created, int Duration, double At) x) => x.Created > 0 && !double.IsNaN(foodGap) ? Math.Min(Clock() * 1000 + x.Duration, x.Created + foodGap + x.Duration) / 1000 : x.At + x.Duration / 1000.0;

    // What each player had on the last time it was known, by the game's instance of the buff: food goes on when they are far, when the map changes and when this app is closed and opened again.
    readonly Dictionary<long, List<(long Instance, int Id, double Ends)>> eatenBefore = new();
    void KeepFood() { foreach (var e in entities.Values) KeepFood(e); }
    void KeepFood(Entity e)
    {
        if (!IsPlayer(e.Uuid) || !e.Known && e.Eaten == null) return;
        var l = FoodOf(e); if (l.Count > 0) eatenBefore[e.Uuid] = l; else eatenBefore.Remove(e.Uuid);
    }
    /// <summary>The foods on someone now: what the game said and, when it has not said everything, what is remembered.</summary>
    List<(long Instance, int Id, double Ends)> FoodOf(Entity e)
    {
        StillOn(e); var l = new List<(long, int, double)>(); double t = Clock() - 5;
        if (e.Eaten != null) foreach (var (i, v) in e.Eaten) if (FoodEnds(v) is var ends && ends > t) l.Add((i, v.Id, ends));
        if (!e.Known && eatenBefore.TryGetValue(e.Uuid, out var b)) foreach (var x in b) if (x.Ends > t && !(e.Eaten?.ContainsKey(x.Instance) ?? false)) l.Add(x);
        foreach (var x in l) switch (Food.Of(x.Item2)?.Kind) { case 'F': e.HadFood = true; break; case 'S': e.HadSerum = true; break; }
        return l;
    }
    /// <summary>The same as text, with the time of the day, to go on after the app is opened again.</summary>
    public string FoodSaved
    {
        get { lock (gate) { KeepFood(); double t = Clock(), wall = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0; return string.Join("\n", eatenBefore.SelectMany(p => p.Value.Where(x => x.Ends > t).Select(x => $"{p.Key}\t{x.Instance}\t{x.Id}\t{Math.Round((x.Ends - t + wall) / 10) * 10:0}"))); } }
        set
        {
            lock (gate)
            {
                double t = Clock(), wall = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
                foreach (var line in value.Split('\n'))
                {
                    var x = line.TrimEnd('\r').Split('\t'); if (x.Length != 4 || !long.TryParse(x[0], out long u) || !long.TryParse(x[1], out long i) || !int.TryParse(x[2], out int id) || !long.TryParse(x[3], out long at)) continue;
                    if (Food.Of(id) == null || at <= wall || at > wall + 7200) continue;
                    if (!eatenBefore.TryGetValue(u, out var l)) eatenBefore[u] = l = new(); l.Add((i, id, at - wall + t));
                }
            }
        }
    }

    /// <summary>Your team with the food and serum of each one; alone, you, and with <paramref name="around"/> whoever is near.</summary>
    public List<Eater> FoodNow(bool around)
    {
        var list = new List<Eater>();
        lock (gate)
        {
            if (me == 0) return list;
            var who = team.Count > 1 ? team.Uuids.ToList() : new List<long> { me };
            if (team.Count < 2 && around && entities.TryGetValue(me, out var p) && p.HasPosition) who.AddRange(Teammates(p).Select(e => e.Uuid).Take(19));
            foreach (long u in who)
            {
                var (n, c) = NameOf(u); entities.TryGetValue(u, out var e); Eaten f = default, s = default, x = default;
                foreach (var v in e != null ? FoodOf(e) : eatenBefore.TryGetValue(u, out var had) ? had.Where(q => q.Ends > Clock() - 5).ToList() : new())
                {
                    var one = new Eaten(v.Id, v.Ends);
                    switch (Food.Of(v.Id).Kind) { case 'F': if (one.Ends > f.Ends) f = one; break; case 'S': if (one.Ends > s.Ends) s = one; break; default: if (one.Ends > x.Ends) x = one; break; }
                }
                
                list.Add(new(u, n, c, Math.Max(1, team.GroupOf(u)), u == me, e?.Known ?? false, e != null, f, s, x) { FoodKnown = e != null && (e.Known || e.HadFood), SerumKnown = e != null && (e.Known || e.HadSerum) });
            }
        }
        return list.OrderBy(m => m.Group).ThenByDescending(m => m.Me).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}

/// <summary>Over the game: who of the team has food and serum on, with the minutes left, and who lacks them.</summary>
public sealed class FoodPanel : FrameworkElement
{
    const double NameW = 116, Top = 44, PerColumn = 10;
    // With what each one gives there is a second line under the time, and more room.
    static bool Tells => MeterLook.FoodTells;
    static double FoodW => Tells ? 156 : 62; static double SerumW => Tells ? 122 : 62;
    static double ColW => NameW + FoodW + SerumW + 10; static double RowH => Tells ? 36 : 24;
    List<World.Eater> people = new(); double now; int drawn;
    public FoodPanel() { Width = ColW + 16; Height = 120; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }
    public void Set(List<World.Eater> l, double at)
    {
        var sum = new HashCode(); foreach (var p in l) { sum.Add(p with { Food = default, Serum = default, Extra = default }); sum.Add(p.Food.Id); sum.Add(p.Serum.Id); sum.Add(Left(p.Food, at)); sum.Add(Left(p.Serum, at)); }
        sum.Add(MeterLook.FoodStyle); sum.Add(Tells); sum.Add(English); sum.Add(MeterLook.FoodBack); sum.Add(IconStore.Version); int code = sum.ToHashCode(); if (code == drawn) return; // the same minutes: nothing to draw
        drawn = code; people = l; now = at;
        int cols = Math.Max(1, (int)Math.Ceiling(l.Count / PerColumn)), rows = (int)Math.Min(PerColumn, Math.Max(1, l.Count));
        double w = 16 + cols * ColW + (cols - 1) * 10, h = Top + rows * RowH + 8; if (w != Width) Width = w; if (h != Height) Height = h;
        InvalidateVisual();
    }
    /// <summary>Time left in few letters: minutes, and seconds in the last one.</summary>
    internal static string Left(World.Eaten x, double now) { double s = x.Ends - now; return x.Id == 0 ? "" : s >= 60 ? $"{Math.Floor(s / 60):0} min" : $"{Math.Max(0, Math.Ceiling(s)):0} s"; }
    internal const string Good = "#5BE08A", Bad = "#EE6B6B", Soon = "#F2C230";
    internal static string ColorOf(World.Eaten x, double now) => x.Id == 0 ? Bad : x.Ends - now < 120 ? Soon : Good;

    protected override void OnRender(DrawingContext d)
    {
        var soft = MeterPanel.B(Styles.Soft); var ink = MeterPanel.B("#FFFFFF");
        int style = MeterLook.FoodStyle; double back = MeterLook.FoodBack; string dark = style == 1 ? "#000000" : "#121418";
        // Floating: no box around, the title and each row on their own dark piece.
        if (style == 2) d.DrawRoundedRectangle(MeterPanel.B(dark, back), null, new Rect(8, 2, ColW, Top - 6), 4, 4);
        else d.DrawRoundedRectangle(MeterPanel.B(dark, back), new Pen(MeterPanel.B("#FFFFFF", .14 * back), 1), new Rect(.5, .5, Width - 1, Height - 1), 8, 8);
        LifePanel.Say(d, T("COMIDA Y SERUM", "FOOD AND SERUM"), 9.5, soft, 10, 6, strong: true);
        int noFood = people.Count(p => p.FoodKnown && p.Food.Id == 0), noSerum = people.Count(p => p.SerumKnown && p.Serum.Id == 0);
        int unknown = people.Count(p => !p.FoodKnown && p.Food.Id == 0 || !p.SerumKnown && p.Serum.Id == 0); bool none = noFood + noSerum == 0;
        if (none && unknown > 0) LifePanel.Say(d, T($"? = no se sabe todavía ({unknown})", $"? = not known yet ({unknown})"), 11.5, soft, 10, 20, Width - 20, strong: true);
        else LifePanel.Say(d, noFood + noSerum == 0 ? T("Todos listos", "Everybody ready") : T("Faltan: ", "Missing: ") + string.Join(" · ", new[] { noFood > 0 ? T($"{noFood} comida", $"{noFood} food") : "", noSerum > 0 ? T($"{noSerum} serum", $"{noSerum} serum") : "" }.Where(s => s != "")), 11.5, MeterPanel.B(noFood + noSerum == 0 ? Good : Bad), 10, 20, Width - 20, strong: true);
        for (int i = 0; i < people.Count; i++)
        {
            var p = people[i]; double x = 8 + (int)(i / PerColumn) * (ColW + 10), y = Top + i % PerColumn * RowH; var r = new Rect(x, y, ColW, RowH - 2);
            if (style == 2) d.DrawRoundedRectangle(MeterPanel.B(dark, back), null, r, 4, 4);
            d.DrawRoundedRectangle(MeterPanel.B("#FFFFFF", p.Me ? .12 : .05), null, r, 4, 4);
            if (p.Class != 0) { d.PushOpacityMask(MeterPanel.Mask(p.Class)); d.DrawRectangle(p.Seen ? MeterPanel.B(MeterPanel.ColorOf(p.Class)) : soft, null, new Rect(x + 5, y + (RowH - 2 - 14) / 2, 14, 14)); d.Pop(); }
            LifePanel.Say(d, p.Name == "" ? "?" : p.Name, 12, p.Seen ? ink : soft, x + 24, y + (RowH - 20) / 2, NameW - 28, strong: true);
            One(d, p.Food, Food.FoodIcon, x + NameW, y, FoodW, p.FoodKnown); One(d, p.Serum, Food.SerumIcon, x + NameW + FoodW + 4, y, SerumW, p.SerumKnown);
        }
    }
    void One(DrawingContext d, World.Eaten e, string icon, double x, double y, double wide, bool known)
    {
        var q = new Rect(x, y + (RowH - 18) / 2, 16, 16); bool no = e.Id == 0; d.PushOpacity(no ? .35 : 1);
        d.DrawRoundedRectangle(MeterPanel.B("#2A2C31"), null, q, 3, 3); if (IconStore.Get(icon) is { } pic) d.DrawImage(pic, q); d.Pop();
        string gives = Tells && !no ? Food.Of(e.Id)?.Short : null; double top = gives != null ? y + 2 : y + (RowH - 24) / 2 + (no ? 1 : 3);
        if (gives != null) LifePanel.Say(d, gives, 10, MeterPanel.B("#D5D9E0"), x + 21, y + 17, wide - 23);
        LifePanel.Say(d, no ? known ? "✗" : "?" : Left(e, now), no ? 13 : 11, no && !known ? MeterPanel.B(Styles.Soft) : MeterPanel.B(ColorOf(e, now)), x + 21, top, wide - 21, strong: true);
    }

    public static List<World.Eater> Sample(bool raid)
    {
        int[] foods = { 2032363, 2032363, 2032363, 2032383, 2032313, 2032373 }, serums = { 2033213, 2033373, 2033283, 2033383, 2033213 };
        int[] food = { 24, 11, 0, 27, 1, 18, 29, 6, 0, 22 }, serum = { 8, 0, 0, 9, 4, 7, 1, 5, 0, 6 };
        return LifePanel.Sample(raid).Select((m, i) => new World.Eater(m.Uuid, m.Name, m.Class, m.Group, m.Me, m.Life >= 0, m.Life >= 0, food[i % 10] == 0 ? default : new(foods[i % 6], food[i % 10] * 60 + 20), serum[i % 10] == 0 ? default : new(serums[i % 5], serum[i % 10] * 60 + 20), default) { FoodKnown = m.Life >= 0, SerumKnown = m.Life >= 0 }).ToList();
    }
}
