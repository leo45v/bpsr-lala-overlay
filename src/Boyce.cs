using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Anti-Imagine Boyce. Times and sizes were measured in recorded fights: it casts the same at the same second every time.
/// It stands in the middle; its clones appear around it, 25 m away, and what they fire is known from where they stand and look.
/// </summary>
public partial class World
{
    const int BoyceId = 34000, CrossClone = 34001, MeteorSpot = 34005, BurstClone = 34007, CenterClone = 34030, ChaseClone = 34031, MarkClone = 34004;
    const int BoyceOpens = 3400002, BoyceStaff = 3400004, BoyceSpikes = 3400010, BoyceThrust = 3400003, BoyceAssault = 3400022, BoyceCross = 3400005, BoyceClones = 3400009, BoyceBurst = 3400021, BoyceRhapsody = 3400025;
    const int SpikeZone = 3400002, StormZone = 3400009, FrostZone = 3400005;
    const int IceEcho = 884858, ThrustMark = 884800, SpikeMark = 884807, CloneMark = 884804, AssaultRight = 884842;
    // Beams: 5 m to each side. Counting the beams each player stood in gave the hits they took, in 78 of the 80 cases looked at.
    const double BeamSide = 5.4, BeamLong = 52, CrossLands = 7.26, ChaseLands = 5.3, MarkedLands = 5.3, MeteorLands = 4, MeteorRadius = 6, ArenaReach = 23;
    // The burst does not reach whoever is next to the one that makes it: 4 m from the boss was safe and 7.8 m was not; 7.5 m from a clone was safe and 16.9 m was not.
    const double BurstLands = 3.2, BurstSafe = 5, BigBurstLands = 17.7, BigBurstSafe = 7.5, CenterLands = 11.36;
    const double ThrustLands = 3, ThrustRadius = 4, StaffLands = 2.2, AssaultLands = 3.8, AssaultReach = 60;
    static readonly double[] SpikeHits = { 1.7, 3.6 };
    static readonly (double At, int Skill)[] BoyceScript = { (4.7, BoyceStaff), (11, BoyceSpikes), (20.7, BoyceThrust), (25, BoyceAssault), (32.3, BoyceCross), (46.8, BoyceClones), (50, BoyceBurst), (57.1, BoyceRhapsody) };

    static int EchoOf(Entity e) => e.Buffs.Where(b => b.Value == IceEcho).Select(b => Math.Max(1, e.Stacks.GetValueOrDefault(b.Key, 1))).DefaultIfEmpty(0).Max();

    readonly List<(double Born, (double X, double Z) Spot)> crossSpots = new();

    static (double X, double Z)? Nearest((double X, double Z) from, Func<double, double, double, bool> bad, double cx, double cz)
    {
        for (double d = 0; d <= 26; d++)
            for (int g = 0; g < 32; g++)
            {
                double x = from.X + Math.Sin(g * Math.PI / 16) * d, z = from.Z + Math.Cos(g * Math.PI / 16) * d;
                if ((x - cx) * (x - cx) + (z - cz) * (z - cz) <= ArenaReach * ArenaReach && !bad(x, z, 1)) return (x, z);
            }
        return null;
    }

    View LookBoyce(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        var n = entities.Values.FirstOrDefault(e => e.Id == BoyceId && e.HasPosition && e.State != Dead);
        if (n == null || Math.Abs(p.X - n.X) > 60 || Math.Abs(p.Z - n.Z) > 60) return null;
        double t = Clock(), cx = n.Nx, cz = n.Nz; bool alive = p.State != Dead, tank = classId is 9 or 12;
        var bars = new List<TimerBar>(); var zones = new List<Zone>(); var lanes = new List<Lane>(); var ms = new List<Marker>();
        (double X, double Z)? goal = null; bool risk = false;
        static double D(double x, double z, double x2, double z2) => Math.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));
        static bool InBeam(Entity c, double facing, double x, double z, double side)
        {
            double a = facing * Math.PI / 180, dx = x - c.X, dz = z - c.Z;
            return dx * Math.Sin(a) + dz * Math.Cos(a) > 0 && Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a)) <= side;
        }
        // Everything that is on its way: when it lands, whether a point is inside (with that margin), and how it is drawn.
        var coming = new List<(double Left, Func<double, double, double, bool> Hits)>();
        List<Entity> Alive(int id, double lasts) => entities.Values.Where(e => e.Id == id && e.HasPosition && t - e.BornAt < lasts + .15).ToList();
        double Held(Entity e, int buff) => e.Buffs.ContainsValue(buff) && e.Applied.TryGetValue(buff, out double at) ? t - at : -1;
        void Coming(int skill, double after, string label, IconKind icon, Tone tone, string advice, bool pinned = false)
        {
            double left = after - SinceCast(skill);
            if (left > 0) bars.Add(new(label, left, after, tone, advice, pinned, icon));
        }
        string stay = T("Bien, quédate aquí", "Good, stay here"), heal = T("¡Cúrate o usa tu defensa!", "Heal or use a defensive!");
        string Side((double X, double Z) g) => Toward(g.X - p.X, g.Z - p.Z);
        int echo = alive ? EchoOf(p) : 0;

        // Beams in a grid: three waves, 2 s apart.
        var crosses = Alive(CrossClone, CrossLands);
        var waves = crosses.GroupBy(e => Math.Round(e.BornAt * 2)).OrderBy(g => g.Key).ToList();
        bool still = SinceCast(BoyceCross) < 6.2; int landed = still ? 0 : Math.Max(0, 3 - waves.Count); // the last ones take a while to appear
        for (int i = 0; i < Math.Min(2, waves.Count); i++) // a third one on top would only hide the way out
            foreach (var c in waves[i]) lanes.Add(new(c.X, c.Z, c.Facing ?? 0, BeamLong, BeamSide, i == 0 ? Tone.Danger : Tone.Alert, (landed + i + 1).ToString())); // looking at 0, the game does not say it
        if (waves.Count > 0)
        {
            var w = waves[0].ToList();
            coming.Add((w.Min(c => c.BornAt) + CrossLands - t, (x, z, m) => w.Any(c => InBeam(c, c.Facing ?? 0, x, z, BeamSide + m))));
            // One safe spot per wave, each the nearest to the one before. They stay put once chosen, so there is something to walk to.
            crossSpots.RemoveAll(q => t - q.Born > CrossLands + .15 || q.Born > t);
            for (int i = 0; i < waves.Count; i++)
            {
                var wave = waves[i].ToList(); double born = wave.Min(c => c.BornAt);
                if (crossSpots.Any(q => Math.Abs(q.Born - born) < .6)) continue;
                var from = i == 0 ? (p.X, p.Z) : crossSpots.Where(q => q.Born < born).Select(q => q.Spot).DefaultIfEmpty((p.X, p.Z)).Last();
                if (Nearest(from, (x, z, m) => wave.Any(c => InBeam(c, c.Facing ?? 0, x, z, BeamSide + m)), cx, cz) is { } spot) crossSpots.Add((born, spot));
            }
            for (int i = 0; i < crossSpots.Count; i++) ms.Add(new(MarkerKind.Safe, crossSpots[i].Spot.X, crossSpots[i].Spot.Z, (landed + i + 1).ToString(), false));
        }
        // Beams that follow a player until they fire. They are also what takes Ice Echo away: one stack each.
        var chasers = Alive(ChaseClone, ChaseLands).Concat(Alive(MarkClone, MarkedLands)).Where(c => c.Facing != null).ToList();
        foreach (var c in chasers) lanes.Add(new(c.X, c.Z, c.Facing.Value, BeamLong, BeamSide, echo > 0 ? Tone.Own : Tone.Danger));
        if (chasers.Count > 0)
        {
            double left = chasers.Min(c => c.BornAt) + ChaseLands - t; bool inside = chasers.Any(c => InBeam(c, c.Facing.Value, p.X, p.Z, BeamSide + .3));
            if (left > 0) bars.Add(new(T("Rayos que te siguen", "Beams that follow you"), left, ChaseLands, echo > 0 ? Tone.Own : inside ? Tone.Danger : Tone.Good,
                echo > 0 ? T("Cada rayo quita 1 Ice Echo", "Each beam takes 1 Ice Echo") : T("Sal de las franjas", "Leave the strips"), true, IconKind.Spear));
        }
        // Meteors: pairs that go around the boss, a second apart.
        var meteors = Alive(MeteorSpot, MeteorLands).OrderBy(e => e.BornAt).ToList();
        foreach (var c in meteors) { double left = c.BornAt + MeteorLands - t; zones.Add(new(c.X, c.Z, MeteorRadius, false, left < 2)); coming.Add((left, (x, z, m) => D(x, z, c.X, c.Z) < MeteorRadius + m)); }
        // Ground left by its attacks.
        foreach (var (id, r, lasts) in new[] { (SpikeZone, 3.0, 1.8), (StormZone, 6.0, 8.3), (FrostZone, 4.0, 17.5) })
            foreach (var c in entities.Where(e => e.Value.Id == id && !IsPlayer(e.Key) && e.Value.HasPosition && t - e.Value.BornAt < lasts).Select(e => e.Value))
            {
                zones.Add(new(c.X, c.Z, r, false, true)); coming.Add((.1, (x, z, m) => D(x, z, c.X, c.Z) < r + m));
                if (alive && D(p.X, p.Z, c.X, c.Z) < r && !bars.Any(b => b.Label.StartsWith("¡Estás en el hielo") || b.Label.StartsWith("You are in the ice"))) bars.Add(new(T("¡Estás en el hielo!", "You are in the ice!"), 0, 1, Tone.Danger, T("Sal del círculo rojo", "Leave the red circle"), true, IconKind.Hit, 1));
            }

        // The bursts: the safe place is next to whoever makes them.
        double burst = BurstLands - SinceCast(BoyceBurst);
        if (burst > 0)
        {
            bool near = D(p.X, p.Z, n.X, n.Z) <= BurstSafe;
            zones.Add(new(n.X, n.Z, BurstSafe, false, true, true)); if (alive && !near) { goal = (n.X, n.Z); risk = true; }
            bars.Add(new("Zero-Degree Burst", burst, BurstLands, near ? Tone.Good : Tone.Danger, near ? stay : T("¡Pégate al jefe!", "Get next to the boss!"), true, IconKind.Hit));
        }
        var makers = Alive(BurstClone, BigBurstLands);
        if (makers.Count > 0)
        {
            double left = makers.Min(c => c.BornAt) + BigBurstLands - t; var c0 = makers.MinBy(c => D(p.X, p.Z, c.X, c.Z)); double far = D(p.X, p.Z, c0.X, c0.Z); bool near = far <= BigBurstSafe;
            foreach (var c in makers) zones.Add(new(c.X, c.Z, BigBurstSafe, false, true, true));
            bool now = left < 7;
            if (alive && !near && now) { goal = (c0.X, c0.Z); risk = true; }
                        if (left > 0) bars.Add(new(T("Explosión grande", "Big burst"), left, BigBurstLands, near ? Tone.Good : Tone.Danger, near ? stay : now ? T("¡Ve al círculo verde!", "Go to a green circle!") : T("Luego, a un círculo verde", "Then, to a green circle"), now, IconKind.Bomb));
        }
        var middle = Alive(CenterClone, CenterLands);
        if (middle.Count > 0 && middle.Min(c => c.BornAt) + CenterLands - t is var mid && mid > 0)
        {
            // They come out together with the beams that follow a player, which fire 6 s earlier: until then only those are drawn.
            // Three strips that cross in the middle: the clones look sideways, so the way is from each clone to the center.
            var ways = middle.Select(c => (C: c, A: Math.Atan2(cx - c.X, cz - c.Z) * 180 / Math.PI)).ToList(); bool In(double x, double z, double m) => ways.Any(w => InBeam(w.C, w.A, x, z, BeamSide + m));
            bool inside = In(p.X, p.Z, .3);
            if (chasers.Count == 0) foreach (var w in ways) lanes.Add(new(w.C.X, w.C.Z, w.A, BeamLong, BeamSide, mid < 5 ? Tone.Danger : Tone.Alert));
            if (mid < 5) coming.Add((mid, In));
            bars.Add(new(T("Rayos al centro", "Beams on the center"), mid, CenterLands, inside ? Tone.Danger : Tone.Good, inside ? T("¡Sal de las 3 franjas!", "Leave the 3 strips!") : stay, mid < 5, IconKind.Cone));
        }

        // Marks. The thrust hits around its target, in front of the boss or behind it: up to 2 million to whoever was within 2.4 m, nothing from 3.9 m on.
        foreach (var (u, e) in entities)
        {
            if (!IsPlayer(u) || !e.HasPosition || e.State == Dead) continue;
            double held = Held(e, ThrustMark); if (held < 0 || held >= ThrustLands) continue;
            double left = ThrustLands - held, far = D(p.X, p.Z, e.X, e.Z); bool mine = e == p, inside = !mine && far < ThrustRadius;
            zones.Add(new(e.X, e.Z, ThrustRadius, mine, true));
            if (!mine) coming.Add((left, (x, z, m) => D(x, z, e.X, e.Z) < ThrustRadius + m));
            bars.Add(new(mine ? T("Frost Thrust en ti", "Frost Thrust on you") : string.IsNullOrEmpty(e.Label) ? "Frost Thrust" : "Frost Thrust · " + e.Label, left, ThrustLands, mine ? Tone.Own : inside ? Tone.Danger : Tone.Good, mine ? T("¡Usa tu defensa, solo!", "Use a defensive, alone!") : inside ? T("¡Aléjate del marcado!", "Away from the marked one!") : T("Lejos del marcado, bien", "Away from the marked one, good"), true, IconKind.Shield));
        }
        if (alive)
        {
            double spikes = Held(p, SpikeMark), clone = Held(p, CloneMark); int i = spikes < 0 ? -1 : Array.FindIndex(SpikeHits, h => h > spikes);
            if (i >= 0) bars.Add(new(T($"Ice Spike en ti {i + 1}/2", $"Ice Spike on you {i + 1}/2"), SpikeHits[i] - spikes, i == 0 ? SpikeHits[0] : SpikeHits[1] - SpikeHits[0], Tone.Own, T("¡Muévete! Cae donde estabas", "Move! It lands where you were"), true, IconKind.Spear));
            if (clone >= 0 && clone < MarkedLands) bars.Add(new(T("Un clon sale de ti", "A clone comes out of you"), MarkedLands - clone, MarkedLands, Tone.Own, T("Dispara un rayo: apártate", "It fires a beam: step aside"), true, IconKind.Figure));
            if (echo > 0) bars.Add(new($"Ice Echo x{echo}", 0, 1, Tone.Danger, T("Un rayo de clon quita 1", "A clone beam takes 1 off"), true, IconKind.Crystal, 1));
        }

        Coming(BoyceStaff, StaffLands, T("Daño a todos", "Hits everyone"), IconKind.Hit, Tone.Danger, heal);
        // Two opposite quarters of the arena, seen from the boss: with this mark, front right and back left; without it, front left and back right.
        double assault = AssaultLands - SinceCast(BoyceAssault);
        if (assault > 0)
        {
            double look = n.Facing ?? 0, a = look * Math.PI / 180, sign = n.Buffs.ContainsValue(AssaultRight) ? 1 : -1;
            bool Cut(double x, double z, double m) { double dx = x - n.X, dz = z - n.Z, ahead = dx * Math.Sin(a) + dz * Math.Cos(a), right = (dx * Math.Cos(a) - dz * Math.Sin(a)) * sign; return ahead * right > 0 || Math.Min(Math.Abs(ahead), Math.Abs(right)) < .6 + m; }
            for (int i = 0; i < 4; i++) zones.Add(new(n.X, n.Z, AssaultReach, false, true, i % 2 == 1, look + sign * 45 + i * 90 + 180, 135)); // red, green, red, green
            bool inside = Cut(p.X, p.Z, 0); coming.Add((assault, Cut));
            bars.Add(new("Frost Assault", assault, AssaultLands, inside ? Tone.Danger : Tone.Good, inside ? T("¡Ve a un lado verde!", "Go to a green side!") : stay, true, IconKind.Half));
        }

        // Stand where the next thing does not reach.
        if (coming.Count > 0 && alive && goal == null)
        {
            double first = coming.Min(c => c.Left); var next = coming.Where(c => c.Left < Math.Max(first, 0) + .6).ToList();
            bool Bad(double x, double z, double m) => next.Any(c => c.Hits(x, z, m));
            if (first < 5 && Bad(p.X, p.Z, .4))
            {
                risk = true; double best = double.MaxValue;
                // The nearest spot out of it; between two alike, the one that the wave after that does not reach either.
                for (double d = 1; d <= 26; d++)
                    for (int g = 0; g < 32; g++)
                    {
                        double x = p.X + Math.Sin(g * Math.PI / 16) * d, z = p.Z + Math.Cos(g * Math.PI / 16) * d;
                        if (D(x, z, cx, cz) > ArenaReach || Bad(x, z, .8)) continue;
                        double cost = d + (waves.Count > 1 && waves[1].Any(c => InBeam(c, c.Facing ?? 0, x, z, BeamSide)) ? 3 : 0);
                        if (cost < best) { best = cost; goal = (x, z); }
                    }
            }
        }
        if (waves.Count > 0)
        {
            double left = waves[0].Min(c => c.BornAt) + CrossLands - t; int number = landed + 1;
            bool inside = waves[0].Any(c => InBeam(c, c.Facing ?? 0, p.X, p.Z, BeamSide + .4));
            string label = T($"Rayos en cruz {number}/3", $"Beam grid {number}/3");
            if (inside && crossSpots.Count > 0) goal = crossSpots[0].Spot;
            if (left > 0) bars.Add(new(label, left, CrossLands, inside ? Tone.Danger : Tone.Good, inside ? T($"¡Ve al punto {number}!", $"Go to spot {number}!") : stay, left < 4.5, IconKind.Cone));
        }
        if (meteors.Count > 0 && meteors.FirstOrDefault(c => D(p.X, p.Z, c.X, c.Z) < MeteorRadius) is { } over)
            bars.Add(new("Meteor Storm", Math.Max(.05, over.BornAt + MeteorLands - t), MeteorLands, Tone.Danger, goal is { } g2 ? Side(g2) : T("Sal del círculo", "Leave the circle"), true, IconKind.Bomb));

        // What the script brings next; each known cast puts it back on time.
        if (fightStart != double.MinValue)
        {
            double drift = 0, seen = double.MinValue;
            foreach (var (at, skill) in BoyceScript)
                if (raidCasts.TryGetValue(skill, out double cast) && cast > seen && Math.Abs(cast - fightStart - at) < 6) { seen = cast; drift = cast - fightStart - at; }
            foreach (var (at, skill) in BoyceScript)
            {
                double left = fightStart + at + drift - t; if (left <= (skill is BoyceThrust or BoyceSpikes ? -.8 : .3) || left > 25 || skill == BoyceClones) continue;
                var (name, icon, what) = skill switch
                {
                    BoyceStaff => (T("Daño a todos", "Hits everyone"), IconKind.Hit, heal), BoyceSpikes => ("Ice Spike", IconKind.Spear, T("Marca a dos: muévanse", "Marks two: keep moving")),
                    BoyceThrust => ("Frost Thrust", IconKind.Shield, T("Lejos del marcado", "Away from the marked one")), BoyceAssault => ("Frost Assault", IconKind.Half, T("Medio mapa: ve al lado verde", "Half the map: go to a green side")),
                    BoyceCross => (T("Rayos en cruz", "Beam grid"), IconKind.Cone, T("Mira el mapa: tres tandas", "Watch the map: three waves")), BoyceBurst => ("Zero-Degree Burst", IconKind.Hit, T("Pégate al jefe", "Get next to the boss")),
                    _ => (T("Meteoros y explosión grande", "Meteors and big burst"), IconKind.Bomb, T("Prepárate", "Get ready"))
                };
                left += skill switch { BoyceStaff => StaffLands, BoyceSpikes => .7 + SpikeHits[0], BoyceThrust => .8 + ThrustLands, BoyceAssault => AssaultLands, BoyceBurst => BurstLands, _ => 0 }; // counts to the hit, not to the cast; the marks take .8 s more to show up
                if (!bars.Any(b => b.Label.StartsWith(name))) bars.Add(new(name, left, 29, Tone.Alert, what, IconKind: icon));
            }
        }

        ms.Insert(0, new(MarkerKind.Bad, n.X, n.Z, waves.Count > 0 ? "" : "Boyce", false, true));
        foreach (var c in makers) ms.Add(new(MarkerKind.Good, c.X, c.Z, "", false, true));
        foreach (var c in Teammates(p)) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        var party = Fallen();
        foreach (var e in Teammates(p).Prepend(p))
            if (e.State != Dead && EchoOf(e) is > 0 and var stacks) party.Add(new(e == p ? T("Tú", "You") : string.IsNullOrEmpty(e.Label) ? "?" : e.Label, "Ice Echo x" + stacks, IconKind.Crystal, stacks > 1 ? Tone.Danger : Tone.Alert, Mine: e == p));
        bars = bars.OrderBy(b => b.IconKind == IconKind.Crystal ? 3 : b.Remaining).ToList(); // the marks stay below what is about to land
        if (goal is { } safe && waves.Count == 0) ms.Add(new(MarkerKind.Safe, safe.X, safe.Z, "", false));
        double side = Math.Clamp(Math.Max(Math.Abs(p.X - cx), Math.Abs(p.Z - cz)) + 5, waves.Count > 0 ? 14 : 27, 42); // closer for the grid: its safe spots are a few meters apart
        return new("Boyce", cx, cz, (p.X, p.Z), ms, goal, null, side, Bars: bars, Zones: zones, Lanes: lanes, AtRisk: risk, Party: party, MeName: string.IsNullOrEmpty(p.Label) ? T("Tú", "You") : p.Label);
    }

    static string BoyceCause(int skill) => skill switch
    {
        3400068 => T("Explosión grande", "Big burst"), BoyceBurst => "Zero-Degree Burst", 3400051 => "Frost Thrust", 3400006 => T("Rayos en cruz", "Beam grid"), 3400014 => "Frostbeam", 3400057 => T("Rayos al centro", "Beams on the center"),
        3400054 => "Meteor Storm", 3400052 => "Ice Spike", BoyceAssault => "Frost Assault", 3400059 => "Ice Storm", 3400055 => T("Zona del suelo", "Ground area"), BoyceStaff => T("Daño a todos", "Hits everyone"), BoyceRhapsody => "Ice Rhapsody",
        3400002 or 3920 => T("Ataque del jefe", "Boss attack"), _ => null
    };
}
