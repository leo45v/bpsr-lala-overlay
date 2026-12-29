using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What a Stormblade Moonstrike keeps count of and is not one plain buff of the game: the charges of the Divine Sickle out of how many it needs, the doubled ones left, the Thunder Sigils,
/// the Moonblades on the ground and how many Divine Sickles went into this Tonatiuh. They only show; they never say what to do. Only for yourself.
/// </summary>
public static class MoonBars
{
    /// <summary>Their numbers on a bar: not buffs of the game.</summary>
    public const int Charge = 900000111, Twice = 900000112, Seals = 900000113, Blades = 900000114, Window = 900000115;
    public const int Counter = 2200602, Ready = 2200601, Wheel = 1719; public const double BladesLast = 35, WrathLast = 20; public const int Goal = 4, Close = 3;
    const string Green = "#6EE7A0", Violet = "#C4A3FF", Yellow = "#FFD148", Blue = "#5CC8F2", Low = "#8573B0";
    const string Sickle = "stormblade/skill/weapon_tdl-01_tf01_5544459437439574016.png";
    public static readonly int[] Ids = { Charge, Twice, Seals, Blades, Window };
    public static bool Ours(int id) => id is >= Charge and <= Window;
    public static string Name(int id) => id switch
    {
        Charge => T("Cargas del Divine (Moonstrike)", "Divine charges (Moonstrike)"), Twice => T("Divine dobles que quedan (Moonstrike)", "Doubled Divines left (Moonstrike)"),
        Seals => T("Thunder Sigils (Moonstrike)", "Thunder Sigils (Moonstrike)"), Blades => T("Moonblades en el piso", "Moonblades on the ground"), _ => T("Divine en este Tonatiuh", "Divines in this Tonatiuh"),
    };
    public static string Icon(int id) => id switch
    {
        Charge => Sickle, Twice => "buff/common_icon03_8900073195624449876.png", Seals => "stormblade/skill/weapon_tdl-01_tg02_-857792875300157552.png",
        Blades => "stormblade/skill/weapon_tdl-01_kx04_7614798060604092699.png", _ => "resonance_skill/skill_aoyi_skill_icon_087.png",
    };
    public static string Help(int id) => id switch
    {
        Charge => T("Cuántas tienes y cuántas pide. Verde cuando faltan 3 o menos; «Listo» si ya hay un Divine para usar", "How many you have and how many it takes. Green with 3 or less to go; “Ready” when there is a Divine to use"),
        Twice => T("Los que todavía salen dobles por Stormflash", "Those that still come out twice because of Stormflash"), Seals => T("Los que tienes y los que caben. Moonstrike gasta 3", "Those you have and how many fit. Moonstrike spends 3"),
        Blades => T("Lo que les queda desde tu último Scythe Wheel: 35 s", "What they have left since your last Scythe Wheel: 35 s"), _ => T("Los Divine que ya pegaron en este Tonatiuh, y lo que le queda", "The Divines that already hit in this Tonatiuh, and what it has left"),
    };
    /// <summary>Found by any of these words, in either language.</summary>
    public static bool Found(string q) => q.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => "moonstrike divine sickle cargas charges dobles doubled sellos thunder sigils moonblades scythe wheel tonatiuh".Contains(w, StringComparison.OrdinalIgnoreCase));

    /// <summary>Cap: how many charges it takes (21, or 14 with much luck). Seals: -1 while the game has not said them. Blades and Left: seconds.</summary>
    public readonly record struct Now(int Charges, int Cap, bool Ready, int Twice, int Seals, int Room, double Blades, int Window, double Left);
    public static readonly Now Example = new(17, 21, true, 2, 4, 6, 24, 2, 12);

    /// <summary>Null: nothing to show now (the bar does not keep the place of what is missing).</summary>
    public static TrackPanel.Cell Cell(Tracking.Item it, Now s, Tracking.Bar b)
    {
        TrackPanel.Cell Count(string text, double part, string tone, bool none, string under = "") => b.Bars
            ? new(it.Icon, it.Shown, "", under == "" ? text : $"{under}  {text}", none ? .0001 : Math.Clamp(part, .0001, 1), false, none, false, false, Tone: none ? null : tone)
            : new(it.Icon, it.Shown, "", under, none ? 0 : Math.Clamp(part, 0, 1), false, none, false, false, Main: text, Tone: none ? null : tone);
        TrackPanel.Cell Off() => b.Keep ? new(it.Icon, it.Shown, "", "", 0, false, true, false, false) : null;
        switch (it.Id)
        {
            case Charge: return Count($"{s.Charges}/{s.Cap}", s.Charges / (double)Math.Max(1, s.Cap), s.Charges >= s.Cap - Close ? Green : Violet, false, s.Ready ? T("Listo", "Ready") : "");
            case Twice: return s.Twice > 0 ? Count($"×{s.Twice}", s.Twice / 2.0, Yellow, false) : Off();
            case Seals: return s.Seals < 0 ? Off() : Count($"{s.Seals}/{s.Room}", s.Seals / (double)Math.Max(1, s.Room), s.Seals >= 3 ? Violet : Low, false);
            case Blades: return s.Blades <= 0 ? Off() : new(it.Icon, it.Shown, "", Tracking.Seconds(s.Blades), Math.Clamp(s.Blades / BladesLast, 0, 1), it.WarnBefore > 0 && s.Blades <= it.WarnBefore, false, false, false, Left: s.Blades, Total: BladesLast, Last: it.WarnBefore);
            default:
                if (s.Left <= 0) return Off();
                var c = Count($"{s.Window}/{Goal}", s.Left / WrathLast, s.Window >= Close ? Green : Blue, false, Tracking.Seconds(s.Left)); return b.Bars ? c : c with { Left = s.Left, Total = WrathLast };
        }
    }
}

public partial class World
{
    int moonTwice, moonCap = 21, moonShort, moonSeals = -1, moonRoom = 6, moonWindow; double moonWheel = double.NegativeInfinity, moonHit = double.NegativeInfinity, moonGiven = double.NegativeInfinity;
    void ForgetMoon() { moonTwice = moonWindow = 0; moonSeals = -1; moonCap = 21; moonShort = 0; moonWheel = moonHit = moonGiven = double.NegativeInfinity; }
    /// <summary>A buff on yourself, before it is written down: what was there is what there was before it.</summary>
    void NoteMoon(Entity e, long instance, int id)
    {
        bool Had(int buff) { foreach (var (i, x) in e.Buffs) if (x == buff && i != instance) return true; return false; }
        if (id == Moon.Twice) { if (!appearing || moonTwice == 0) GiveTwice(); }
        else if (appearing || e.Buffs.GetValueOrDefault(instance) == id) return; // it was already on
        else if (id == Moon.Wrath) moonWindow = 0;
        else if (id == MoonBars.Ready && !Had(id))
        {
            // It fills up when it has all it takes: the last number seen says which of the two it is.
            int n = 0; foreach (var (i, x) in e.Buffs) if (x == MoonBars.Counter) n = Math.Max(n, e.Stacks.GetValueOrDefault(i));
            if (n >= 19) { moonCap = 21; moonShort = 0; } else if (n == 13 && ++moonShort >= 2) moonCap = 14;
        }
    }
    void GiveTwice() { moonTwice = 2; moonGiven = Clock(); }
    void NoteMoonUse(int skill)
    {
        if (skill == MoonBars.Wheel) moonWheel = Clock();
        else if (skill == Moon.Storm && entities.TryGetValue(me, out var p) && p.Buffs.ContainsValue(Moon.Twice)) GiveTwice();
    }
    /// <summary>One Divine Sickle lands as several hits: the first one counts.</summary>
    void NoteMoonHit()
    {
        double t = Clock(); if (t - moonHit < 1.5) return; moonHit = t; if (moonTwice > 0) moonTwice--;
        if (entities.TryGetValue(me, out var p) && p.Buffs.ContainsValue(Moon.Wrath)) moonWindow++;
    }
    /// <summary>The numbers of the resources, one after another: at the end, the sigils you have and how many fit.</summary>
    void NoteSeals(ReadOnlySpan<byte> v)
    {
        int at = 0, n = 0; long a = 0, b = 0; while (at < v.Length) { a = b; b = Pb.Varint(v, ref at); n++; }
        if (n >= 4 && b is > 0 and <= 20 && a >= 0 && a <= b) { moonSeals = (int)a; moonRoom = (int)b; }
    }
    /// <summary>What the bars of Moonstrike show now. The buffs come from those already read for the bars.</summary>
    public MoonBars.Now MyMoon(Dictionary<int, (int Stacks, double Ends, double Total)> on)
    {
        lock (gate)
        {
            double now = Clock(); if (!on.ContainsKey(Moon.Twice) && now - moonGiven > .5) moonTwice = 0;
            double left = on.TryGetValue(Moon.Wrath, out var w) ? Math.Max(0, w.Ends - now) : 0;
            return new(on.GetValueOrDefault(MoonBars.Counter).Stacks, moonCap, on.ContainsKey(MoonBars.Ready), moonTwice, moonSeals, moonRoom, Math.Max(0, moonWheel + MoonBars.BladesLast - now), moonWindow, left);
        }
    }
}
