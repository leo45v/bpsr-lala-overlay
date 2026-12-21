using static LalaOverlay.Language;

namespace LalaOverlay;

public enum Shape { Chest, Campfire, Rock, Tree, Bush, FlatRock } // same order as the game's effects

/// <summary>A prop in the fight, or a party member turned into one.</summary>
public record Prop(Shape Shape, double X, double Z, bool IsTeammate = false);

/// <summary>
/// Final fight: Nappo scatters props and turns the players into others. After 11 s, every prop that is not
/// next to what it needs, or is next to what it cannot stand, becomes an extra Nappo; a player who is not
/// next to what they need dies in one hit.
/// </summary>
public static class Disguise
{
    public const double Lasts = 11;
    const double Near = 5;   // measured: 4 m already counts and 12 m does not
    const double Far = 8;   // margin for the ones to avoid
    public const double ArriveDistance = 3;

    static readonly string[] label = { "Cofre", "Fogata", "Piedra", "Árbol", "Arbusto", "Piedra plana" }, name = { "Chest", "Campfire", "Rock", "Tree", "Bush", "Flat rock" };
    static readonly string[] toThe = { "al cofre", "a la fogata", "a la piedra", "al árbol", "al arbusto", "a la piedra plana" };
    static readonly string[] fromThe = { "del cofre", "de la fogata", "de la piedra", "del árbol", "del arbusto", "de la piedra plana" };
    public static string Label(Shape f) => T(label[(int)f], name[(int)f]);
    static string The(Shape f) => "the " + name[(int)f].ToLowerInvariant();

    // N = I need it close, A = it needs me, X = keep away. Rows: me. Columns: chest, campfire, rock, tree, bush, flat rock.
    static readonly string[] Rules = { "X.NN..", "...XXN", "A...XX", "AX..N.", ".XXA..", ".NX..." };
    public static char Link(Shape me, Shape other) => Rules[(int)me][(int)other];

    static double D(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    static bool TooClose(Prop o, IEnumerable<Prop> everyone) => everyone.Any(q => q != o && Link(o.Shape, q.Shape) == 'X' && D(q.X, q.Z, o.X, o.Z) <= Near);
    static bool Missing(Prop o, IEnumerable<Prop> everyone) => Rules[(int)o.Shape].Contains('N') && !everyone.Any(q => q != o && Link(o.Shape, q.Shape) == 'N' && D(q.X, q.Z, o.X, o.Z) <= Near);

    /// <summary>Whether this prop will spawn a clone with everyone where they are now.</summary>
    public static bool Decoy(Prop o, List<Prop> everyone) => !o.IsTeammate && (TooClose(o, everyone) || Missing(o, everyone));

    /// <summary>Where to go (null = stay) and what to say. "previous" is the last target, to avoid changing its mind.</summary>
    public static ((double X, double Z)? GoTo, Prop Target, string Says) Decide(Shape me, double x, double z, List<Prop> others, Prop previous = null, bool arrived = false)
    {
        Prop best = null; double score = double.MinValue;
        // First, what the player needs: without it they die. Those who need nothing go save a prop that can still be fixed.
        bool needy = Rules[(int)me].Contains('N') && others.Any(o => Link(me, o.Shape) == 'N');
        bool Fixable(Prop q) => !q.IsTeammate && Link(q.Shape, me) == 'N' && Missing(q, others) && !TooClose(q, others);
        foreach (var o in others)
        {
            if (Link(me, o.Shape) != (needy ? 'N' : 'A')) continue;
            if (!needy && !Fixable(o)) continue;
            double p = -D(o.X, o.Z, x, z);
            if (others.Any(q => q != o && Link(me, q.Shape) == 'X' && D(q.X, q.Z, o.X, o.Z) <= Near)) p -= 40; // there is something to avoid next to it
            if (o.IsTeammate) p -= 25; // props do not move
            if (others.Any(q => Fixable(q) && D(q.X, q.Z, o.X, o.Z) <= Near)) p += 10; // saves another one along the way
            if (previous != null && previous.Shape == o.Shape && previous.IsTeammate == o.IsTeammate && D(previous.X, previous.Z, o.X, o.Z) < 3) p += 20;
            if (p > score) { score = p; best = o; }
        }
        string left = T("¡Quédate aquí!", "Stay here!");
        if (best != null)
            return D(best.X, best.Z, x, z) <= (arrived ? ArriveDistance + 1 : ArriveDistance - .3) ? // margin so the caption does not flicker
                (null, best, left) : ((best.X, best.Z), best, T("Ve " + toThe[(int)best.Shape], "Go to " + The(best.Shape)));
        var threat = others.Where(q => Link(me, q.Shape) == 'X').OrderBy(q => D(q.X, q.Z, x, z)).FirstOrDefault();
        if (threat == null || D(threat.X, threat.Z, x, z) >= Far) return (null, null, left);
        double d = Math.Max(.1, D(threat.X, threat.Z, x, z));
        return ((x + (x - threat.X) / d * 10, z + (z - threat.Z) / d * 10), null, T("Aléjate " + fromThe[(int)threat.Shape], "Move away from " + The(threat.Shape)));
    }
}
