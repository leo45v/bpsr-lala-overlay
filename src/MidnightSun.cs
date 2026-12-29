using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Midnight Sun in Nightmare. Times come from three recorded attempts, the last one a kill. The order of its attacks shifts by some
/// seconds from one attempt to the next, so every warning counts from the attack itself and never from the start of the fight.
/// </summary>
public partial class World
{
    const int NightSun = 103510, NightAdd = 103511;
    bool nightSeen; // which Midnight Sun this is: both share many attacks
    const int NsCleave = 10350025, NsRing = 10350032, NsCone = 10350031, NsBlow = 10350036, NsTether = 10350030, NsCall = 10350023, NsMarks = 10350010, NsStun = 10350033, NsOrbs = 10350014, NsSky = 10350015, NsCollapse = 10350018,
        NsOrb = 10350012, NsCold = 829649, NsPierced = 829650, NsOrbTurn = 829618, NsMeteor = 829626, NsFragile = 829654, NsCloneMark = 829642;
    // Shared mark: whoever is close when it lands takes a part. Who takes the first one and also the second takes 6 or 7 times more.
    const double ColdLands = 5.1, ColdRadius = 4.7, FrontLands = 1.1, CleaveReach = 13, ConeLands = 2.6, ConeReach = 13, ConeHalf = 22, BlowLands = 5, SkyLands = 15, OrbStrikes = 6.5, OrbSoaked = 8.3, OrbNear = 3, CopySpin = 8;
    static readonly double[] OrbHits = { 1.6, 4.6, 7.6, 10.6 };
    // The copies: when their blow lands, how long after starting the second attack it goes off, and when that is if nothing told us yet.
    static readonly Dictionary<int, (double Blow, double Blast, double Usual)> Copies = new() { [103501] = (6.3, 1.5, 8.9), [103502] = (6.25, 1, 9.4), [103503] = (4.75, 1.3, 8.4), [103504] = (5.3, 2.3, 9.4), [103505] = (4.5, .7, 7.8) };
    static readonly Dictionary<int, double> NightGround = new() { [10350029] = 15.3, [10350052] = 6, [10350005] = 5, [10350004] = 5, [10350006] = 5.2, [10350019] = 4.5, [10350020] = 4.5, [10350034] = 4, [10350037] = 3.4, [10350008] = 5.5, [10350009] = 3.5 };
    static readonly HashSet<int> NightDrops = new() { 10350004, 10350006, 10350008, 10350009 }; // left at the feet of someone marked
    readonly Dictionary<long, double> copyTurned = new(); // the copies nobody countered, and since when they get ready to blow

    // The buff that says somebody took an orb: the one they stand on.
    const int NsTaken = 829613; readonly HashSet<int> orbsTaken = new();
    void TookOrb(Entity e) { if (e.HasPosition && OrbSpots.Any(s => Math.Abs(s.X - e.X) < 6 && Math.Abs(s.Z - e.Z) < 6)) orbsTaken.Add(OrbNumber(e)); }

    // Opened in the middle of the fight the boss never appeared to us, and in Hard it shares most attacks: these are only seen in Nightmare.
    static readonly HashSet<int> OnlyNight = new() { 103505, 10350006, 10350020, NsCone, NsBlow, 10350037 };
    void TellNight(int id) { if (nightSeen || !OnlyNight.Contains(id)) return; nightSeen = true; foreach (var x in entities.Values) if (x.Id == Boss3) x.Id = NightSun; }

    // What comes next. In ten attempts the order was always this one, and it starts over once the three adds fall; what shifts is the time between one and the next (usually a second, now and then four).
    const int NsOpens = 10350022, NsCallAgain = 10350003; const double CopiesShow = 6.7;
    static readonly (int Skill, double After)[] NightScript = { (NsOpens, 0), (NsRing, 11.4), (NsTether, 9.3), (NsCall, 11.8), (NsRing, 11.9), (NsBlow, 12.8), (NsTether, 11.1), (NsMarks, 15.4), (NsRing, 11.4), (NsTether, 16.3), (NsBlow, 8.2), (NsRing, 12.6), (NsCall, 4.2), (NsStun, 20.5), (NsCallAgain, 11.8), (NsOrbs, 10.6), (NsSky, 18.5), (NsCollapse, 19) };
    int nightStep = -1; double nightStepAt;
    void FollowNight(int skill)
    {
        int at = -1;
        if (skill == NsOpens) at = 0;
        else if (nightStep >= 0) { for (int i = nightStep + 1; i <= nightStep + 3 && i < NightScript.Length; i++) if (NightScript[i].Skill == skill) { at = i; break; } }
        else if (NightScript.Count(x => x.Skill == skill) == 1) at = Array.FindIndex(NightScript, x => x.Skill == skill); // opened in the middle of the fight: one that comes only once tells where it is
        if (at >= 0) { nightStep = at; nightStepAt = Clock(); }
    }
    void NightComing(List<TimerBar> bars, double t)
    {
        if (nightStep < 0) return;
        double at = nightStepAt; int shown = 0;
        for (int i = nightStep; i < NightScript.Length && shown < 3; i++)
        {
            var (skill, after) = NightScript[i]; bool copies = skill is NsCall or NsCallAgain;
            if (i > nightStep) at = Math.Max(at + after, t); else if (!copies) continue;
            double left = at + (copies ? CopiesShow : 0) - t; if (left > 25) break; if (left <= .3) continue;
            var (name, icon) = skill switch
            {
                NsRing => (T("Daño a todos y conos", "Hits everyone, then cones"), IconKind.Cone), NsTether => (T("Stacks: dos grupos", "Stacks: two groups"), IconKind.Orbs), NsCall or NsCallAgain => (T("Clones: salen 3 o 4", "Copies: 3 or 4 coming"), IconKind.Figure),
                NsBlow => (T("Golpe al tank", "Tank strike"), IconKind.Shield), NsStun => (T("Aturde a todos", "Stuns everyone"), IconKind.Hit), NsOrbs => (T("Orbes: a sus puntos", "Orbs: to your points"), IconKind.Orbs), NsCollapse => (T("Adds: salen 3", "Adds: 3 coming"), IconKind.Hit), _ => (null, IconKind.Hit)
            };
            if (name == null || bars.Any(b => b.Label.StartsWith(name))) continue;
            bars.Add(new(name, left, 25, Tone.Alert, IconKind: icon)); shown++;
        }
    }

    void OnNightSkill(long u, Entity e)
    {
        if (e.Id == NightSun) { raidCasts[e.Using] = Clock(); FollowNight(e.Using); if (e.Using == NsOrbs) orbsTaken.Clear(); }
        else if (Copies.ContainsKey(e.Id) && e.Using % 10 == 2) copyTurned[u] = Clock();
    }

    View LookNightSun(Entity p, bool hasMe)
    {
        if (p == null) return null;
        var boss = entities.Values.FirstOrDefault(e => e.Id == NightSun && e.HasPosition && e.State != Dead);
        if (boss == null) return null;
        double t = Clock(); bool alive = hasMe && p.State != Dead, risk = false;
        var bars = new List<TimerBar>(); var zones = new List<Zone>(); var lanes = new List<Lane>(); var ms = new List<Marker> { new(MarkerKind.Bad, boss.X, boss.Z, "", false, true) };
        double From(double x, double z) => hasMe ? Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) : double.MaxValue;
        double Held(Entity e, int buff) => e.Buffs.ContainsValue(buff) && e.Applied.TryGetValue(buff, out double at) ? t - at : -1;
        string NameOf(Entity e) => string.IsNullOrEmpty(e.Label) ? "?" : e.Label;
        // A slice in front of someone: is this player inside?
        bool Ahead(double x, double z, double facing, double half, double reach)
        {
            double off = Math.Abs(((Math.Atan2(p.X - x, p.Z - z) * 180 / Math.PI - facing) % 360 + 540) % 360 - 180);
            return alive && off <= half && From(x, z) <= reach;
        }
        void Slice(double x, double z, double facing, double half, double reach, bool inside) => zones.Add(new(x, z, reach, false, true, alive && !inside, facing + 180, 180 - half));
        void Coming(int skill, double after, string label, Tone tone, string advice, IconKind icon, bool pinned = true) { double left = after - SinceCast(skill); if (left > 0 && left <= after) bars.Add(new(label, left, after, tone, advice, pinned, icon)); }
        string guard = T("¡Cúrate o usa tu defensa!", "Heal or use a defensive!");

        // Ground first: what is under everything else.
        bool puddle = false, drop = false;
        foreach (var g in entities.Values.Where(e => NightGround.ContainsKey(e.Id) && e.HasPosition && e.State != Dead))
        {
            double r = NightGround[g.Id]; bool inside = alive && From(g.X, g.Z) < r; zones.Add(new(g.X, g.Z, r, false, inside)); // only the edge while you are out: green would look like the stacks
            if (inside) { risk = true; if (NightDrops.Contains(g.Id)) drop = true; else puddle = true; }
        }

        // Its copies. Using the class's counter right before their blow gets rid of them; if nobody does, they blow up on the whole raid.
        var parry = new List<TimerBar>(); var blasts = new List<TimerBar>();
        foreach (var (u, c) in entities.Where(x => Copies.ContainsKey(x.Value.Id) && x.Value.HasPosition && x.Value.State != Dead).OrderByDescending(x => x.Value.BornAt + Copies[x.Value.Id].Blow)) // the next one is drawn on top
        {
            var (blow, blast, usual) = Copies[c.Id]; double age = t - c.BornAt; if (age > 20) continue;
            bool near = From(c.X, c.Z) < 10; ms.Add(age < blow ? new(MarkerKind.Bad, c.X, c.Z, Math.Ceiling(blow - age).ToString("0"), true, true, Decoy: true) : new(MarkerKind.Bad, c.X, c.Z, T("Clon", "Copy"), false, true)); // while it can still be countered: a figure with the seconds
            if (age < blow) parry.Add(new(T("Clon: haz parry", "Copy: parry it"), blow - age, blow, near ? Tone.Own : Tone.Alert, blow - age < .7 ? T("¡PARRY YA!", "PARRY NOW!") : near ? T("Parry justo antes del golpe", "Parry right before its blow") : T("Que alguien cerca haga parry", "Someone close has to parry"), near && blow - age < 2.5, IconKind.Shield));
            else
            {
                double left = copyTurned.TryGetValue(u, out double turned) && turned >= c.BornAt ? turned + blast - t : c.BornAt + usual - t;
                if (left > 0) blasts.Add(new(T("Explota el clon", "Copy blows up"), left, usual - blow, Tone.Danger, c.Id == 103505 ? T("Aléjate del clon", "Get away from the copy") : guard, true, IconKind.Bomb));
                if (c.Id == 103505 && left < 2) { bool inside = alive && From(c.X, c.Z) < CopySpin; risk |= inside; zones.Add(new(c.X, c.Z, CopySpin, false, true, alive && !inside)); if (inside && left <= 0) bars.Add(new(T("El clon está girando", "The copy is spinning"), 0, 1, Tone.Danger, T("¡Sal del círculo!", "Out of the circle!"), true, IconKind.Bomb, 1)); }
            }
        }

        // With several at once: the two next blows and the next blast; the map shows them all.
        bars.AddRange(parry.OrderBy(b => b.Remaining).Take(2)); if (blasts.Count > 0) { var b = blasts.MinBy(b => b.Remaining); bars.Add(blasts.Count > 1 ? b with { Label = b.Label + " x" + blasts.Count } : b); }

        double cleave = FrontLands - SinceCast(NsCleave);
        if (cleave > 0 && boss.Facing is double f)
        {
            bool inside = Ahead(boss.X, boss.Z, f, 90, CleaveReach); risk |= inside; Slice(boss.X, boss.Z, f, 90, CleaveReach, inside);
            bars.Add(new(T("Corte de frente", "Frontal cleave"), cleave, FrontLands, inside ? Tone.Danger : Tone.Good, inside ? T("¡Ponte detrás!", "Get behind it!") : T("Aquí no te llega", "It does not reach you"), inside, IconKind.Slashes));
        }
        Coming(NsRing, 1, T("Daño a todos", "Hits everyone"), Tone.Danger, guard, IconKind.Hit);
        // Five cones, one after the other, each one aimed when it shows up.
        double coneLeft = double.MaxValue; bool inCone = false;
        foreach (var c in entities.Values.Where(e => e.Using == NsCone && e.HasPosition && e.Facing != null && t - e.BornAt < ConeLands))
        {
            bool inside = Ahead(c.X, c.Z, c.Facing.Value, ConeHalf, ConeReach); risk |= inside; Slice(c.X, c.Z, c.Facing.Value, ConeHalf, ConeReach, inside);
            double left = ConeLands - (t - c.BornAt); if (inside == inCone ? left < coneLeft : inside) coneLeft = left; inCone |= inside;
        }
        if (coneLeft < 10) bars.Add(new(T("Conos", "Cones"), coneLeft, ConeLands, inCone ? Tone.Danger : Tone.Good, inCone ? T("¡Sal del cono!", "Out of the cone!") : T("Aquí no te llega", "It does not reach you"), inCone, IconKind.Cone));

        double blowLeft = BlowLands - SinceCast(NsBlow);
        if (blowLeft > 0 && boss.Facing is double bf)
        {
            bool mine = alive && boss.Aim == me, inside = !mine && Ahead(boss.X, boss.Z, bf, 20, 8); risk |= inside;
            lanes.Add(new(boss.X, boss.Z, bf, 8, 1.6, mine ? Tone.Own : inside ? Tone.Danger : Tone.Good));
            bars.Add(new(mine ? T("Golpe al tank: va por ti", "Tank strike: on you") : T("Golpe al tank", "Tank strike"), blowLeft, BlowLands, mine ? Tone.Own : inside ? Tone.Danger : Tone.Alert, mine ? T("¡Tu defensa más fuerte!", "Your strongest defensive!") : T("No te pongas delante", "Do not stand in front"), mine || inside, IconKind.Shield));
        }
        if (Held(p, NsFragile) is >= 0 and < 45 and var weak) bars.Add(new(T("Frágil: cambien de tank", "Fragile: swap tanks"), 45 - weak, 45, Tone.Own, T("El siguiente golpe pega mucho más", "The next strike hits far harder"), false, IconKind.Shield));

        // The shared mark comes twice, for two different groups.
        bool pierced = p.Buffs.ContainsValue(NsPierced);
        foreach (var (u, e) in entities)
        {
            if (!IsPlayer(u) || e.State == Dead || !e.HasPosition || Held(e, NsCold) is not (>= 0 and < ColdLands and var cold)) continue;
            bool mine = e == p, close = From(e.X, e.Z) < ColdRadius, wrong = !mine && pierced;
            risk |= wrong && close; zones.Add(new(e.X, e.Z, ColdRadius, false, true, !wrong)); if (!mine) ms.Add(new(wrong ? MarkerKind.Bad : MarkerKind.Good, e.X, e.Z, NameOf(e), false));
            bars.Add(new(mine ? T("Stack en ti", "Stack on you") : T("Stack · ", "Stack · ") + NameOf(e), ColdLands - cold, ColdLands, wrong ? Tone.Danger : mine ? Tone.Own : Tone.Good,
                wrong ? T("Ya recibiste una: ¡no entres!", "You took one already: stay out!") : mine ? T("Quédate con tu grupo", "Stay with your group") : T("Entra si es tu grupo", "Go in if it is your group"), true, IconKind.Orbs));
        }
        if (SinceCast(NsTether) < 2.8) Coming(NsTether, 2.8, T("Vienen 2 stacks", "Two stacks coming"), Tone.Alert, T("Dos grupos, uno para cada una", "Two groups, one for each"), IconKind.Orbs);

        // Marks that leave an area where you stand, and a copy with it.
        if (alive)
        {
            double mark = Math.Max(Math.Max(Held(p, NsCloneMark), Held(p, AreaMark1)), Held(p, AreaMark2));
            if (mark is >= 0 and < 5.2) bars.Add(new(T("Marca: sale un clon aquí", "Mark: a copy comes out here"), 5.2 - mark, 5.2, Tone.Own, T("Sal de tu círculo", "Leave your circle"), true, IconKind.Figure));
            if (Held(p, ShortMark) is >= 0 and < 3 and var d) bars.Add(new(T("Te marcó el jefe", "Marked by the boss"), 3 - d, 3, Tone.Own, T("Aléjate del grupo", "Away from the group"), true, IconKind.Hit));
            if (Held(p, NsMeteor) is >= 0 and < 6.5 and var m) bars.Add(new(T("Meteoritos a tus pies", "Meteors at your feet"), 6.5 - m, 6.5, Tone.Own, T("No dejes de moverte, lejos del grupo", "Keep moving, away from the group"), true, IconKind.Hit));
        }
        Coming(NsStun, .8, T("Aturde a todos", "Stuns everyone"), Tone.Alert, guard, IconKind.Hit);

        // Five light points, always the same order: each needs someone standing on it until it is soaked. One left out makes the last hit five times bigger.
        var points = entities.Values.Where(e => e.Id == NsOrb && e.HasPosition && e.State != Dead && !orbsTaken.Contains(OrbNumber(e))).ToList();
        double orbs = SinceCast(NsOrbs), sky = SinceCast(NsSky);
        if (orbs < 34 && !(sky < orbs && sky > SkyLands))
        {
            var lit = points.Where(e => e.Applied.ContainsKey(NsOrbTurn)).OrderBy(e => e.Applied[NsOrbTurn]).ToList();
            foreach (var o in points.Except(lit)) ms.Add(new(MarkerKind.Neutral, o.X, o.Z, OrbNumber(o).ToString(), false, true));
            if (lit.Count == 0 && orbs < 2) bars.Add(new(T("Orbes: uno en cada punto", "Orbs: one on each point"), Math.Max(0, 2 - orbs), 2, Tone.Alert, T("Salen en orden, del 1 al 5", "They come in order, 1 to 5"), true, IconKind.Orbs));
            foreach (var o in lit)
            {
                double since = t - o.Applied[NsOrbTurn], left = (since < OrbStrikes ? OrbStrikes : OrbSoaked) - since; if (left <= 0) left = 0;
                var on = entities.FirstOrDefault(x => IsPlayer(x.Key) && x.Value.HasPosition && x.Value.State != Dead && (x.Value.X - o.X) * (x.Value.X - o.X) + (x.Value.Z - o.Z) * (x.Value.Z - o.Z) < OrbNear * OrbNear).Value;
                zones.Add(new(o.X, o.Z, OrbNear, false, true, on != null)); ms.Add(new(on != null ? MarkerKind.Good : MarkerKind.Bad, o.X, o.Z, OrbNumber(o).ToString(), false, true));
                bars.Add(new(T("Orbe ", "Orb ") + OrbNumber(o) + " · " + (on == null ? T("nadie", "nobody") : on == p ? T("tú", "you") : NameOf(on)), left, OrbStrikes, on == null ? Tone.Danger : on == p ? Tone.Own : Tone.Good, on == null ? T("¡Que entre uno!", "One player in!") : on == p ? T("Quédate hasta tomarlo", "Stay until you take it") : null, on == null || on == p, IconKind.Orbs, left == 0 ? 1 : null));
            }
        }
        int hit = Array.FindIndex(OrbHits, x => x > orbs);
        if (hit >= 0) bars.Add(new(T($"Daño a todos {hit + 1}/4", $"Hits everyone {hit + 1}/4"), OrbHits[hit] - orbs, hit == 0 ? OrbHits[0] : 3, Tone.Alert, guard, false, IconKind.Hit));
        if (sky < SkyLands) bars.Add(new("Sky Awakening", SkyLands - sky, SkyLands, Tone.Danger, points.Count > 0 ? T($"Orbes sin tomar: {points.Count}. ¡Defensa al final!", $"Orbs left: {points.Count}. Defensive at the end!") : T("¡Guarda tu defensa para el final!", "Keep a defensive for the end!"), true, IconKind.Hit));

        var adds = entities.Values.Where(e => e.Id is NightAdd or Boss3Add && e.HasPosition && e.State != Dead).ToList(); bool pulse = t - pulseHitAt < 2.5;
        foreach (var a in adds) ms.Add(new(MarkerKind.Bad, a.X, a.Z, "Add", true, true));
        if (adds.Count > 0 && (pulse || boss.Combat == true)) bars.Add(new(T("Adds: quedan ", "Adds: left ") + adds.Count, 0, 1, Tone.Alert, null, false, IconKind.Hit, adds.Count / 3.0));
        else if (pulse) bars.Add(new(T("¡PULSO a todos!", "PULSE on everyone!"), 0, 1, Tone.Alert, null, false, IconKind.Hit, 1));
        else Coming(NsCollapse, 3.2, T("Adds: salen 3", "Adds: 3 coming"), Tone.Danger, T("Repártanse para matarlos", "Split up to kill them"), IconKind.Hit);

        foreach (var c in Teammates(p)) if (Held(c, NsCold) is < 0 or >= ColdLands) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        NightComing(bars, t);
        bars = bars.OrderBy(b => b.Fill != null ? 6 : b.Remaining).ToList();
        if (puddle || drop) bars.Insert(0, new(drop ? T("¡Estás en una zona marcada!", "You are in a marked area!") : T("¡Estás en un charco!", "You are in a puddle!"), 0, 1, Tone.Danger, T("Sal del círculo rojo", "Leave the red circle"), true, IconKind.Hit, 1));
        return new(NightRoom, 0, 0, hasMe ? (p.X, p.Z) : null, ms, null, null, 38, Bars: bars, Zones: zones, AtRisk: risk, Lanes: lanes, Party: SinRows(p, t));
    }

    // The five always light up in this order, seen both times: west, south-west, south-east, north, east.
    static readonly (double X, double Z)[] OrbSpots = { (-11.4, 3.7), (-7.1, -9.7), (7.1, -9.7), (0, 12), (11.4, 3.7) };
    static int OrbNumber(Entity o) => 1 + Array.IndexOf(OrbSpots, OrbSpots.MinBy(s => (s.X - o.X) * (s.X - o.X) + (s.Z - o.Z) * (s.Z - o.Z)));

    public const string NightRoom = "Lampsis: Midnight Sun (Nightmare)";

    static string NightCause(int skill) => skill switch
    {
        1090912 or 1090911 => T("Stack", "Stack"), 1090512 or 1090612 or 1090712 or 1090812 => T("Explotó un clon", "A copy blew up"), 1090511 or 1090611 or 1090711 or 1090811 or 1091311 => T("Golpe del clon", "Copy's blow"), 1091312 => T("Clon girando", "Spinning copy"),
        NsCone => T("Conos", "Cones"), NsBlow => T("Golpe al tank", "Tank strike"), 10350013 or NsSky => "Sky Awakening", 10350004 or 10350006 or 10350008 or 10350009 => T("Zona marcada", "Marked area"), 10350020 => T("Meteoritos", "Meteors"), 10350037 => T("Bola que se mueve", "Moving orb"), 829616 => T("Orbe", "Orb"), NsCleave => T("Corte de frente", "Frontal cleave"), _ => null
    };
}
