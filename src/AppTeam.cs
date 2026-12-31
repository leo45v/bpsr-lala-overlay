using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The team's life and the alerts of the fight, over the game. Both use what the meter reads, so they need it on.</summary>
public partial class App
{
    readonly LifePanel lifePanel = new(); Overlay lifeWin; readonly NoticePanel notices = new(); Overlay noticeWin; readonly VowPanel vowPanel = new(); Overlay vowWin;

    void MakeTeamWindows()
    {
        double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
        Overlay Make(FrameworkElement e, string title, string es, string en, double[] at, double left, double top) =>
            new(e, title, SaveTeamPlaces, () => T(es, en)) { Left = double.IsNaN(at[0]) ? left : at[0], Top = double.IsNaN(at[1]) ? top : at[1], Zoom = at[2] };
        lifeWin = Make(lifePanel, "Lala team life (overlay)", "Vida del grupo y la raid", "Party and raid life", MeterLook.LifeAt, sw - 560, sh * .12);
        foodWin = Make(foodPanel, "Lala food and serums (overlay)", "Comida y serums", "Food and serums", MeterLook.FoodAt, sw - 300, sh * .42);
        vowWin = Make(vowPanel, "Lala party vows (overlay)", "Votos del grupo", "Party vows", MeterLook.VowAt, 250, sh * .3); VowPanel.Scale = () => vowWin?.Drawn ?? 1;
        noticeWin = Make(notices, "Lala fight alerts (overlay)", "Avisos de la pelea", "Fight alerts", MeterLook.NoticeAt, sw / 2 + 190, sh * .45);
    }
    void SaveTeamPlaces()
    {
        if (lifeWin == null || noticeWin == null || foodWin == null || vowWin == null) return;
        foreach (var (w, at) in new[] { (lifeWin, MeterLook.LifeAt), (noticeWin, MeterLook.NoticeAt), (foodWin, MeterLook.FoodAt), (vowWin, MeterLook.VowAt) }) { at[0] = w.Left; at[1] = w.Top; at[2] = w.Zoom; }
        MeterLook.Save();
    }
    static bool AnyNotice { get => MeterLook.WarnShared || MeterLook.WarnDeath || MeterLook.WarnRecord; set => MeterLook.WarnShared = MeterLook.WarnDeath = MeterLook.WarnRecord = value; }

    readonly Dictionary<int, double> sharedAt = new(); Meter.Fight deathOf, recordOf; int deathsSeen; bool teamShown;
    void PulseTeam(int n)
    {
        if (moving)
        {
            vowPanel.Set(VowPanel.Sample);
            if (!teamShown) { teamShown = true; lifePanel.Set(LifePanel.Sample(true)); foodPanel.Set(FoodPanel.Sample(false), 0); notices.ShowSample(true); }
            foreach (var (w, s) in new[] { (lifeWin, MeterLook.On && MeterLook.Life > 0), (noticeWin, MeterLook.On && AnyNotice), (foodWin, MeterLook.Food > 0), (vowWin, MeterLook.VowList) }) if (s && !w.IsVisible) w.Show(); else if (!s && w.IsVisible) w.Hide();
            return;
        }
        if (teamShown) { teamShown = false; notices.ShowSample(false); }
        PulseFood(n);
        if (n % (light ? 30 : 6) != 0) return; // five times a second is enough
        bool vowed = false; if (MeterLook.VowList && world.Reading && GameInFront()) { var l = world.PartyVows(); vowed = l.Count > 0; if (vowed) vowPanel.Set(l); }
        if (vowed && !vowWin.IsVisible) vowWin.Show(); else if (!vowed && vowWin.IsVisible) vowWin.Hide(); if (vowed && n % 60 == 0) vowWin.BringToFront();
        bool on = MeterLook.On && world.Reading && GameInFront(), life = false;
        if (MeterLook.On && world.Reading && (MeterLook.Life > 0 || MeterLook.WarnShared))
        {
            bool raid = world.InRaidTeam; bool want = on && (MeterLook.Life == 2 || MeterLook.Life == 1 && raid);
            if (want || MeterLook.WarnShared)
            {
                var team = world.TeamLife();
                if (want && team.Count > 1) { life = true; lifePanel.Set(team); }
                if (MeterLook.WarnShared) SharedHarm(team, raid);
            }
        }
        if (MeterLook.On && (MeterLook.WarnDeath || MeterLook.WarnRecord)) LookAtFight();
        double now = world.Clock(); notices.Tick(now);
        bool show = on && notices.Any;
        foreach (var (w, s) in new[] { (lifeWin, life), (noticeWin, show) }) { if (s && !w.IsVisible) w.Show(); else if (!s && w.IsVisible) w.Hide(); if (s && n % 60 == 0) w.BringToFront(); }
    }

    /// <summary>A debuff that piles up on several of the team at once: how many and who. Once, and again only after a while.</summary>
    void SharedHarm(List<World.Mate> team, bool raid)
    {
        double now = world.Clock(); const int High = 3; int many = raid ? 3 : 2;
        foreach (var g in team.Where(m => m.Harm != null && !m.Down).SelectMany(m => m.Harm.Where(h => h.Stacks >= High).Select(h => (m, h.Id, h.Stacks))).GroupBy(x => x.Id))
        {
            int count = g.Count(); if (count < many) continue;
            // While it stays the wait starts over, so a debuff that everyone always has is told only once.
            bool quiet = sharedAt.TryGetValue(g.Key, out double last) && now - last < 20; sharedAt[g.Key] = now; if (quiet || raid && count * 2 > team.Count) continue; // on most of the raid it is just how the fight goes
            string name = World.HarmOf(g.Key).Name; if (name == "") continue;
            notices.Add(new() { Kind = "debuff", Title = T($"{name} x{g.Max(x => x.Stacks)} en {count} {(raid ? "de la raid" : "del grupo")}", $"{name} x{g.Max(x => x.Stacks)} on {count} of the {(raid ? "raid" : "party")}"), Color = "#FF8A7A", Edge = "#FF5A5A", Until = now + 5, People = g.OrderByDescending(x => x.Stacks).Select(x => (x.m.Name, x.m.Class)).ToList() });
        }
    }

    void LookAtFight()
    {
        double now = world.Clock(); long me = world.Me; Notice death = null; Meter.Fight won = null; string boss = ""; double mine = 0; long mineTotal = 0;
        world.ReadMeter(m =>
        {
            var f = m.Now; if (f == null || !f.People.TryGetValue(me, out var p)) return 0;
            if (deathOf != f) { deathOf = f; deathsSeen = 0; }
            if (p.Falls.Count > deathsSeen)
            {
                deathsSeen = p.Falls.Count; var x = p.Falls[^1];
                if (MeterLook.WarnDeath && now - f.Start - x.At < 4) death = DeathNotice(m, x, now);
            }
            if (f.Ended && recordOf != f)
            {
                recordOf = f;
                if (MeterLook.WarnRecord && f.BossKilled && p.Damage[0] > 0 && f.Targets.TryGetValue(f.BossUuid, out var b)) { won = f; boss = m.MonsterName(b.Id); mineTotal = p.Damage[0]; mine = mineTotal / Math.Max(1, f.Seconds(Meter.All, f.Last)); }
            }
            return 0;
        });
        if (death != null) notices.Add(death);
        if (won == null) return;
        int scene = won.Scene ?? 0; // the saved fights are read apart, so the game's panels do not wait for the disk
        Task.Run(() =>
        {
            var best = MeterHistory.List(3000).Where(e => e.Boss == boss && e.Scene == scene && e.Killed == 1 && e.MyDamage > 0 && e.MyDamage != mineTotal).Select(MyDps).DefaultIfEmpty(0).Max();
            if (best > 0 && mine > best) Dispatcher.BeginInvoke(() => notices.Add(RecordNotice(boss, mine, best, world.Clock())));
        });
    }
    static Notice RecordNotice(string boss, double mine, double best, double now) => new() { Kind = "record", Title = T($"¡Nuevo récord contra {boss}!", $"New record against {boss}!"), Sub = T($"{MeterLook.Short(mine)} DPS  ·  +{(mine / best - 1) * 100:0.#}% sobre tu mejor marca ({MeterLook.Short(best)})", $"{MeterLook.Short(mine)} DPS  ·  +{(mine / best - 1) * 100:0.#}% over your best ({MeterLook.Short(best)})"), Color = "#F2C230", Edge = "#F2C230", Until = now + 8 };
    internal static Notice DeathNotice(Meter m, Meter.Fall x, double now)
    {
        var hits = x.Blows.Where(b => !b.Heal).TakeLast(3).ToList(); var n = new Notice { Kind = "death", Until = now + 9 };
        if (hits.Count == 0) { n.Title = T("Te mató una mecánica del jefe", "Killed by a boss mechanic"); return n; }
        var last = hits[^1]; string what = HitName(m, last.Skill, last.Buff, last.By), by = last.By > 0 ? m.MonsterName(last.By) : "";
        n.Title = T($"Te mató {what}", $"Killed by {what}");
        // From how much life, and how fast: the life before the first of these hits is the one left by the blow or heal before it.
        int at = Array.IndexOf(x.Blows, hits[0]); double from = at > 0 ? x.Blows[at - 1].Life : -1, took = x.At - hits[0].At;
        string fell = from > 0 ? T($"bajaste de {from * 100:0}% a 0 en {took:0.0} s", $"you went from {from * 100:0}% to 0 in {took:0.0} s") : "";
        n.Sub = string.Join("  ·  ", new[] { LeftSays(x) is var left && left != "" ? left : by != "" ? T("de ", "from ") + by : "", fell }.Where(s => s != ""));
        for (int i = 0; i < hits.Count; i++) { var b = hits[i]; double ago = x.At - b.At; n.Blows.Add(((ago < .05 ? "0.0" : $"-{ago:0.0}") + " s", HitName(m, b.Skill, b.Buff, b.By), MeterLook.Short(b.Amount), i == hits.Count - 1 ? 0 : b.Life)); }
        return n;
    }

    /// <summary>The settings of both, in a tab of the meter.</summary>
    /// <param name="only">0: all, with pictures; 1: the life; 2: the alerts.</param>
    void TeamTab(StackPanel box, Func<string, UIElement, string, bool, Grid> line, Action saved, int only = 0)
    {
        UIElement Flag(bool v, Action<bool> set) => Switch(v, x => { set(x); saved(); });
        if (only != 2) box.Children.Add(line(T("Vida de tu grupo sobre el juego", "Your team's life over the game"), Segmented(new[] { T("No", "Off"), T("En raid", "In raids"), T("Siempre", "Always") }, MeterLook.Life, i => { MeterLook.Life = i; saved(); }), T("Un panel aparte con la vida de cada uno, a quién apunta el jefe, quién cayó y los debuffs de la pelea.", "Its own panel with everyone's life, who the boss is on, who is down and the debuffs of the fight."), false));
        if (only == 1) return;
        if (only == 0) box.Children.Add(new Border { Child = new Viewbox { Child = Sample(new LifePanel(), p => p.Set(LifePanel.Sample(MeterLook.Life != 2))), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxHeight = 210, HorizontalAlignment = HorizontalAlignment.Left }, Margin = new Thickness(0, 2, 0, 8), Opacity = MeterLook.Life == 0 ? .35 : 1 });
        if (only == 0) box.Children.Add(Caption(T("Avisos de la pelea", "Fight alerts"), 10));
        box.Children.Add(line(T("Un debuff se acumula en varios", "A debuff piles up on several"), Flag(MeterLook.WarnShared, x => MeterLook.WarnShared = x), T("Con 3 cargas o más en 3 de la raid, o en 2 del grupo. Lo que le cae a casi toda la raid no se avisa.", "With 3 stacks or more on 3 of the raid, or 2 of the party. What falls on most of the raid is not told."), false));
        box.Children.Add(line(T("Qué te mató", "What killed you"), Flag(MeterLook.WarnDeath, x => MeterLook.WarnDeath = x), T("Al caer: los últimos golpes y cuánta vida te dejó cada uno.", "When you fall: the last hits and the life each one left you."), false));
        box.Children.Add(line(T("Nuevo récord contra un jefe", "New record against a boss"), Flag(MeterLook.WarnRecord, x => MeterLook.WarnRecord = x), T("Al matarlo con más DPS que en tus peleas guardadas.", "When you kill it with more DPS than in your saved fights."), false));
        if (only != 0) return;
        box.Children.Add(new Viewbox { Child = Sample(new NoticePanel(), p => p.ShowSample(true)), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxHeight = 230, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 6), Opacity = AnyNotice ? 1 : .35 });
        box.Children.Add(new TextBlock { Text = T("Para moverlos o cambiarles el tamaño: página Editor de paneles, o Ctrl+Shift+M sobre el juego.", "To move or resize them: Panel editor page, or Ctrl+Shift+M over the game."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap });
        static E Sample<E>(E e, Action<E> fill) { fill(e); return e; }
    }
}
