using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Raid (Twilight's Edge). Timings and distances were measured in a recorded Hard fight; the arena is centered on 0,0,
/// the boss stands on its east side and never moves.
/// </summary>
public partial class World
{
    /// <summary>Twilight's Edge, in its three difficulties.</summary>
    public static bool IsRaid(int? e) => e is >= 13031 and <= 13033;

    const int PolarNight = 103600, PolarNightBody = 103601, LightOrb = 103602, DarkOrb = 103603, LightSphere = 10360097;
    const int NorthHalf = 10360001, SouthHalf = 10360002, HitAll = 10360003, BlackHoles = 10360004, Cones = 10360005, Orbs = 10360010, OrbsTurn = 10360011, Darkfall = 10360012;
    const int HoleSkill = 10360096, Corrosion = 829721, SphereArrived = 829716;
    // A hole goes off as soon as somebody comes within 15 m, once it is active; it adds 4 stacks of the 10 that kill.
    const double HoleRadius = 15, HoleActive = 3.3, HoleLasts = 20; const int HoleStacks = 4, DeadlyStacks = 10;
    // The dark orb hits whoever is more than 45 m away from it, every 5 s.
    const double OrbReach = 45, ConeRadius = 7, SphereRadius = 5;
    const double DarknessStarts = 5.9, ConesBlast = 12.5, OrbsCrash = 7;
    static readonly double[] NorthHits = { 1.95, 2.85 }, SouthHits = { 1.95 };
    static readonly (double X, double Z)[] ConeSpots = { (0, 30), (0, -30) };

    readonly Dictionary<int, double> raidCasts = new();
    readonly Dictionary<long, (double X, double Z, double Born)> holes = new();
    double SinceCast(int skill) => raidCasts.TryGetValue(skill, out double t) ? Clock() - t : double.MaxValue;

    double orbsCrashIn = OrbsCrash;
    double fightStart = double.MinValue;
    void ResetRaid() { raidCasts.Clear(); leftBy.Clear(); coldEnded.Clear(); holes.Clear(); copyTurned.Clear(); nightStep = -1; fightStart = double.MinValue; }

    // What each player took lately from anything that is not another player, to tell afterwards what killed them.
    readonly List<(double T, long Who, int Skill, long Amount)> wounds = new();
    readonly List<(double T, long Who, int Skill)> deaths = new();
    void OnDamage(long u, ReadOnlySpan<byte> d)
    {
        double t = Clock(); wounds.RemoveAll(w => t - w.T > 40); deaths.RemoveAll(w => t - w.T > 40);
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field != 2) continue;
            long amount = 0, from = 0; int skill = 0; bool killed = false;
            var q = new Pb(r.Payload);
            while (q.Next()) if (q.Field == 6) amount = q.Num; else if (q.Field == 11) from = q.Num; else if (q.Field == 12) skill = (int)q.Num; else if (q.Field == 17) killed = q.Num != 0;
            if (IsPlayer(from)) continue;
            // The swords of a tank strike that nobody took are the same attack as the ones of the charges: the moment tells them apart.
            if (skill == SwordStrike && SinceCast(TankStrike) is > 2.5 and < 4.6) skill = StrikeMissed;
            if (amount > 0 && (killed || CauseOf(skill) != Unknown)) wounds.Add((t, u, skill, amount));
            if (killed) deaths.Add((t, u, skill));
            if (skill == HoleSkill) holes.Remove(from); // that hole went off
            if (skill == PulseHit) pulseHitAt = t;
        }
    }

    void OnRaidSkill(long u, Entity e)
    {
        TellNight(e.Using);
        if (e.Id == 0 && e.Using / 100 == Boss3) e.Id = nightSeen ? NightSun : Boss3; // its attacks are 10350xxx: known even if it appeared before we started
        if (e.Using == HoleSkill && e.HasPosition) holes[u] = (e.X, e.Z, Clock());
        else if (e.Id == NightSun || Copies.ContainsKey(e.Id)) OnNightSkill(u, e);
        else if (e.Id == BoyceId) { if (e.Using == BoyceOpens) { raidCasts.Clear(); fightStart = Clock(); } raidCasts[e.Using] = Clock(); }
        else if (IsBoyceTrash(e.Id) || IsBarrenTrash(e.Id) || IsDragonTrash(e.Id)) OnTrashSkill(u, e);
        else if (e.Id is Wirda or Denvel or Igoreus) raidCasts[e.Using] = Clock();
        else if (e.Id == PolarNight || IsLampsis(e.Id) || Unmask(u, e))
        {
            raidCasts[e.Using] = Clock();
            if (e.Using == Burst || e.Id == PolarNight && fightStart == double.MinValue) fightStart = Clock(); // Lampsis always opens with it, and only once
        }
    }

    static int CorrosionOf(Entity e) => e.Buffs.Where(b => b.Value == Corrosion).Sum(b => Math.Max(1, e.Stacks.GetValueOrDefault(b.Key, 1)));

    // Boss 3 in Hard. Three adds come with it; from the pull, something in the center hits the whole raid every second,
    // wherever they stand, until the three adds are dead. Measured in two attempts: the pulse ended some 4 s after the last add.
    const int Boss3 = 103500, Boss3Add = 103508, Boss3Pulse = 103509, PulseHit = 829623;
    double pulseHitAt = double.MinValue;
    // Ground areas of Midnight Sun and how far they reach, from the hits measured on players (90% of the hits fall inside).
    static readonly Dictionary<int, double> Boss3Ground = new() { [10350029] = 15, [10350052] = 6, [10350005] = 5, [10350019] = 4.5, [10350034] = 4 };
    const int Sin = 829604, SinPunishment = 829602, Barrage = 829639, AreaMark1 = 829640, AreaMark2 = 829641, ShortMark = 829609; const double PunishmentTime = 120;

    View LookBoss3(Entity p, bool hasMe)
    {
        if (p == null) return null;
        double t = Clock();
        // Started in the middle of the fight the boss never appeared to us: its attacks or the pulse still tell it is there.
        var boss = entities.Values.FirstOrDefault(e => e.Id == Boss3);
        bool pulse = entities.Values.Any(e => e.Id == Boss3Pulse && e.State != Dead) || t - pulseHitAt < 2.5;
        if ((boss == null || boss.State == Dead) && !pulse) return null;
        var bars = new List<TimerBar>(); var ms = new List<Marker>();
        var adds = entities.Values.Where(e => e.Id == Boss3Add && e.HasPosition && e.State != Dead).ToList();
        if (boss is { HasPosition: true }) ms.Add(new(MarkerKind.Bad, boss.X, boss.Z, "", false, true));
        foreach (var a in adds) ms.Add(new(MarkerKind.Bad, a.X, a.Z, "Add", true, true));
        var zones = new List<Zone>(); bool inside = false;
        foreach (var g in entities.Values.Where(e => Boss3Ground.ContainsKey(e.Id) && e.HasPosition && e.State != Dead))
        {
            double r = Boss3Ground[g.Id]; bool mine = hasMe && Math.Sqrt((g.X - p.X) * (g.X - p.X) + (g.Z - p.Z) * (g.Z - p.Z)) < r;
            inside |= mine; zones.Add(new(g.X, g.Z, r, mine, true));
        }
        string left = adds.Count > 0 ? T(" · adds vivos: ", " · adds alive: ") + adds.Count : "";
        if (pulse) bars.Add(new(T("¡PULSO a todos!", "PULSE on everyone!") + left, 0, 1, Tone.Danger, T("Maten los 3 adds YA y curen", "Kill the 3 adds NOW and heal"), true, IconKind.Hit, 1));
        else if (adds.Count > 0 && boss?.Combat == true) bars.Add(new(T("Adds: quedan ", "Adds: left ") + adds.Count, 0, 1, Tone.Alert, null, false, IconKind.Hit, adds.Count / 3.0));
        // Marks on this player, as measured: 4 s before ten small areas rain around them; 5 s that leave an area at their feet.
        double Held(int buff) => p.Buffs.ContainsValue(buff) && p.Applied.TryGetValue(buff, out double at) ? t - at : -1;
        if (p.State != Dead)
        {
            if (Held(Barrage) is var b && b >= 0 && b < 4) bars.Add(new(T("¡Te marcó! Caen 10 zonas cerca de ti", "Marked! Ten areas fall around you"), 4 - b, 4, Tone.Own, T("Llévalas lejos del grupo", "Take them away from the group"), true, IconKind.Hit));
            if (Math.Max(Held(AreaMark1), Held(AreaMark2)) is var c && c >= 0 && c < 5) bars.Add(new(T("Marca: deja una zona a tus pies", "Mark: leaves an area at your feet"), 5 - c, 5, Tone.Own, T("No la sueltes en el grupo", "Do not drop it on the group"), true, IconKind.Hit));
            if (Held(ShortMark) is var d && d >= 0 && d < 3) bars.Add(new(T("Te marcó el jefe", "Marked by the boss"), 3 - d, 3, Tone.Own, null, true, IconKind.Hit));
        }
        if (inside && p.State != Dead) bars.Insert(0, new(T("¡Estás en un charco!", "You are in a puddle!"), 0, 1, Tone.Danger, T("Sal del círculo rojo", "Leave the red circle"), true, IconKind.Hit, 1));
        double side = 38; // the arena is about 35 m around the center
        return new("Lampsis: Midnight Sun", 0, 0, hasMe ? (p.X, p.Z) : null, ms, null, null, side, Bars: bars, Zones: zones, Party: SinRows(p, t));
    }

    List<PartyRow> SinRows(Entity p, double t)
    {
        // Sin: stacks that never go away, and the 120 s punishment.
        var party = Fallen();
        foreach (var e in Teammates(p).Prepend(p))
        {
            int n = e.SinCount;
            double pun = e.Buffs.ContainsValue(SinPunishment) && e.Applied.TryGetValue(SinPunishment, out double pa) ? PunishmentTime - (t - pa) : -1;
            if (n == 0 && pun <= 0 || e.State == Dead) continue;
            string name = e == p ? T("Tú", "You") : string.IsNullOrEmpty(e.Label) ? "?" : e.Label;
            party.Add(new(name, "Sin " + n + (pun > 0 ? T(" · castigo", " · punishment") : ""), IconKind.Dark, n >= 3 ? Tone.Danger : n == 2 ? Tone.Alert : Tone.Own, pun > 0 ? pun : null, pun > 0 ? pun / PunishmentTime : n / 3.0, e == p));
        }
        return party;
    }

    View LookPolarNight(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        var body = entities.Values.FirstOrDefault(e => e.Id == PolarNightBody);
        if (body == null || body.State == Dead || !entities.Values.Any(e => e.Id == PolarNight) || Math.Abs(p.X) > 60 || Math.Abs(p.Z) > 60) return null;
        double t = Clock(); bool alive = p.State != Dead, tank = classId is 9 or 12;
        var bars = new List<TimerBar>(); var zones = new List<Zone>(); var lanes = new List<Lane>(); var ms = new List<Marker>();
        (double X, double Z)? goal = null; bool risk = false; string progress = null;
        void Coming(int skill, double after, string label, IconKind icon, Tone tone = Tone.Danger, string advice = null)
        {
            double left = after - SinceCast(skill);
            if (left > 0) bars.Add(new(label, left, after, tone, advice, IconKind: icon));
        }
        double From(double x, double z) => Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z));
        void Leave(double x, double z) { risk = true; goal ??= (x, z); }
        int stacks = CorrosionOf(p);

        // Light spheres: outside their glow, corrosion grows every second. Each one has to be walked to the center.
        var spheres = entities.Values.Where(e => e.Id == LightSphere && e.HasPosition).ToList();
        if (spheres.Count > 0)
        {
            int arrived = spheres.Count(e => e.Buffs.ContainsValue(SphereArrived));
            progress = $"{arrived}/{spheres.Count}";
            foreach (var e in spheres) { zones.Add(new(e.X, e.Z, SphereRadius, false, false, true)); ms.Add(new(MarkerKind.Good, e.X, e.Z, "", false, true)); }
            var near = spheres.MinBy(e => From(e.X, e.Z));
            bool covered = From(near.X, near.Z) <= SphereRadius - .6;
            if (alive && !covered) Leave(near.X, near.Z);
            string stay = covered ? T("Quédate en la luz", "Stay in the light") : T("¡Entra en la luz!", "Get into the light!");
            double starts = DarknessStarts - SinceCast(Darkfall);
            if (starts > 0) bars.Add(new(T("Empieza la oscuridad", "Darkness starts"), starts, DarknessStarts, Tone.Danger, stay, true, IconKind.Dark));
            else bars.Add(new(T("Esferas en el centro", "Spheres at the center") + $" {arrived}/{spheres.Count}", 0, 1, covered ? Tone.Good : Tone.Danger, stay, true, IconKind.Dark, 1));
        }
        else Coming(Darkfall, 2.3, "Darkfall", IconKind.Dark, Tone.Danger, T("Busca una esfera de luz", "Find a light sphere"));

        // Half of the arena. North is up on the map.
        void Half(int skill, double[] hits, bool north)
        {
            double s = SinceCast(skill); int i = Array.FindIndex(hits, h => h > s);
            if (i < 0) return;
            double edge = north ? -5 : 1.5;
            lanes.Add(new(0, edge, north ? 0 : 180, 60, 60, Tone.Danger));
            bool inside = north ? p.Z > edge : p.Z < edge;
            if (alive && inside) Leave(p.X, north ? edge - 4 : edge + 4);
            bars.Add(new(north ? T("Golpea el norte", "North side hit") : T("Golpea el sur", "South side hit"), hits[i] - s, hits[^1], Tone.Danger, north ? T("Ve al sur (abajo en el mapa)", "Go south (down on the map)") : T("Ve al norte (arriba en el mapa)", "Go north (up on the map)"), IconKind: IconKind.Half));
        }
        Half(NorthHalf, NorthHits, true); Half(SouthHalf, SouthHits, false);

        foreach (var k in holes.Where(h => t - h.Value.Born > HoleLasts).Select(h => h.Key).ToList()) holes.Remove(k);
        if (holes.Count > 0)
        {
            foreach (var h in holes.Values) { bool active = t - h.Born >= HoleActive; zones.Add(new(h.X, h.Z, HoleRadius, false, active)); ms.Add(new(MarkerKind.Bad, h.X, h.Z, "", false, true)); }
            var closest = holes.Values.MinBy(h => From(h.X, h.Z)); double d = From(closest.X, closest.Z);
            bool canTake = tank && stacks + HoleStacks < DeadlyStacks;
            if (alive && !canTake && d < HoleRadius + 1) Leave(0, 0);
            double wait = holes.Values.Min(h => h.Born) + HoleActive - t;
            string says = canTake ? T("Absórbelos de a uno, máximo 2", "Soak one at a time, 2 at most") : tank ? T("¡No absorbas más!", "Do not soak any more!") : T("Quédate fuera de los círculos", "Stay out of the circles");
            string name = T("Agujeros negros", "Black holes");
            bars.Add(wait > 0 ? new(name, wait, HoleActive, Tone.Danger, says, true, IconKind.BlackHole) : new(name, 0, 1, Tone.Danger, says, true, IconKind.BlackHole, holes.Count / 4.0));
        }
        else Coming(BlackHoles, 1.5, T("Agujeros negros", "Black holes"), IconKind.BlackHole);

        if (SinceCast(Cones) < ConesBlast)
        {
            Coming(Cones, ConesBlast, T("Explotan los conos", "Cones explode"), IconKind.Cone, Tone.Danger, tank ? T("Norte y sur", "North and south") : T("Quédate en el centro", "Stay in the center"));
            double left = ConesBlast - SinceCast(Cones);
            foreach (var (x, z) in ConeSpots) { zones.Add(new(x, z, ConeRadius, false, left < 4)); if (alive && !tank && left < 5 && From(x, z) < ConeRadius + 1) Leave(0, 0); }
        }

        var light = entities.Values.FirstOrDefault(e => e.Id == LightOrb && e.HasPosition); var dark = entities.Values.FirstOrDefault(e => e.Id == DarkOrb && e.HasPosition);
        if (light != null) ms.Add(new(MarkerKind.Good, light.X, light.Z, T("Luz", "Light"), true, true));
        if (dark != null)
        {
            ms.Add(new(MarkerKind.Bad, dark.X, dark.Z, T("Oscura", "Dark"), false, true));
            zones.Add(new(dark.X, dark.Z, OrbReach, false, false));
            if (alive && From(dark.X, dark.Z) > OrbReach - 1)
            {
                Leave(0, 0);
                bars.Add(new(T("Lejos de la esfera oscura", "Too far from the dark orb"), 0, 1, Tone.Danger, T("¡Vuelve al centro!", "Back to the center!"), true, IconKind.Orbs, 1));
            }
        }
        if (light == null && dark == null) Coming(Orbs, 5.2, T("Esferas de luz y oscuridad", "Light and dark orbs"), IconKind.Orbs, Tone.Alert);
        else
        {
            // They crash 7 s after turning when they stand 90 degrees apart, 13 s when 180. Only who is jumping or dodging right then lives.
            if (light != null && dark != null && SinceCast(OrbsTurn) < 1)
            {
                double apart = Math.Abs(Math.Atan2(light.X, light.Z) - Math.Atan2(dark.X, dark.Z)) * 180 / Math.PI; if (apart > 180) apart = 360 - apart;
                orbsCrashIn = apart > 135 ? 13 : 7;
            }
            double crash = orbsCrashIn - SinceCast(OrbsTurn);
            if (crash > -.5 && crash < orbsCrashIn)
                bars.Add(new(T("Chocan las esferas", "Orbs collide"), Math.Max(0, crash), orbsCrashIn, Tone.Danger, crash < 1.2 ? T("¡SALTA o ESQUIVA YA!", "JUMP or DODGE NOW!") : T("Salta o esquiva justo al chocar", "Jump or dodge right when they crash"), crash < 4, IconKind.Orbs));
        }
        Coming(HitAll, 2.6, T("Daño a todos", "Hits everyone"), IconKind.Hit, Tone.Alert);

        if (stacks >= HoleStacks) bars.Add(new("Dark Corrosion", 0, 1, stacks >= 7 ? Tone.Danger : Tone.Own, stacks + T(" de 10: con 10 mueres", " of 10: 10 kills you"), true, IconKind.Dark, stacks / (double)DeadlyStacks));

        foreach (var c in Teammates(p)) { bool down = c.State == Dead; ms.Add(new(down ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true)); }
        // What is most urgent comes first: the large panel only holds three.
        bars = bars.OrderBy(b => b.Label == "Dark Corrosion" && stacks < 7 ? 3.5 : b.Remaining).ToList();
        return new("Lampsis: Polar Night", 0, 0, (p.X, p.Z), ms, goal, null, 38, Bars: bars, Zones: zones, AtRisk: risk, Progress: progress, Lanes: lanes);
    }
}
