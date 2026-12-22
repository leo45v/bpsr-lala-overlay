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
        public int Slot, Config, Refine, Perfection, MaxPerfection, Sigil, SigilLevel;
        /// <summary>Attribute id, the roll inside its range (0..100), the kind (0 basic, 1 advanced, 2 reforged, 3 special), and the table (school or plain).</summary>
        public readonly List<(int Id, int Roll, int Kind, bool School)> Attrs = new();
    }

    List<MyPiece> myPieces; List<int> myEmblem; long mineOf;
    /// <summary>Your pieces and the factor items of your active emblem: from the game when you enter, else as saved the last time.</summary>
    public (List<MyPiece> Pieces, List<int> Emblem) MyBuild { get { lock (gate) { if (mineOf != me && me != 0) LoadMine(); return (myPieces, myEmblem); } } }
    /// <summary>Off in tests, so a recording does not overwrite your saved build.</summary>
    public static bool SaveMine = true;

    // One small file per character, so the build shows without entering the game again after the app restarts.
    static string MineFile(long u) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", $"mi-equipo-{u}.txt");

    void LoadMine()
    {
        mineOf = me; myPieces = null; myEmblem = null;
        try
        {
            var f = MineFile(me); if (!File.Exists(f)) return;
            var pieces = new List<MyPiece>();
            foreach (var line in File.ReadAllLines(f))
            {
                var x = line.Split('\t');
                if (x[0] == "E") myEmblem = x.Skip(1).Where(v => v != "").Select(int.Parse).ToList();
                else if (x[0] == "P" && x.Length >= 9)
                {
                    var p = new MyPiece { Slot = int.Parse(x[1]), Config = int.Parse(x[2]), Refine = int.Parse(x[3]), Perfection = int.Parse(x[4]), MaxPerfection = int.Parse(x[5]), Sigil = int.Parse(x[6]), SigilLevel = int.Parse(x[7]) };
                    foreach (var a in x[8].Split(',', StringSplitOptions.RemoveEmptyEntries)) { var q = a.Split(':'); p.Attrs.Add((int.Parse(q[0]), int.Parse(q[1]), int.Parse(q[2]), q[3] == "1")); }
                    pieces.Add(p);
                }
            }
            if (pieces.Count > 0) myPieces = pieces;
        }
        catch (Exception) { myPieces = null; myEmblem = null; } // a damaged file is ignored: entering the game writes it again
    }

    void WriteMine()
    {
        if (!SaveMine || mineOf == 0 || myPieces == null) return;
        try
        {
            var lines = myPieces.Select(p => string.Join("\t", "P", p.Slot, p.Config, p.Refine, p.Perfection, p.MaxPerfection, p.Sigil, p.SigilLevel, string.Join(",", p.Attrs.Select(a => $"{a.Id}:{a.Roll}:{a.Kind}:{(a.School ? 1 : 0)}")))).ToList();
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
        List<MyPiece> pieces = null; List<int> emblem = null; long owner = me;
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field == 1 && r.Num != 0) owner = (r.Num << 16) | 640; // the character id, as a player uuid
            else if (r.Field == 7) ReadItems(r.Payload, items);
            else if (r.Field == 12) pieces = ReadEquip(r.Payload, items);
            else if (r.Field == 101) emblem = ReadEmblem(r.Payload);
        }
        if (pieces is { Count: > 0 }) myPieces = pieces;
        if (emblem != null) myEmblem = emblem;
        if (pieces is { Count: > 0 } || emblem != null) { mineOf = owner; WriteMine(); }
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
