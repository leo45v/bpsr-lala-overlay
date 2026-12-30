using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Bars and presets as a code to copy and paste. It says what is on each bar, how it looks and where it goes (as a part of the screen, for any size of it).
/// It never takes names of players, and what comes in a code is checked: pictures and names come from this program's own lists.
/// </summary>
public static class Sharing
{
    public const string Mark = "LALA1-";
    public const int MaxBars = 6, MaxItems = 18, MaxPresets = 5;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    /// <summary>What a code brings: a whole preset, or one bar.</summary>
    public record Found(int Class, int Spec, string Name, bool Whole, List<Tracking.Bar> Bars) { public int Things => Bars.Sum(b => b.Items.Count); }

    public static Tracking.Bar Copy(Tracking.Bar b) { var l = new List<Tracking.Bar>(); Tracking.Bar at = null; foreach (var x in Tracking.Lines(b)) Tracking.ReadBar(x, l, ref at); return l[0]; }

    public static string Write(int cls, Tracking.Preset from, Tracking.Bar only, Catalog names, double sw, double sh)
    {
        var o = new List<string> { $"H;{cls};{from.Spec};{(only == null ? 1 : 0)};{from.Name}" };
        foreach (var b0 in only != null ? new List<Tracking.Bar> { only } : from.Bars)
        {
            if (b0.Items.Count == 0) continue;
            var b = Copy(b0); b.Only = ""; b.Visible = true;
            if (double.IsFinite(b.Left) && double.IsFinite(b.Top)) { b.Left = Math.Round(b.Left / sw * 10000); b.Top = Math.Round(b.Top / sh * 10000); } else b.Left = b.Top = double.NaN;
            b.Zoom = Math.Round(b.Zoom, 2); b.Opacity = Math.Round(b.Opacity, 2); b.Size = Math.Round(b.Size); b.Spacing = Math.Round(b.Spacing);
            foreach (var i in b.Items) { i.Icon = ""; if (i.Own != "" && !names.HasPicture(i.Own)) i.Own = ""; if (Known(names, i.Kind, i.Id, out _, out _)) i.Name = ""; }
            o.AddRange(Tracking.Lines(b).Select(l => l.StartsWith("I;") ? l.TrimEnd(';') : l));
        }
        var raw = Encoding.UTF8.GetBytes(string.Join("\n", o)); using var m = new MemoryStream();
        using (var z = new BrotliStream(m, CompressionLevel.SmallestSize, true)) z.Write(raw);
        return Mark + Text(m.ToArray().Concat(Check(m.ToArray())).ToArray());
    }
    static string Text(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    static byte[] Check(byte[] b) { uint h = 2166136261; foreach (var x in b) h = (h ^ x) * 16777619; h ^= h >> 15; return new[] { (byte)h, (byte)(h >> 8), (byte)(h >> 16) }; }
    static bool Known(Catalog c, char kind, int id, out string name, out string icon)
    {
        name = icon = ""; if (c == null) return false;
        if (kind == 'S') { var s = c.Skills.FirstOrDefault(x => x.Id == id); if (s == null) return false; name = s.Name; icon = s.Icon; return true; }
        if (!c.BuffNames.TryGetValue(id, out name)) { name = ""; return false; }
        icon = c.BuffIcons.GetValueOrDefault(id, ""); return true;
    }

    /// <summary>Is there something like a code in this text.</summary>
    public static bool Looks(string s) => s != null && s.Length < 200000 && Regex.IsMatch(s, @"LALA\d+-", RegexOptions.IgnoreCase);
    /// <summary>Reads a code, alone or in the middle of a message. Null, and why, if it cannot.</summary>
    public static Found Read(string s, Catalog names, double sw, double sh, out string why)
    {
        why = null; if (string.IsNullOrWhiteSpace(s)) return null;
        var m = s.Length > 200000 ? Match.Empty : Regex.Match(s, @"LALA(\d+)-", RegexOptions.IgnoreCase);
        if (!m.Success) { why = T("Esto no es un código de Lala. Empieza con LALA1-", "This is not a Lala code. They start with LALA1-"); return null; }
        if (m.Groups[1].Value != "1") { why = T("Este código es de una Lala más nueva. Actualiza la tuya para usarlo.", "This code is from a newer Lala. Update yours to use it."); return null; }
        var rest = s[(m.Index + m.Length)..]; var bytes = Whole(Regex.Match(rest, @"^[\w-]+", RegexOptions.ECMAScript).Value) ?? Whole(Regex.Match(rest, @"^[\w\s-]+", RegexOptions.ECMAScript).Value); // a chat may cut it in lines
        string bad = T("Este código está cortado o mal copiado. Pide que te lo copien de nuevo.", "This code is cut or badly copied. Ask for it again.");
        if (bytes == null) { why = bad; return null; }
        try
        {
            using var z = new BrotliStream(new MemoryStream(bytes), CompressionMode.Decompress); var all = new byte[65536]; int n = 0; for (int r; n < all.Length && (r = z.Read(all, n, all.Length - n)) > 0;) n += r;
            if (n == all.Length) { why = bad; return null; }
            var lines = Encoding.UTF8.GetString(all, 0, n).Split('\n'); var h = lines[0].Split(';', 5);
            if (h.Length < 5 || h[0] != "H" || !int.TryParse(h[1], out int cls) || !(cls == Tracking.General || App.Classes.Any(c => c.Id == cls))) { why = bad; return null; }
            int spec = int.TryParse(h[2], out int sp) && Talents.Specs.Any(x => x.Id == sp && x.Class == cls) ? sp : 0;
            var bars = new List<Tracking.Bar>(); Tracking.Bar at = null; foreach (var l in lines.Skip(1)) Tracking.ReadBar(l, bars, ref at);
            foreach (var b in bars) Clean(b, names, sw, sh);
            bars.RemoveAll(b => b.Items.Count == 0); if (bars.Count > MaxBars) bars.RemoveRange(MaxBars, bars.Count - MaxBars);
            if (bars.Count == 0) { why = bad; return null; }
            return new(cls, spec, Language.Saved(Short(h[4], T("Importado", "Imported"))), h[3] == "1", bars);
        }
        catch { why = bad; return null; }
    }
    static byte[] Whole(string s)
    {
        s = Regex.Replace(s, @"\s", "").Replace('-', '+').Replace('_', '/'); if (s.Length < 8 || s.Length % 4 == 1) return null;
        try { var b = Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '=')); var body = b[..^3]; return Check(body).AsSpan().SequenceEqual(b.AsSpan(b.Length - 3)) ? body : null; } catch { return null; }
    }
    static string Short(string s, string none) { s = new string((s ?? "").Where(c => !char.IsControl(c) && c != ';').ToArray()).Trim(); return s == "" ? none : s.Length > 40 ? s[..40] : s; }
    static void Clean(Tracking.Bar b, Catalog names, double sw, double sh)
    {
        double Fine(double v, double lo, double hi, double none) => double.IsFinite(v) ? Math.Clamp(v, lo, hi) : none;
        b.Name = Language.Saved(Short(b.Name, "Buffs")); b.Only = ""; b.Tracks = Math.Clamp(b.Tracks, 0, 3); b.Size = Fine(b.Size, 20, 80, 40); b.Spacing = Fine(b.Spacing, 0, 24, 4); b.Opacity = Fine(b.Opacity, .2, 1, 1); b.Zoom = Fine(b.Zoom, .5, 2.5, 1);
        if (double.IsFinite(b.Left) && double.IsFinite(b.Top)) { b.Left = Math.Clamp(Math.Round(b.Left / 10000 * sw), 0, sw - 80); b.Top = Math.Clamp(Math.Round(b.Top / 10000 * sh), 0, sh - 60); } else b.Left = b.Top = double.NaN;
        b.Items = b.Items.Where(i => i.Id > 0).DistinctBy(i => (i.Kind, i.Id)).Take(MaxItems).ToList();
        foreach (var i in b.Items)
        {
            i.Name = Known(names, i.Kind, i.Id, out var n, out var icon) ? n : Short(i.Name, $"{i.Id}"); i.Icon = icon; if (i.Own != "" && names?.HasPicture(i.Own) != true) i.Own = ""; if (i.Alias != "") i.Alias = Language.Saved(Short(i.Alias, ""));
            i.Charges = Math.Clamp(i.Charges, 1, 999); i.WarnBefore = Math.Clamp(i.WarnBefore, i.Id == Sigils.Id ? -1 : 0, 60);
        }
    }

    // ---- What to do with it: nothing of yours is replaced. ----

    static bool Same(Tracking.Item a, Tracking.Item b) => a.Kind == b.Kind && a.Id == b.Id;
    static bool Alike(Tracking.Bar a, Tracking.Bar b)
    {
        if ((a.Tracks == 3) != (b.Tracks == 3)) return false;
        int both = a.Items.Count(x => b.Items.Any(y => Same(x, y))); return both > 0 && both * 2 >= (a.Name == b.Name ? Math.Min(a.Items.Count, b.Items.Count) : Math.Max(a.Items.Count, b.Items.Count));
    }
    /// <summary>For each bar of the code, which of these is the same one (-1: none).</summary>
    static int[] Pair(List<Tracking.Bar> code, List<Tracking.Bar> mine)
    {
        var pairs = Enumerable.Repeat(-1, code.Count).ToArray();
        foreach (var (i, j, _) in code.SelectMany((c, i) => mine.Select((m, j) => (i, j, How: Alike(c, m) ? c.Items.Count(x => m.Items.Any(y => Same(x, y))) * 2 + (c.Name == m.Name ? 1 : 0) : 0))).Where(x => x.How > 0).OrderByDescending(x => x.How))
            if (pairs[i] < 0 && !pairs.Contains(j)) pairs[i] = j;
        return pairs;
    }
    /// <summary>Your preset most like the code (-1: none is), and how many buffs and skills it lacks.</summary>
    public static (int Preset, int Lacks) Nearest(Found f, Tracking.Profile mine, int open)
    {
        int best = -1, how = 0, lacks = 0;
        for (int k = 0; k < mine.Presets.Count; k++)
        {
            if (!f.Whole && k != open) continue;
            var pairs = Pair(f.Bars, mine.Presets[k].Bars); int n = pairs.Count(p => p >= 0); if (n == 0 || n * 2 < f.Bars.Count) continue;
            int less = f.Bars.Select((b, i) => pairs[i] < 0 ? b.Items.Count : b.Items.Count(x => !mine.Presets[k].Bars[pairs[i]].Items.Any(y => Same(x, y)))).Sum(), points = n * 1000 - less * 4 + (k == open ? 1 : 0);
            if (best < 0 || points > how) { best = k; how = points; lacks = less; }
        }
        return (best, lacks);
    }
    /// <summary>A bar of the code as it will come in: with or without its look (and alerts) and its place.</summary>
    static Tracking.Bar Coming(Tracking.Bar b, bool look, bool place)
    {
        var c = Copy(b); if (!look) { c = new Tracking.Bar { Name = c.Name, Tracks = c.Tracks, Left = c.Left, Top = c.Top, Items = c.Items }; foreach (var i in c.Items) { i.Own = ""; i.OnGain = i.OnReady = i.SayBefore = false; if (i.Id != Sigils.Id) { i.OnLoss = false; i.WarnBefore = 0; } } }
        if (!place) { c.Left = c.Top = double.NaN; c.Zoom = 1; }
        return c;
    }
    /// <summary>Your bars with what they lack added (yours keep their look and place), and how many things did not fit.</summary>
    public static (List<Tracking.Bar> Bars, int Left) Add(Found f, List<Tracking.Bar> mine, bool look, bool place, bool separate = false, ISet<int> skip = null)
    {
        var o = mine.Select(Copy).ToList(); if (o.Count == 1 && o[0].Items.Count == 0) o.Clear();
        var pairs = separate ? Enumerable.Repeat(-1, f.Bars.Count).ToArray() : Pair(f.Bars, o); int out_ = 0, had = o.Count;
        for (int i = 0; i < f.Bars.Count; i++)
        {
            if (skip?.Contains(i) == true) continue; // the others keep the pair they had
            if (pairs[i] >= 0 && pairs[i] < had)
            {
                var to = o[pairs[i]];
                foreach (var x in Coming(f.Bars[i], look, place).Items) { if (to.Items.Any(y => Same(x, y))) continue; if (to.Items.Count >= MaxItems) { out_++; continue; } to.Items.Add(x); if (to.Tracks == (x.IsSkill ? 1 : 0)) to.Tracks = 2; }
            }
            else if (o.Count >= MaxBars) out_ += f.Bars[i].Items.Count;
            else { var c = Coming(f.Bars[i], look, place); if (o.Any(b => b.Name == c.Name)) { int n = 2; while (o.Any(b => b.Name == $"{c.Name} {n}")) n++; c.Name += $" {n}"; } o.Add(c); }
        }
        return (o, out_);
    }
    /// <summary>For each bar of the code, which of yours it goes with (-1: none) and what that one lacks.</summary>
    public static List<(int Yours, List<Tracking.Item> Lacks)> Missing(Found f, List<Tracking.Bar> mine) { var p = Pair(f.Bars, mine); return f.Bars.Select((b, i) => (p[i], p[i] < 0 ? b.Items.ToList() : b.Items.Where(x => !mine[p[i]].Items.Any(y => Same(x, y))).ToList())).ToList(); }
    public static List<Tracking.Bar> Fresh(Found f, bool look, bool place, ISet<int> skip = null) => f.Bars.Where((_, i) => skip?.Contains(i) != true).Select(b => Coming(b, look, place)).ToList();
    public static string FreeName(string name, List<Tracking.Preset> l) { if (l.All(p => p.Name != name)) return name; int n = 2; while (l.Any(p => p.Name == $"{name} {n}")) n++; return $"{name} {n}"; }

    /// <summary>Test: codes of a settings file, good, cut, changed and repeated.</summary>
    public static void Test(string settings, string output)
    {
        var s = new StringBuilder(); int wrong = 0; void Ok(string what, bool ok) { s.AppendLine((ok ? "ok    " : "WRONG ") + what); if (!ok) wrong++; }
        var names = Catalog.Read(); Tracking.Load(File.ReadAllLines(settings)); Ok("the file is written as it was", Tracking.All().SequenceEqual(File.ReadAllLines(settings))); File.WriteAllText(output + ".code", Write(Tracking.LastClass, Tracking.ProfileOf(Tracking.LastClass).Now, null, names, 1920, 1080)); File.WriteAllText(output + ".one", Write(Tracking.LastClass, Tracking.ProfileOf(Tracking.LastClass).Now, Tracking.ProfileOf(Tracking.LastClass).Now.Bars[0], names, 1920, 1080)); string Say(IEnumerable<Tracking.Bar> l) => string.Join("\n", l.SelectMany(Tracking.Lines));
        { // the other language and back: the names of this program change, and nothing is lost
            var one = Tracking.All(); Language.English = !Language.English; Tracking.NameOwn(); File.WriteAllLines(output + ".other", Tracking.All()); Language.English = !Language.English; Tracking.NameOwn(); Ok("other language and back", Tracking.All().SequenceEqual(one)); File.WriteAllLines(output + ".this", one);
        }
        foreach (var (cls, prof) in Tracking.Profiles.ToList())
            foreach (var pr in prof.Presets.Where(p => p.Bars.Any(b => b.Items.Count > 0)))
            {
                var mine = pr.Bars.Where(b => b.Items.Count > 0).ToList(); string code = Write(cls, pr, null, names, 1920, 1080); s.AppendLine($"-- {cls} {pr.Name}: {mine.Count} bars, {mine.Sum(b => b.Items.Count)} things, {code.Length} letters");
                var f = Read(code, names, 1920, 1080, out var why); Ok("reads " + why, f != null); if (f == null) continue;
                Ok("class, spec, name", f.Class == cls && f.Spec == pr.Spec && f.Name == pr.Name && f.Whole); Ok("same things and alerts", f.Bars.Zip(mine).All(q => q.First.Items.Select(i => (i.Kind, i.Id, i.Charges, i.WarnBefore, i.OnGain, i.OnLoss, i.OnReady, i.SayBefore, i.Alias, i.Name, i.Icon)).SequenceEqual(q.Second.Items.Select(i => (i.Kind, i.Id, i.Charges, i.WarnBefore, i.OnGain, i.OnLoss, i.OnReady, i.SayBefore, i.Alias, i.Name, i.Icon)))));
                foreach (var (a, b) in f.Bars.Zip(mine)) foreach (var (x, y) in a.Items.Zip(b.Items)) if ((x.Name, x.Icon) != (y.Name, y.Icon)) s.AppendLine($"   {y.Id}: {y.Name} {y.Icon} -> {x.Name} {x.Icon}");
                Ok("same look", f.Bars.Zip(mine).All(q => { var (a, b) = (Copy(q.First), Copy(q.Second)); foreach (var x in new[] { a, b }) { x.Items.Clear(); x.Left = x.Top = 0; x.Only = ""; x.Visible = true; x.Zoom = Math.Round(x.Zoom, 2); x.Opacity = Math.Round(x.Opacity, 2); } return Say(new[] { a }) == Say(new[] { b }); }));
                Ok("same place, within 1", f.Bars.Zip(mine).All(q => double.IsNaN(q.Second.Left) || Math.Abs(q.First.Left - q.Second.Left) <= 1 && Math.Abs(q.First.Top - q.Second.Top) <= 1));
                var small = Read(code, names, 1280, 720, out _); Ok("inside a smaller screen", small.Bars.All(b => double.IsNaN(b.Left) || b.Left is >= 0 and <= 1200 && b.Top is >= 0 and <= 660));
                Ok("in a message, in quotes and in lines", Read("mira: `" + code + "` usa eso", names, 1920, 1080, out _) != null && Read("hola " + string.Join("\r\n", code.Chunk(60).Select(x => new string(x))), names, 1920, 1080, out _) != null);
                int passed = 0; for (int n = Mark.Length; n < code.Length; n++) if (Read(code[..n], names, 1920, 1080, out _) != null) passed++; Ok($"cut anywhere: refused ({passed} passed)", passed == 0);
                var rnd = new Random(5); passed = 0; const string Abc = "ABCDEFGHJKabcdefghjk0123456789-_"; for (int n = 0; n < 3000; n++) { var c = code.ToCharArray(); int at = rnd.Next(Mark.Length, c.Length); char was = c[at]; while (c[at] == was) c[at] = Abc[rnd.Next(Abc.Length)]; var g = Read(new string(c), names, 1920, 1080, out _); if (g != null && Say(g.Bars) != Say(f.Bars)) passed++; } Ok($"one letter changed: refused ({passed} of 3000 passed)", passed == 0);
                var (same, lacks) = Nearest(f, prof, prof.Active); Ok("your own code: nothing to add", same >= 0 && lacks == 0); var again = Add(f, pr.Bars, true, true).Bars; Ok("adding it leaves all as it was", Say(again) == Say(mine));
                // Without one bar and one thing: only those come back, and the rest does not move.
                var less = pr.Bars.Select(Copy).Where(b => b.Items.Count > 0).ToList(); if (less.Count > 1) { less.RemoveAt(less.Count - 1); less[0].Items.RemoveAt(0); less[0].Left += 77; less[0].Size = 61;
                    var p2 = new Tracking.Profile { Presets = new() { new() { Bars = less } } }; var near = Nearest(f, p2, 0); Ok($"lacks a bar and a thing: {near.Lacks}", near.Preset == 0 && near.Lacks == 1 + mine[^1].Items.Count);
                    var miss = Missing(f, less); Ok("what each bar lacks", miss[0].Lacks.Count == 1 && miss[^1].Yours == -1 && miss.Skip(1).SkipLast(1).All(m => m.Lacks.Count == 0));
                    var r1 = Add(f, less, true, true, false, new HashSet<int> { mine.Count - 1 }); Ok("without the last bar: only the thing comes", r1.Bars.Count == less.Count && r1.Bars[0].Items.Count == mine[0].Items.Count); var r2 = Add(f, less, true, true, false, new HashSet<int> { 0 }); Ok("without the first: only the last bar comes", r2.Bars.Count == mine.Count && r2.Bars[0].Items.Count == less[0].Items.Count);
                    Ok("a new one with two bars left out", Fresh(f, true, true, new HashSet<int> { 0, 1 }).Count == Math.Max(0, mine.Count - 2)); Ok("all left out: yours as it was", Say(Add(f, less, true, true, false, Enumerable.Range(0, mine.Count).ToHashSet()).Bars) == Say(less));
                    var r = Add(f, less, true, true); Ok("comes back whole, yours keeps look and place", r.Left == 0 && r.Bars.Count == mine.Count && r.Bars.Sum(b => b.Items.Count) == mine.Sum(b => b.Items.Count) && r.Bars[0].Left == less[0].Left && r.Bars[0].Size == 61); }
                var other = new Tracking.Profile { Presets = new() { new() { Bars = new() { new() { Items = new() { new() { Kind = 'B', Id = 99 } } } } } } }; Ok("very different: a new one", Nearest(f, other, 0).Preset == -1);
                var bare = Fresh(f, false, false); Ok("without look or place", bare.All(b => b.Size == 40 && double.IsNaN(b.Left) && !b.Bars && b.Ending == 0) && bare.Sum(b => b.Items.Count) == f.Things);
                var one = Read(Write(cls, pr, mine[0], names, 1920, 1080), names, 1920, 1080, out _); Ok($"one bar ({Write(cls, pr, mine[0], names, 1920, 1080).Length} letters)", one is { Whole: false, Bars.Count: 1 });
            }
        foreach (var t in new[] { "", "hola", "LALA1-", "LALA1-abc", "LALA2-abcdefgh", "LALA1-" + new string('A', 5000) }) { var f = Read(t, names, 1920, 1080, out var why); Ok($"refused: {(t.Length > 20 ? t[..20] : t)} | {why}", f == null); }
        string Made(string text) { using var m = new MemoryStream(); using (var z = new BrotliStream(m, CompressionLevel.Fastest, true)) z.Write(Encoding.UTF8.GetBytes(text)); return Mark + Text(m.ToArray().Concat(Check(m.ToArray())).ToArray()); }
        Ok("a huge one is refused", Read(Made(new string('x', 30_000_000)), names, 1920, 1080, out _) == null); Ok("unknown class", Read(Made("H;77;0;1;x\nR;1;0;0;0;0;1;40;4;1;0;0;1;a\nI;B;5"), names, 1920, 1080, out _) == null);
        var odd = Read(Made("H;3;999;1;\u0007\nR;9;0;0;0;0;1;NaN;-5;Infinity;1e99;-1e99;NaN;" + new string('n', 900) + "\nX;5;1;0;zzz;900;99;1;1\n" + string.Join("\n", Enumerable.Range(1, 40).Select(i => $"I;B;{90000000 + i};-4;900;1;0;0;../../x.png;malo"))), names, 1920, 1080, out _);
        Ok("odd values are put right", odd != null && odd.Spec == 0 && odd.Bars[0] is { Tracks: <= 3, Size: 40, Zoom: 1, Name.Length: 40, Items.Count: 18, Ending: <= 5 } ob && ob.Items.All(i => i.Icon == "" && i.Charges == 1 && i.WarnBefore == 60));
        s.AppendLine(wrong == 0 ? "ALL OK" : $"{wrong} WRONG"); File.WriteAllText(output, s.ToString());
    }
}
