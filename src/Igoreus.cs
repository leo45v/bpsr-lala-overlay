using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Igoreus, the boss of Dragon Claw. Times come from four recorded attempts, the last one a kill: it repeats the same order every time.</summary>
public partial class World
{
    const int Igoreus = 1399, ThunderCore = 1397, WindCore = 1398, WindOrb = 3912, StartOrb = 140116, ThunderOrb = 3913, BurstMark = 995171, BallMark = 995192,
        IgoAll = 140192, IgoLightning = 140195, IgoCores = 140197, IgoCores2 = 140196, IgoRecover = 140102, IgoLeap = 140139, IgoSmash = 140105, IgoClaw = 140101, IgoBreath = 140133, IgoShield = 140199, IgoRoar = 140191;
    // Cores: eaten 18 s after the cast that brings them, always. In the second half they come on their own and last 8.4 s (seen once).
    const double CoresEaten = 18, CoresShow = 3, Cores2Eaten = 8.4, AllLands = 1.35, BurstMarkLands = 4.2, BallLands = 4.3, LeapLands = 2, SmashLands = 1, ClawLands = 1.1, BreathLands = 2.6, ShieldUp = 10.2, StartOrbLands = 2.8, StartOrbRadius = 5;
    static readonly double[] LightningHits = { 1.7, 3.1, 4.5 };

    View LookIgoreus(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        var n = entities.Values.FirstOrDefault(e => e.Id == Igoreus && e.HasPosition && e.State != Dead);
        if (n == null || Math.Abs(p.X - n.X) > 70 || Math.Abs(p.Z - n.Z) > 70) return null;
        double t = Clock(); bool alive = p.State != Dead, onMe = alive && n.Aim != 0 && n.Aim == me;
        bool risk = false; var zones = new List<Zone>(); var bars = new List<TimerBar>(); var ms = new List<Marker> { new(MarkerKind.Bad, n.X, n.Z, "Igoreus", false, true) };
        string heal = T("¡Cúrate o usa tu defensa!", "Heal or use a defensive!");
        void Coming(int skill, double after, string label, Tone tone, string advice, IconKind icon, bool pinned = true) { double left = after - SinceCast(skill); if (left > 0 && left <= after) bars.Add(new(label, left, after, tone, advice, pinned, icon)); }
        double Held(Entity e, int buff) => e.Buffs.ContainsValue(buff) && e.Applied.TryGetValue(buff, out double at) ? t - at : -1;

        // What it eats: one core gave it 10 million back, two gave it 40.
        double eaten = SinceCast(IgoCores2) < Cores2Eaten ? Cores2Eaten - SinceCast(IgoCores2) : CoresEaten - SinceCast(IgoCores);
        double total = SinceCast(IgoCores2) < Cores2Eaten ? Cores2Eaten : CoresEaten;
        var cores = entities.Values.Where(e => e.Id is ThunderCore or WindCore && e.HasPosition && e.State != Dead && !(e.MaxHp > 0 && e.Hp <= 0)).ToList();
        bool eats = eaten > 0 && eaten <= total;
        var thunder = eats ? cores.Where(e => e.Id == ThunderCore || total == Cores2Eaten).ToList() : new();
        if (eats && total - eaten < CoresShow && thunder.Count == 0 && total == CoresEaten) bars.Add(new(T("Salen orbes", "Orbs coming"), CoresShow - (total - eaten), CoresShow, Tone.Alert, T("Dos: repártanse", "Two: split up"), true, IconKind.Orbs));
        else if (thunder.Count > 0) bars.Add(new(T($"Se come los orbes x{thunder.Count}", $"Eats the orbs x{thunder.Count}"), eaten, total, Tone.Danger, thunder.Count > 1 ? T("¡Rómpanlos! Se cura mucho", "Break them! Big heal") : T("¡Rompan el que falta!", "Break the one left!"), true, IconKind.Orbs));
        foreach (var c in cores)
        {
            if (c.Id == ThunderCore && !eats) continue;
            string life = c.MaxHp > 0 ? $" {Math.Ceiling(100.0 * c.Hp / c.MaxHp)}%" : "";
            ms.Add(new(MarkerKind.Good, c.X, c.Z, (c.Id == ThunderCore ? T("Rayo", "Thunder") : T("Viento", "Wind")) + life, true, true));
            if (c.Id == WindCore && total != Cores2Eaten) bars.Add(new(T("Orbe de viento", "Wind orb") + life, 0, 1, Tone.Alert, T("¡Rómpanlo!", "Break it!"), false, IconKind.Orbs, c.MaxHp > 0 ? (double)c.Hp / c.MaxHp : 1));
        }
        // A broken core leaves a sphere. Making wind and thunder crash into each other is what stops the roar.
        foreach (var o in entities.Values.Where(e => e.Id is WindOrb or ThunderOrb && e.HasPosition))
            ms.Add(new(MarkerKind.Safe, o.X, o.Z, o.Id == ThunderOrb ? T("Esfera de rayo", "Thunder sphere") : T("Esfera de viento", "Wind sphere"), false));
        // The ones it leaves at the start: 2.8 s. The only one hit stood 4 m away, and nobody was hit from 5.7.
        foreach (var o in entities.Values.Where(e => e.Id == StartOrb && e.HasPosition && t - e.BornAt < StartOrbLands))
        {
            bool inside = alive && (p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z) < StartOrbRadius * StartOrbRadius; risk |= inside; double left = StartOrbLands - (t - o.BornAt);
            zones.Add(new(o.X, o.Z, StartOrbRadius, false, true, alive && !inside)); if (inside) bars.Add(new(T("Orbe que explota", "Exploding orb"), left, StartOrbLands, Tone.Danger, T("¡Sal del círculo!", "Out of the circle!"), true, IconKind.Bomb));
        }
        double rec = SinceCast(IgoRecover);
        if (rec < 5) bars.Add(new(T("Se empieza a curar", "Starts healing"), 5 - rec, 5, Tone.Alert, T("¡Corre hacia él y pégale!", "Run to it and hit it!"), true, IconKind.Orbs));
        else if (rec < 12) bars.Add(new(T("Se está curando", "It is healing"), 0, 1, Tone.Danger, T("¡Pégale ya!", "Hit it now!"), true, IconKind.Orbs, 1));

        Coming(IgoAll, AllLands, T("Daño a todos", "Hits everyone"), Tone.Danger, heal, IconKind.Hit);
        int hit = Array.FindIndex(LightningHits, x => x > SinceCast(IgoLightning));
        if (hit >= 0) bars.Add(new(T($"Rayos {hit + 1}/3", $"Lightning {hit + 1}/3"), LightningHits[hit] - SinceCast(IgoLightning), hit == 0 ? LightningHits[0] : LightningHits[hit] - LightningHits[hit - 1], Tone.Danger, T("Dos seguidos matan: ¡defensa!", "Two in a row kill: defensive!"), true, IconKind.Hit));
        foreach (var (u, e) in entities)
        {
            if (!IsPlayer(u) || e.State == Dead) continue;
            bool mine = e == p; string who = string.IsNullOrEmpty(e.Label) ? "?" : e.Label;
            if (Held(e, BurstMark) is >= 0 and < BurstMarkLands and var burst) { bars.Add(new(mine ? T("Thunder Burst en ti", "Thunder Burst on you") : "Thunder Burst · " + who, BurstMarkLands - burst, BurstMarkLands, mine ? Tone.Own : Tone.Alert, mine ? T("Pega muy fuerte: ¡defensa!", "Hits very hard: defensive!") : null, mine, IconKind.Bomb)); if (!mine && e.HasPosition) ms.Add(new(MarkerKind.Bomb, e.X, e.Z, who, true)); }
            if (Held(e, BallMark) is >= 0 and < BallLands and var ball) bars.Add(new(mine ? T("Bola de rayo contra ti", "Lightning ball at you") : T("Bola de rayo · ", "Lightning ball · ") + who, BallLands - ball, BallLands, mine ? Tone.Own : Tone.Alert, mine ? T("¡Usa tu defensa!", "Use a defensive!") : null, mine, IconKind.Bomb));
        }
        if (onMe)
        {
            string guard = T("¡Defensa!", "Defensive!");
            Coming(IgoLeap, LeapLands, T("Salto contra ti", "Leap at you"), Tone.Own, guard, IconKind.Shield);
            Coming(IgoSmash, SmashLands, T("Golpe fuerte en ti", "Heavy hit on you"), Tone.Own, guard, IconKind.Shield);
            Coming(IgoClaw, ClawLands, T("Golpe fuerte en ti", "Heavy hit on you"), Tone.Own, guard, IconKind.Shield);
        }
        Coming(IgoBreath, BreathLands, "Wind Breath", Tone.Alert, T("No te quedes delante", "Do not stand in front"), IconKind.Cone);
        Coming(IgoShield, ShieldUp, T("Rugido", "Roar"), Tone.Danger, T("¡Choquen viento y rayo!", "Crash wind into thunder!"), IconKind.Orbs);
        if (SinceCast(IgoRoar) < 60) bars.Add(new(T("Daño a todos sin parar", "Hits everyone nonstop"), 0, 1, Tone.Danger, T("Cada 2 s: ¡mátenlo ya!", "Every 2 s: kill it now!"), true, IconKind.Hit, 1));
        foreach (var c in Teammates(p)) if (Held(c, BurstMark) is < 0 or >= BurstMarkLands) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        double half = 16; foreach (var m in ms.Where(m => m.MarkerKind is MarkerKind.Good or MarkerKind.Safe).Select(m => (m.X, m.Z)).Append((p.X, p.Z))) half = Math.Max(half, Math.Max(Math.Abs(m.X - n.X), Math.Abs(m.Z - n.Z)) + 6);
        return new("Dragon Claw · Igoreus", n.X, n.Z, (p.X, p.Z), ms, null, null, Math.Min(half, 45), Bars: bars.OrderBy(b => b.Fill != null ? 99 : b.Remaining).ToList(), Zones: zones, AtRisk: risk, Party: Fallen(), MeName: string.IsNullOrEmpty(p.Label) ? T("Tú", "You") : p.Label);
    }

    static string IgoreusCause(int skill) => skill switch
    {
        140169 => T("Rayos", "Lightning"), 140158 => "Thunder Burst", 140107 => T("Bola de rayo", "Lightning ball"), IgoSmash or IgoClaw => T("Golpe fuerte", "Heavy hit"), IgoLeap => T("Salto", "Leap"),
        IgoBreath => "Wind Breath", IgoAll or IgoRoar => T("Daño a todos", "Hits everyone"), 140143 => "Jump Strike", 140160 => "Wind Explosion", _ => null
    };
}
