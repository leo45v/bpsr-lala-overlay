using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The enemies before Anti-Imagine Boyce that kill: Reminiscence: Guilt in the first room, and the Manifestations that carry a player's class.
/// Each repeats its strong attack at a fixed pace, so it can be told before it starts. Measured in three recorded runs.
/// </summary>
public partial class World
{
    const int Guilt = 34017, MobSpear = 34022, MobBow = 34023, MobMage = 34025, MobSword = 34029;
    const int GuiltOpens = 884847, BowShot = 2801005, BowRain = 2801006, RainSpot = 3400015, SpearCombo = 302525, SpearHit = 302524, SwordSpin = 3081036, SwordFront = 3081037, MageBurst = 3400048;
    // The blow on the tank goes in a line from Guilt: 0.8 million to whoever was behind or in front of the tank, up to 17 m away.
    const double GuiltLands = 6.1, GuiltReach = 20, GuiltSide = 2.2, ShotLands = 1.9, RainEvery = 12.4, RainLasts = 2.6, RainRadius = 4, ComboEvery = 8.5, ComboFirst = 5, ComboLasts = 1, FrontReach = 5.5, FrontSide = 2;
    const double SpinLands = 3.4, SpinRadius = 4, SwordFrontLands = 1.7, MageLands = 1.05, MageRadius = 5, TrashSees = 28;
    readonly Dictionary<(long Who, int Skill), double> mobCasts = new();
    readonly Dictionary<long, (double First, double Last)> mobFights = new();

    // The map holds still while the player walks around in it, and only moves along when they get near its edge.
    const double TrashHalf = 18, TrashFree = 8, Spare = .6; // green only this far out of an attack: right at its edge it is not sure
    (double X, double Z, double At) trashEye = (0, 0, double.MinValue);

    // Three small ones, together: every 3 s each hits only whoever it is looking at, .9 s after it starts. 34 deaths in one run.
    static bool IsEcho(int id) => id is 34032 or 34033 or 34034;
    static bool IsBoyceTrash(int id) => IsEcho(id) || id is Guilt or MobSpear or MobBow or MobMage or MobSword;

    void OnTrashSkill(long u, Entity e)
    {
        double t = Clock(); mobCasts[(u, e.Using)] = t;
        // The same enemy comes back with the same number on the next run: after a pause it is a new fight.
        if (mobFights.TryGetValue(u, out var f) && t - f.Last < 15) mobFights[u] = (f.First, t);
        else { mobFights[u] = (t, t); foreach (var k in mobCasts.Keys.Where(k => k.Who == u && k.Skill != e.Using).ToList()) mobCasts.Remove(k); }
    }

    View LookBoyceTrash(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        double t = Clock(); bool alive = p.State != Dead, tank = classId is 9 or 12;
        List<TimerBar> bars = null; var zones = new List<Zone>(); var lanes = new List<Lane>(); var ms = new List<Marker>();
        var coming = new List<(double Left, Func<double, double, double, bool> Hits)>();
        static double D(double x, double z, double x2, double z2) => Math.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));
        string away = T("Bien, lejos", "Good, away"); int onMeNow = 0;
        foreach (var (u, e) in entities)
        {
            if (!IsBoyceTrash(e.Id) || !e.HasPosition || e.State == Dead || D(p.X, p.Z, e.X, e.Z) > TrashSees) continue;
            double Since(int skill) => mobCasts.TryGetValue((u, skill), out double at) && at <= t ? t - at : double.MaxValue;
            bool fighting = mobFights.TryGetValue(u, out var fight) && t - fight.Last < 12;
            entities.TryGetValue(e.Aim, out var target); if (target is not { HasPosition: true }) target = null;
            if (IsEcho(e.Id)) { if (!fighting) continue; ms.Add(new(MarkerKind.Bad, e.X, e.Z, "", target == p, true)); if (target == p) onMeNow++; continue; }
            bool onMe = target == p; double face = e.Facing ?? 0, a = face * Math.PI / 180, ex = e.X, ez = e.Z;
            void Bar(string label, double left, double total, Tone tone, string advice, IconKind icon, bool pinned) => (bars ??= new()).Add(new(label, Math.Max(left, .05), total, tone, advice, pinned, icon));
            void Circle(double x, double z, double r, double left, string label, double total, string advice, IconKind icon, bool mine = false)
            {
                bool inside = alive && D(p.X, p.Z, x, z) < r + Spare;
                zones.Add(new(x, z, r, mine, left < 2, alive && !mine && !inside)); // green while it does not reach this player
                if (!mine) coming.Add((left, (px, pz, m) => D(px, pz, x, z) < r + m));
                Bar(label, left, total, mine ? Tone.Own : inside ? Tone.Danger : Tone.Good, mine || inside ? advice : away, icon, true);
            }
            void Front(double left, string label, double total, string advice, IconKind icon)
            {
                bool Hit(double x, double z, double m) { double dx = x - ex, dz = z - ez, ahead = dx * Math.Sin(a) + dz * Math.Cos(a); return ahead > -1 - m && ahead < FrontReach + m && Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a)) < FrontSide + m; }
                bool inside = alive && Hit(p.X, p.Z, Spare);
                lanes.Add(new(ex, ez, face, FrontReach, FrontSide, alive && !onMe && !inside ? Tone.Good : Tone.Danger)); if (!onMe) coming.Add((left, Hit));
                Bar(label, left, total, onMe ? Tone.Own : inside ? Tone.Danger : Tone.Good, onMe ? T("Va por ti: ¡defensa!", "It is on you: defensive!") : inside ? advice : away, icon, true);
            }
            string aside = T("¡Sal de su frente!", "Get out of its front!"); string name = null;
            switch (e.Id)
            {
                case Guilt:
                {
                    if (!e.Buffs.ContainsValue(GuiltOpens) || !e.Applied.TryGetValue(GuiltOpens, out double at)) break;
                    // The game does not say who it is on: it was the tank every time.
                    target = tank ? p : Teammates(p).Where(c => c.ClassId is 9 or 12 && c.State != Dead).OrderBy(c => D(c.X, c.Z, ex, ez)).FirstOrDefault(); onMe = target == p; if (target == null) break;
                    double left = at + GuiltLands - t; name = "Guilt"; if (left is <= 0 or > GuiltLands) break;
                    double way = Math.Atan2(target.X - ex, target.Z - ez), sin = Math.Sin(way), cos = Math.Cos(way);
                    bool Line(double x, double z, double m) { double dx = x - ex, dz = z - ez; return dx * sin + dz * cos is var ahead && ahead > -m && ahead < GuiltReach + m && Math.Abs(dx * cos - dz * sin) < GuiltSide + m; }
                    bool within = !onMe && alive && Line(p.X, p.Z, Spare);
                    lanes.Add(new(ex, ez, way * 180 / Math.PI, GuiltReach, GuiltSide, onMe ? Tone.Own : alive && !within ? Tone.Good : Tone.Danger)); if (!onMe) coming.Add((left, Line));
                    Bar(T("Guilt · golpe al tank", "Guilt · tank hit"), left, GuiltLands, onMe ? Tone.Own : within ? Tone.Danger : Tone.Good, onMe ? T("¡Defensa! Apunta lejos del grupo", "Defensive! Aim it off the group") : within ? T("¡Sal de la línea del tank!", "Out of the tank's line!") : T("Bien, fuera de la línea", "Good, off the line"), IconKind.Shield, true);
                    break;
                }
                case MobBow:
                {
                    if (!fighting) break;
                    name = T("Arquero", "Marksman"); double shot = Since(BowShot), rain = Since(BowRain);
                    if (rain < RainLasts)
                    {
                        // The circle shows up .8 s after the cast, some 2.5 m in front of it.
                        var spot = entities.Where(x => x.Value.Id == RainSpot && !IsPlayer(x.Key) && x.Value.HasPosition && t - x.Value.BornAt < RainLasts).Select(x => x.Value).OrderBy(x => D(x.X, x.Z, ex, ez)).FirstOrDefault();
                        Circle(spot?.X ?? ex + 2.5 * Math.Sin(a), spot?.Z ?? ez + 2.5 * Math.Cos(a), RainRadius, rain < .8 ? .8 - rain : .1, T("Lluvia de flechas", "Arrow rain"), .8, T("¡Sal del círculo!", "Leave the circle!"), IconKind.Arrow);
                        break;
                    }
                    if (shot < ShotLands && target != null)
                    {
                        lanes.Add(new(ex, ez, Math.Atan2(target.X - ex, target.Z - ez) * 180 / Math.PI, D(ex, ez, target.X, target.Z), .5, onMe ? Tone.Danger : alive ? Tone.Good : Tone.Alert));
                        if (onMe) Bar(T("El arquero te apunta", "The Marksman aims at you"), ShotLands - shot, ShotLands, Tone.Danger, T("¡Esquiva o defensa!", "Dodge or defensive!"), IconKind.Arrow, true);
                    }
                    double next = fight.First + RainEvery - t; if (rain > 60 && next is > 0 and < 7) Bar(T("Lluvia de flechas", "Arrow rain"), next, 7, Tone.Alert, T("Apártate del arquero", "Move away from the Marksman"), IconKind.Arrow, next < 3);
                    break;
                }
                case MobSpear:
                {
                    if (!fighting) break;
                    name = T("Lancero", "Wind Knight"); double combo = Since(SpearCombo);
                    if (combo < ComboLasts) { Front(ComboLasts - combo, T("Combo del lancero", "Wind Knight combo"), ComboLasts, aside, IconKind.Spear); break; }
                    // It gives no time once it starts, so what counts is the warning before it.
                    double next = combo < 60 ? ComboEvery - combo : Since(SpearHit) < 60 ? fight.First + ComboFirst - t : -1;
                    if (next is > -2.5 and < 3) Front(Math.Max(0, next), T("Combo del lancero", "Wind Knight combo"), 3, aside, IconKind.Spear);
                    break;
                }
                case MobSword:
                {
                    if (!fighting) break;
                    name = T("Mandoble", "Mercenary"); double spin = Since(SwordSpin), front = Since(SwordFront);
                    if (spin < SpinLands) Circle(ex, ez, SpinRadius, SpinLands - spin, T("Mandoble · 3 golpes", "Mercenary · 3 hits"), SpinLands, onMe ? T("Va por ti: ¡defensa!", "It is on you: defensive!") : T("¡Aléjate de él!", "Get away from it!"), IconKind.Katana, onMe);
                    else if (front < SwordFrontLands) Front(SwordFrontLands - front, T("Mandoble · golpe de frente", "Mercenary · frontal hit"), SwordFrontLands, aside, IconKind.Katana);
                    break;
                }
                case MobMage:
                {
                    if (!fighting) break;
                    name = T("Mago", "Frost Mage"); double burst = Since(MageBurst);
                    if (burst < MageLands) Circle(ex, ez, MageRadius, MageLands - burst, T("Mago · Absolute Zero", "Frost Mage · Absolute Zero"), MageLands, T("¡Aléjate de él!", "Get away from it!"), IconKind.Crystal);
                    break;
                }
            }
            if (name != null) ms.Add(new(MarkerKind.Bad, ex, ez, name, false, true));
        }
        if (ms.Count == 0) return null;
        if (alive && !tank && onMeNow > 0) (bars ??= new()).Add(new(T($"Van por ti x{onMeNow}", $"On you x{onMeNow}"), 0, 1, Tone.Danger, T("¡Llévalos al tank o defensa!", "Take them to the tank, or defensive!"), true, IconKind.Shield, 1));
        foreach (var c in Teammates(p).Where(c => D(p.X, p.Z, c.X, c.Z) < TrashSees)) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        (double X, double Z)? goal = null; bool risk = false; 
        bool Bad(double x, double z, double m) => coming.Any(c => c.Hits(x, z, m));
        if (alive && Bad(p.X, p.Z, Spare))
        {
            risk = true;
            for (double d = 1; d <= 12 && goal == null; d++)
                for (int g = 0; g < 24 && goal == null; g++)
                    if (p.X + Math.Sin(g * Math.PI / 12) * d is var x && p.Z + Math.Cos(g * Math.PI / 12) * d is var z && !Bad(x, z, Spare + .4)) goal = (x, z);
        }
        if (goal is { } safe) ms.Add(new(MarkerKind.Safe, safe.X, safe.Z, "", false));
        // Green only when something is drawn and none of it reaches this player; an attack on them, or one about to come, is never "safe".
        bool hurt = risk || alive && bars?.Any(b => b.Tone == Tone.Danger) == true;
        bool? calm = !alive || coming.Count == 0 && !hurt ? null : hurt ? false : bars.Any(b => b.Tone == Tone.Own || b.Tone == Tone.Alert && b.Pinned) ? null : true;
        if (t - trashEye.At is < 0 or > 6)
        {
            var near = entities.Values.Where(e => IsBoyceTrash(e.Id) && e.HasPosition && e.State != Dead && D(p.X, p.Z, e.X, e.Z) < 14).ToList();
            trashEye = ((near.Sum(e => e.X) + p.X) / (near.Count + 1), (near.Sum(e => e.Z) + p.Z) / (near.Count + 1), t);
        }
        trashEye = (Math.Clamp(trashEye.X, p.X - TrashFree, p.X + TrashFree), Math.Clamp(trashEye.Z, p.Z - TrashFree, p.Z + TrashFree), t);
        return new("Boyce · Trash", trashEye.X, trashEye.Z, (p.X, p.Z), ms, goal, null, TrashHalf, Bars: bars?.OrderBy(b => b.IconKind == IconKind.Shield && b.Fill != null ? 99 : b.Remaining).ToList(), Zones: zones, Lanes: lanes, AtRisk: hurt, Safe: calm, Party: Fallen(), MeName: string.IsNullOrEmpty(p.Label) ? T("Tú", "You") : p.Label);
    }
}
