using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Lampsis in Nightmare. Its opening was the same, to the second, in the recorded attempts.</summary>
public partial class World
{
    static bool IsLampsis(int id) => id is 103410 or 103420 or 103400; // 103400: the Hard one, without the Nightmare timeline
    const int Burst = 3395170, SpearCast = 3395166, TankStrike = 3395174, TankFollowUp = 3395175, Cleave = 3395176, Explosions = 3395177, CirclesCast = 3395179, Minions = 3395178, Wheel = 3395164;
    const int SpearMark = 829517, CircleMark = 829537, LockOn = 829548, Accumulation = 829528, SwordStrike = 829530, BladeVulnerable = 829531, Circle = 2002414, Chaser = 103423, ExplosionOrb = 3395177, Lightbound = 103421;
    // The marked player drops it after 4 s and it goes off 1.45 s later. It has the shape of Pac-Man:
    // it hit up to 16 m counting the margin, and nobody standing in its mouth, which opens behind where it faces.
    const double CircleRadius = 15.5, HalfMouth = 35, CircleDrops = 4, CircleBlast = 5.45, CircleFuse = 1.45, VulnerableTime = 40;
    static readonly double[] ExplosionWaves = { 4.45, 7.65, 10.8, 14.05 }, FollowUpHits = { 2.1, 2.6, 3.1, 3.6 };
    // Seconds after the first cast of the fight, up to where the attempts got.
    static readonly (double At, int Skill)[] Opening = { (9, SpearCast), (15.3, TankStrike), (44.3, CirclesCast), (59, Explosions), (78.4, TankStrike), (98.3, Minions),
        (133.8, SpearCast), (140.8, TankStrike), (153.9, Wheel), (183.9, CirclesCast), (193.9, TankStrike), (207.2, SpearCast), (228, Minions), (249.5, TankStrike) };
    // Eight Lightbound appear 24 m away and close in. In the last attempts their chains caught players 2.5 m or more from the center.
    // In Hard they are another figure: three waves of eight, 11 s apart, from 20 m and slower.
    const double RingStart = 24, RingSpeed = 1.47, Huddle = 2.2, HardRingStart = 20, HardRingSpeed = .95; const int HardLightbound = 33962;

    /// <summary>If the app was opened after the boss appeared, its own attacks give it away. It stands in the center unless it says otherwise.</summary>
    static bool Unmask(long u, Entity e)
    {
        if (e.Id != 0 || IsPlayer(u) || e.Using is not (3395173 or Burst or SpearCast or TankStrike or TankFollowUp or Cleave or Explosions or CirclesCast or Minions or Wheel)) return false;
        e.Id = 103410; e.HasPosition = true;
        return true;
    }

    // Light Accumulation: at 15 stacks, 15 s after the last one, or on a jump, it strikes its carrier. Four stacks were enough to kill.
    const double SwordsLast = 15, BeamReach = 7, BeamHalfWidth = 1.2;
    (int Stacks, double Left) SwordsOf(Entity e)
    {
        int n = e.Buffs.Where(b => b.Value == Accumulation).Select(b => Math.Max(1, e.Stacks.GetValueOrDefault(b.Key, 1))).DefaultIfEmpty(0).Max();
        double left = n == 0 ? 0 : e.Applied.GetValueOrDefault(Accumulation, double.MinValue) + SwordsLast - Clock();
        return left <= 0 ? (0, 0) : (n, left);
    }

    // Tank strike: a strip in front of the boss. When nobody took it, its swords fell on the raid, about a million each.
    // Twice it happened with two tanks in front, for a reason not known yet, so everyone is told to have a defensive ready.
    const double StrikeLands = 2.85, StrikeEnds = 4.4, StrikeReach = 8, StrikeHalfWidth = 1.7;
    static bool InStrike(Entity boss, Entity e)
    {
        if (boss.Facing is not { } f) return false;
        double a = f * Math.PI / 180, dx = e.X - boss.X, dz = e.Z - boss.Z, ahead = dx * Math.Sin(a) + dz * Math.Cos(a), side = Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a));
        return ahead > 0 && ahead < StrikeReach && side <= StrikeHalfWidth;
    }

    // A circle left where it still covers the group is what kills: with two of them in the middle it hit 6 to 11 people, with all of them far away 0 to 3.
    static bool NearGroup(Dictionary<long, Entity> entities, Entity c) =>
        entities.Count(e => IsPlayer(e.Key) && e.Value != c && e.Value.HasPosition && e.Value.State != Dead && !e.Value.Buffs.ContainsValue(CircleMark) && Math.Sqrt((e.Value.X - c.X) * (e.Value.X - c.X) + (e.Value.Z - c.Z) * (e.Value.Z - c.Z)) < CircleRadius) >= 3;

    const double CircleSpot = 22;
    /// <summary>Where to run, as seen on the map: north is up.</summary>
    static string Toward(double dx, double dz)
    {
        int s = (int)Math.Round(((Math.Atan2(dx, dz) * 180 / Math.PI) + 360) % 360 / 45) % 8;
        string[] es = { "↑ arriba", "↗ arriba a la derecha", "→ derecha", "↘ abajo a la derecha", "↓ abajo", "↙ abajo a la izquierda", "← izquierda", "↖ arriba a la izquierda" };
        string[] en = { "↑ up", "↗ up and right", "→ right", "↘ down and right", "↓ down", "↙ down and left", "← left", "↖ up and left" };
        return T("¡Corre ", "Run ") + T(es[s], en[s]) + T(" del mapa!", " on the map!");
    }
    int circleSide = -1; double circleGiven = double.MinValue;

    // Consecutive Explosion: four orbs 3.5 m around the middle. They go off one by one, 3.2 s apart: first the one in front of the boss,
    // then clockwise. Whoever stands in the circle takes the blast for the raid and keeps a debuff for 5 s.
    const int OrbSick = 829535; const double OrbSoak = 1.75, OrbSickTime = 5, OrbGap = 3.2; static readonly double[] OrbPops = { 3.1, 6.3, 9.5, 12.7 };
    (double Born, double Facing, double X, double Z) orbFront;
    List<(Entity Orb, double At, int Index)> LampsisOrbs(Entity boss, double t)
    {
        var all = entities.Values.Where(e => e.Id == ExplosionOrb && e.HasPosition && t - e.BornAt < 14).ToList();
        if (all.Count == 0) return new();
        double born = all.Min(e => e.BornAt);
        // The order is fixed when they appear: the boss keeps turning afterwards.
        if (orbFront.Born != born) orbFront = (born, boss.Facing ?? 180, boss.X, boss.Z);
        double Angle(Entity e) => ((Math.Atan2(e.X - orbFront.X, e.Z - orbFront.Z) * 180 / Math.PI - orbFront.Facing) % 360 + 360 + 45) % 360; // 45: the one in front comes first
        return all.OrderBy(Angle).Select((e, i) => (e, born + OrbPops[Math.Min(i, 3)], i)).Where(x => x.Item2 > t - .2).ToList();
    }

    static bool AboutToStrike((int Stacks, double Left) c) => c.Stacks >= 12 || c.Stacks >= 3 && c.Left <= 4;

    View LookLampsis(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        var n = entities.Values.FirstOrDefault(e => IsLampsis(e.Id) && e.HasPosition && e.State != Dead);
        if (n == null || Math.Abs(p.X - n.X) > 60 || Math.Abs(p.Z - n.Z) > 60) return null;
        double t = Clock(); bool alive = p.State != Dead, tank = classId is 9 or 12;
        var bars = new List<TimerBar>(); var zones = new List<Zone>(); var ms = new List<Marker>();
        (double X, double Z)? goal = null; bool risk = false;
        double From(double x, double z) => Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z));
        void Leave(double x, double z, double r)
        {
            double dx = p.X - x, dz = p.Z - z, d = Math.Sqrt(dx * dx + dz * dz);
            if (d < .3) { dx = p.X - n.X; dz = p.Z - n.Z; d = Math.Sqrt(dx * dx + dz * dz); if (d < .3) { dx = 0; dz = 1; d = 1; } }
            risk = true; goal ??= (x + dx / d * (r + 3), z + dz / d * (r + 3));
        }
        void Coming(int skill, double after, string label, IconKind icon, Tone tone = Tone.Danger, string advice = null)
        {
            double left = after - SinceCast(skill);
            if (left > 0) bars.Add(new(label, left, after, tone, advice, IconKind: icon));
        }
        void Series(int skill, double[] hits, string label, IconKind icon, string advice)
        {
            double s = SinceCast(skill); int i = Array.FindIndex(hits, h => h > s);
            if (i >= 0) bars.Add(new($"{label} {i + 1}/{hits.Length}", hits[i] - s, i == 0 ? hits[0] : hits[i] - hits[i - 1], Tone.Danger, advice, IconKind: icon));
        }
        string front = tank ? T("¡Usa tu defensa!", "Use a defensive!") : T("No te pongas delante del jefe", "Do not stand in front of the boss"), heal = T("¡Cúrate o usa tu defensa!", "Heal or use a defensive!");
        const string spear = "Giant Light Spear", scissors = "Giant Light Scissors", explosion = "Consecutive Explosion";
        string strike = T("Golpe al tank", "Tank strike");

        // What this player carries.
        double Held(int buff) => p.Buffs.ContainsValue(buff) && p.Applied.TryGetValue(buff, out double at) ? t - at : -1;
        if (alive)
        {
            double mark = Held(CircleMark), aimed = Held(SpearMark), weak = Held(BladeVulnerable);
            if (mark >= 0 && mark < CircleDrops) { bars.Add(new(T("Pizza en ti", "Pizza on you"), CircleDrops - mark, CircleDrops, NearGroup(entities, p) ? Tone.Danger : Tone.Good, NearGroup(entities, p) ? T("¡Aléjate del grupo!", "Get away from the group!") : T("Bien, déjala aquí", "Good, leave it here"), true, IconKind.Cone)); }
            if (aimed >= 0 && aimed < 3) bars.Add(new(spear, 3 - aimed, 3, Tone.Own, T("Te apunta a ti", "Aimed at you"), true, IconKind.Spear));
            if (Held(LockOn) >= 0) bars.Add(new(T("Te persigue una figura de luz", "A light figure is chasing you"), 0, 1, Tone.Own, null, true, IconKind.Figure, 1));
            var (light, left) = SwordsOf(p);
            if (light > 0)
            {
                bool soon = AboutToStrike((light, left));
                string todo = soon ? T("¡Usa tu defensa y no saltes!", "Use a defensive, do not jump!") : tank ? T("¡No saltes!", "Do not jump!") : T("No saltes ni pases delante del jefe", "No jumping, stay out of its front");
                bars.Add(new(soon ? T($"¡VAS A EXPLOTAR! {light}/15", $"YOU ARE ABOUT TO BLOW! {light}/15") : $"Light Accumulation {light}/15", left, SwordsLast, soon ? Tone.Danger : Tone.Own, todo, true, IconKind.Slashes));
            }
            if (tank && weak >= 0 && weak < VulnerableTime) bars.Add(new(T("Vulnerable: cambien de tank", "Vulnerable: swap tanks"), VulnerableTime - weak, VulnerableTime, Tone.Alert, IconKind: IconKind.Shield));
        }

        Coming(Burst, 2.4, T("Daño a todos", "Hits everyone"), IconKind.Hit, Tone.Danger, heal);
        Coming(SpearCast, 4.4, spear, IconKind.Spear, Tone.Alert);
        double striking = SinceCast(TankStrike);
        if (striking < StrikeEnds)
        {
            var takers = entities.Where(e => IsPlayer(e.Key) && e.Value.HasPosition && e.Value.State != Dead && InStrike(n, e.Value)).Select(e => e.Value).ToList();
            bool here = takers.Contains(p); double left = Math.Max(0, StrikeLands - striking);
            string names = string.Join(", ", takers.Take(3).Select(e => e == p ? T("tú", "you") : string.IsNullOrEmpty(e.Label) ? "?" : e.Label));
            int struck = entities.Count(e => IsPlayer(e.Key) && !takers.Contains(e.Value) && e.Value.ClassId is not (9 or 12) && e.Value.Applied.TryGetValue(SwordStrike, out double at) && at > t - striking + 2.5);
            if (struck >= 2) bars.Add(new(T("¡ESPADAS EN LA RAID!", "SWORDS ON THE RAID!"), Math.Max(.1, StrikeEnds - striking), StrikeEnds - StrikeLands, Tone.Danger, T("¡Defensa y curación YA!", "Defensives and healing NOW!"), true, IconKind.Slashes));
            else if (striking > StrikeLands + .9) { }
            else if (takers.Count == 0) bars.Add(new(T("¡NADIE AL FRENTE! Cae en la raid", "NOBODY IN FRONT! It hits the raid"), left, StrikeLands, Tone.Danger, tank ? T("¡Ponte al frente del jefe!", "Get in front of the boss!") : T("¡Un tank al frente! Usa tu defensa", "A tank in front! Use a defensive"), true, IconKind.Shield));
            else if (alive && here && !tank) bars.Add(new(strike, left, StrikeLands, Tone.Danger, T("¡Sal del frente del jefe!", "Get out of the boss's front!"), true, IconKind.Shield));
            else bars.Add(new(strike, left, StrikeLands, here ? Tone.Danger : Tone.Alert, here ? T("¡Usa tu defensa!", "Use a defensive!") : T("Defensa lista. Al frente: ", "Defensive ready. In front: ") + names, true, IconKind.Shield));
        }
        Series(TankFollowUp, FollowUpHits, T("Ráfaga del tank", "Tank follow-up"), IconKind.Slashes, heal);
        Coming(Cleave, 1.2, "Cleave", IconKind.Katana, Tone.Danger, front);
        var orbs = LampsisOrbs(n, t);
        if (orbs.Count == 0) Series(Explosions, ExplosionWaves, explosion, IconKind.Bomb, heal);
        if (orbs.Count > 0)
        {
            // One person in the circle of the next orb: nobody, and it hits the whole raid; several, and each of them takes it in full.
            var (o, at, i) = orbs[0]; double left = at - t;
            var inside = entities.Where(e => IsPlayer(e.Key) && e.Value.HasPosition && e.Value.State != Dead && Math.Sqrt((e.Value.X - o.X) * (e.Value.X - o.X) + (e.Value.Z - o.Z) * (e.Value.Z - o.Z)) < OrbSoak).Select(e => e.Value).ToList();
            bool mineIn = inside.Contains(p); double sick = p.Buffs.ContainsValue(OrbSick) && p.Applied.TryGetValue(OrbSick, out double s0) ? OrbSickTime - (t - s0) : 0;
            string who = string.Join(", ", inside.Take(3).Select(e => e == p ? T("tú", "you") : string.IsNullOrEmpty(e.Label) ? "?" : e.Label));
            string where = Toward(o.X - n.X, o.Z - n.Z).Replace(T("¡Corre ", "Run "), "").Replace(T(" del mapa!", " on the map!"), "");
            string label = T($"Orbe {i + 1}/4 · {where}", $"Orb {i + 1}/4 · {where}");
            if (alive && mineIn && sick > left) bars.Add(new(label, left, OrbGap, Tone.Danger, T("¡SAL! Aún tienes el debuff", "GET OUT! You still have the debuff"), true, IconKind.Bomb));
            else if (inside.Count == 0) bars.Add(new(label, left, OrbGap, Tone.Danger, T("¡Nadie lo come! Que entre uno solo", "Nobody soaks it! One player, alone"), left < 3, IconKind.Bomb));
            else if (inside.Count > 1) bars.Add(new(label, left, OrbGap, Tone.Danger, T("¡Solo uno! Están: ", "Only one! Inside: ") + who, left < 3, IconKind.Bomb));
            else bars.Add(new(label, left, OrbGap, mineIn ? Tone.Own : Tone.Good, mineIn ? T("Lo comes tú: quédate", "You soak it: stay") : T("Lo come: ", "Soaked by: ") + who, left < 3, IconKind.Bomb));
            for (int k = 0; k < orbs.Count; k++)
                zones.Add(new(orbs[k].Orb.X, orbs[k].Orb.Z, OrbSoak, k == 0 && mineIn && inside.Count == 1, k == 0, k == 0 && inside.Count == 1 && !(mineIn && sick > left)));
        }

        // Swords about to strike several players at once: the Lightbound summon gives 4 stacks to the whole raid.
        var carriers = entities.Where(e => IsPlayer(e.Key) && e.Value.State != Dead).Select(e => SwordsOf(e.Value)).Where(c => c.Stacks > 0).ToList();
        var together = carriers.GroupBy(c => Math.Round(c.Left)).OrderByDescending(g => g.Count()).FirstOrDefault();
        if (together != null && together.Count() >= 4 && together.Min(c => c.Left) is var firstStrike)
        {
            int many = together.Count(); bool me = alive && SwordsOf(p) is { Stacks: > 0 } own && Math.Abs(own.Left - firstStrike) < 1;
            // One warning for the whole group instead of two for the same blow.
            if (me && firstStrike < 8) bars.RemoveAll(b => b.IconKind == IconKind.Slashes);
            bars.Add(new(me ? T($"¡EXPLOTAN {many}, TÚ TAMBIÉN!", $"{many} BLOW UP, YOU TOO!") : T($"¡EXPLOTAN {many} A LA VEZ!", $"{many} BLOW UP AT ONCE!"), firstStrike, SwordsLast, Tone.Danger,
                me && firstStrike < 3 ? T("¡Defensa AHORA!", "Defensive NOW!") : T("Guarda tu defensa para esto", "Save your defensive for this"), firstStrike < 8, IconKind.Slashes));
        }
        // Otherwise, by name, whoever is about to get struck: it took 1 to 4.5 million from the carrier alone.
        else
        {
            var next = entities.Where(e => IsPlayer(e.Key) && e.Value != p && e.Value.State != Dead).Select(e => (e.Value.Label, Swords: SwordsOf(e.Value))).Where(e => AboutToStrike(e.Swords)).OrderByDescending(e => e.Swords.Stacks).ToList();
            if (next.Count > 0)
                bars.Add(new(T("Explotan espadas en", "Swords about to blow on"), next.Min(e => e.Swords.Left), SwordsLast, Tone.Danger, string.Join(", ", next.Take(3).Select(e => $"{(string.IsNullOrEmpty(e.Label) ? "?" : e.Label)} {e.Swords.Stacks}/15")), true, IconKind.Slashes));
        }
        // The beams that add stacks follow the boss's front.
        var lanes = new List<Lane>();
        if (n.Facing is { } facing) lanes.Add(new(n.X, n.Z, facing, striking < StrikeEnds ? StrikeReach : BeamReach, striking < StrikeEnds ? StrikeHalfWidth : BeamHalfWidth, tank ? Tone.Alert : Tone.Danger));

        // Circles: first on the marked players, then where they were dropped.
        var dropped = entities.Values.Where(e => e.Id == Circle && e.HasPosition && t - e.BornAt < CircleFuse + .3).ToList();
        // True if that point is hit: inside the radius and out of the mouth. Room is the margin asked for.
        bool Bitten(double x, double z, double room) => dropped.Any(c =>
        {
            double dx = x - c.X, dz = z - c.Z, d = Math.Sqrt(dx * dx + dz * dz);
            if (d > CircleRadius + room) return false;
            if (c.Facing is not { } f || d < room) return true;
            double off = Math.Abs(((Math.Atan2(dx, dz) * 180 / Math.PI - f - 180) % 360 + 540) % 360 - 180);
            return off > HalfMouth || d * Math.Sin((HalfMouth - off) * Math.PI / 180) < room * .5;
        });
        bool safe = alive && dropped.Count > 0 && !Bitten(p.X, p.Z, .5);
        foreach (var c in dropped) zones.Add(new(c.X, c.Z, CircleRadius, false, true, Good: safe, Gap: c.Facing + 180, HalfGap: HalfMouth));
        // Whoever carries one gets a side of the arena to leave it: far from the group and from the other carriers.
        if (alive && p.Buffs.ContainsValue(CircleMark) && p.Applied.TryGetValue(CircleMark, out double given) && t - given < CircleDrops)
        {
            var others = entities.Where(e => IsPlayer(e.Key) && e.Value != p && e.Value.HasPosition && e.Value.State != Dead && e.Value.Buffs.ContainsValue(CircleMark)).Select(e => e.Value).ToList();
            double Worth(int side)
            {
                double x = Math.Sin(side * Math.PI / 4) * CircleSpot, z = Math.Cos(side * Math.PI / 4) * CircleSpot;
                double apart = others.Select(o => Math.Sqrt((o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z))).DefaultIfEmpty(CircleSpot).Min();
                return Math.Min(apart, CircleSpot) - .8 * From(x, z) + (side == circleSide ? 5 : 0); // it does not change its mind for a little
            }
            if (circleGiven != given) { circleGiven = given; circleSide = -1; }
            circleSide = Enumerable.Range(0, 8).MaxBy(Worth);
            if (NearGroup(entities, p)) { risk = true; goal = (Math.Sin(circleSide * Math.PI / 4) * CircleSpot, Math.Cos(circleSide * Math.PI / 4) * CircleSpot); }
        }
        if (alive && dropped.Count > 0 && Bitten(p.X, p.Z, .5))
        {
            risk = true;
            // The nearest point that none of them reaches.
            for (double d = 1; goal == null && d <= 24; d += 1)
                for (int g = 0; g < 24; g++)
                {
                    double x = p.X + Math.Sin(g * Math.PI / 12) * d, z = p.Z + Math.Cos(g * Math.PI / 12) * d;
                    if (!Bitten(x, z, 1.2)) { goal = (x, z); break; }
                }
        }
        foreach (var (u, c) in entities)
        {
            if (!IsPlayer(u) || !c.HasPosition || c.State == Dead || !c.Buffs.ContainsValue(CircleMark) || !c.Applied.TryGetValue(CircleMark, out double at) || t - at > CircleDrops) continue;
            zones.Add(new(c.X, c.Z, CircleRadius, c == p, t - at > CircleDrops - 2));
            // The one who carries it leaves; the group only moves if it is still on top of them at the end.
            if (c != p && alive && !p.Buffs.ContainsValue(CircleMark) && t - at > CircleDrops - 1.5 && From(c.X, c.Z) < CircleRadius) Leave(c.X, c.Z, CircleRadius);
        }
        // Who carries one, in big letters, until they go off.
        string slice = safe ? T("A salvo, quédate aquí", "Safe, stay here") : goal is { } way ? Toward(way.X - p.X, way.Z - p.Z) : T("¡A la abertura de la pizza!", "Into the open slice!");
        var holders = entities.Where(e => IsPlayer(e.Key) && e.Value.State != Dead && e.Value.Buffs.ContainsValue(CircleMark) && e.Value.Applied.TryGetValue(CircleMark, out double at) && t - at < CircleBlast).ToList();
        if (holders.Count > 0)
        {
            double left = holders.Max(e => e.Value.Applied[CircleMark]) + CircleBlast - t; bool mine = holders.Any(e => e.Value == p);
            string who = string.Join(", ", holders.Where(e => e.Value != p).Select(e => string.IsNullOrEmpty(e.Value.Label) ? "?" : e.Value.Label));
            if (mine && who != "") who = T("Tú, ", "You, ") + who; else if (mine) who = T("Tú", "You");
            // The first second is everybody still in the middle: only name who has not left by then.
            string near = string.Join(", ", holders.Where(e => e.Value != p && t - e.Value.Applied[CircleMark] is > 1.2 and < CircleDrops && NearGroup(entities, e.Value)).Select(e => string.IsNullOrEmpty(e.Value.Label) ? "?" : e.Value.Label));
            bars.Add(new(scissors + " (Pizza)", left, CircleBlast, safe ? Tone.Good : Tone.Danger, dropped.Count > 0 ? slice : near != "" ? T("Muy cerca del grupo: ", "Too close to the group: ") + near : who, true, IconKind.Cone));
        }
        else if (SinceCast(CirclesCast) < 1.5 + CircleBlast) Coming(CirclesCast, 1.5 + CircleBlast, scissors, IconKind.Cone, safe ? Tone.Good : Tone.Danger, dropped.Count > 0 ? slice : T("Lejos de los marcados", "Away from marked players"));

        const string lightbound = "Lightbound"; string huddle = T("¡Todos juntos en el centro!", "Everyone stack in the center!");
        double toCenter = Math.Sqrt(p.X * p.X + p.Z * p.Z); double? close_in = null;
        void Center(bool urgent)
        {
            // Green while the player is in; red, with the arrow, while out.
            bool safe = toCenter <= Huddle;
            zones.Add(new(0, 0, Huddle, false, !safe, safe));
            if (alive && !safe) { goal ??= (0, 0); risk |= urgent; }
        }
        if (SinceCast(Minions) < 4.6)
        {
            Coming(Minions, 4.6, lightbound, IconKind.Figure, toCenter <= Huddle ? Tone.Good : Tone.Danger, toCenter <= Huddle ? T("En el centro, quédate aquí", "In the center, stay here") : huddle);
            if (figuresNear() == 0) Center(true);
        }
        int figuresNear() => entities.Values.Count(e => e.Id is Lightbound or HardLightbound && e.HasPosition && e.State != Dead);
        var figures = entities.Values.Where(e => e.Id is Lightbound or HardLightbound && e.HasPosition && e.State != Dead).ToList();
        bool hard = figures.Any(e => e.Id == HardLightbound); double speed = hard ? HardRingSpeed : RingSpeed, start = hard ? HardRingStart : RingStart;
        if (figures.Count > 0)
        {
            double inner = figures.Min(e => Math.Sqrt(e.X * e.X + e.Z * e.Z)), mine = Math.Sqrt(p.X * p.X + p.Z * p.Z);
            bool inside = mine < inner, centered = mine <= Huddle;
            // In Hard they go on into the middle and killed players standing there too: until the safe spot is known, only show them.
            string todo = !alive ? null : hard ? T("No toques las figuras", "Do not touch the figures") : centered ? T("En el centro, quédate aquí", "In the center, stay here") : inside ? T("¡Entra al centro!", "Get into the center!") : T("No toques las figuras", "Do not touch the figures");
            bars.Add(new(lightbound, Math.Max(0, (inner - 3) / speed), (start - 3) / speed, !alive || hard ? Tone.Alert : centered ? Tone.Good : Tone.Danger, todo, true, IconKind.Figure));
            zones.Add(new(0, 0, inner, false, false));
            foreach (var e in figures) ms.Add(new(MarkerKind.Bad, e.X, e.Z, "", false, true));
            if (inside && !hard) { Center(true); close_in = Math.Max(inner, mine); }
        }

        var wheel = AddWheel(n, p, alive, bars, zones);

        // What the opening brings next.
        // Each known cast puts the count back on time, in case a phase started earlier or later.
        double drift = 0, seen = double.MinValue;
        if (fightStart != double.MinValue && n.Id != 103400)
            foreach (var (at, skill) in Opening)
                if (raidCasts.TryGetValue(skill, out double cast) && cast > seen && Math.Abs(cast - fightStart - at) < 8) { seen = cast; drift = cast - fightStart - at; }
        if (fightStart != double.MinValue && n.Id != 103400)
            foreach (var (at, skill) in Opening)
            {
                double left = fightStart + at + drift - t;
                if (left <= .3 || left > 45) continue;
                var (name, icon) = skill switch { SpearCast => (spear, IconKind.Spear), TankStrike => (strike, IconKind.Shield), CirclesCast => (scissors, IconKind.Cone), Minions => (lightbound, IconKind.Figure), Wheel => (T("Rueda de runas", "Rune wheel"), IconKind.Orbs), _ => (explosion, IconKind.Bomb) };
                if (!bars.Any(b => b.Label.StartsWith(name))) bars.Add(new(name, left, 45, skill == SpearCast ? Tone.Alert : Tone.Danger, skill == CirclesCast ? T("Prepárate para separarte", "Get ready to spread") : skill == TankStrike ? front : skill == Minions ? huddle : skill == Wheel ? T("Daño constante a todos", "Constant damage to everyone") : null, IconKind: icon));
            }

        ms.Add(new(MarkerKind.Bad, n.X, n.Z, "Lampsis", false, true));
        foreach (var e in entities.Values)
        {
            if (!e.HasPosition || e.State == Dead) continue;
            if (e.Id == ExplosionOrb) ms.Add(new(MarkerKind.Good, e.X, e.Z, "", true, true));
            else if (e.Id == Chaser) ms.Add(new(MarkerKind.Neutral, e.X, e.Z, "", false, true, true));
        }
        foreach (var c in Teammates(p)) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        bars = bars.OrderBy(b => b.Label.StartsWith("¡VAS") || b.Label.StartsWith("YOU ARE") || b.Label.StartsWith("¡NADIE") || b.Label.StartsWith("NOBODY") || b.Label.StartsWith("¡ESPADAS") || b.Label.StartsWith("SWORDS ON") ? -1 : b.IconKind == IconKind.Orbs && b.Pinned ? 3.8 : b.Label.StartsWith("Light Accumulation") && b.Tone == Tone.Own ? 3.5 : b.Remaining).ToList();
        // The map closes in with the figures, so the center can be seen well.
        double side = close_in is { } edge ? Math.Clamp(Math.Min(edge + 3, 14), Math.Min(42, Math.Sqrt(p.X * p.X + p.Z * p.Z) + 3), 42) : Math.Clamp(Math.Max(Math.Abs(p.X), Math.Abs(p.Z)) + 6, 26, 42);
        if (orbs.Count > 0) side = Math.Clamp(Math.Sqrt(p.X * p.X + p.Z * p.Z) + 4, 8, Math.Max(8, side)); // close up on the orbs while they go off
        return new(n.Id == 103400 ? "Lampsis (Hard)" : "Lampsis", 0, 0, (p.X, p.Z), ms, goal, null, side, Bars: bars, Zones: zones, Lanes: lanes, AtRisk: risk, Party: Fallen().Concat(PartyOf(p)).Concat(wheel).ToList());
    }

    // Rune wheel: the boss shows one of two runes and three rings have to be turned to match it. An odd number of players on
    // a ring turns it clockwise, an even one counterclockwise, and with nobody it stays still.
    const int FirstRune = 829506, SecondRune = 829509;
    static readonly (int Id, double From, double To)[] Rings = { (103401, 5.5, 14.5), (103402, 14.5, 21), (103403, 25, 33) };
    // Facing of each ring when the first rune was matched. The second one has not been seen matched yet.
    static readonly double[] FirstRuneMatched = { 297, 118.3, 209.3 };
    const double RingTolerance = 3;

    /// <summary>One line per ring for the party panel, and a big alert for the ring this player is standing on.</summary>
    List<PartyRow> AddWheel(Entity n, Entity p, bool alive, List<TimerBar> bars, List<Zone> zones)
    {
        var rows = new List<PartyRow>();
        bool first = n.Buffs.ContainsValue(FirstRune), second = n.Buffs.ContainsValue(SecondRune);
        if (!first && !second) return rows;
        double mine = Math.Sqrt(p.X * p.X + p.Z * p.Z);
        var names = new[] { T("Interior", "Inner"), T("Medio", "Middle"), T("Exterior", "Outer") };
        for (int i = 0; i < Rings.Length; i++)
        {
            var (id, from, to) = Rings[i];
            zones.Add(new(0, 0, to, false, false));
            int people = entities.Count(e => IsPlayer(e.Key) && e.Value.HasPosition && e.Value.State != Dead && Math.Sqrt(e.Value.X * e.Value.X + e.Value.Z * e.Value.Z) is var d && d >= from && d < to);
            var ring = entities.Values.FirstOrDefault(e => e.Id == id && e.Facing != null);
            string now = people == 0 ? T("quieto", "still") : people % 2 == 1 ? "↻" : "↺", todo = now, big = people % 2 == 1 ? T("Impar: gira ↻", "Odd: turning ↻") : T("Par: gira ↺", "Even: turning ↺");
            var tone = Tone.Alert; double fill = 1;
            if (first && ring != null)
            {
                double left = ((FirstRuneMatched[i] - ring.Facing.Value) % 360 + 540) % 360 - 180; // positive = clockwise
                fill = 1 - Math.Abs(left) / 180;
                if (Math.Abs(left) <= RingTolerance)
                {
                    tone = people == 0 ? Tone.Good : Tone.Danger; todo = people == 0 ? T("listo", "done") : T("¡salgan!", "get off!");
                    big = T("¡Alineado, sal del anillo!", "Matched, get off the ring!");
                }
                else
                {
                    bool odd = left > 0; string need = odd ? T("impar", "odd") : T("par", "even");
                    todo = $"{Math.Abs(left):0}° {(odd ? "↻" : "↺")} {need}";
                    big = people % 2 == 1 == odd ? T($"Va bien, faltan {Math.Abs(left):0}°", $"Good, {Math.Abs(left):0}° to go") : T($"Gira al revés: hace falta un {need}", $"Wrong way: needs an {need} number");
                }
            }
            rows.Add(new($"{names[i]} · {people}", todo, IconKind.Orbs, tone, Fill: fill, Wheel: true));
            if (alive && mine >= from && mine < to) bars.Add(new(T("Anillo ", "Ring: ") + names[i].ToLowerInvariant() + " · " + people, 0, 1, tone, big, true, IconKind.Orbs, fill));
        }
        return rows;
    }

    const int StrikeMissed = -3395174;
    static string Unknown => T("Daño sin identificar", "Unidentified damage");
    string CauseOf(int skill) => BoyceCause(skill) ?? DungeonCause(skill) ?? DragonCause(skill) ?? IgoreusCause(skill) ?? (nightSeen ? NightCause(skill) : null) ?? skill switch
    {
        829623 => T("Pulso a todos (adds vivos)", "Raid pulse (adds alive)"),
        10350029 => T("Charco grande", "Large puddle"), 10350034 => T("Lluvia de zonas", "Rain of areas"), 10350005 or 10350019 => T("Zona chica del suelo", "Small ground area"),
        10350021 => T("Zona del centro", "Center area"), 829620 => T("Pilar", "Pillar"), 10350027 => T("Golpe al marcado", "Hit on the marked player"), 1090512 or 1090511 => T("Golpe al tank", "Tank strike"),
        10350014 => T("Daño a todos", "Hits everyone"), 10350001 or 10350025 or 10350028 or 10350032 => T("Ataque del jefe", "Boss attack"),
        3395159 => "Pizza", SwordStrike => T("Cargas", "Charges"), StrikeMissed => T("Tank no lo recibió", "Strike not taken"), 829539 => T("Clon que te sigue", "Chasing clone"), 829438 => T("Cadena de Lightbound", "Lightbound chain"), 829533 => T("Sangrado de la lanza", "Spear bleed"), 829536 => T("Orbes (Consecutive Explosion)", "Orbs (Consecutive Explosion)"),
        TankStrike or TankFollowUp => T("Golpe al tank", "Tank strike"), Cleave => "Cleave", Burst => T("Daño a todos", "Hits everyone"), 3395141 => "Lightbound", 3395157 => T("Zona del suelo", "Ground area"), 829507 => T("Lanza", "Spear"), Minions => "Lightbound", 3395106 => T("Ataque del jefe", "Boss attack"), _ => Unknown
    };

    static string Millions(double v) => (v / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " M";

    /// <summary>What took the life away from those players in the seconds before they fell, from more to less.</summary>
    List<(string Cause, double Each)> TakenBefore(List<(double T, long Who, int Skill)> fallen) =>
        fallen.SelectMany(d => wounds.Where(w => w.Who == d.Who && w.T <= d.T && d.T - w.T < 8)).GroupBy(w => CauseOf(w.Skill))
            .Select(g => (g.Key, g.Sum(w => (double)w.Amount) / fallen.Count)).OrderByDescending(x => x.Item2).ToList();

    /// <summary>What killed this player, and whatever killed three or more at about the same time.</summary>
    List<PartyRow> Fallen()
    {
        var l = new List<PartyRow>(); double t = Clock();
        var mine = deaths.LastOrDefault(d => d.Who == me && t - d.T < 30);
        if (mine.Who != 0)
        {
            var taken = TakenBefore(new() { mine }); string last = CauseOf(mine.Skill); double most = Math.Max(1, taken.Select(x => x.Each).DefaultIfEmpty(1).Max());
            foreach (var x in taken.OrderByDescending(x => x.Cause == last).Take(3))
                l.Add(new(x.Cause, Millions(x.Each), IconKind.Hit, x.Cause == last ? Tone.Danger : Tone.Alert, Fill: x.Each / most, Mine: x.Cause == last, Fallen: 1));
        }
        var groups = new List<List<(double T, long Who, int Skill)>>();
        foreach (var d in deaths.Where(d => t - d.T < 30))
        {
            var g = groups.LastOrDefault(g => CauseOf(g[0].Skill) == CauseOf(d.Skill) && d.T - g[^1].T < 4);
            if (g == null) groups.Add(new() { d }); else if (g.All(x => x.Who != d.Who)) g.Add(d);
        }
        foreach (var g in groups.Where(g => g.Count >= 3).TakeLast(2).Reverse())
        {
            string cause = CauseOf(g[0].Skill); var before = TakenBefore(g); double own = before.FirstOrDefault(x => x.Cause == cause).Each;
            var first = before.FirstOrDefault(x => x.Cause != cause && x.Each > own);
            l.Add(new($"{cause} · {g.Count}", first.Cause != null ? T("antes: ", "first: ") + first.Cause + " " + Millions(first.Each) : Millions(own), IconKind.Hit, Tone.Danger, Fallen: 2));
            l.Add(new(string.Join(", ", g.Select(d => d.Who == me ? T("Tú", "You") : names.GetValueOrDefault(d.Who, "?"))), "", IconKind.Hit, Tone.Alert, Fill: 0, Fallen: 2));
        }
        return l;
    }

    /// <summary>Who carries the pizza, the spear, a clone or the swords, and how each tank is doing.</summary>
    List<PartyRow> PartyOf(Entity p)
    {
        double t = Clock(); var l = new List<(int Order, PartyRow Row)>();
        // The Lightbound summon leaves 4 stacks on almost everybody, and 15 s later they all go off together.
        var ending = Teammates(p).Prepend(p).Where(e => e.State != Dead).Select(SwordsOf).Where(c => c.Stacks > 0 && c.Left < 8).Select(c => c.Left).ToList();
        double Held(Entity e, int buff) => e.Buffs.ContainsValue(buff) && e.Applied.TryGetValue(buff, out double at) ? t - at : double.MaxValue;
        foreach (var e in Teammates(p).Prepend(p))
        {
            string name = e == p ? T("Tú", "You") : e.Label; if (string.IsNullOrEmpty(name)) name = "?";
            bool mine = e == p, isTank = e.ClassId is 9 or 12 || mine && classId is 9 or 12;
            if (e.State != Dead)
            {
                if (Held(e, CircleMark) is var a && a < CircleBlast) l.Add((0, new(name, a >= CircleDrops ? T("PIZZA soltada", "PIZZA dropped") : NearGroup(entities, e) ? T("PIZZA cerca", "PIZZA too close") : T("PIZZA lejos", "PIZZA far"), IconKind.Cone, a < CircleDrops && !NearGroup(entities, e) ? Tone.Good : Tone.Danger, CircleBlast - a, 1, mine)));
                if (Held(e, OrbSick) is var c && c < OrbSickTime) l.Add((5, new(name, T("Comió orbe · no repetir", "Soaked an orb · not again"), IconKind.Bomb, Tone.Alert, OrbSickTime - c, 1 - c / OrbSickTime, mine)));
                if (Held(e, SpearMark) is var b && b < 3) l.Add((1, new(name, T("Lanza", "Spear"), IconKind.Spear, Tone.Alert, 3 - b, 1 - b / 3, mine)));
                if (Held(e, LockOn) < double.MaxValue) l.Add((2, new(name, T("Clon detrás", "Clone chasing"), IconKind.Figure, Tone.Decoy, Mine: mine)));
                var (n, left) = SwordsOf(e);
                bool danger = AboutToStrike((n, left)) || left < 8 && ending.Count(x => Math.Abs(x - left) < 1) >= 4;
                if (n > 0) l.Add(((danger ? 50 : 100) - n, new(name, (danger ? T("¡PELIGRO! ", "DANGER! ") : "") + n + "/15", IconKind.Slashes, danger ? Tone.Danger : Tone.Own, left, danger ? 1 : n / 15.0, mine)));
            }
            if (!isTank) continue;
            double weak = Held(e, BladeVulnerable); int times = e.Buffs.Where(b => b.Value == BladeVulnerable).Select(b => Math.Max(1, e.Stacks.GetValueOrDefault(b.Key, 1))).DefaultIfEmpty(0).Max();
            l.Add((200, e.State == Dead ? new(name, T("Muerto", "Dead"), IconKind.Shield, Tone.Alert, Fill: 0, Mine: mine, Tank: true)
                : weak < VulnerableTime ? new(name, "Vulnerable x" + times, IconKind.Shield, Tone.Danger, VulnerableTime - weak, 1 - weak / VulnerableTime, mine, true)
                : new(name, T("Libre", "Ready"), IconKind.Shield, Tone.Good, Mine: mine, Tank: true)));
        }
        // The tanks always fit; the rest, by urgency.
        var tanks = l.Where(x => x.Row.Tank).ToList();
        return l.Where(x => !x.Row.Tank).OrderBy(x => x.Order).Take(12 - Math.Min(4, tanks.Count)).Concat(tanks.Take(4)).Select(x => x.Row).ToList();
    }
}
