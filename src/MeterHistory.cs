using System.Globalization;
using System.IO;
using System.Text;

namespace LalaOverlay;

/// <summary>
/// Past fights, saved on disk (one text file per day), never kept in memory: only the list of fights is read when the page asks for it,
/// and a fight's numbers only when it is opened. Each fight starts with its format version: an update that changes the format
/// skips the fights it does not understand instead of breaking.
/// </summary>
public static partial class MeterHistory
{
    public const string Format = "v1";
    public static string FolderOverride;
    public static string Folder => FolderOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "peleas");
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    /// <summary>A saved fight. Scene: where (0 unknown); Killed: 1 the boss died, 0 it did not, -1 no boss; Life: boss life at the end (-1 unknown).</summary>
    public record Entry(string File, long Offset, DateTime When, double Seconds, string Boss, long Total, double Dps, string Top)
    {
        public bool Raid; public int Scene, Master, Killed = -1, Deaths, Players; public double Life = -1; public long MyDamage; public string MyName = "", Names = ""; // Names: everybody in it, in lower case, to search
        /// <summary>The share of the data that was missing (0: complete), since when and how many times.</summary>
        public double Missing, MissedFrom; public int Gaps;
    }

    static string Clean(string s) => (s ?? "").Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');

    static readonly object writing = new(); // two fights that end together are saved one after the other
    /// <summary>Writes a finished fight at the end of today's file.</summary>
    public static void Save(Meter m, Meter.Fight f, long me)
    {
        try
        {
            long total = f.Total(Meter.All); if (total <= 0) return;
            double secs = f.Seconds(Meter.All, f.Last);
            string boss = f.BossUuid != 0 ? m.MonsterName(f.Targets[f.BossUuid].Id) : "";
            var s = new StringBuilder();
            s.Append("F|").Append(Format).Append('|').Append(f.When.ToString("s", Inv)).Append('|').Append(secs.ToString("0.0", Inv)).Append('|').Append(Clean(boss)).Append('|').Append(total)
             .Append('|').Append(f.Seconds(Meter.BossesAndElites, f.Last).ToString("0.0", Inv)).Append('|').Append(f.Seconds(Meter.Bosses, f.Last).ToString("0.0", Inv))
             .Append('|').Append(f.Scene ?? 0).Append('|').Append(f.BossUuid == 0 ? -1 : f.BossKilled ? 1 : 0).Append('|').Append(f.BossLife.ToString("0.####", Inv)).Append('|').Append(f.Raid ? 1 : 0).Append('|').Append(f.Incomplete ? f.Missing.ToString("0.####", Inv) : "0").Append('|').Append(f.MissedFrom.ToString("0.0", Inv)).Append('|').Append(f.Gaps).Append('|').Append(f.Master).Append('\n');
            var more = new StringBuilder(); var foes = FoesKept(f); int nth = 0; // the rest, compressed in one line at the end
            foreach (var p in f.People.Values.Where(p => p.Damage[0] > 0 || p.Heal > 0 || p.Taken > 0).OrderByDescending(p => p.Damage[0]))
            {
                s.Append("P|").Append(Clean(p.Name)).Append('|').Append(p.Class).Append('|').Append(p.Power).Append('|').Append(p.Damage[0]).Append('|').Append(p.Damage[1]).Append('|').Append(p.Damage[2])
                 .Append('|').Append(p.Heal).Append('|').Append(p.Taken).Append('|').Append(p.Deaths).Append('|').Append(p.Hits).Append('|').Append(p.Crits).Append('|').Append(p.Lucky).Append('|').Append(p.Max)
                 .Append('|').Append(p.Active.ToString("0.0", Inv)).Append('|').Append(p.Uuid == me ? 1 : 0).Append('|').Append(p.Mate ? 1 : 0)
                 .Append('|').Append(p.Group).Append('|').Append(p.TakenHits).Append('|').Append(p.TakenMax).Append('|').Append(p.TakenCrits).Append('|').Append(p.Blocks).Append('|').Append(p.Shield).Append('|').Append(p.Healed).Append('|').Append(p.Season).Append('\n');
                Detail(more, p, nth, SaveHits(p, nth, secs)); SaveAgainst(more, f, p, foes); nth++;
                // Damage every 2 seconds, for the chart.
                if (p.PerSecond.Count > 0)
                {
                    s.Append("C");
                    for (int i = 0; i < p.PerSecond.Count; i += 2) s.Append('|').Append(p.PerSecond[i] + (i + 1 < p.PerSecond.Count ? p.PerSecond[i + 1] : 0));
                    s.Append('\n');
                }
                foreach (var k in p.Skills.Values.Where(k => k.Damage[0] > 0 || k.Heal > 0).OrderByDescending(k => k.Damage[0] + k.Heal).Take(25))
                    s.Append("S|").Append(k.Id).Append('|').Append(k.Buff ? 1 : 0).Append('|').Append(k.Damage[0]).Append('|').Append(k.Damage[1]).Append('|').Append(k.Damage[2]).Append('|').Append(k.Heal)
                     .Append('|').Append(k.Hits).Append('|').Append(k.Crits).Append('|').Append(k.Lucky).Append('|').Append(k.Max).Append('\n');
            }
            FightDetail(more, f); SaveFoes(more, f, foes);
            s.Append("Z|").Append(Pack(more.ToString())).Append('\n').Append('\n');
            Directory.CreateDirectory(Folder);
            lock (writing) File.AppendAllText(Path.Combine(Folder, f.When.ToString("yyyy-MM-dd", Inv) + ".txt"), s.ToString());
        }
        catch { }
    }

    /// <summary>The saved fights, newest first: only their first line is read.</summary>
    public static List<Entry> List(int most = 300)
    {
        var all = new List<Entry>();
        try
        {
            if (!Directory.Exists(Folder)) return all;
            foreach (var file in Directory.GetFiles(Folder, "*.txt").OrderByDescending(x => x))
            {
                using var r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), Encoding.UTF8); // does not stop a fight from being saved meanwhile
                long at = 0; string top = null; Entry open = null;
                var found = new List<Entry>();
                for (string l; (l = r.ReadLine()) != null;)
                {
                    long here = at; at += Encoding.UTF8.GetByteCount(l) + 1;
                    if (l.StartsWith("Z|", StringComparison.Ordinal)) continue; // the long line: nothing of it goes in the list
                    var p = l.Split('|');
                    if (p[0] == "F")
                    {
                        if (open != null) found.Add(open with { Top = top ?? "" }); open = null; top = null;
                        if (p.Length >= 6 && p[1] == Format && DateTime.TryParse(p[2], Inv, DateTimeStyles.None, out var w) && double.TryParse(p[3], NumberStyles.Float, Inv, out double secs) && long.TryParse(p[5], out long tot))
                        {
                            open = new(file, here, w, secs, p[4], tot, tot / Math.Max(1, secs), "");
                            if (p.Length > 10) { open.Scene = int.TryParse(p[8], out int sc) ? sc : 0; open.Killed = int.TryParse(p[9], out int k) ? k : -1; open.Life = double.TryParse(p[10], NumberStyles.Float, Inv, out double lf) ? lf : -1; open.Raid = p.Length > 11 && p[11] == "1"; }
                            if (p.Length > 14) { open.Missing = double.TryParse(p[12], NumberStyles.Float, Inv, out double ms) ? ms : 0; open.MissedFrom = double.TryParse(p[13], NumberStyles.Float, Inv, out double mf) ? mf : 0; open.Gaps = int.TryParse(p[14], out int mg) ? mg : 0; }
                            if (p.Length > 15) open.Master = int.TryParse(p[15], out int ml) ? ml : 0;
                        }
                    }
                    else if (p[0] == "P" && open != null && p.Length > 1)
                    {
                        top ??= p[1]; open.Players++; open.Names += p[1].ToLowerInvariant() + "\n";
                        if (p.Length >= 17) { if (int.TryParse(p[9], out int dd)) open.Deaths += dd; if (p[15] == "1") { open.MyDamage = long.TryParse(p[4], out long md) ? md : 0; open.MyName = p[1]; } }
                    }
                }
                if (open != null) found.Add(open with { Top = top ?? "" });
                found.Reverse(); all.AddRange(found);
                if (all.Count >= most) break;
            }
        }
        catch { }
        return all.Take(most).ToList();
    }

    /// <summary>Reads one saved fight back, to look at it in the meter.</summary>
    public static Meter.Fight Load(Entry e, bool light = false) // light: without the long line, which holds everything but the totals and the skills
    {
        try
        {
            using var fs = new FileStream(e.File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            fs.Seek(e.Offset, SeekOrigin.Begin);
            using var r = new StreamReader(fs, Encoding.UTF8);
            var head = r.ReadLine()?.Split('|'); if (head == null || head[0] != "F" || head[1] != Format) return null;
            double D(string s) => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : 0;
            long L(string s) => long.TryParse(s, out long v) ? v : 0;
            var f = new Meter.Fight { Start = 0, Last = D(head[3]), Ended = true, When = e.When, Step = 2, BossLife = e.Life, Scene = e.Scene == 0 ? null : e.Scene, Master = e.Master, Raid = e.Raid, SavedMissing = e.Missing, MissedFrom = e.MissedFrom, Gaps = e.Gaps }; var order = new List<Meter.Fighter>();
            if (head.Length > 7) { f.From[1] = 0; f.To[1] = D(head[6]); f.From[2] = 0; f.To[2] = D(head[7]); }
            Meter.Fighter p = null; long n = 1;
            for (string l; (l = r.ReadLine()) != null && l != "";)
            {
                var x = l.Split('|');
                if (x[0] == "P" && x.Length >= 17)
                {
                    p = new Meter.Fighter { Uuid = x[15] == "1" ? -1 : n++, Name = x[1], Class = (int)L(x[2]), Power = L(x[3]), Heal = L(x[7]), Taken = L(x[8]), Deaths = L(x[9]), Hits = L(x[10]), Crits = L(x[11]), Lucky = L(x[12]), Max = L(x[13]), Active = D(x[14]), Mate = x[16] == "1" };
                    p.Damage[0] = L(x[4]); p.Damage[1] = L(x[5]); p.Damage[2] = L(x[6]);
                    if (x.Length >= 24) { p.Group = (int)L(x[17]); p.TakenHits = L(x[18]); p.TakenMax = L(x[19]); p.TakenCrits = L(x[20]); p.Blocks = L(x[21]); p.Shield = L(x[22]); p.Healed = L(x[23]); }
                    if (x.Length >= 25) p.Season = L(x[24]);
                    f.People[p.Uuid] = p; order.Add(p);
                }
                else if (x[0] == "Z" && x.Length > 1) { if (light) continue; ReadDetail(Unpack(x[1]), f, order); }
                else if (x[0] == "C" && p != null) { for (int i = 1; i < x.Length; i++) p.PerSecond.Add(L(x[i])); }
                else if (x[0] == "S" && x.Length >= 11 && p != null)
                {
                    var k = new Meter.Skill { Id = (int)L(x[1]), Buff = x[2] == "1", Heal = L(x[6]), Hits = L(x[7]), Crits = L(x[8]), Lucky = L(x[9]), Max = L(x[10]) };
                    k.Damage[0] = L(x[3]); k.Damage[1] = L(x[4]); k.Damage[2] = L(x[5]);
                    p.Skills[k.Id] = k;
                }
            }
            f.Saved = e.Boss;
            return f;
        }
        catch { return null; }
    }

    const string Hidden = "x1"; // a deleted fight: the same length as Format, so nothing else moves and it can be brought back
    static string Bin => Path.Combine(Folder, "borradas"); // the days with deleted fights, to take them out of the disk
    /// <summary>Deletes these fights (or brings them back). They leave the lists at once, and the disk the next time Lala opens (<see cref="Sweep"/>).</summary>
    public static int Hide(IEnumerable<Entry> fights, bool back = false)
    {
        int done = 0; byte[] from = Encoding.ASCII.GetBytes("F|" + (back ? Hidden : Format) + "|"), to = Encoding.ASCII.GetBytes("F|" + (back ? Format : Hidden) + "|");
        lock (writing)
            foreach (var g in fights.GroupBy(e => e.File))
                try
                {
                    if (!back) File.AppendAllText(Bin, Path.GetFileName(g.Key) + "\n"); // before: a day noted for nothing does no harm
                    using var fs = new FileStream(g.Key, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite); var now = new byte[from.Length];
                    foreach (var e in g) { fs.Position = e.Offset; if (fs.ReadAtLeast(now, now.Length, false) < now.Length || !now.SequenceEqual(from)) continue; fs.Position = e.Offset; fs.Write(to); done++; }
                }
                catch { }
        return done;
    }

    /// <summary>On opening: takes the deleted fights out of the disk, with their reports. Each day is written apart first, so a failure leaves it as it was.</summary>
    public static void Sweep()
    {
        lock (writing)
            try
            {
                if (!File.Exists(Bin)) return;
                foreach (string name in File.ReadAllLines(Bin).Distinct())
                {
                    string file = Path.Combine(Folder, name), fresh = file + ".nuevo"; if (name != Path.GetFileName(name) || !name.EndsWith(".txt") || !File.Exists(file)) continue;
                    bool drop = false, any = false; var gone = new List<string>();
                    using (var r = new StreamReader(file, Encoding.UTF8)) using (var w = new StreamWriter(fresh, false, new UTF8Encoding(false)) { NewLine = "\n" })
                        for (string l; (l = r.ReadLine()) != null;)
                        {
                            if (l.StartsWith("F|", StringComparison.Ordinal)) { drop = l.StartsWith("F|" + Hidden + "|", StringComparison.Ordinal); if (drop) gone.Add(l.Split('|')[2]); else any = true; }
                            if (!drop) w.WriteLine(l);
                        }
                    if (gone.Count == 0) { File.Delete(fresh); continue; }
                    if (any) File.Move(fresh, file, true); else { File.Delete(fresh); File.Delete(file); }
                    foreach (string s in gone) if (DateTime.TryParse(s, Inv, DateTimeStyles.None, out var when)) Trouble.Forget(when);
                }
                File.Delete(Bin);
            }
            catch { }
    }

    /// <summary>How much the saved fights take on disk.</summary>
    public static (int Days, long Bytes) Size()
    {
        try { if (!Directory.Exists(Folder)) return (0, 0); var fs = Directory.GetFiles(Folder, "*.txt"); return (fs.Length, fs.Sum(x => new FileInfo(x).Length)); }
        catch { return (0, 0); }
    }

    /// <summary>How many saved days <see cref="Forget"/> would delete.</summary>
    public static int Older(int days)
    {
        try { return !Directory.Exists(Folder) ? 0 : Directory.GetFiles(Folder, "????-??-??.txt").Count(file => days == 0 || DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file), "yyyy-MM-dd", Inv, DateTimeStyles.None, out var d) && d < DateTime.Today.AddDays(-days)); }
        catch { return 0; }
    }

    /// <summary>Deletes the days older than <paramref name="days"/> (0: all of them). Only this folder's day files.</summary>
    public static int Forget(int days)
    {
        int gone = 0;
        try
        {
            if (!Directory.Exists(Folder)) return 0;
            var limit = DateTime.Today.AddDays(-days);
            foreach (var file in Directory.GetFiles(Folder, "????-??-??.txt"))
                if (days == 0 || DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file), "yyyy-MM-dd", Inv, DateTimeStyles.None, out var d) && d < limit) { File.Delete(file); gone++; }
            string reports = Path.Combine(Folder, "informes"); // the reports of those days go with them
            if (Directory.Exists(reports)) foreach (var file in Directory.GetFiles(reports, "????-??-??_*.txt"))
                if (days == 0 || DateTime.TryParseExact(Path.GetFileName(file)[..10], "yyyy-MM-dd", Inv, DateTimeStyles.None, out var r) && r < limit) File.Delete(file);
            Outbox.Forget(days);
        }
        catch { }
        return gone;
    }
}
