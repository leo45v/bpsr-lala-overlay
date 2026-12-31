namespace LalaOverlay;

/// <summary>
/// Your team as the game keeps it: who is in it and, in a raid, in which of its groups (1 to 4, five places each).
/// The game says it when you join, when someone comes or goes and when the leader moves people; your own profile repeats it on every map.
/// </summary>
public sealed class Team
{
    // Character number → group (0 while unknown).
    readonly Dictionary<long, int> members = new();
    readonly Dictionary<int, List<long>> groups = new();
    // When each one came in: the places go by it.
    readonly Dictionary<long, long> since = new();
    long id; bool twenty;
    public int Count => members.Count;
    /// <summary>A twenty-place team, or one where more than one group has people.</summary>
    public bool Raid => members.Count > 0 && (twenty || members.Values.Where(g => g > 0).Distinct().Count() > 1);
    /// <summary>Everybody in the team, as player ids.</summary>
    public IEnumerable<long> Uuids => members.Keys.Select(c => c << 16 | 640);
    /// <summary>Everybody in the order the game lists them: group by group, each one by its places.</summary>
    public List<long> InOrder() { var l = groups.OrderBy(g => g.Key).SelectMany(g => g.Value).Where(members.ContainsKey).Distinct().ToList(); l.AddRange(members.Keys.Where(c => !l.Contains(c)).OrderBy(c => since.GetValueOrDefault(c, long.MaxValue)).ToList()); return l.Select(c => c << 16 | 640).ToList(); }
    public bool Has(long uuid) => members.ContainsKey(uuid >> 16);
    /// <summary>The group (1 to 4) of a player; 0 if it is not known.</summary>
    public int GroupOf(long uuid) => members.GetValueOrDefault(uuid >> 16);
    public string Report => $"team {members.Count} raid {Raid}: " + string.Join(" | ", members.GroupBy(m => m.Value).OrderBy(g => g.Key).Select(g => $"g{g.Key}: {g.Count()}"));

    /// <summary>For the tests: somebody who already left is still held; the next profile has to take them out. And the order by when they came in, without the groups.</summary>
    public string Test(long ghost, bool noGroups) { if (ghost != 0) members[ghost] = 0; if (noGroups) groups.Clear(); return Report; }

    void Clear() { members.Clear(); groups.Clear(); since.Clear(); id = 0; twenty = false; }

    /// <summary>A team message (its first field); <paramref name="me"/> is your character number.</summary>
    public void Read(uint method, ReadOnlySpan<byte> d, long me)
    {
        var r = new Pb(d);
        switch (method)
        {
            case 1: // the team's base data
                while (r.Next()) if (r.Field == 1) Base(r.Payload, me);
                break;
            case 3: // someone joined (or you did: then everyone comes)
                while (r.Next()) if (r.Field == 1) Base(r.Payload, me); else if (r.Field == 2 && id != 0) Member(r.Payload, 0);
                break;
            case 4: // someone left
                while (r.Next()) if (r.Field == 1) { if (r.Num == me && me != 0) { Clear(); return; } members.Remove(r.Num); since.Remove(r.Num); }
                break;
            case 0xd: Clear(); break;
            case 0x12: // matched with others
                bool ok = false; ReadOnlySpan<byte> info = default;
                while (r.Next()) if (r.Field == 1) ok = r.Num != 0; else if (r.Field == 2) info = r.Payload;
                if (!ok || info.Length == 0) return;
                Clear(); ReadOnlySpan<byte> basis = default;
                var a = new Pb(info); while (a.Next()) if (a.Field == 3) basis = a.Payload;
                if (basis.Length > 0) Base(basis, me);
                a = new Pb(info); while (a.Next()) if (a.Field == 2) MapEntry(a.Payload);
                Regroup();
                break;
            case 0x1d: // people moved between groups
                var fresh = new Dictionary<int, List<long>>();
                while (r.Next()) { if (r.Field == 1 && r.Num != 0) return; if (r.Field == 2) Group(r.Payload, fresh); }
                if (fresh.Count == 0) return;
                groups.Clear(); foreach (var (k, v) in fresh) groups[k] = v;
                Regroup();
                break;
        }
    }

    /// <summary>The team inside a character's own profile: it fills in a team formed before the app was open.</summary>
    public void Profile(ReadOnlySpan<byte> d, long me)
    {
        long who = 0; ReadOnlySpan<byte> team = default;
        var r = new Pb(d); while (r.Next()) if (r.Field == 1) who = r.Num; else if (r.Field == 12) team = r.Payload;
        if (me != 0 && who != me) return;
        long t = 0; var q = new Pb(team); while (q.Next()) if (q.Field == 1) t = q.Num;
        if (t == 0) { Clear(); return; }
        if (id != 0 && id != t) Clear();
        id = t;
        // The profile names everybody and says how many they are: who is not there has left, even if the message of it was missed.
        int count = 0; var here = new HashSet<long>();
        q = new Pb(team); while (q.Next()) if (q.Field == 4) count = (int)q.Num; else if (q.Field == 8) here.Add(MapEntry(q.Payload));
        if (count > 0 && here.Count == count) foreach (var c in members.Keys.Where(c => !here.Contains(c)).ToList()) { members.Remove(c); since.Remove(c); }
        Regroup();
    }

    void Base(ReadOnlySpan<byte> d, long me)
    {
        long t = 0; bool big = false; var fresh = new Dictionary<int, List<long>>();
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 1) t = r.Num; else if (r.Field == 8) big = r.Num == 1; else if (r.Field == 9) Group(r.Payload, fresh);
        if (t == 0) { Clear(); return; }
        if (t != id) Clear();
        id = t; twenty = big;
        if (fresh.Count > 0) { groups.Clear(); foreach (var (k, v) in fresh) groups[k] = v; }
        if (me != 0) members.TryAdd(me, 0);
        Regroup();
    }
    long MapEntry(ReadOnlySpan<byte> d)
    {
        long key = 0; ReadOnlySpan<byte> v = default;
        var r = new Pb(d); while (r.Next()) if (r.Field == 1) key = r.Num; else if (r.Field == 2) v = r.Payload;
        return Member(v, key);
    }
    long Member(ReadOnlySpan<byte> d, long key)
    {
        long who = key, at = 0; int g = 0;
        var r = new Pb(d); while (r.Next()) if (r.Field == 1 && r.Num != 0) who = r.Num; else if (r.Field == 8) g = (int)r.Num; else if (r.Field == 2 && r.Payload.Length == 0) at = r.Num;
        if (who == 0) return 0; if (at > 0) since[who] = at;
        if (g is > 0 and <= 4 || !members.ContainsKey(who)) members[who] = g is > 0 and <= 4 ? g : 0;
        return who;
    }
    static void Group(ReadOnlySpan<byte> d, Dictionary<int, List<long>> into)
    {
        int key = 0; ReadOnlySpan<byte> v = default; var who = new List<long>();
        var r = new Pb(d); while (r.Next()) if (r.Field == 1) key = (int)r.Num; else if (r.Field == 2) v = r.Payload;
        r = new Pb(v);
        while (r.Next())
        {
            if (r.Field == 1) { if (key == 0) key = (int)r.Num; continue; }
            if (r.Field != 2) continue;
            if (r.Payload.Length == 0) { if (r.Num != 0) who.Add(r.Num); }
            else { int p = 0; var list = r.Payload; while (p < list.Length) { long c = Pb.Varint(list, ref p); if (c != 0) who.Add(c); } }
        }
        if (key > 0) into[key] = who;
    }
    void Regroup() { foreach (var (g, who) in groups) foreach (var c in who) if (members.ContainsKey(c)) members[c] = g; }
}

public partial class World
{
    readonly Team team = new();
    /// <summary>Whether you are in a raid team (more than one group).</summary>
    public bool InRaidTeam { get { lock (gate) return team.Raid; } }
    public string TeamReport { get { lock (gate) return team.Report; } }
    /// <summary>For the tests: the team in order, and as it was read.</summary>
    public string TeamInOrder { get { lock (gate) return string.Join(", ", team.InOrder().Select(u => NameOf(u).Item1)) + " | " + string.Join(", ", team.Uuids.Select(u => NameOf(u).Item1)); } }

    void OnTeam(uint method, ReadOnlySpan<byte> d) => team.Read(method, d, me >> 16);
    void OnProfile(ReadOnlySpan<byte> d) { var r = new Pb(d); while (r.Next()) if (r.Field == 1) { team.Profile(r.Payload, me >> 16); if (scene == null) PlaceSaid(r.Payload); } }
    /// <summary>Opened halfway through a dungeon, the app missed the message of entering it. Your profile, sent every ten seconds or so, says where you are too.</summary>
    void PlaceSaid(ReadOnlySpan<byte> d)
    {
        long who = 0; int at = 0; var r = new Pb(d);
        while (r.Next()) if (r.Field == 1) who = r.Num; else if (r.Field == 10) { var p = new Pb(r.Payload); while (p.Next()) if (p.Field == 6) at = (int)p.Num; }
        if (at <= 0 || me == 0 || who != me >> 16) return;
        scene = lastScene = at; meter?.PlaceKnown(at);
    }
}
