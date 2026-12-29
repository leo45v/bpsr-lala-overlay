using System.IO;
namespace LalaOverlay;

/// <summary>
/// Your own build, from the full character the game sends when you enter the game: each equipped piece with its exact rolls,
/// refine level, perfection and sigil, and the factors of your active emblem. Other players' builds are never sent.
/// </summary>
public partial class World
{
    public sealed class MyPiece
    {
        public int Slot, Config, Refine, Perfection, MaxPerfection, Sigil, SigilLevel, Breaks;
        /// <summary>The level of a piece raised so many times: a weapon goes 320, 340, 360, 380; the rest 340, 350 or 360, 365, 370.</summary>
        public static int Level(int slot, int gs, int breaks) => gs + (breaks == 0 ? 0 : slot == 200 ? 20 * breaks + (gs == 100 ? 20 : 0) : (gs % 100 == 60 ? 5 : 10) * breaks);
        // Each time a piece is raised its attributes come from another part of the tables: from an id, to an id, times raised. No id is in two of them.
        static readonly (int From, int To, int Times)[] Plain = { (3496, 3513, 1), (3514, 3522, 2), (4131, 4136, 1), (4137, 4139, 2), (4773, 4778, 1), (4779, 4781, 2) };
        static readonly (int From, int To, int Times)[] OfSchool = { (291, 304, 1), (321, 336, 2), (353, 368, 3), (369, 384, 1), (401, 416, 2), (433, 448, 3), (577, 592, 3), (593, 656, 1), (657, 688, 2), (691, 692, 1), (693, 694, 2), (695, 696, 3), (701, 702, 1), (703, 704, 2), (705, 708, 3), (745, 762, 1), (763, 780, 2), (781, 798, 3), (835, 852, 1), (853, 870, 2), (871, 888, 3), (1825, 1860, 1), (1915, 1950, 1), (1951, 1986, 2), (2317, 2320, 1), (2321, 2322, 2), (2323, 2326, 1), (2327, 2328, 2), (2383, 2400, 1), (2401, 2418, 2), (2419, 2436, 3), (2491, 2508, 1), (2509, 2526, 2), (2527, 2544, 3), (3715, 3750, 1), (3805, 3840, 1), (3841, 3876, 2) };
        /// <summary>Times raised: what the game says (nothing: never) or, only in a build saved by an older version (-1), what its attributes tell. Not otherwise: a weapon that drops at the top level has the same ones as another raised up to it.</summary>
        public int Raised => Breaks >= 0 ? Breaks : Attrs.Where(a => a.Kind < 2).Select(a => (a.School ? OfSchool : Plain).FirstOrDefault(r => a.Id >= r.From && a.Id <= r.To).Times).DefaultIfEmpty(0).Max();
        /// <summary>How many times at least a weapon was raised, from how it looks: this season it changes the first and the second time, last season the third. The third time looks like the second.</summary>
        public static int BreaksSeen(int look) => look / 100000 != 73 && look / 100000 != 74 ? 0 : (look % 1000) switch { 141 => 1, 142 => 2, 62 => 3, _ => 0 };
        /// <summary>A weapon that can still be raised: of other players the game only says which one it is.</summary>
        public static bool CanRise(int slot, int gs) => slot == 200 && (gs % 100 == 20 || gs == 100);
        /// <summary>Attribute id, the roll inside its range (0..100), the kind (0 basic, 1 advanced, 2 reforged, 3 special), and the table (school or plain).</summary>
        public readonly List<(int Id, int Roll, int Kind, bool School)> Attrs = new();
    }

    List<MyPiece> myPieces; List<int> myEmblem; long mineOf;
    /// <summary>Your pieces and the factor items of your active emblem: from the game when you enter, else as saved the last time.</summary>
    public (List<MyPiece> Pieces, List<int> Emblem) MyBuild { get { lock (gate) { if (mineOf != me && me != 0) LoadMine(); return (myPieces, myEmblem); } } }
    /// <summary>Off in tests, so a recording does not overwrite your saved build.</summary>
    public static bool SaveMine = true;

    // One small file per character, so the build shows without entering the game again after the app restarts.
    static string MineFile(long u) => Path.Combine(MineFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo"), $"mi-equipo-{u}.txt");
    /// <summary>Test: another folder for these files.</summary>
    public static string MineFolder;

    (int Slot, int Id)[] wornNow; int wornLook;
    /// <summary>What you wear and how your weapon looks, as the game last said it: it only does when you change maps or a piece, so it is kept for when the app opens in between. Only yours, never other players'.</summary>
    public ((int Slot, int Id)[] Gear, int Look) MyWorn { get { lock (gate) { var p = MyBuild.Pieces; return (wornNow ?? p?.Select(x => (x.Slot, x.Config)).ToArray(), wornLook); } } }
    void KeepWorn(Entity e)
    {
        if (e.Gear is not { Length: > 0 }) return;
        if (mineOf != me) LoadMine();
        int look = e.WeaponLook != 0 ? e.WeaponLook : wornNow != null && wornNow.SequenceEqual(e.Gear) ? wornLook : 0;
        if (look == wornLook && wornNow != null && wornNow.SequenceEqual(e.Gear)) return;
        wornNow = e.Gear; wornLook = look; WriteMine();
    }
    /// <summary>Test: as if the app had just opened, only with what is saved.</summary>
    internal void ReloadMine() { lock (gate) LoadMine(); }

    void LoadMine()
    {
        mineOf = me; myPieces = null; myEmblem = null; wornNow = null; wornLook = 0;
        try
        {
            var f = MineFile(me); if (!File.Exists(f)) return;
            var pieces = new List<MyPiece>();
            foreach (var line in File.ReadAllLines(f))
            {
                var x = line.Split('\t');
                if (x[0] == "E") myEmblem = x.Skip(1).Where(v => v != "").Select(int.Parse).ToList();
                else if (x[0] == "G" && x.Length >= 3) { wornLook = int.Parse(x[1]); wornNow = x[2].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(g => g.Split(':')).Select(g => (int.Parse(g[0]), int.Parse(g[1]))).ToArray(); }
                else if (x[0] == "P" && x.Length >= 9)
                {
                    var p = new MyPiece { Slot = int.Parse(x[1]), Config = int.Parse(x[2]), Refine = int.Parse(x[3]), Perfection = int.Parse(x[4]), MaxPerfection = int.Parse(x[5]), Sigil = int.Parse(x[6]), SigilLevel = int.Parse(x[7]), Breaks = x.Length > 9 && int.TryParse(x[9], out int up) ? up : -1 };
                    foreach (var a in x[8].Split(',', StringSplitOptions.RemoveEmptyEntries)) { var q = a.Split(':'); p.Attrs.Add((int.Parse(q[0]), int.Parse(q[1]), int.Parse(q[2]), q[3] == "1")); }
                    pieces.Add(p);
                }
            }
            if (pieces.Count > 0) myPieces = pieces;
        }
        catch (Exception) { myPieces = null; myEmblem = null; wornNow = null; wornLook = 0; } // a damaged file is ignored: entering the game writes it again
    }

    void WriteMine()
    {
        if (!SaveMine || mineOf == 0 || myPieces == null && wornNow == null) return;
        try
        {
            var lines = (myPieces ?? new()).Select(p => string.Join("\t", "P", p.Slot, p.Config, p.Refine, p.Perfection, p.MaxPerfection, p.Sigil, p.SigilLevel, string.Join(",", p.Attrs.Select(a => $"{a.Id}:{a.Roll}:{a.Kind}:{(a.School ? 1 : 0)}")), p.Breaks)).ToList();
            if (wornNow != null) lines.Add($"G\t{wornLook}\t" + string.Join(",", wornNow.Select(g => $"{g.Slot}:{g.Id}")));
            if (myEmblem != null) lines.Add("E\t" + string.Join("\t", myEmblem));
            Directory.CreateDirectory(Path.GetDirectoryName(MineFile(mineOf))); File.WriteAllLines(MineFile(mineOf), lines);
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    const int EmblemFunction = 800522;

    void OnMyCharacter(ReadOnlySpan<byte> d) { try { ReadMine(d); } catch (InvalidDataException) { } } // a malformed part leaves the last good build
    void ReadMine(ReadOnlySpan<byte> d)
    {
        var items = new Dictionary<long, MyPiece>();
        List<MyPiece> pieces = null; List<int> emblem = null; long owner = me; ReadOnlySpan<byte> packages = default, modules = default;
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field == 1 && r.Num != 0) owner = (r.Num << 16) | 640; // the character id, as a player uuid
            else if (r.Field == 7) { packages = r.Payload; ReadItems(r.Payload, items); }
            else if (r.Field == 57) modules = r.Payload;
            else if (r.Field == 12) pieces = ReadEquip(r.Payload, items);
            else if (r.Field == 101) emblem = ReadEmblem(r.Payload);
        }
        if (pieces is { Count: > 0 }) myPieces = pieces;
        if (emblem != null) myEmblem = emblem;
        if (pieces is { Count: > 0 } || emblem != null) { if (mineOf != owner) { wornNow = null; wornLook = 0; } mineOf = owner; WriteMine(); }
        ReadModules(packages, modules, owner);
    }

    // ItemPackage: packages (map) -> Package.items (map) -> Item {1 uuid, 2 config, 10 equip attributes}. Only gear has field 10.
    static void ReadItems(ReadOnlySpan<byte> d, Dictionary<long, MyPiece> items)
    {
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field != 1) continue;
            var pack = Value(r.Payload);
            var q = new Pb(pack);
            while (q.Next())
            {
                if (q.Field != 4) continue;
                var it = new Pb(Value(q.Payload)); long uuid = 0; int config = 0; ReadOnlySpan<byte> attr = default;
                while (it.Next()) { if (it.Field == 1) uuid = it.Num; else if (it.Field == 2) config = (int)it.Num; else if (it.Field == 10) attr = it.Payload; }
                if (attr.Length == 0 || uuid == 0) continue;
                var p = new MyPiece { Config = config };
                var a = new Pb(attr);
                while (a.Next())
                    switch (a.Field)
                    {
                        case 7: p.Perfection = (int)a.Num; break;
                        case 18: p.Breaks = (int)a.Num; break;
                        case 15: p.MaxPerfection = (int)a.Num; break;
                        case 10: case 11: case 12: AddAttr(p, a.Payload, a.Field - 10, false); break;
                        case 17: { var s = new Pb(a.Payload); while (s.Next()) if (s.Field is >= 1 and <= 4) AddAttr(p, s.Payload, s.Field - 1, true); break; }
                    }
                items[uuid] = p;
            }
        }
    }

    static void AddAttr(MyPiece p, ReadOnlySpan<byte> entry, int kind, bool school)
    {
        var e = new Pb(entry); int id = 0, roll = 0;
        while (e.Next()) { if (e.Field == 1) id = (int)e.Num; else if (e.Field == 2) roll = (int)e.Num; }
        if (id != 0) p.Attrs.Add((id, roll, kind, school));
    }

    // A map entry {1 key, 2 value}: its value.
    static ReadOnlySpan<byte> Value(ReadOnlySpan<byte> entry) { var e = new Pb(entry); while (e.Next()) if (e.Field == 2) return e.Payload; return default; }

    // EquipList: 1 slots (slot -> {2 item uuid, 3 refine level}), 5 sigils (item uuid -> {1 sigil item, 2 level}).
    static List<MyPiece> ReadEquip(ReadOnlySpan<byte> d, Dictionary<long, MyPiece> items)
    {
        var bySlot = new List<(int Slot, long Uuid, int Refine)>(); var sigils = new Dictionary<long, (int Item, int Level)>();
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field == 1)
            {
                var v = new Pb(Value(r.Payload)); int slot = 0, refine = 0; long uuid = 0;
                while (v.Next()) { if (v.Field == 1) slot = (int)v.Num; else if (v.Field == 2) uuid = v.Num; else if (v.Field == 3) refine = (int)v.Num; }
                if (slot > 0 && uuid != 0) bySlot.Add((slot, uuid, refine));
            }
            else if (r.Field == 5)
            {
                var e = new Pb(r.Payload); long key = 0; ReadOnlySpan<byte> val = default;
                while (e.Next()) { if (e.Field == 1) key = e.Num; else if (e.Field == 2) val = e.Payload; }
                var v = new Pb(val); int item = 0, level = 0;
                while (v.Next()) { if (v.Field == 1) item = (int)v.Num; else if (v.Field == 2) level = (int)v.Num; }
                if (key != 0 && item != 0) sigils[key] = (item, level);
            }
        }
        var list = new List<MyPiece>();
        foreach (var (slot, uuid, refine) in bySlot.OrderBy(x => x.Slot))
        {
            if (!items.TryGetValue(uuid, out var p)) continue;
            p.Slot = slot; p.Refine = refine;
            if (sigils.TryGetValue(uuid, out var s)) { p.Sigil = s.Item; p.SigilLevel = s.Level; }
            list.Add(p);
        }
        return list;
    }

    // Season emblem: season -> function -> {1 areas (template -> {2 middle nodes (-> {1 item}), 5 active}), 2 active templates}.
    // The latest season with an emblem; the factors are the items of its active areas.
    static List<int> ReadEmblem(ReadOnlySpan<byte> d)
    {
        int bestSeason = -1; List<int> best = null;
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field != 1) continue;
            var e = new Pb(r.Payload); int season = 0; ReadOnlySpan<byte> line = default;
            while (e.Next()) { if (e.Field == 1) season = (int)e.Num; else if (e.Field == 2) line = e.Payload; }
            var l = new Pb(line);
            while (l.Next())
            {
                if (l.Field != 1) continue;
                var f = new Pb(l.Payload); int func = 0; ReadOnlySpan<byte> sub = default;
                while (f.Next()) { if (f.Field == 1) func = (int)f.Num; else if (f.Field == 2) sub = f.Payload; }
                if (func != EmblemFunction || season < bestSeason) continue;
                var active = new HashSet<int>(); var areas = new List<(int Tpl, bool Active, List<int> Items)>();
                var s = new Pb(sub);
                while (s.Next())
                {
                    if (s.Field == 2)
                    {
                        if (s.Payload.Length > 0) { int p = 0; while (p < s.Payload.Length) active.Add((int)Pb.Varint(s.Payload, ref p)); }
                        else active.Add((int)s.Num);
                    }
                    else if (s.Field == 1)
                    {
                        var ae = new Pb(s.Payload); int tpl = 0; ReadOnlySpan<byte> area = default;
                        while (ae.Next()) { if (ae.Field == 1) tpl = (int)ae.Num; else if (ae.Field == 2) area = ae.Payload; }
                        var a = new Pb(area); bool on = false; var its = new List<int>();
                        while (a.Next())
                        {
                            if (a.Field == 5) on = a.Num != 0;
                            else if (a.Field == 2) { var n = new Pb(Value(a.Payload)); while (n.Next()) if (n.Field == 1 && n.Num != 0) its.Add((int)n.Num); }
                        }
                        areas.Add((tpl, on, its));
                    }
                }
                if (areas.Count == 0) continue;
                var items = areas.Where(x => active.Count > 0 ? active.Contains(x.Tpl) : x.Active).SelectMany(x => x.Items).ToList();
                bestSeason = season; best = items;
            }
        }
        return best;
    }
}
