using System.IO;

namespace LalaOverlay;

/// <summary>What your group puts on the boss (debuffs, marks). Off unless chosen: then nothing of this is read or kept.</summary>
public partial class World
{
    sealed class Mark { public int Id; public long By, Created; public double Total; }

    bool marking;
    /// <summary>Whether the debuffs on monsters are followed (a choice of the meter, off at first).</summary>
    public bool MarkBoss
    {
        get => marking;
        set
        {
            if (value == marking) return;
            if (value) System.Threading.Tasks.Task.Run(() => MarkNames.Of(0)); // the names, read before the first fight
            lock (gate) { marking = value; if (!value) foreach (var e in entities.Values) e.Marks = null; }
        }
    }
    void NoteMark(Entity e, long instance, int id, long by, long created, int duration)
    {
        if (e.ClassId != 0 || !IsPlayer(by)) return;
        Skew(created); (e.Marks ??= new())[instance] = new Mark { Id = id, By = by, Created = created, Total = duration > 0 ? duration / 1000.0 : 0 };
    }
    /// <summary>When it runs out, in our clock (NaN: it does not).</summary>
    double EndOf(Mark k) => k.Total > 0 && k.Created > 0 ? Local(k.Created) + k.Total : double.NaN;

    /// <summary>Notes for the history what is on the boss; called a few times a second.</summary>
    void SampleMarks(Meter.Fight f, Entity b)
    {
        if (!marking || b.Marks == null || b.Hp <= 0) return;
        double now = Clock(); float t = (float)(now - f.Start); if (t < 0) return;
        foreach (var (i, k) in b.Marks)
        {
            if (now > EndOf(k) + 1.5 || MarkNames.Of(k.Id).Icon == "") continue; // its end was missed; or one of the game's inner workings
            if (!f.Marks.TryGetValue(k.Id, out var m)) { if (f.Marks.Count >= 80) continue; f.Marks[k.Id] = m = new Meter.BossMark { Id = k.Id }; }
            m.Total = Math.Max(m.Total, k.Total); m.Most = Math.Max(m.Most, b.Stacks.GetValueOrDefault(i, 1));
            var (n, c) = NameOf(k.By); if (n != "") m.By[(n, c)] = m.By.GetValueOrDefault((n, c)) + 1;
            if (m.On.Count > 0 && t - m.On[^1].To <= 1) m.On[^1] = (m.On[^1].From, Math.Max(t, m.On[^1].To));
            else if (m.On.Count < 600) m.On.Add((t, t));
        }
    }

    /// <summary>What is on the boss now, in the order it was first put on in this fight: stacks, seconds left and how long it lasts (0: until it is taken off).</summary>
    public void MarksNow(Meter.Fight f, List<(int Id, int Stacks, double Left, double Total)> into)
    {
        into.Clear();
        if (!marking || f == null || f.Ended || f.BossUuid == 0 || !entities.TryGetValue(f.BossUuid, out var b) || b.Marks == null || b.Hp <= 0) return;
        double now = Clock();
        foreach (int id in f.Marks.Keys)
        {
            int stacks = 0; double left = double.NaN, total = 0; bool on = false;
            foreach (var (i, k) in b.Marks)
            {
                if (k.Id != id) continue;
                double ends = EndOf(k); if (now > ends + 1.5) continue;
                on = true; stacks = Math.Max(stacks, b.Stacks.GetValueOrDefault(i, 1));
                if (!double.IsNaN(ends) && (double.IsNaN(left) || ends - now > left)) { left = Math.Max(0, ends - now); total = k.Total; }
            }
            if (on) into.Add((id, stacks, double.IsNaN(left) ? 0 : left, total));
        }
    }
}

/// <summary>The names and icons of what can be put on a boss: only the ones with a picture, and read only when something needs them.</summary>
public static class MarkNames
{
    static readonly Lazy<Dictionary<int, (string Name, string Icon)>> all = new(() =>
    {
        var c = Catalog.Read(); var d = new Dictionary<int, (string, string)>();
        foreach (var (id, icon) in c.BuffIcons)
        {
            string n = c.BuffNames.GetValueOrDefault(id, "").Split(" -  -")[0].Split(" (")[0].Split(" _")[0].Trim();
            if (n is "" or "Buff" or "Empty buff" || n.Any(ch => ch >= 0x250)) continue;
            d[id] = (n, icon);
        }
        return d;
    });
    public static (string Name, string Icon) Of(int id) => all.Value.GetValueOrDefault(id, ("", ""));
}

/// <summary>What you chose about bosses: the mechanics to dodge, the debuffs to see over the game, and your own names for both. Saved in jefes.txt.</summary>
public static class BossPrefs
{
    static readonly HashSet<string> dodge = new(); static readonly Dictionary<string, string> named = new(); static readonly Dictionary<string, bool> shown = new();
    public static bool CountTanks; public static int Version;
    static bool read;
    static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "jefes.txt");
    /// <summary>Tests: nothing is read or written.</summary>
    public static bool Memory;

    static void Read()
    {
        if (read) return; read = true; if (Memory) return;
        try
        {
            if (!System.IO.File.Exists(File)) return;
            foreach (var l in System.IO.File.ReadAllLines(File))
            {
                var p = l.Split('\t');
                if (p[0] == "tanks") CountTanks = true;
                else if (p[0] == "dodge" && p.Length > 2) dodge.Add(p[1] + "\t" + p[2]);
                else if (p[0] == "name" && p.Length > 2) named[p[1]] = p[2];
                else if (p[0] == "show" && p.Length > 2) shown[p[1]] = p[2] == "1";
            }
        }
        catch { }
    }
    public static void Save()
    {
        Version++; if (Memory) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File));
            System.IO.File.WriteAllLines(File, (CountTanks ? new[] { "tanks" } : Array.Empty<string>()).Concat(dodge.Select(d => "dodge\t" + d)).Concat(named.Select(n => $"name\t{n.Key}\t{n.Value}")).Concat(shown.Select(s => $"show\t{s.Key}\t{(s.Value ? 1 : 0)}")));
        }
        catch { }
    }
    public static bool Dodge(string boss, string mechanic) { Read(); return dodge.Contains(boss + "\t" + mechanic); }
    public static bool AnyDodge(string boss) { Read(); return dodge.Any(d => d.StartsWith(boss + "\t")); }
    public static void SetDodge(string boss, string mechanic, bool on) { Read(); if (on) dodge.Add(boss + "\t" + mechanic); else dodge.Remove(boss + "\t" + mechanic); Save(); }
    /// <summary>Your name for it, or the game's.</summary>
    public static string Named(string name) { Read(); return named.GetValueOrDefault(name, name); }
    public static void Rename(string name, string to) { Read(); to = (to ?? "").Replace('\t', ' ').Trim(); if (to == "" || to == name) named.Remove(name); else named[name] = to; Save(); }
    /// <summary>Over the game, at first, the ones that last a while and run out; the rest only change too fast to read, or never.</summary>
    public static bool Shown(string name, double total) { Read(); return shown.TryGetValue(name, out bool s) ? s : total >= 3; }
    public static void Show(string name, bool on) { Read(); shown[name] = on; Save(); }
    /// <summary>Heavy Guardian and Shield Knight: the boss hits them on purpose.</summary>
    public static bool Tank(int cls) => cls is 9 or 12;
    public static bool Counts(int cls) { Read(); return CountTanks || !Tank(cls); }
}
