using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Players side by side: who can be compared in each place, the window, and more than one detail open at once.</summary>
public partial class App
{
    Window compareWin; CompareView compareView;
    List<Rival> rivals = new(); readonly List<long> comparing = new(); string compareTitle = ""; Func<bool> compareLive; long comparedAt;

    /// <summary>With the meter off, what is saved is read with the names alone.</summary>
    T FromMeter<T>(Func<Meter, T> look) where T : class => world.ReadMeter(look) ?? (MeterLook.On ? null : look(histNames ?? new Meter()));

    /// <summary>The players of a fight. Which: the damage counted (all, bosses...), as in the place it is opened from.</summary>
    List<Rival> RivalsOf(Meter.Fight f, int which) => f.People.Values.Where(p => p.Damage[which] > 0).OrderByDescending(p => p.Damage[which])
        .Select(p => new Rival(p.Uuid, p.Name, p.Class, p.Damage[which], p.Uuid == -1 || p.Uuid == world.Me, m => Details(m, p.Uuid, f, which: which))).ToList();
    /// <summary>The players that hit in the same seconds as a test: all with its clock.</summary>
    List<Rival> RivalsOf(Meter.Fight cut, string name)
    {
        Rival Of(Meter.Fighter p, Meter.Fight its)
        {
            bool me = p.Uuid == -1 || p.Uuid == world.Me; var x = new Dummy.Test { Name = name, Who = me ? 0 : p.Uuid, WhoName = me ? "" : p.Name == "" ? "?" : p.Name, WhoClass = p.Class };
            return new(p.Uuid, p.Name, p.Class, its.People[-1].Damage[0], me, m => Details(m, -1, its, x));
        }
        return TestFight.Others(cut).Select(p => (p, f: TestFight.Beside(cut, p))).Where(x => x.f != null).Select(x => Of(x.p, x.f)).Prepend(Of(cut.WholeOf, cut)).OrderByDescending(r => r.Damage).ToList();
    }

    /// <summary>The first choice: all of the same class (with more than fit, those with most damage, and always the one asked for and you); with nobody else of it, you, or whoever did most.</summary>
    static List<long> Picks(List<Rival> all, long key)
    {
        var one = all.FirstOrDefault(r => r.Key == key) ?? all[0]; var alike = all.Where(r => r.Class == one.Class).ToList();
        if (alike.Count > 1) return alike.OrderBy(r => r == one || r.Me ? 0 : 1).ThenByDescending(r => r.Damage).Take(CompareView.Most).OrderByDescending(r => r.Damage).Select(r => r.Key).ToList();
        var other = all.Where(r => r != one).OrderBy(r => r.Me ? 0 : 1).ThenByDescending(r => r.Damage).First();
        return new[] { one, other }.OrderByDescending(r => r.Damage).Select(r => r.Key).ToList();
    }

    void CompareDetail(DetailData d)
    {
        if (d.Test != "") { if (testFight is { Whole: not null } cut) CompareCut(cut, testName); return; }
        if (world.ReadMeter(m => opened ?? picked ?? m.Now) is { } f) CompareFight(f, d.Uuid, "", MeterLook.Targets);
    }
    void CompareCut(Meter.Fight cut, string name)
    {
        var all = FromMeter(_ => RivalsOf(cut, name)); if (all is not { Count: > 1 }) return;
        OpenCompare(all, Picks(all, cut.WholeOf.Uuid), $"{name} · {MeterLook.Clock(cut.Last)}", null);
    }
    void CompareFight(Meter.Fight f, long who, string title, int which = Meter.All)
    {
        var (all, name) = FromMeter(m => Tuple.Create(RivalsOf(f, which), title != "" ? title : f.BossUuid != 0 && f.Targets.TryGetValue(f.BossUuid, out var b) ? m.MonsterName(b.Id) : "")) is { } x ? (x.Item1, x.Item2) : (null, "");
        if (all is not { Count: > 1 }) return;
        OpenCompare(all, Picks(all, who), name, () => !f.Ended);
    }
    /// <summary>Finished tests side by side, each with its own clock. False: fewer than two are still saved.</summary>
    bool CompareTests(List<Dummy.Test> tests, bool quiet = false)
    {
        var found = tests.Select(x => (x, f: world.ReadMeter(m => m.Past.Prepend(m.Now).Where(f => f != null).Select(f => TestFight.Cut(f, world.Me, x)).FirstOrDefault(c => c != null)) ?? TestFight.Find(x))).Where(x => x.f != null).ToList();
        if (found.Count < 2) return false;
        string Who((Dummy.Test x, Meter.Fight f) t) => t.f.People[-1].Name; bool repeated = found.Select(Who).Distinct().Count() < found.Count; // the same player twice: by the name of the test
        var all = found.Select((t, i) => { string name = repeated ? t.x.Mine ? t.x.Name : $"{t.x.WhoName} · {t.x.Name}" : Who(t); return new Rival(i + 1, name, t.f.People[-1].Class, t.x.Damage, t.x.Mine, m => { var d = Details(m, -1, t.f, t.x); if (d != null) d.Name = name; return d; }); }).OrderByDescending(r => r.Damage).ToList();
        OpenCompare(all, all.Take(CompareView.Most).Select(r => r.Key).ToList(), tests.Select(x => x.Name).Distinct().Count() == 1 ? tests[0].Name : T("Pruebas en el muñeco", "Dummy tests"), null, quiet); return true;
    }

    void OpenCompare(List<Rival> all, List<long> picks, string title, Func<bool> live, bool quiet = false)
    {
        rivals = all; comparing.Clear(); comparing.AddRange(picks); compareTitle = title; compareLive = live;
        if (compareWin == null)
        {
            compareView = new CompareView(); var w = DarkWindow(compareView, 860, 840); w.MinWidth = 640; w.Title = T("Comparar jugadores", "Compare players"); w.ShowActivated = !quiet;
            compareView.Closed = w.Close;
            compareView.Toggled = k => { if (!comparing.Remove(k) && comparing.Count < CompareView.Most) comparing.Add(k); DrawCompare(); };
            compareView.SameClass = () => { var one = rivals.First(r => r.Key == comparing[0]); var p = Picks(rivals, one.Key); comparing.Clear(); comparing.AddRange(p); DrawCompare(); };
            compareView.Opened = k => { if (rivals.FirstOrDefault(r => r.Key == k) is { } r) OpenExtra(r.Build, compareLive, (compareTitle, rivals, k)); };
            w.Closed += (_, _) => { compareWin = null; compareView = null; rivals = new(); compareLive = null; };
            compareWin = w;
        }
        compareView.Tab = CompareView.Page.Summary; compareView.OpenSkill = 0; compareView.Adding = false;
        DrawCompare(); if (compareWin == null) return;
        if (compareWin.WindowState == WindowState.Minimized) compareWin.WindowState = WindowState.Normal;
        if (!compareWin.IsVisible) compareWin.Show(); if (!quiet) compareWin.Activate();
    }
    void DrawCompare()
    {
        if (compareView == null) return; comparedAt = Environment.TickCount64;
        var l = FromMeter(m => comparing.Select(k => (k, d: rivals.First(r => r.Key == k).Build(m))).Where(x => x.d != null).ToList());
        if (l is not { Count: > 0 }) { compareWin.Close(); return; }
        compareView.Set(l.Select(x => x.d).ToList(), l.Select(x => x.k).ToList(), rivals, compareTitle);
    }

    // ---- more than one detail at once (Ctrl + click on the meter) ----
    const int MostExtras = 3;
    sealed class Extra { public Window Win; public MeterDetail View; public Func<Meter, DetailData> Build; public Func<bool> Live; public object Key; }
    readonly List<Extra> extras = new();
    static bool CtrlDown => GetAsyncKeyState(0x11) < 0;
    void OpenExtra(Meter.Fight f, long u) { if (f != null) OpenExtra(m => Details(m, u, f, which: MeterLook.Targets), () => !f.Ended, (f, u), d => CompareFight(f, d.Uuid, "", MeterLook.Targets)); }
    void OpenExtra(Func<Meter, DetailData> build, Func<bool> live, object key, Action<DetailData> compare = null)
    {
        if (extras.FirstOrDefault(x => Equals(x.Key, key)) is { } same) { same.Win.Activate(); return; }
        if (FromMeter(build) is not { } d) return;
        while (extras.Count >= MostExtras) extras[0].Win.Close(); // with the usual one, four
        var e = new Extra { View = new MeterDetail { ListHeight = double.PositiveInfinity, Width = double.NaN, CornerRadius = new CornerRadius(0), BorderThickness = new Thickness(0) }, Build = build, Live = live, Key = key };
        e.Win = DarkWindow(e.View, 720, 820); e.Win.Title = $"{d.Name} — {T("detalle de la pelea", "fight detail")}"; e.View.Closed = e.Win.Close; e.View.CompareClicked = compare; e.Win.Closed += (_, _) => extras.Remove(e);
        // Beside the last one while it fits on the screens; if not, a step lower.
        if ((extras.Count > 0 ? extras[^1].Win : detailWin ?? compareWin) is { } by && !double.IsNaN(by.Left))
        {
            double all = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth, left = by.Left + by.ActualWidth + 8; bool fits = left + 720 <= all;
            e.Win.WindowStartupLocation = WindowStartupLocation.Manual; e.Win.Left = fits ? left : by.Left + 36; e.Win.Top = fits ? by.Top : by.Top + 36;
        }
        extras.Add(e); e.View.Set(d); e.Win.Show();
    }

    List<Dummy.Test> comparedParty;
    /// <summary>With the meter's clock: what is open of a fight that goes on follows it, every second and a half; and a test of several that has ended opens the comparison.</summary>
    void FollowCompare()
    {
        long now = Environment.TickCount64;
        if (world.ReadMeter(m => m.Dummy.PartyDone) is { } party && !ReferenceEquals(party, comparedParty)) { comparedParty = party; if (world.ReadMeter(m => m.Clock - m.Dummy.EndedAt < 10)) CompareTests(party.ToList(), true); }
        if (now - comparedAt < 1500 || compareWin == null && extras.Count == 0) return;
        if (Mouse.LeftButton == MouseButtonState.Pressed && (compareWin is { IsActive: true } || extras.Any(x => x.Win.IsActive))) return; // the bar that is being dragged is not let go
        comparedAt = now;
        static bool Seen(Window w) => w is { IsVisible: true } && w.WindowState != WindowState.Minimized;
        if (compareLive != null && Seen(compareWin)) { bool on = compareLive(); DrawCompare(); if (!on) compareLive = null; }
        foreach (var e in extras.Where(e => e.Live != null && Seen(e.Win)).ToList()) { bool on = e.Live(); if (FromMeter(e.Build) is { } d) e.View.Set(d); if (!on) e.Live = null; }
    }
}
