using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The enemies of Dragon Claw. Times and sizes come from two recorded attempts, so an attack whose reach is not sure is told
/// with its time only and never as a safe place.
/// </summary>
public partial class World
{
    const int Bow1 = 1471, ShieldGoblin = 1475, Boar = 1480, BoarKing = 1485, Bow2 = 1495, AxeGoblin = 1497;
    const int Stab = 100430, ArrowShot = 100734, ArrowFall = 100739, AxeCleave = 100808, AxeBlow = 100861, KingStomps = 1700117;
    const double StabLands = 2.2, StabReach = 5, StabSide = 2, ArrowLands = 1.2, FallLands = 4.6, CleaveBlow = 5.2, CleaveRadius = 21, AxeBlowLands = 1.6, AxeBlowRadius = 9, KingRadius = 8;
    static readonly double[] KingHits = { 2.1, 4.2, 6.1 };

    static bool IsDragonTrash(int id) => id is Bow1 or ShieldGoblin or Boar or BoarKing or Bow2 or AxeGoblin or 1496 or 1498;

    View LookDragonTrash(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        double t = Clock(); bool alive = p.State != Dead, tank = classId is 9 or 12, risk = false; int onMeNow = 0, boars = 0;
        List<TimerBar> bars = null; var zones = new List<Zone>(); var lanes = new List<Lane>(); var ms = new List<Marker>();
        void Bar(string label, double left, double total, Tone tone, string advice, IconKind icon, bool pinned = true) => (bars ??= new()).Add(new(label, Math.Max(left, .05), total, tone, advice, pinned, icon));
        foreach (var (u, e) in entities)
        {
            if (!IsDragonTrash(e.Id) || !e.HasPosition || e.State == Dead) continue;
            double dx = p.X - e.X, dz = p.Z - e.Z, far = Math.Sqrt(dx * dx + dz * dz); if (far > TrashSees) continue;
            if (!mobFights.TryGetValue(u, out var fight) || t - fight.Last > 12) continue;
            double Since(int skill) => mobCasts.TryGetValue((u, skill), out double at) && at <= t ? t - at : double.MaxValue;
            // Whatever it started later cancels the one before.
            double latest = mobCasts.Where(c => c.Key.Who == u && c.Value <= t).Select(c => c.Value).DefaultIfEmpty(double.MinValue).Max();
            double Now(int skill) => Since(skill) is var s && t - s >= latest - .01 ? s : double.MaxValue;
            bool onMe = e.Aim != 0 && e.Aim == me; string name = e.Id switch { BoarKing => "Boarrier King", AxeGoblin => T("Hacha", "Axe"), ShieldGoblin => T("Escudo", "Shield"), _ => "" };
            ms.Add(new(MarkerKind.Bad, e.X, e.Z, name, onMe, true));
            if (onMe) { if (e.Id == Boar) boars++; else onMeNow++; }
            void Circle(double r, double left, double total, string label, string advice)
            {
                bool inside = alive && far < r + Spare; risk |= inside;
                zones.Add(new(e.X, e.Z, r, false, left < 2, alive && !inside));
                Bar(label, left, total, inside ? Tone.Danger : Tone.Good, inside ? advice : T("Bien, lejos", "Good, away"), IconKind.Hit);
            }
            string flee = T("¡Aléjate de él!", "Get away from it!");
            switch (e.Id)
            {
                case ShieldGoblin when Now(Stab) < StabLands:
                {
                    double left = StabLands - Now(Stab), a = (e.Facing ?? 0) * Math.PI / 180, ahead = dx * Math.Sin(a) + dz * Math.Cos(a);
                    bool inside = alive && ahead > -1 && ahead < StabReach + Spare && Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a)) < StabSide + Spare; risk |= inside;
                    lanes.Add(new(e.X, e.Z, e.Facing ?? 0, StabReach, StabSide, alive && !inside ? Tone.Good : Tone.Danger));
                    if (inside || onMe && alive) Bar(T("Estocada del escudo", "Shield goblin stab"), left, StabLands, onMe ? Tone.Own : Tone.Danger, onMe ? T("Mata: ¡esquiva o defensa!", "It kills: dodge or defensive!") : T("¡Sal de su frente!", "Get out of its front!"), IconKind.Shield);
                    break;
                }
                case Bow1 or Bow2:
                    if (onMe && alive && Now(ArrowShot) < ArrowLands) Bar(T("Flecha contra ti", "Arrow on you"), ArrowLands - Now(ArrowShot), ArrowLands, Tone.Danger, T("¡Esquiva o defensa!", "Dodge or defensive!"), IconKind.Arrow);
                    if (Now(ArrowFall) < FallLands) Bar(T("Lluvia de flechas", "Arrow rain"), FallLands - Now(ArrowFall), FallLands, Tone.Alert, T("Muévete", "Keep moving"), IconKind.Arrow, FallLands - Now(ArrowFall) < 2);
                    break;
                case AxeGoblin:
                    // It killed four at once. Everyone seen within 20 m was hit in three casts; farther out is not sure, so it never turns green.
                    if (Now(AxeCleave) < CleaveBlow)
                    {
                        double left = CleaveBlow - Now(AxeCleave); bool inside = alive && far < CleaveRadius + Spare; risk |= inside;
                        zones.Add(new(e.X, e.Z, CleaveRadius, false, true, false));
                        Bar(T("¡GIRO DEL HACHA!", "AXE SPIN!"), left, CleaveBlow, Tone.Danger, inside ? T("Mata a todos: ¡corre lejos o defensa!", "It kills everyone: run far or defensive!") : T("No te acerques", "Stay away"), IconKind.Wind);
                    }
                    else if (Now(AxeBlow) < AxeBlowLands) Circle(AxeBlowRadius, AxeBlowLands - Now(AxeBlow), AxeBlowLands, T("Golpe del hacha", "Axe blow"), flee);
                    break;
                case BoarKing when Now(KingStomps) < KingHits[^1]:
                {
                    int i = Array.FindIndex(KingHits, h => h > Now(KingStomps));
                    Circle(KingRadius, KingHits[i] - Now(KingStomps), i == 0 ? KingHits[0] : KingHits[i] - KingHits[i - 1], $"Boarrier King {i + 1}/3", flee);
                    break;
                }
            }
        }
        if (ms.Count == 0) return null;
        void OnMe(string label, string advice) => (bars ??= new()).Add(new(label, 0, 1, Tone.Danger, advice, true, IconKind.Shield, 1));
        // A boar gives .7 s between starting and hitting for up to 1.8 million: what counts is knowing it is on you.
        if (alive && !tank && boars > 0) OnMe(T($"Jabalí contra ti x{boars}", $"Boar on you x{boars}"), T("Mata de un golpe: ¡al tank!", "Kills in one hit: to the tank!"));
        if (alive && !tank && onMeNow > 0) OnMe(T($"Van por ti x{onMeNow}", $"On you x{onMeNow}"), T("¡Llévalos al tank o defensa!", "Take them to the tank, or defensive!"));
        foreach (var c in Teammates(p).Where(c => Math.Abs(p.X - c.X) < TrashSees && Math.Abs(p.Z - c.Z) < TrashSees)) ms.Add(new(c.State == Dead ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, "", false, true));
        if (t - trashEye.At is < 0 or > 6) trashEye = (p.X, p.Z, t);
        trashEye = (Math.Clamp(trashEye.X, p.X - TrashFree, p.X + TrashFree), Math.Clamp(trashEye.Z, p.Z - TrashFree, p.Z + TrashFree), t);
        return new("Dragon Claw · Trash", trashEye.X, trashEye.Z, (p.X, p.Z), ms, null, null, TrashHalf, Bars: bars?.GroupBy(b => b.Label).Select(g => g.MinBy(b => b.Remaining)).OrderBy(b => b.IconKind == IconKind.Wind ? -1 : b.Fill != null ? 99 : b.Remaining).ToList(), Zones: zones, Lanes: lanes, AtRisk: risk, Party: Fallen(), MeName: string.IsNullOrEmpty(p.Label) ? T("Tú", "You") : p.Label);
    }

    static string DragonCause(int skill) => skill switch
    {
        1701209 => T("Jabalí", "Boar"), Stab => T("Estocada del escudo", "Shield goblin stab"), 10073401 => T("Flecha", "Arrow"), ArrowFall => T("Lluvia de flechas", "Arrow rain"),
        AxeCleave => "Gale Cleave", AxeBlow or 100862 => T("Golpe del hacha", "Axe blow"), KingStomps or 10100106 => "Boarrier King", _ => null
    };
}
