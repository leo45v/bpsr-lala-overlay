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

    // Areas that come out where a player stands. In two recordings the puddle of the mark (829626) came out at the feet of a marked one every time,
    // and the others right on a player whenever that player was standing still. When nobody is on the spot, nothing is said: blaming the wrong one is worse.
    static readonly HashSet<int> DropsOn = new() { 10350004, 10350005, 10350006, 10350008, 10350009 };
    const int MarkPuddle = 10350019, TankPuddle = 10350029;
    readonly Dictionary<long, Meter.Left> leftBy = new();
    void WhoLeft(long u, Entity area)
    {
        if (!area.HasPosition || area.Id != MarkPuddle && area.Id != TankPuddle && area.Id != Circle && !DropsOn.Contains(area.Id)) return;
        string Named(long who) => names.GetValueOrDefault(who, "");
        if (area.Id == TankPuddle)
        {
            var boss = entities.Values.FirstOrDefault(e => e.Id is Boss3 or NightSun && e.HasPosition && e.State != Dead && Math.Abs(e.X - area.X) < 3 && Math.Abs(e.Z - area.Z) < 3);
            if (boss != null && Named(boss.Aim) is var tank && tank != "") leftBy[u] = new(tank, Meter.Whose.UnderBoss);
            return;
        }
        int mark = area.Id == MarkPuddle ? NsMeteor : area.Id == Circle ? CircleMark : 0; bool marked = mark != 0; /* the pizza of Polar Night is left by its mark too: 40 out of 40 */ var near = new List<(double D, string Name)>();
        foreach (var (w, e) in entities)
        {
            if (!IsPlayer(w) || !e.HasPosition || e.State == Dead || marked && !e.Buffs.ContainsValue(mark)) continue;
            double d = Math.Sqrt((e.X - area.X) * (e.X - area.X) + (e.Z - area.Z) * (e.Z - area.Z)); if (d < (marked ? 3 : .5)) near.Add((d, Named(w)));
        }
        near.Sort((a, b) => a.D.CompareTo(b.D)); if (marked && near.Count > 1 && (near[1].D - near[0].D > 1 || near[0].D < .1 && near[1].D > .3)) near.RemoveRange(1, near.Count - 1);
        if (near.Count is 1 or 2 && near.All(n => n.Name != "")) leftBy[u] = new(string.Join(T(" o ", " or "), near.Select(n => n.Name)), Meter.Whose.Area);
    }

    // The stack lands on whoever carries the mark: in 18 out of 18 they were within 1.5 m of it, and the mark goes away at that same moment. The tank strike goes to whom the boss is on.
    readonly Dictionary<long, double> coldEnded = new();
    Meter.Left WhoseBlow(long source, int skill)
    {
        if (leftBy.TryGetValue(source, out var area)) return area;
        if (!entities.TryGetValue(source, out var from)) return default;
        if (skill == NsBlow) return names.GetValueOrDefault(from.Aim, "") is var tank && tank != "" ? new(tank, Meter.Whose.Aimed) : default;
        if (skill is not (1090911 or 1090912) || !from.HasPosition) return default;
        string who = ""; double best = 2.5, now = Clock();
        foreach (var (u, e) in entities)
        {
            if (!IsPlayer(u) || !e.HasPosition || !e.Buffs.ContainsValue(NsCold) && now - coldEnded.GetValueOrDefault(u, double.MinValue) > .5) continue;
            double d = Math.Sqrt((e.X - from.X) * (e.X - from.X) + (e.Z - from.Z) * (e.Z - from.Z)); if (d < best) { best = d; who = names.GetValueOrDefault(u, ""); }
        }
        return who == "" ? default : new(who, Meter.Whose.Stack);
    }

    // The buff that says somebody took an orb: the one they stand on.
    // The light first strikes whoever stands there and throws them up; the orb is theirs 1.7 to 1.9 s later. Both times it struck and the orb was not
    // taken, the player had not been thrown. The boss counts them itself: a stack for each orb and, with the fifth, another buff the game calls "done right".
    const int NsTaken = 829613, NsStruck = 829616, NsOrbsDone = 829646; const double OrbTaking = 2.6, SecondChance = 3.8, OrbResult = 14;
    readonly HashSet<int> orbsTaken = new(); readonly Dictionary<int, string> orbTakers = new(); readonly Dictionary<int, (string Who, double T)> orbStruck = new();
    static bool OnOrb(Entity e) => e.HasPosition && OrbSpots.Any(s => Math.Abs(s.X - e.X) < 6 && Math.Abs(s.Z - e.Z) < 6);
    string OrbName(Entity e) => e.Uuid == me ? T("Tú", "You") : string.IsNullOrEmpty(e.Label) ? "?" : e.Label;
    void TookOrb(Entity e) { if (OnOrb(e)) { orbsTaken.Add(OrbNumber(e)); orbTakers[OrbNumber(e)] = OrbName(e); } }
    void StruckOnOrb(Entity e) { if (OnOrb(e)) orbStruck[OrbNumber(e)] = (OrbName(e), Clock()); }

    // The five orbs one by one, and how it ended. It stays a while after the last hit, which is when there is time to look.
    List<PartyRow> OrbRows(Entity boss, double t, List<TimerBar> bars)
    {
        var rows = new List<PartyRow>(); double orbs = SinceCast(NsOrbs), sky = SinceCast(NsSky); bool closing = sky < orbs;
        if (orbs > 60 || closing && sky > SkyLands + OrbResult) return rows;
        bool done = boss.Buffs.ContainsValue(NsOrbsDone) || orbsTaken.Count == 5, over = closing && sky > SkyLands; var missing = new List<int>();
        for (int n = 1; n <= 5; n++)
        {
            if (orbsTaken.Contains(n)) { rows.Add(new(n + " · " + orbTakers.GetValueOrDefault(n, "?"), T("Tomado", "Taken"), IconKind.Orbs, Tone.Good, Mine: orbTakers.GetValueOrDefault(n) == T("Tú", "You"))); continue; }
            var o = entities.Values.FirstOrDefault(e => e.Id == NsOrb && e.HasPosition && OrbNumber(e) == n);
            double lit = o != null && o.Applied.TryGetValue(NsOrbTurn, out double at) && at > t - orbs ? t - at : -1;
            var on = o == null ? null : entities.Where(x => IsPlayer(x.Key) && x.Value.HasPosition && x.Value.State != Dead).Select(x => x.Value).Where(x => (x.X - o.X) * (x.X - o.X) + (x.Z - o.Z) * (x.Z - o.Z) < OrbNear * OrbNear).MinBy(x => (x.X - o.X) * (x.X - o.X) + (x.Z - o.Z) * (x.Z - o.Z));
            bool struck = orbStruck.TryGetValue(n, out var hit), taking = struck && t - hit.T < OrbTaking, failed = !taking && (struck || lit > OrbStrikes + .8);
            string here = on == null ? T("nadie", "nobody") : OrbName(on);
            if (over) { rows.Add(new(n + " · " + (struck ? hit.Who : T("nadie", "nobody")), struck ? T("No lo tomó", "Did not take it") : T("Faltó", "Missed"), IconKind.Orbs, Tone.Danger)); missing.Add(n); }
            else if (failed) { rows.Add(new(n + " · " + here, on == null ? T("Falta: ¡que entre uno!", "Missing: one in!") : T("Falló: ¡quédate!", "Failed: stay!"), IconKind.Orbs, Tone.Danger, Mine: on != null && on.Uuid == me)); missing.Add(n); }
            else if (taking) rows.Add(new(n + " · " + hit.Who, T("Tomándolo", "Taking it"), IconKind.Orbs, Tone.Alert));
            else if (lit >= 0) rows.Add(new(n + " · " + here, on == null ? T("¡Que entre uno!", "One player in!") : T("Le cae la luz", "Light coming"), IconKind.Orbs, on == null ? Tone.Danger : Tone.Alert, Math.Max(0, OrbStrikes - lit), Math.Clamp(1 - lit / OrbStrikes, 0, 1), on != null && on.Uuid == me));
            else rows.Add(new(n + " · " + here, T("Espera su turno", "Waiting"), IconKind.Orbs, Tone.Alert, Fill: 0, Mine: on != null && on.Uuid == me));
        }
        string title = done ? T("Orbes · 5 de 5 · ¡bien hecho!", "Orbs · 5 of 5 · well done!") : over ? T($"Orbes · {orbsTaken.Count} de 5 · no salió", $"Orbs · {orbsTaken.Count} of 5 · failed") : T($"Orbes · {orbsTaken.Count} de 5", $"Orbs · {orbsTaken.Count} of 5");
        for (int i = 0; i < rows.Count; i++) rows[i] = rows[i] with { Orbs = title };
        // The result, large and where one is looking.
        if (done && closing) bars.Add(new(T("Orbes: 5 de 5", "Orbs: 5 of 5"), 0, 1, Tone.Good, T("¡Bien hecho!", "Well done!"), true, IconKind.Orbs, 1));
        else if (missing.Count > 0 && closing && sky > SecondChance) bars.Add(new((missing.Count == 1 ? over ? T("Faltó el orbe ", "Missed orb ") : T("Falta el orbe ", "Missing orb ") : over ? T("Faltaron los orbes ", "Missed orbs ") : T("Faltan los orbes ", "Missing orbs ")) + string.Join(", ", missing), 0, 1, Tone.Danger, over ? T($"Tomaron {orbsTaken.Count} de 5", $"{orbsTaken.Count} of 5 taken") : T("Aún se puede: ¡que entre uno!", "Still possible: one player in!"), true, IconKind.Orbs, 1));
        return rows;
    }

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
        if (e.Id == NightSun) { raidCasts[e.Using] = Clock(); FollowNight(e.Using); if (e.Using == NsOrbs) { orbsTaken.Clear(); orbTakers.Clear(); orbStruck.Clear(); } }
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
        bool pierced = p.Buffs.ContainsValue(NsPierced); var sharing = new List<PartyRow>();
        foreach (var (u, e) in entities)
        {
            if (!IsPlayer(u) || e.State == Dead || !e.HasPosition || Held(e, NsCold) is not (>= 0 and < ColdLands and var cold)) continue;
            bool mine = e == p, close = From(e.X, e.Z) < ColdRadius, wrong = !mine && pierced;
            // Who stands in it, for whoever is calling the raid: with the mark of the first one still on, they die.
            foreach (var (w, o) in entities)
            {
                if (!IsPlayer(w) || o.State == Dead || !o.HasPosition || o != e && (o.X - e.X) * (o.X - e.X) + (o.Z - e.Z) * (o.Z - e.Z) >= ColdRadius * ColdRadius) continue;
                bool dies = o.Buffs.ContainsValue(NsPierced);
                sharing.Add(new(o == p ? T("Tú", "You") : NameOf(o), !dies ? "" : o == p ? o == e ? T("¡MUERES! Defensa", "YOU DIE! Defensive") : T("¡MUERES! Sal", "YOU DIE! Get out") : o == e ? T("¡MUERE! Lo lleva", "DIES! Has it") : T("¡MUERE! Que salga", "DIES! Get out"), IconKind.Orbs, dies ? Tone.Danger : Tone.Good, ColdLands - cold, 1, o == p, Stack: mine ? T("ti", "you") : NameOf(e)));
            }
            risk |= wrong && close; zones.Add(new(e.X, e.Z, ColdRadius, false, true, !wrong)); if (!mine) ms.Add(new(wrong ? MarkerKind.Bad : MarkerKind.Good, e.X, e.Z, NameOf(e), false));
            // With the mark of the first one still on (12 s), the second killed 7 out of 7.
            if (alive && wrong && close) bars.Insert(0, new(T("Stack de ", "Stack on ") + NameOf(e) + T(" · te mata", " · it kills you"), ColdLands - cold, ColdLands, Tone.Danger, T("¡SAL! Ya recibiste uno", "GET OUT! You took one already"), true, IconKind.Orbs));
            else bars.Add(new(mine ? T("Stack en ti", "Stack on you") : "Stack · " + NameOf(e), ColdLands - cold, ColdLands, wrong || mine && pierced ? Tone.Danger : mine ? Tone.Own : Tone.Good,
                wrong ? T("Ya recibiste uno: no entres", "You took one already: stay out") : mine && pierced ? T("Ya recibiste uno: ¡tu mejor defensa!", "You took one already: your best defensive!") : mine ? T("Quédate con tu grupo", "Stay with your group") : T("Entra si es tu grupo", "Go in if it is your group"), true, IconKind.Orbs));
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
                bool late = sky < orbs && sky > SecondChance; // from here on they all go together in one bar
                double since = t - o.Applied[NsOrbTurn], left = (since < OrbStrikes ? OrbStrikes : OrbSoaked) - since; if (left <= 0) left = 0;
                var on = entities.FirstOrDefault(x => IsPlayer(x.Key) && x.Value.HasPosition && x.Value.State != Dead && (x.Value.X - o.X) * (x.Value.X - o.X) + (x.Value.Z - o.Z) * (x.Value.Z - o.Z) < OrbNear * OrbNear).Value;
                zones.Add(new(o.X, o.Z, OrbNear, false, true, on != null)); ms.Add(new(on != null ? MarkerKind.Good : MarkerKind.Bad, o.X, o.Z, OrbNumber(o).ToString(), false, true));
                if (!late) bars.Add(new(T("Orbe ", "Orb ") + OrbNumber(o) + " · " + (on == null ? T("nadie", "nobody") : on == p ? T("tú", "you") : NameOf(on)), left, OrbStrikes, on == null ? Tone.Danger : on == p ? Tone.Own : Tone.Good, on == null ? T("¡Que entre uno!", "One player in!") : on == p ? T("Quédate hasta tomarlo", "Stay until you take it") : null, on == null || on == p, IconKind.Orbs, left == 0 ? 1 : null));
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
        var orbRows = OrbRows(boss, t, bars);
        NightComing(bars, t);
        bars = bars.OrderBy(b => b.Fill != null ? 6 : b.Remaining).ToList();
        if (puddle || drop) bars.Insert(0, new(drop ? T("¡Estás en una zona marcada!", "You are in a marked area!") : T("¡Estás en un charco!", "You are in a puddle!"), 0, 1, Tone.Danger, T("Sal del círculo rojo", "Leave the red circle"), true, IconKind.Hit, 1));
        return new(NightRoom, 0, 0, hasMe ? (p.X, p.Z) : null, ms, null, null, 38, Bars: bars, Zones: zones, AtRisk: risk, Lanes: lanes, Party: sharing.OrderBy(r => r.Left).ThenByDescending(r => r.Tone == Tone.Danger).ThenByDescending(r => r.Mine).ThenBy(r => r.Name).Concat(orbRows).Concat(SinRows(p, t)).ToList());
    }

    // The five always light up in this order, seen both times: west, south-west, south-east, north, east.
    static readonly (double X, double Z)[] OrbSpots = { (-11.4, 3.7), (-7.1, -9.7), (7.1, -9.7), (0, 12), (11.4, 3.7) };
    static int OrbNumber(Entity o) => 1 + Array.IndexOf(OrbSpots, OrbSpots.MinBy(s => (s.X - o.X) * (s.X - o.X) + (s.Z - o.Z) * (s.Z - o.Z)));

    public const string NightRoom = "Lampsis: Midnight Sun (Nightmare)";

    /// <summary>The attacks of Midnight Sun, which the game's tables leave without a name. The copies share numbers with Hard's tank strikes, so those need to know whose the hit was.</summary>
    internal static string MidnightName(int skill, int by) => (by is NightSun or 103501 or 103502 or 103503 or 103504 or 103505 or 103512 || skill is >= 10350000 and < 10360000 ? NightCause(skill) : null) ?? skill switch
    {
        10350029 => T("Charco grande", "Large puddle"), MarkPuddle => T("Charco de la marca", "Puddle of the mark"), 10350005 => T("Zona marcada", "Marked area"), 10350034 => T("Lluvia de zonas", "Rain of areas"), 10350021 => T("Zona del centro", "Center area"),
        10350027 => T("Golpe al marcado", "Hit on the marked player"), NsOrbs => T("Orbes: daño a todos", "Orbs: hits everyone"), NsRing => T("Daño a todos", "Hits everyone"), 10350001 or 10350028 => T("Ataque del jefe", "Boss attack"),
        NsTether => T("Stacks: dos grupos", "Stacks: two groups"), NsCall or NsCallAgain => T("Llama a los clones", "Calls its copies"), NsStun => T("Aturde a todos", "Stuns everyone"), _ => null
    };

    static string NightCause(int skill) => skill switch
    {
        1090912 or 1090911 => T("Stack", "Stack"), 1090512 or 1090612 or 1090712 or 1090812 => T("Explotó un clon", "A copy blew up"), 1090511 or 1090611 or 1090711 or 1090811 or 1091311 => T("Golpe del clon", "Copy's blow"), 1091312 => T("Clon girando", "Spinning copy"),
        NsCone => T("Conos", "Cones"), NsBlow => T("Golpe al tank", "Tank strike"), 10350013 or NsSky => "Sky Awakening", 10350004 or 10350006 or 10350008 or 10350009 => T("Zona marcada", "Marked area"), 10350020 => T("Meteoritos", "Meteors"), 10350037 => T("Bola que se mueve", "Moving orb"), 829616 => T("Orbe", "Orb"), NsCleave => T("Corte de frente", "Frontal cleave"), _ => null
    };
}
