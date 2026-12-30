using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Barren Courtyard and its boss Wirda, and Denvel of Dark Mist Fortress. Times and sizes come from one recorded run of each,
/// so only what was seen is told: where the way out of an attack is not known, there is no safe place drawn.
/// </summary>
public partial class World
{
    // The enemies before Wirda. Of 38 opening blows, 33 landed on whoever the enemy was looking at, always in front of it: up to 6 m away and 2 m to each side.
    const int BladeA = 6611025, BladeB = 6611026, BladeC = 6611028, FinA = 6611027, FinB = 6611030, Shade = 6611037;
    const int FinBlow = 1123801, FinSweep = 1123802, FinLine = 1123804, ShadeBlast = 400348;
    const double BladeLands = 1.1, BladeReach = 6, FinReach = 7, BlowSide = 2, FinSide = 2.6, SweepLands = 3, SweepReach = 7.5, SweepSide = 4.2, LineLands = 2.3, LineReach = 17, LineSide = 1.6, ShadeLands = 5.8;

    static bool IsBlade(int id) => id is BladeA or BladeB or BladeC;
    static bool IsBarrenTrash(int id) => IsBlade(id) || id is FinA or FinB or Shade;

    View LookBarrenTrash(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        double t = Clock(); bool alive = p.State != Dead, tank = classId is 9 or 12;
        List<TimerBar> bars = null; var lanes = new List<Lane>(); var ms = new List<Marker>(); int onMeNow = 0, shades = 0; double shadeLeft = 0; bool risk = false;
        static double D(double x, double z, double x2, double z2) => Math.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));
        foreach (var (u, e) in entities)
        {
            if (!IsBarrenTrash(e.Id) || !e.HasPosition || e.State == Dead || D(p.X, p.Z, e.X, e.Z) > TrashSees) continue;
            if (!mobFights.TryGetValue(u, out var fight) || t - fight.Last > 12) continue;
            double Since(int skill) => mobCasts.TryGetValue((u, skill), out double at) && at <= t ? t - at : double.MaxValue;
            bool onMe = e.Aim != 0 && e.Aim == me;
            ms.Add(new(MarkerKind.Bad, e.X, e.Z, "", onMe, true));
            if (e.Id == Shade) { double left = ShadeLands - Since(ShadeBlast); if (onMe && left > 0) { shades++; shadeLeft = Math.Max(shadeLeft, left); } continue; }
            if (onMe) onMeNow++;
            // Only the attack it is making now: the time since its last cast says which one.
            int now = mobCasts.Where(c => c.Key.Who == u && c.Value <= t).OrderByDescending(c => c.Value).Select(c => c.Key.Skill).FirstOrDefault();
            var (lands, reach, side) = IsBlade(e.Id) ? (BladeLands, BladeReach, BlowSide) : now switch { FinBlow => (BladeLands, FinReach, FinSide), FinSweep => (SweepLands, SweepReach, SweepSide), FinLine => (LineLands, LineReach, LineSide), _ => (0.0, 0.0, 0.0) };
            double leftNow = lands - Since(now); if (leftNow <= -.3) continue;
            double a = (e.Facing ?? 0) * Math.PI / 180, dx = p.X - e.X, dz = p.Z - e.Z, ahead = dx * Math.Sin(a) + dz * Math.Cos(a);
            bool inside = alive && ahead > -1 && ahead < reach + Spare && Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a)) < side + Spare;
            lanes.Add(new(e.X, e.Z, e.Facing ?? 0, reach, side, alive && !inside ? Tone.Good : Tone.Danger));
            if (!inside) continue;
            risk = true;
            if (now is FinSweep or FinLine) (bars ??= new()).Add(new(T("Golpe de frente", "Frontal hit"), Math.Max(.05, leftNow), lands, Tone.Danger, T("¡Sal de su frente!", "Get out of its front!"), true, IconKind.Katana));
        }
        if (ms.Count == 0) return null;
        if (alive && shades > 0) (bars ??= new()).Add(new(T($"Sombras contra ti x{shades}", $"Shades on you x{shades}"), shadeLeft, ShadeLands, Tone.Danger, T("Pegan juntas: ¡defensa!", "They hit together: defensive!"), true, IconKind.Figure));
        if (alive && onMeNow > 0 && !tank) (bars ??= new()).Add(new(T($"Van por ti x{onMeNow}", $"On you x{onMeNow}"), 0, 1, Tone.Danger, T("¡Llévalos al tank o defensa!", "Take them to the tank, or defensive!"), true, IconKind.Shield, 1));
        foreach (var c in Teammates(p).Where(c => D(p.X, p.Z, c.X, c.Z) < TrashSees)) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        if (t - trashEye.At is < 0 or > 6) trashEye = (p.X, p.Z, t);
        trashEye = (Math.Clamp(trashEye.X, p.X - TrashFree, p.X + TrashFree), Math.Clamp(trashEye.Z, p.Z - TrashFree, p.Z + TrashFree), t);
        return new("Barren · Trash", trashEye.X, trashEye.Z, (p.X, p.Z), ms, null, null, TrashHalf, Bars: bars?.GroupBy(b => b.Label).Select(g => g.MinBy(b => b.Remaining)).OrderBy(b => b.IconKind == IconKind.Shield ? 99 : b.Remaining).ToList(), Lanes: lanes, AtRisk: risk || shades > 0, Party: Fallen(), MeName: string.IsNullOrEmpty(p.Label) ? T("Tú", "You") : p.Label);
    }

    const int Wirda = 4711, WirdaField = 884607;
    const int WirdaTwo = 470101, WirdaFour = 470102, WirdaAll = 470104, WirdaAllLast = 470117, WirdaPulses = 470125, WirdaHeavyMark = 884603, WirdaRing = 884602;
    const int FieldPulse = 884650, FieldRing1 = 884643, FieldRing2 = 884644;
    const double FieldCore = 3.4, FieldRings = 8.5, FieldLands1 = 3.9, FieldLands2 = 4.1, HeavyLands = 5;

    View LookWirda(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        var n = entities.Values.FirstOrDefault(e => e.Id == Wirda && e.HasPosition && e.State != Dead);
        if (n == null || Math.Abs(p.X - n.X) > 60 || Math.Abs(p.Z - n.Z) > 60) return null;
        double t = Clock(); bool alive = p.State != Dead, tank = classId is 9 or 12, risk = false;
        var bars = new List<TimerBar>(); var zones = new List<Zone>(); var ms = new List<Marker> { new(MarkerKind.Bad, n.X, n.Z, "Wirda", false, true) };
        string heal = T("¡Cúrate o usa tu defensa!", "Heal or use a defensive!"), hits = T("Daño a todos", "Hits everyone");
        void Coming(int skill, double after, string label, Tone tone, string advice, IconKind icon) { double left = after - SinceCast(skill); if (left > 0 && left <= after) bars.Add(new(label, left, after, tone, advice, left < 4, icon)); }
        double Held(Entity e, int buff) => e.Buffs.ContainsValue(buff) && e.Applied.TryGetValue(buff, out double at) ? t - at : -1;
        Coming(WirdaAll, 1.2, hits, Tone.Danger, heal, IconKind.Hit); Coming(WirdaAllLast, 1.3, hits, Tone.Danger, heal, IconKind.Hit);
        if (SinceCast(WirdaPulses) < 2.7) Coming(WirdaPulses, 2.7, hits + " 1/2", Tone.Danger, heal, IconKind.Hit); else Coming(WirdaPulses, 4.3, hits + " 2/2", Tone.Danger, heal, IconKind.Hit);
        if (Held(n, WirdaRing) is >= 0 and < 10 and var ring) bars.Add(new(T("Daño constante", "Constant damage"), 10 - ring, 10, Tone.Alert, T("Pega cada segundo a todos", "Hits everyone each second"), false, IconKind.Hit));
        foreach (var (u, e) in entities)
            if (IsPlayer(u) && e.State != Dead && Held(e, WirdaHeavyMark) is >= 0 and < HeavyLands and var heavy)
                bars.Add(new(e == p ? T("Golpe fuerte en ti", "Heavy hit on you") : T("Golpe fuerte · ", "Heavy hit · ") + (string.IsNullOrEmpty(e.Label) ? "?" : e.Label), HeavyLands - heavy, HeavyLands, e == p ? Tone.Own : Tone.Alert, e == p ? T("¡Usa tu defensa!", "Use a defensive!") : null, e == p, IconKind.Shield));
        // Everyone gets a mark at once; whoever had not matched it 25.5 s later was punished. The game sends the same thing to all five, so who goes with whom is not known.
        if (Held(p, PairMark) is >= 0 and < PairEnds and var paired) bars.Add(new(T("Busca a tu pareja", "Find your pair"), PairEnds - paired, PairEnds, PairEnds - paired < 8 ? Tone.Danger : Tone.Alert, T("Misma marca: juntos al charco", "Same mark: into the puddle together"), PairEnds - paired < 12, IconKind.Figure));
        if (tank && alive) { Coming(WirdaTwo, 2.6, T("Golpe al tank", "Tank hit"), Tone.Own, T("¡Defensa!", "Defensive!"), IconKind.Shield); Coming(WirdaFour, 2.9, T("Golpe al tank", "Tank hit"), Tone.Own, T("¡Defensa!", "Defensive!"), IconKind.Shield); }
        // The field at the end follows a player: its middle hits each second, and its rings go off one after the other, further out each time.
        foreach (var f in entities.Where(x => x.Value.Id == WirdaField && !IsPlayer(x.Key) && x.Value.HasPosition && x.Value.Buffs.ContainsValue(FieldPulse)).Select(x => x.Value))
        {
            double far = D2(p, f), one = Held(f, FieldRing1), two = Held(f, FieldRing2);
            double left = two is >= 0 and < FieldLands2 ? FieldLands2 - two : one is >= 0 and < FieldLands1 ? FieldLands1 - one : 0;
            if (left > 0) zones.Add(new(f.X, f.Z, FieldRings, false, left < 2)); zones.Add(new(f.X, f.Z, FieldCore, false, true));
            bool core = alive && far < FieldCore + .3, inside = core || alive && left > 0 && far < FieldRings; risk |= inside;
            bars.Add(new(left > 0 ? T("Zona que explota", "Bursting field") : T("Zona en el suelo", "Field on the ground"), left > 0 ? left : 0, left > 0 ? FieldLands2 : 1, inside ? Tone.Danger : Tone.Good, inside ? T("¡Aléjate de la zona!", "Away from the field!") : T("Bien, lejos", "Good, away"), true, IconKind.Bomb, left > 0 ? null : 1));
        }
        foreach (var c in Teammates(p)) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        return new("Wirda", n.X, n.Z, (p.X, p.Z), ms, null, null, Math.Clamp(Math.Max(Math.Abs(p.X - n.X), Math.Abs(p.Z - n.Z)) + 5, 16, 40), Bars: bars.OrderBy(b => b.Remaining).ToList(), Zones: zones, AtRisk: risk, Party: Fallen(), MeName: string.IsNullOrEmpty(p.Label) ? T("Tú", "You") : p.Label);
        static double D2(Entity a, Entity b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    }

    const int PairMark = 884659; const double PairEnds = 25.5;
    const int Denvel = 1708, DenvelRoar = 170107, DenvelCleave = 170109, DenvelWaning = 170212, DecayDark = 881622, DecayLight = 881672, VoidDecay = 881692, DenvelLethal = 170205;
    const double RoarLands = 2.9, CleaveLands = 10.9, WaningLands = 6.3, VoidDecayLands = 15, DecayTouch = 2.5, LethalLands = 2.2;

    View LookDenvel(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        var n = entities.Values.FirstOrDefault(e => e.Id == Denvel && e.HasPosition && e.State != Dead);
        if (n == null || Math.Abs(p.X - n.X) > 60 || Math.Abs(p.Z - n.Z) > 60) return null;
        double t = Clock(); var bars = new List<TimerBar>(); var ms = new List<Marker> { new(MarkerKind.Bad, n.X, n.Z, "Denvel", false, true) };
        string heal = T("¡Cúrate o usa tu defensa!", "Heal or use a defensive!"), hits = T("Daño a todos", "Hits everyone");
        void Coming(int skill, double after, string advice) { double left = after - SinceCast(skill); if (left > 0 && left <= after) bars.Add(new(hits, left, after, Tone.Danger, advice, left < 4, IconKind.Hit)); }
        double Held(Entity e, int buff) => e.Buffs.ContainsValue(buff) && e.Applied.TryGetValue(buff, out double at) ? t - at : -1;
        Coming(DenvelRoar, RoarLands, heal); 
        double cleave = SinceCast(DenvelCleave); // 10.9 s after the cast one time and 12.7 s the other
        if (cleave < 12.9) bars.Add(new(hits, Math.Max(.05, CleaveLands - cleave), CleaveLands, Tone.Danger, cleave > CleaveLands - 2 ? T("Cae en cualquier momento", "It lands any moment") : heal, cleave > CleaveLands - 4, IconKind.Hit));
        Coming(DenvelWaning, WaningLands, heal); Coming(DenvelLethal, LethalLands, heal);
        // Two players get marked. If those two touch, it blows, and the later the weaker (what the game says of it); if the time runs out, it kills everybody.
        // Recorded: touching at once and at 0 killed all, and with 1.7 s left it took 155 thousand twice. A meter apart was not touching.
        var pair = entities.Where(x => IsPlayer(x.Key) && x.Value.State != Dead && Held(x.Value, VoidDecay) is >= 0 and < VoidDecayLands).Select(x => x.Value).ToList();
        if (pair.Count > 0)
        {
            string Who(Entity e) => string.IsNullOrEmpty(e.Label) ? "?" : e.Label;
            bool mine = pair.Contains(p); double left = VoidDecayLands - pair.Max(e => Held(e, VoidDecay)); var other = pair.FirstOrDefault(e => e != p); bool touch = left < DecayTouch;
            foreach (var e in pair) if (e != p && e.HasPosition) ms.Add(new(MarkerKind.Bomb, e.X, e.Z, Who(e), true));
            double apart = mine && other is { HasPosition: true } ? Math.Sqrt((p.X - other.X) * (p.X - other.X) + (p.Z - other.Z) * (p.Z - other.Z)) : -1;
            string what = pair.Count == 1 ? mine ? T("Estás sin pareja: ¡defensa!", "No partner left: defensive!") : T("Está sin pareja: ¡defensa!", "No partner left: defensive!")
                : mine ? touch ? T($"¡Toca a {Who(other)} YA!", $"Touch {Who(other)} NOW!") : apart is >= 0 and < 2 ? T($"¡Sepárate de {Who(other)}, aún no!", $"Off {Who(other)}, not yet!") : left < 7 && apart > 5 ? T($"Acércate a {Who(other)} sin tocar", $"Get near {Who(other)}, no touching") : T("Cerca, pero sin tocarse", "Stay near, do not touch")
                : p.ClassId == 12 && left is < 9 and > 4 ? T("Radiant Infusion con todos cerca", "Radiant Infusion, everyone close") : left < 6 ? T("Van a tocarse: ¡vida y escudos!", "About to touch: health and shields!") : T("Se tocan al final", "They touch at the end");
            bars.Add(new(mine ? T("Void Decay en ti", "Void Decay on you") + (other != null ? T(" y en ", " and ") + Who(other) : "") : "Void Decay · " + string.Join(" + ", pair.Select(Who)), left, VoidDecayLands, mine ? Tone.Own : left < 6 ? Tone.Danger : Tone.Alert, what, true, IconKind.Dark));
        }
        foreach (var c in Teammates(p)) if (Held(c, VoidDecay) < 0) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        var zones = new List<Zone>(); var lanes = new List<Lane>(); bool risk = DenvelPhase(p, n, t, bars, ms, zones, lanes);
        // While somebody holds the middle, that is what everything comes from: the map stays on it.
        var middle = entities.Where(x => IsPlayer(x.Key) && x.Value.HasPosition && x.Value.State != Dead && Held(x.Value, InMiddle) is >= 0 and < 47).Select(x => x.Value).FirstOrDefault();
        double cx = middle?.X ?? n.X, cz = middle?.Z ?? n.Z;
        return new("Denvel", cx, cz, (p.X, p.Z), ms, null, null, Math.Clamp(Math.Max(Math.Abs(p.X - cx), Math.Abs(p.Z - cz)) + 5, middle != null ? 28 : 20, 42), Bars: bars.OrderBy(b => b.Fill != null ? 99 : b.Remaining).ToList(), Zones: zones, Lanes: lanes, AtRisk: risk, Party: Fallen(), MeName: string.IsNullOrEmpty(p.Label) ? T("Tú", "You") : p.Label);
    }

    static string DungeonCause(int skill) => skill switch
    {
        1123601 or 1123602 or 1123701 or 1123702 or FinBlow or FinSweep or FinLine => T("Golpe de frente", "Frontal hit"), 1123820 => T("Ráfaga a distancia", "Ranged burst"), ShadeBlast => T("Sombras", "Shades"),
        470107 => T("Golpe fuerte", "Heavy hit"), WirdaTwo or WirdaFour or 4721 or 4722 or 4723 => T("Golpe al tank", "Tank hit"), WirdaAll or WirdaAllLast or WirdaPulses => T("Daño a todos", "Hits everyone"), FieldPulse or FieldRing1 or FieldRing2 => T("Zona que explota", "Bursting field"),
        VoidDecay => "Void Decay", VoidLines => T("Líneas", "Lines"), BlackOrb => T("Bola negra", "Black orb"), VoidPuddle or FloorMark => T("Charco", "Puddle"), 881601 => "Fracture", 881603 => T("Línea del centro", "Middle line"), DenvelCombo or DenvelCombo2 => T("Golpe al tank", "Tank hit"), 170259 or 170260 => "Void Corruption Waning", DenvelRoar => "Roar", DenvelCleave => "Cleave", _ => null
    };
}
