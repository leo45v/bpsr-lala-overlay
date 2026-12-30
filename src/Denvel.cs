using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The rest of Denvel: the orb phase with its eight lines, the marks and the line everybody has to cross.
/// The times come from one recorded run of three attempts, and what to do from the people who play it.
/// </summary>
public partial class World
{
    const int VoidLines = 7009, VoidCross = 7008, BlackOrb = 7003, GoldOrb = 7005, VoidMiddle = 2150, VoidPuddle = 170252, VoidFloor = 170255, VoidStack = 881613, InMiddle = 881608, VoidShield = 881601,
        SplitMark = 881618, FloorMark = 881693, CrossedLine = 881638, DenvelCombo = 170101, DenvelCombo2 = 170201, Decimation = 170210;
    // The lines: eight, one each 45 degrees, new ones every 5 s, always aimed another way. Who was hit stood within .8 m of the middle of one.
    // Up to Master 15 it is another one: only four, in a cross, and they take twice as long (one run in Master 6; from 16 on there are more).
    const double CrossLinesLand = 4, FirstCross = 6.1, LinesLand = 2.05, LinesEvery = 5, FirstLines = 8, VoidLineReach = 26, VoidLineSide = 1, SplitLands = 6.9, FloorLands = 5.9, LineBlows = 1.6, LineStays = 11.8, ShieldLasts = 11, ShieldBlows = 10.2, PuddleRadius = 4;
    static readonly double[] ComboHits = { 1.4, 2.8, 3.7 }, ComboHits2 = { 1, 2.4, 3.9, 5.4 };

    double linesAt = double.MinValue; // when the last ones came out: they are gone before the next ones
    static int StacksOf(Entity e, int buff) { foreach (var (i, id) in e.Buffs) if (id == buff) return e.Stacks.GetValueOrDefault(i, 1); return 0; }

    bool DenvelPhase(Entity p, Entity n, double t, List<TimerBar> bars, List<Marker> ms, List<Zone> zones, List<Lane> lanes)
    {
        bool alive = p.State != Dead, risk = false; string Name(Entity e) => string.IsNullOrEmpty(e.Label) ? "?" : e.Label;
        double Held(Entity e, int buff) => e.Buffs.ContainsValue(buff) && e.Applied.TryGetValue(buff, out double at) ? t - at : -1;
        var players = entities.Where(x => IsPlayer(x.Key) && x.Value.State != Dead).Select(x => x.Value).ToList();

        var middle = players.FirstOrDefault(e => Held(e, InMiddle) >= 0); bool phase = middle != null && Held(middle, InMiddle) < 47;
        double cleave = SinceCast(DenvelCleave);
        if (middle == null && cleave < CleaveLands && entities.Values.Any(e => e.Id == VoidMiddle && t - e.BornAt < CleaveLands))
            bars.Add(new(T("Nadie en el centro", "Nobody in the middle"), CleaveLands - cleave, CleaveLands, Tone.Danger, T("¡El tank al escudo del centro!", "Tank, take the shield in the middle!"), true, IconKind.Shield));
        if (phase)
        {
            int full = StacksOf(middle, VoidStack);
            bars.Add(new(middle == p ? T($"Corrupción {full}/100", $"Corruption {full}/100") : T($"Corrupción de {Name(middle)} {full}/100", $"Corruption of {Name(middle)} {full}/100"), 0, 1, full >= 70 ? Tone.Danger : Tone.Alert, full >= 70 ? T("A 100 mueren: ¡bola dorada!", "At 100 you die: golden orb!") : T("La dorada le quita 50", "The golden one takes 50 off"), false, IconKind.Dark, Math.Min(1, full / 100.0)));
            foreach (var o in entities.Values.Where(e => e.HasPosition && e.Id is BlackOrb or GoldOrb))
                ms.Add(o.Id == GoldOrb ? new(MarkerKind.Good, o.X, o.Z, T("Dorada", "Golden"), true, true) : new(MarkerKind.Bad, o.X, o.Z, "", false, false));
        }
        var lines = entities.Values.Where(e => e.Id is VoidLines or VoidCross && e.HasPosition).OrderByDescending(e => e.BornAt).FirstOrDefault();
        int rays = lines?.Id == VoidCross ? 4 : 8; double lands = lines?.Id == VoidCross ? CrossLinesLand : LinesLand;
        if (lines != null)
        {
            double age = t - lines.BornAt; linesAt = lines.BornAt;
            if (age < lands)
            {
                bool inside = false; double dx = p.X - lines.X, dz = p.Z - lines.Z;
                for (int i = 0; i < rays; i++)
                {
                    double g = ((lines.Facing ?? 0) + i * 360 / rays) % 360, a = g * Math.PI / 180, ahead = dx * Math.Sin(a) + dz * Math.Cos(a), side = Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a));
                    bool mine = alive && middle != p && ahead > 0 && ahead < VoidLineReach && side < VoidLineSide + .3; inside |= mine;
                    lanes.Add(new(lines.X, lines.Z, g, VoidLineReach, VoidLineSide, mine ? Tone.Danger : Tone.Good));
                }
                risk |= inside;
                bars.Add(new(T("Líneas", "Lines"), lands - age, lands, inside ? Tone.Danger : Tone.Good, inside ? T("¡Sal de la línea!", "Out of the line!") : T("Bien, entre líneas", "Good, between lines"), true, IconKind.Slashes));
            }
        }
        if (phase && (lines == null || t - lines.BornAt >= lands))
        {
            double start = t - Held(middle, InMiddle); bool first = linesAt < start; double wait = master >= 16 ? FirstLines : FirstCross; double next = (first ? start + wait : linesAt + LinesEvery) - t; // the first ones came 8 and 8.8 s after the shield was taken
            if (next > -1) bars.Add(new(first ? T("Primeras líneas", "First lines") : T("Próximas líneas", "Next lines"), Math.Max(.05, next), first ? wait : LinesEvery - lands, Tone.Alert, first ? T("Salen del centro", "From the middle") : T("Cambian de lugar", "They move"), next < 2, IconKind.Slashes));
        }

        if (Held(n, VoidShield) is >= 0 and < ShieldLasts and var shield) bars.Add(new(T("Escudo del jefe", "Boss shield"), Math.Max(.05, ShieldBlows - shield), ShieldBlows, shield > ShieldBlows - 4 ? Tone.Danger : Tone.Alert, shield > ShieldBlows - 4 ? T("Va a pegar: ¡defensa!", "It is about to hit: defensive!") : T("¡Rómpanlo antes de 0!", "Break it before 0!"), true, IconKind.Shield));
        if (alive && n.Aim != 0 && n.Aim == me)
            foreach (var (skill, hits) in new[] { (DenvelCombo, ComboHits), (DenvelCombo2, ComboHits2) })
                if (Array.FindIndex(hits, x => x > SinceCast(skill)) is >= 0 and var i) bars.Add(new(T($"Golpe al tank {i + 1}/{hits.Length}", $"Tank hit {i + 1}/{hits.Length}"), hits[i] - SinceCast(skill), i == 0 ? hits[0] : hits[i] - hits[i - 1], Tone.Own, i == hits.Length - 1 ? T("El último es el más fuerte", "The last one is the strongest") : null, true, IconKind.Shield));

        // Two arrows: whoever carried one was not hurt by the other's. Everybody else took both.
        var arrows = players.Where(e => Held(e, DecayDark) is >= 0 and < WaningLands || Held(e, DecayLight) is >= 0 and < WaningLands).ToList();
        if (arrows.Count > 0)
        {
            double left = WaningLands - arrows.Max(e => Math.Max(Held(e, DecayDark), Held(e, DecayLight))); bool mine = arrows.Contains(p); var other = arrows.FirstOrDefault(e => e != p);
            bars.Add(new(mine ? T("Flecha en ti", "Arrow mark on you") : T("Flechas · ", "Arrow marks · ") + string.Join(" + ", arrows.Select(Name)), left, WaningLands, mine ? Tone.Own : Tone.Danger, mine ? T("Uno arriba y otro abajo", "One up, one down") + (other != null ? T(", con ", ", with ") + Name(other) : "") : T("Aléjate de los dos", "Away from both"), true, IconKind.Arrow));
        }
        foreach (var e in players.Where(e => Held(e, SplitMark) is >= 0 and < SplitLands))
        {
            bool mine = e == p; double left = SplitLands - Held(e, SplitMark);
            bars.Add(new(mine ? T("Marca en ti", "Mark on you") : T("Marca · ", "Mark · ") + Name(e), left, SplitLands, mine ? Tone.Own : Tone.Alert, mine ? T("Sepárate: deja un charco", "Spread: it leaves a puddle") : T("Aléjate", "Stay away"), mine, IconKind.Bomb));
            if (!mine && e.HasPosition) ms.Add(new(MarkerKind.Bomb, e.X, e.Z, Name(e), true));
        }
        foreach (var e in players.Where(e => Held(e, FloorMark) is >= 0 and < FloorLands))
            bars.Add(new(e == p ? T("Charco en ti", "Puddle on you") : T("Charco · ", "Puddle · ") + Name(e), FloorLands - Held(e, FloorMark), FloorLands, e == p ? Tone.Own : Tone.Alert, e == p ? T("Explota: ¡defensa!", "It blows: defensive!") : null, e == p, IconKind.Dark));
        foreach (var o in entities.Values.Where(e => e.HasPosition && e.Id is VoidPuddle or VoidFloor))
        {
            bool inside = alive && (p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z) < PuddleRadius * PuddleRadius; risk |= inside; zones.Add(new(o.X, o.Z, PuddleRadius, false, true));
        }

        // The line in the middle: the first one to cross makes it blow on everybody (1.6 s after the cast one time, 5.6 s the other), and the rest have to follow. It stays 11.8 s.
        double line = SinceCast(Decimation);
        if (line < LineStays)
        {
            bool Crossed(Entity e) => Held(e, CrossedLine) is >= 0 and var x && x <= line; int missing = players.Count(e => !Crossed(e)); bool done = Crossed(p);
            if (missing == players.Count) bars.Add(new(T("Línea del centro", "Middle line"), LineStays - line, LineStays, Tone.Danger, T("¡Crucen todos juntos!", "Cross all together!"), true, IconKind.Half));
            else if (missing > 0 || line < LineBlows + 4) bars.Add(new(T($"Crucen la línea · faltan {missing}", $"Cross the line · {missing} left"), LineStays - line, LineStays, done ? Tone.Good : Tone.Danger, done ? T("Ya cruzaste: no vuelvas", "You crossed: do not go back") : T("¡Cruza ya!", "Cross now!"), true, IconKind.Half));
        }
        return risk;
    }
}
