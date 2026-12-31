using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The damage meter in the app: its window over the game, the details of a player, and its settings page.</summary>
public partial class App
{
    MeterPanel meterPanel; Overlay meterWin; MeterDetail meterDetail; Window detailWin;
    DispatcherTimer meterClock;
    Meter.Fight picked; bool meterHistory; long detailOf; Meter.Fight opened; // opened: a saved fight being looked at
    double meterDrawnAt; int detailEvery; long meterErrorAt;
    Action<int> openPage;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPoint p);
    struct CursorPoint { public int X, Y; }
    IEnumerable<Overlay> MeterWindows => new[] { meterWin, pastWin }.Where(w => w != null);

    /// <summary>Turns the meter on or off. Off, its windows close and what it kept goes.</summary>
    void SetMeter(bool on, bool window = true)
    {
        MeterLook.On = on; if (on) MeterLook.Shown = window; MeterLook.Save(); if (!on) SaveTalents(); world.MeterOn = on; if (on) LoadTalents(); ApplyExtras();
        if (!on)
        {
            meterClock?.Stop(); meterClock = null;
            foreach (var w in MeterWindows) w.Close();
            detailWin?.Close(); compareWin?.Close(); missingWin?.Close(); foreach (var x in extras.ToArray()) x.Win.Close();
            meterWin = null; pastWin = null; pastPanel = null; detailWin = null; meterPanel = null; meterDetail = null; opened = null; picked = null; meterHistory = false;
            GC.Collect(2, GCCollectionMode.Forced, true, true);
        }
    }

    void MakeMeterWindows()
    {
        if (meterWin != null) return;
        meterPanel = new MeterPanel { Opacity = MeterLook.Opacity };
        meterWin = new Overlay(meterPanel, "Lala meter (overlay)", SaveMeterPlace, () => T("Medidor de daño", "Damage meter")) { Opacity = opacity, Zoom = MeterLook.Scale, Clickable = !MeterLook.Locked };
        double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
        meterWin.Left = double.IsNaN(MeterLook.Left) ? 24 : MeterLook.Left; meterWin.Top = double.IsNaN(MeterLook.Top) ? sh * .32 : MeterLook.Top;
        if (moving) meterWin.ToggleMove(true);
        meterPanel.Drag = () => { if (!MeterLook.Locked) try { if (moving) meterWin.DragIt(); else { meterWin.DragMove(); SaveMeterPlace(); } } catch { } };
        meterPanel.RowClicked = u => { if (meterPanel.View.Nearby) PlayerWindow(u); else if (CtrlDown) OpenExtra(world.ReadMeter(m => opened ?? picked ?? m.Now), u); else { detailOf = detailOf == u ? 0 : u; ShowDetail(); } };
        meterPanel.SkillClicked = id =>
        {
            long mine = world.ReadMeter(m => (opened ?? picked ?? m.Now)?.People.Keys.FirstOrDefault(k => k == world.Me || k == -1) ?? 0);
            if (mine == 0) return;
            detailOf = mine; ShowDetail();
            if (meterDetail != null) { meterDetail.Tab = 0; meterDetail.OpenSkill = id; meterDetail.Set(meterDetail.Last); }
        };
        meterPanel.Glides = true;
        meterPanel.MissingClicked = () => { var (f, boss) = world.ReadMeter(m => (opened ?? picked ?? m.Now) is { } x ? (x, x.Saved ?? (x.BossUuid != 0 ? m.MonsterName(x.Targets[x.BossUuid].Id) : "")) : (null, "")); ShowMissing(f, boss); };
        meterPanel.HistoryClicked = () => { meterHistory = !meterHistory; if (meterHistory) ListSaved(); DrawMeter(true); };
        meterPanel.FightClicked = i => { if (i >= FromDisk) { OpenSaved(i - FromDisk); return; } picked = i < 0 ? null : world.ReadMeter(m => i < m.Past.Count ? m.Past[i] : null); opened = null; detailOf = 0; ShowDetail(); DrawMeter(true); }; // the list stays open, to go from one fight to another
        meterPanel.LockClicked = () => { MeterLook.Locked = !MeterLook.Locked; MeterLook.Save(); meterWin.Clickable = !MeterLook.Locked; meterPanel.NoticeUntil = Environment.TickCount64 + 2500; DrawMeter(true); };
        // Minimized to one line, or open again. Looking at an earlier fight or at the list opens it meanwhile (see DrawMeter).
        meterPanel.FoldClicked = () =>
        {
            MeterLook.Folded = !meterPanel.Folded; MeterLook.Save(); meterHistory = false;
            if (picked != null || opened != null) { picked = null; opened = null; detailOf = 0; ShowDetail(); }
            DrawMeter(true);
        };
        meterPanel.BackClicked = () => { picked = null; opened = null; detailOf = 0; ShowDetail(); DrawMeter(true); };
        meterPanel.ResetClicked = () => { world.ChangeMeter(m => m.Clear()); picked = null; opened = null; detailOf = 0; ShowDetail(); DrawMeter(true); };
        meterPanel.SettingsClicked = () => { FromTray(); openPage?.Invoke(MeterPage); };
        meterPanel.Resized = () => { if (page == MeterPage) meterShown?.Invoke(true); };
        meterClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(MeterEvery) };
        meterClock.Tick += (_, _) =>
        {
            FollowCompare();
            if (meterWin.IsVisible) { meterSeen = true; DrawMeter(false); return; }
            if (meterSeen) { meterSeen = false; world.ReadMeter(m => { m.Now?.Load.Away(); return 0; }); }
            // The meter is out of sight (another window in front, or hidden), but the detail is a window of its own: it goes on.
            if (detailOf != 0 && detailWin is { IsVisible: true } w && w.WindowState != WindowState.Minimized && ++detailEvery % Math.Max(1, 1000 / MeterEvery) == 0 && !DetailRests()) ShowDetail();
        };
        var pingClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
        pingClock.Tick += (_, _) => { if (meterWin == null) pingClock.Stop(); else PingServer(); };
        pingClock.Start();
        var fpsClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        fpsClock.Tick += (_, _) => { if (meterWin == null) { fpsClock.Stop(); Fps.Watch(0); } else ReadFps(); };
        fpsClock.Start();
        meterClock.Start();
    }
    /// <summary>The meter's window for the panel editor (made even with the meter off, so it can be placed; it only shows when on).</summary>
    Overlay MeterEditorWindow() { MakeMeterWindows(); return meterWin; }
    /// <summary>The level of a piece; of your own, with the times you raised it.</summary>
    int PieceLevel(Meter m, long who, int slot, int id) => LevelOf(m, who, slot, id).Level;
    /// <summary>The same, and whether it could be more: of another player's weapon only the look is known.</summary>
    (int Level, bool More) LevelOf(Meter m, long who, int slot, int id) => world.LevelOf(m, who, slot, id);
    /// <summary>Your character on the session card: name, class, level, ability score and gear level.</summary>
    void Profile(Meter m, MeterView v)
    {
        if (!m.Persons.TryGetValue(world.Me, out var k) || k.Name == "") return;
        v.MyName = k.Name; v.MyClass = k.Class; v.MyPower = k.Power; v.MyLevel = k.Level; v.MySeason = k.SeasonLevel;
        if (GearOf(m, k.Uuid) is { Length: > 0 } worn) v.MyGs = worn.Sum(g => PieceLevel(m, k.Uuid, g.Slot, g.Id));
    }

    // The ping, every 5 s while the meter is on screen: the game's own; if it is not known, a plain echo to its server, like the ping command.
    /// <summary>Milliseconds between refreshes of the meter.</summary>
    internal static int MeterEvery => light ? Math.Max(500, MeterLook.RefreshMs[MeterLook.Refresh]) : MeterLook.RefreshMs[MeterLook.Refresh];
    int meterPing = -1; bool pinging;
    int meterFps = -1, fpsIdle;
    /// <summary>The game's frames per second, once a second while the meter is on screen. Half a minute without it and it stops being read.</summary>
    void ReadFps()
    {
        if (!MeterLook.On || !MeterLook.ShowFps) { Fps.Watch(0); meterFps = -1; return; }
        if (!meterWin.IsVisible) { if (++fpsIdle > 30) Fps.Watch(0); return; }
        fpsIdle = 0; if (GameInFront()) Fps.Watch(lastPid);
        meterFps = Fps.Now();
    }
    async void PingServer()
    {
        if (Capture.GamePing is >= 0 and var own) { meterPing = own; return; }
        uint ip = Capture.ServerIp;
        if (pinging || meterWin == null || !meterWin.IsVisible || ip == 0) { if (ip == 0) meterPing = -1; return; }
        pinging = true;
        try
        {
            var b = BitConverter.GetBytes(ip); if (BitConverter.IsLittleEndian) Array.Reverse(b);
            using var p = new System.Net.NetworkInformation.Ping();
            var r = await p.SendPingAsync(new System.Net.IPAddress(b), 1500);
            meterPing = r.Status == System.Net.NetworkInformation.IPStatus.Success ? (int)r.RoundtripTime : -1;
        }
        catch { meterPing = -1; }
        finally { pinging = false; }
    }
    void SaveMeterPlace() { if (meterWin == null) return; MeterLook.Left = meterWin.Left; MeterLook.Top = meterWin.Top; MeterLook.Scale = meterWin.Zoom; MeterLook.Save(); }

    /// <summary>Called by the app's clock: shows or hides the meter with the game.</summary>
    void PulseMeter()
    {
        if (!MeterLook.On) return;
        MakeMeterWindows();
        // Clicking on the detail or on a player's window takes the front from the game, not the meter from the screen.
        bool onDetail = !overlaysHidden && (detailWin is { IsActive: true } || playerWin is { IsActive: true } || compareWin is { IsActive: true } || extras.Any(x => x.Win.IsActive) || PanelInFront());
        bool show = (moving || world.Reading && (GameInFront() || onDetail)) && (MeterLook.Shown || opened != null);
        // Going from one window to another (from the detail to the meter, on every click) there is an instant with none of them in front: hiding for that made the meter and its list blink, and the click was lost.
        if (show) meterWanted = Environment.TickCount64; else if (meterWin.IsVisible && !overlaysHidden && !gameLoading && (MeterLook.Shown || opened != null) && Environment.TickCount64 - meterWanted < 300) show = true;
        var v = meterPanel.View;
        if (show && !moving && v.Card && MeterLook.Between == 1) show = false; // between fights: hidden
        if (show && !meterWin.IsVisible) { DrawMeter(true); meterWin.Show(); } else if (!show && meterWin.IsVisible) { meterWin.Hide(); pastWin?.Hide(); }
        // Locked, the clicks go to the game, all but the lock and the minimize button: the window takes the mouse only while it is over one of them.
        if (MeterLook.Locked && show && !moving && GetCursorPos(out var cur))
        {
            bool over = false;
            try { foreach (var spot in new[] { meterPanel.LockSpot, meterPanel.FoldSpot }) { var a = meterPanel.PointToScreen(spot.TopLeft); var b = meterPanel.PointToScreen(spot.BottomRight); over |= cur.X >= a.X - 2 && cur.X <= b.X + 2 && cur.Y >= a.Y - 2 && cur.Y <= b.Y + 2; } } catch (InvalidOperationException) { }
            if (meterWin.Clickable != over) meterWin.Clickable = over;
        }
        if (meterClock.Interval.TotalMilliseconds != MeterEvery) meterClock.Interval = TimeSpan.FromMilliseconds(MeterEvery);
    }

    long meterWanted;
    readonly ScreenCheck screenCheck = new(); bool meterSeen;
    void DrawMeter(bool now)
    {
        if (meterPanel == null || !meterWin.IsVisible && !now) return;
        var v = new MeterView { PastOpen = meterHistory, Ping = meterPing, Fps = meterFps };
        try { world.ReadMeter(m => { world.ExactImagines(m); Fill(m, v); if (picked == null && opened == null && m.Now is { } f)
            {
                long ms = Environment.TickCount64; bool was = f.Stuck != null; f.Stuck = screenCheck.Look(f, v.Total, meterWin.IsVisible ? meterPanel.Shown : -1, ms, f.Stuck);
                if (!was && f.Stuck != null) { f.StuckAt = Math.Max(0, world.Now - f.Start); Trouble.Note(f, world.Now, T("Los números se quedan quietos en pantalla", "The numbers get stuck on screen")); }
                if (!f.Ended) { if (meterWin.IsVisible) f.Load.Look(Math.Max(0, world.Now - f.Start), ms, meterFps); else f.Load.Away(); }
            } return 0; }); }
        catch (Exception x)
        {
            Trouble.Fail(world, x);
            // An error in one refresh must not leave the meter stuck: note it (once a minute at most), go back to the live fight and go on.
            if (Environment.TickCount64 - meterErrorAt > 60000) { meterErrorAt = Environment.TickCount64; try { File.AppendAllText(Path.Combine(SettingsFolder, "errores.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} v{Updater.Current} meter\n{x}\n\n"); } catch { } }
            picked = null; opened = null; return;
        }
        meterPanel.Folded = MeterLook.Folded && picked == null && opened == null;
        meterPanel.View = v; meterPanel.GlideEvery = (light ? 66 : 40) * (v.Rows.Count > 8 ? 2 : 1); // a raid is more to draw: half as often
        meterPanel.Opacity = MeterLook.Opacity; meterPanel.Refresh(now); DrawPast(v);
        if (detailOf != 0 && ++detailEvery % Math.Max(1, 1000 / MeterEvery) == 0 && !DetailRests()) ShowDetail();
    }
    (Meter.Fight, long, long, int, bool) detailSeen; int detailSame;
    /// <summary>The detail is drawn whole each time: not while the button is held on it (the bar that is being dragged was let go), nor again and again when the fight has ended and nothing changes (the help texts closed by themselves).</summary>
    bool DetailRests()
    {
        FollowTest(); // a dummy test that ends or begins is seen here too
        if (detailWin is { IsActive: true } && Mouse.LeftButton == MouseButtonState.Pressed) return true;
        var now = world.ReadMeter(m => (detailOf == TestDetail ? testFight : opened ?? picked ?? m.Now) is { Ended: true } f ? (f, f.Total(Meter.All), detailOf, MeterLook.Targets, English) : default);
        if (now.Item1 == null || now != detailSeen) { detailSeen = now; detailSame = 0; return false; }
        return ++detailSame > 3; // a few more times: names and gear can arrive a little later
    }

    // The fights saved on disk, for the meter's own list: only their line (name, time, DPS), read when the list is opened. A fight is loaded when it is clicked.
    const int FromDisk = 100000; List<MeterHistory.Entry> savedList = new(); MeterHistory.Entry savedOpen;
    void ListSaved() => Task.Run(() => { var l = MeterHistory.List(100); Dispatcher.BeginInvoke(() => { savedList = l; if (meterHistory) DrawMeter(false); }); });
    void OpenSaved(int i)
    {
        if (i >= savedList.Count || MeterHistory.Load(savedList[i]) is not { } f) return;
        savedOpen = savedList[i]; opened = f; picked = null; detailOf = 0; ShowDetail(); DrawMeter(true);
    }

    /// <summary>Copies what the meter shows out of the fight being looked at.</summary>
    void Fill(Meter m, MeterView v)
    {
        double now = world.Now;
        long me = world.Me; v.Raid = world.InRaidTeam;
        // A dummy test: waiting, going on, or just ended. With several players, one for each.
        if (m.Dummy.Party is { Count: > 1 } party && (m.Dummy.Armed || m.Dummy.Running || m.Clock - m.Dummy.EndedAt < 20))
            foreach (var x in party) { int step = m.Dummy.IsWaiting(x) ? 0 : m.Dummy.IsRunning(x) ? 1 : 2; v.Tests.Add(new(step, x.Name, x.Seconds, x.Damage, step == 0 ? 0 : x.Dps, x.Goal, x.Limit, x.Target, x.WhoName, step < 2 && x.Who != 0 && !world.IsNear(x.Who), x.Died)); }
        if (m.Dummy.Now is { } test) v.Test = new(1, test.Name, test.Seconds, test.Damage, test.Dps, test.Goal, test.Limit, test.Target, test.WhoName, test.Who != 0 && !world.IsNear(test.Who));
        else if (m.Dummy.Waiting is { } wait) v.Test = new(0, wait.Name, 0, 0, 0, wait.Goal, wait.Limit, wait.Target, wait.WhoName, wait.Who != 0 && !world.IsNear(wait.Who));
        else if (m.Dummy.Ended is { } end && m.Clock - m.Dummy.EndedAt < 20) v.Test = new(2, end.Name, end.Seconds, end.Damage, end.Dps, end.Goal, end.Limit, end.Target, end.WhoName, false, end.Died);
        foreach (var (f, i) in m.Past.Select((f, i) => (f, i)))
        {
            string boss = f.Saved ?? (f.BossUuid != 0 ? m.MonsterName(f.Targets[f.BossUuid].Id) : "");
            // A dummy test is called by its name; with only one, its DPS and not that of everybody around.
            var tests = meterHistory ? m.Dummy.Within(f.Start, f.Last) : new(); var (called, kind) = Dummy.Label(tests);
            v.History.Add((boss, f.When, f.Seconds(Meter.All, now), tests.Count == 1 ? tests[0].Dps : f.Total(Meter.All) / f.Seconds(Meter.All, now), i, called, kind)); if (meterHistory) v.Ends[i] = (f.BossUuid == 0 ? -1 : f.BossKilled ? 1 : 0, f.BossLife);
        }
        if (meterHistory) for (int i = 0; i < savedList.Count; i++)
        {
            var e = savedList[i]; if (m.Past.Any(f => Math.Abs((f.When - e.When).TotalSeconds) < 1.5)) continue; // still in memory: already in the list
            var (called, kind) = TestIn(e); var tests = Dummy.Within(savedTests, e.When, e.Seconds); v.History.Add((e.Boss, e.When, e.Seconds, tests.Count == 1 ? tests[0].Dps : e.Dps, FromDisk + i, called, kind)); v.Ends[FromDisk + i] = (e.Killed, e.Life); if (opened != null && e == savedOpen) v.Lit = FromDisk + i;
        }
        v.Fights = m.Past.Count; v.Bosses = m.Past.Count(f => f.BossUuid != 0);
        foreach (var f in m.Past) { v.InCombat += f.Seconds(Meter.All, now); if (f.People.TryGetValue(me, out var mine)) v.BestDps = Math.Max(v.BestDps, mine.Damage[0] / f.Seconds(Meter.All, now)); }
        var fight = opened ?? picked ?? m.Now;
        if (fight == null) { if (MeterLook.KeepPlayers) Nearby(m, v); return; }
        if ((picked != null || opened != null) && m.Now != null && !m.Now.Ended && m.Now != fight) v.LiveDps = m.Now.Total(Meter.All) / m.Now.Seconds(Meter.All, now);
        v.Fight = opened != null ? -2 : picked != null ? Math.Max(0, m.Past.IndexOf(picked)) : -1;
        v.Raid = fight.Ended ? fight.Raid : v.Raid; if (v.Raid && !fight.People.Values.Any(p => p.Uuid != me && p.Uuid != -1)) v.Raid = false;
        v.Empty = false; v.Live = !fight.Ended; v.Missing = fight.Incomplete ? Math.Round(fight.Missing, 2) : 0;
        // After a fight, it stays for the time chosen; then the card of the session (or nothing).
        if (picked == null && opened == null && fight.Ended && now - fight.Last > MeterLook.KeepSeconds[MeterLook.Keep]) { if (MeterLook.KeepPlayers) Nearby(m, v); else { v.Card = true; Profile(m, v); } return; }
        v.Old = fight.Ended && picked == null && opened == null;
        int w = MeterLook.Targets;
        v.Seconds = fight.Seconds(w, now);
        if (fight.Saved != null) v.Boss = fight.Saved;
        else
        {
            var b = world.BossOf(m, fight); v.Boss = b.Name ?? ""; v.BossLife = fight.Ended ? -1 : b.Life;
            if (!fight.Ended && b.Life >= 0) BossPace(fight, b.Life, b.EnrageAt, now, v);
            if (!fight.Ended && b.EnrageTotal > 0) v.BossEnrageTotal = b.EnrageTotal;
            v.BossEnraged = !fight.Ended && b.Enraged; if (v.BossEnraged) v.BossEnrage = v.BossLifeAtEnrage = -1; // it is here: no mark any more
            v.Doing = world.BossDoing(fight); if (v.Doing is { Cast: not 0 } doing) v.CastName = CastTitle(m, doing.Cast);
        }
        FillExtras(m, fight, v);
        CountPulls(m, fight, v); EndRecap(m, fight, v);
        var people = fight.People.Values.Where(p => (p.Damage[w] > 0 || p.Heal > 0) && (MeterLook.Whose == 2 || MeterLook.Whose == 1 && p.Mate || p.Uuid == me || p.Uuid == -1)).OrderByDescending(p => p.Damage[w]).ToList();
        long total = people.Sum(p => p.Damage[w]);
        v.Total = total; v.Dps = total / v.Seconds;
        if (MeterLook.SoloSkills && people.Count == 1 && (people[0].Uuid == me || people[0].Uuid == -1))
        {
            var p = people[0];
            foreach (var k in p.Skills.Values.Where(k => k.Damage[w] > 0).OrderByDescending(k => k.Damage[w]))
                v.Rows.Add(new(0, m.SkillName(k.Id, k.Buff), p.Class, 0, 0, k.Damage[w] / v.Seconds, 0, (double)k.Damage[w] / Math.Max(1, total), k.Damage[w], false, true, m.SkillIcon(k.Id)));
            return;
        }
        foreach (var p in people)
        {
            (string, string, double, int)[] imgs = null;
            // The imagines in the order they were first seen, so each one keeps its place.
            if (fight.Saved == null && m.Worn(p.Uuid) is { Count: > 0 } seen)
                imgs = seen.OrderByDescending(i => i.Tier >= 0).Take(2).Select(i => (m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, Math.Clamp(i.Ready - now, 0, 300), i.Tier)).ToArray();
            else if (p.Imagines.Count > 0)
                imgs = p.Imagines.Values.Where(i => m.Imagines.ContainsKey(i.Id)).Take(2).Select(i => (m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, 0.0, i.Tier)).ToArray();
            v.Rows.Add(new(p.Uuid, p.Name, p.Class, p.Power, p.Deaths, p.Damage[w] / v.Seconds, p.Heal / fight.Seconds(Meter.All, now), (double)p.Damage[w] / Math.Max(1, total), p.Damage[w], p.Uuid == me || p.Uuid == -1, false, "", imgs, p.Group, p.Hits > 0 ? (double)p.Crits / p.Hits : 0, p.Hits > 0 ? (double)p.Lucky / p.Hits : 0, BadHits(p, v), world.IsFallen(fight, p), !fight.Ended && world.IsTurned(p.Uuid)) { Season = p.Season, Vow = v.Fight == -1 && fight.Saved == null ? world.VowOf(p.Uuid == -1 ? me : p.Uuid) : Vows.In(p), Weapon = fight.Saved == null && MeterLook.ShowWeapon ? WeaponOf(m, p.Uuid == -1 ? me : p.Uuid) : default });
        }
    }

    /// <summary>The name of a boss skill; many have none in the game's tables.</summary>
    static string CastTitle(Meter m, int skill) { string s = m.SkillName(skill, false); return s.StartsWith('#') ? World.MidnightName(skill, 0) ?? T("Habilidad sin nombre", "Unnamed skill") : s; }

    /// <summary>Which attempt on this boss it is, in raids (or everywhere, if chosen so).</summary>
    void CountPulls(Meter m, Meter.Fight f, MeterView v)
    {
        if (MeterLook.Pulls == 0 || MeterLook.Pulls == 1 && !v.Raid || f.BossUuid == 0 || opened != null || picked != null) return;
        var t = m.TryOf(f.Scene ?? 0, v.Boss, DateTime.Now, false);
        v.Won = f.BossKilled; v.Pull = (t?.Pulls ?? 0) + (f.Ended ? 0 : 1); v.Wipes = t?.Wipes ?? 0; v.Kills = t?.Kills ?? 0;
    }

    /// <summary>The app opened again in the middle of a raid: the pulls of the last hours count too.</summary>
    void CountSavedPulls()
    {
        try
        {
            var saved = MeterHistory.List(80).Where(e => e.Boss != "" && e.Killed >= 0 && (DateTime.Now - e.When).TotalHours < 3).OrderBy(e => e.When).ToList();
            if (saved.Count > 0) world.ChangeMeter(m => { if (m.Tries.Count == 0) foreach (var e in saved) m.CountTry(e.Scene, e.Boss, e.Killed == 1, e.Life, e.When); });
        }
        catch { }
    }
    static Dictionary<int, string> mechanicNames; // the boss mechanics that hit as buffs: only read when a fight with falls ends
    Meter.Fight recapOf; readonly List<(string, string)> recap = new();
    /// <summary>When a boss fight ends: dead or not, your DPS against the attempt before, and who fell to what.</summary>
    void EndRecap(Meter m, Meter.Fight f, MeterView v)
    {
        if (!MeterLook.ShowRecap || !f.Ended || f.BossUuid == 0 || opened != null) return;
        if (recapOf != f)
        {
            recapOf = f; recap.Clear();
            string boss = m.MonsterName(f.Targets[f.BossUuid].Id); double secs = f.Seconds(Meter.All, f.Last);
            string head = f.BossKilled ? T($"✓ Jefe muerto en {MeterLook.Clock(secs)}", $"✓ Boss killed in {MeterLook.Clock(secs)}") : f.BossLife >= 0 ? T($"✕ Wipe con el jefe al {f.BossLife * 100:0.#}%", $"✕ Wipe with the boss at {f.BossLife * 100:0.#}%") : "✕ Wipe";
            // The same boss just before this one: your DPS then and now.
            int at = m.Past.IndexOf(f); var before = at < 0 ? null : m.Past.Skip(at + 1).FirstOrDefault(x => x.BossUuid != 0 && x.Scene == f.Scene && m.MonsterName(x.Targets[x.BossUuid].Id) == boss);
            if (before != null && f.People.TryGetValue(world.Me, out var mine) && before.People.TryGetValue(world.Me, out var was) && was.Damage[0] > 0 && mine.Damage[0] > 0)
            {
                double a = was.Damage[0] / before.Seconds(Meter.All, before.Last), b = mine.Damage[0] / secs, ch = (b - a) / a * 100;
                head += T($"  ·  tu DPS {(ch >= 0 ? "+" : "")}{ch:0}% vs. el pull anterior", $"  ·  your DPS {(ch >= 0 ? "+" : "")}{ch:0}% vs. the last pull");
            }
            recap.Add((head, f.BossKilled ? "#43D17A" : "#FF8A7A"));
            var falls = f.People.Values.SelectMany(p => p.Falls.Select(x => (p, x))).OrderBy(x => x.x.At).ToList();
            foreach (var (p, x) in falls.Take(3)) recap.Add(($"☠ {MeterLook.Clock(x.At)}  {(p.Name == "" ? "?" : p.Name)}  ·  {Killer(m, x)}", Styles.Ink));
            if (falls.Count > 3) recap.Add((T($"y {falls.Count - 3} muertes más: míralas en el historial", $"and {falls.Count - 3} more deaths: see them in the history"), Styles.Soft));
            foreach (var line in BadRecap(m, f, boss)) recap.Add((line, "#F2A030"));
        }
        v.Recap.AddRange(recap);
    }

    /// <summary>The name of what hit a player; mechanics come as buffs, whose names are in the other catalog.</summary>
    static string HitName(Meter m, int id, bool buff, int by = 0)
    {
        if (id == 3395159 && !buff) return "Pizza"; // as in the warnings: the table calls it after something else
        string s = m == null ? "#" : m.SkillName(id, buff); if (!s.StartsWith('#')) return s;
        if (by == Meter.Self) return T("Efecto propio", "Own effect");
        if (!buff && World.MidnightName(id, by) is { } known) return known;
        mechanicNames ??= Catalog.Read().BuffNames.Where(b => b.Key >= 100000 && b.Value != "" && b.Value.All(c => c < 0x250)).ToDictionary(b => b.Key, b => b.Value.Split(" (")[0].Split(" _")[0]);
        return mechanicNames.TryGetValue(id, out var n) ? n : T("Ataque", "Attack");
    }
    /// <summary>What a player fell to: the last hit, its amount and whose it was.</summary>
    internal static string Killer(Meter m, Meter.Fall x)
    {
        var last = x.Blows.LastOrDefault(b => !b.Heal);
        if (x.Unseen) return T("No quedó anotado qué lo mató", "What killed them was not saved");
        if (last.Skill == 0) return T("mecánica del jefe", "boss mechanic");
        if (Meter.AtOnce(x)) return T($"Mecánica que mata de una vez (tenía {last.Life * 100:0}% de vida)", $"Mechanic that kills at once (had {last.Life * 100:0}% life)");
        string by = last.By > 0 ? m.MonsterName(last.By) : "";
        return HitName(m, last.Skill, last.Buff, last.By) + (last.Amount > 0 ? $" {MeterLook.Short(last.Amount)}" : "") + (LeftSays(x) is var left && left != "" ? " · " + left : by != "" ? $" ({by})" : "");
    }
    /// <summary>Whose the area that killed was: "left by Ew", or who held the boss there.</summary>
    internal static string LeftSays(Meter.Fall x) => string.IsNullOrEmpty(x.By.Name) ? "" : x.By.How switch
    {
        Meter.Whose.UnderBoss => T($"salió bajo el jefe, lo tenía {x.By.Name}", $"came out under the boss, held by {x.By.Name}"), Meter.Whose.Stack => T($"el stack era de {x.By.Name}", $"the stack was on {x.By.Name}"),
        Meter.Whose.Aimed => T($"iba para {x.By.Name}", $"aimed at {x.By.Name}"), _ => T($"la dejó {x.By.Name}", $"left by {x.By.Name}")
    };

    // The boss's life over the last seconds of this fight: its pace gives the time to kill and where the enrage will catch it.
    readonly List<(double T, double Life)> bossTrail = new(); Meter.Fight trailOf;
    void BossPace(Meter.Fight fight, double life, double enrageAt, double now, MeterView v)
    {
        if (trailOf != fight) { trailOf = fight; bossTrail.Clear(); }
        if (bossTrail.Count == 0 || now - bossTrail[^1].T >= .5) bossTrail.Add((now, life));
        while (bossTrail.Count > 2 && now - bossTrail[0].T > 30) bossTrail.RemoveAt(0);
        var (t0, l0) = bossTrail[0];
        double pace = now - t0 >= 3 ? (l0 - life) / (now - t0) : 0; // life lost per second
        if (pace > 0) v.BossKill = life / pace;
        if (!double.IsNaN(enrageAt) && enrageAt > now)
        {
            v.BossEnrage = enrageAt - now;
            if (pace > 0) v.BossLifeAtEnrage = life - pace * v.BossEnrage; // above 0: alive when the enrage comes
        }
    }

    /// <summary>A player's detail in the fight, in its own normal window (not an overlay): resizes, scrolls, and follows the fight while open.</summary>
    void ShowDetail()
    {
        FollowTest();
        if (detailOf == 0) { detailWin?.Close(); return; }
        var d = world.ReadMeter(m => Details(m, detailOf)) ?? (detailOf == TestDetail && !MeterLook.On ? Details(histNames ?? new Meter(), detailOf) : null); // a saved test opens with the meter off too
        if (d == null) { detailOf = 0; detailWin?.Close(); return; }
        AddMyStats(d);
        if (detailWin == null)
        {
            meterDetail = new MeterDetail { ListHeight = double.PositiveInfinity, Width = double.NaN, CornerRadius = new CornerRadius(0), BorderThickness = new Thickness(0) };
            var w = DarkWindow(meterDetail, 720, 820);
            if (!double.IsNaN(MeterLook.DetailLeft)) { w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = MeterLook.DetailLeft; w.Top = MeterLook.DetailTop; }
            w.LocationChanged += (_, _) => { MeterLook.DetailLeft = w.Left; MeterLook.DetailTop = w.Top; };
            meterDetail.Closed = w.Close; meterDetail.TestClicked = TestOther; meterDetail.CompareClicked = CompareDetail;
            w.Closed += (_, _) => { MeterLook.Save(); detailWin = null; meterDetail = null; detailOf = 0; testFight = null; testFrozen = false; };
            detailWin = w;
        }
        meterDetail.Set(d);
        detailWin.Title = $"{d.Name} — {T("detalle de la pelea", "fight detail")}";
        if (!detailWin.IsVisible) detailWin.Show();
    }

    /// <summary>A dark normal window: no white title bar, resizable from the edges, moved by dragging its top.</summary>
    Window DarkWindow(FrameworkElement view, double width, double height)
    {
        var w = new Window
        {
            Width = width, Height = height, MinWidth = 520, MinHeight = 300, Background = Hex("#121418"), WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.CanResize,
            BorderBrush = Hex("#2A2C31"), BorderThickness = new Thickness(1), Content = view,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = true, Topmost = true, Icon = panel.Icon,
        };
        System.Windows.Shell.WindowChrome.SetWindowChrome(w, new System.Windows.Shell.WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
        view.MouseLeftButtonDown += (_, e) => { if (e.GetPosition(view).Y < 60) try { w.DragMove(); } catch { } };
        Styles.Apply(Current);
        return w;
    }

    const long TestDetail = -7; Meter.Fight testFight; string testName = ""; long testOf; bool testMine = true; Dummy.Test frozenTest; bool testFrozen;
    /// <summary>The detail of whoever is being tested, open during a dummy test, stays as the test ended, even if you go on hitting; with the next test it follows the fight again.</summary>
    void FollowTest()
    {
        if (detailWin == null || opened != null || picked != null) return;
        if (testFrozen && detailOf == TestDetail) { // Another test after it: back to that player, live (whoever is still being tested along with them does not count).
            var (again, of) = world.ReadMeter(m => { long its = testMine ? 0 : testOf; return (m.Dummy.Running && !m.Dummy.Party.Contains(frozenTest), m.Dummy.IsRunning(its) ? its : m.Dummy.Of); });
            if (again) { testFrozen = false; testFight = null; detailOf = of != 0 ? of : world.Me; } return; }
        if (detailOf == 0) return;
        var (f, x) = world.ReadMeter(m => m.Dummy.Done.Take(CompareView.Most).FirstOrDefault(q => detailOf == (q.Who != 0 ? q.Who : world.Me)) is { } e && !ReferenceEquals(e, frozenTest) && m.Clock - e.EndedAt < 5 && !m.Dummy.IsRunning(e.Who)
            ? (m.Past.Prepend(m.Now).Where(q => q != null).Take(3).Select(q => TestFight.Cut(q, world.Me, e)).FirstOrDefault(c => c != null), e) : (null, null));
        if (x == null) return;
        frozenTest = x; if (f == null) return;
        testFight = f; testName = x.Name; testOf = x.Who; testMine = x.Mine; testFrozen = true; detailOf = TestDetail;
    }
    /// <summary>The details of a player: in the fight the meter shows, or in the one given; with a test, those of the test (its fight has only them). Keep: with the hits copied now, for a fight that has ended.</summary>
    DetailData Details(Meter m, long u, Meter.Fight of = null, Dummy.Test x = null, bool keep = false, int which = -1)
    {
        bool test = x != null || of == null && u == TestDetail; if (test && of == null && testFight == null) return null;
        string testName = x?.Name ?? this.testName; bool testMine = x?.Mine ?? this.testMine; long testOf = x?.Who ?? this.testOf;
        var fight = of ?? (test ? testFight : opened ?? picked ?? m.Now); if (test) u = -1; // a dummy test has its own detail: the meter goes on with its fight
        if (fight == null || !fight.People.TryGetValue(u, out var p)) return of != null ? null : Seen(m, u);
        double now = world.Now; int w = test ? 0 : which >= 0 ? which : MeterLook.Targets; double secs = fight.Seconds(w, now);
        long total = fight.People.Values.Sum(x => x.Damage[w]);
        var d = new DetailData
        {
            Uuid = u, Name = p.Name, Class = p.Class, Power = p.Power, Season = p.Season, Deaths = p.Deaths, Damage = p.Damage[w], Heal = p.Heal, Taken = p.Taken, Me = test ? testMine : u == world.Me || u == -1, CanTest = !test && (of == null ? opened == null && picked == null : of.Saved == null) && u != world.Me && u != -1, Seconds = secs,
            Dps = p.Damage[w] / secs, Share = (double)p.Damage[w] / Math.Max(1, total), Active = Math.Clamp(p.Active / fight.Seconds(Meter.All, now), 0, 1),
            Hits = p.Hits, Crits = p.Crits, Lucky = p.Lucky, Both = fight.Saved != null && p.Both == 0 && p.Log.Count == 0 && Math.Min(p.Crits, p.Lucky) > 50 ? -1 : p.Both, LuckyDamage = p.LuckyDamage, Misses = p.Misses, Max = p.Max, Kills = p.Kills,
            TakenHits = p.TakenHits, TakenMax = p.TakenMax, TakenCrits = p.TakenCrits, Blocks = p.Blocks, Shield = p.Shield, Healed = p.Healed,
            Rank = 1 + fight.People.Values.Count(x => x.Damage[w] > p.Damage[w]),
        };
        if (test) d.Test = testName;
        d.When = fight.When; d.Talents = Emblems.Fuller(p.Talents, TalentsOf(m, test ? testMine ? world.Me : testOf : u == -1 ? world.Me : u, fight.Saved != null ? p.Name : null, p.Class));
        d.CanCompare = test ? TestFight.Others(fight).Any() : fight.People.Values.Count(k => k.Damage[w] > 0) > 1;
        foreach (var k in p.Skills.Values.Where(k => k.Damage[w] > 0 || k.Heal > 0).OrderByDescending(k => k.Damage[w]).ThenByDescending(k => k.Heal))
        {
            d.Skills.Add((k.Id, m.SkillName(k.Id, k.Buff), m.SkillIcon(k.Id), k.Damage[w], k.Heal, k.Hits, k.Crits, k.Lucky, k.Max));
            d.SkillMore[k.Id] = (k.CritDamage, k.LuckyDamage, k.MaxCrit, k.MaxNormal, k.Min, k.Top.ToArray()); if (k.Extra > 0) d.Strikes[k.Id] = k.Extra; if (fight.Saved == null || p.Log.Count > 0) d.SkillBoth[k.Id] = k.Both;
        }
        foreach (var k in p.Wounds.Values.OrderByDescending(k => k.Taken).Take(8)) d.Wounds.Add((m.SkillName(k.Id, k.Buff), k.Taken));
        foreach (var (t, s) in p.Casts) d.Casts.Add((m.Imagines.TryGetValue(s, out var im) ? im.Icon : m.SkillIcon(s), m.SkillName(s, false), t));
        foreach (var g in p.Casts.Where(c => Meter.IsRole(c.Skill)).GroupBy(c => c.Skill).OrderByDescending(g => g.Count())) d.Roles.Add((m.SkillIcon(g.Key), m.SkillName(g.Key, false), g.Select(c => c.T).ToArray()));
        d.Names = m; d.Falls = p.Falls.ToArray();
        // Only since the first time it was seen coming out: opened in the middle of a fight, the counter is not known until the game shows it again.
        float since = p.Charged.FirstOrDefault(Charges.Shows, new(float.MaxValue, 0, 0)).At - .05f;
        if (p.Landed.Count > 0) d.Landed = p.Landed.Where(x => x.At >= since).GroupBy(x => x.Skill).ToDictionary(g => g.Key, g => (long)g.Count());
        // Copied only when its tab is open, unless they have to be kept.
        Func<TX[]> Copy<TX>(List<TX> list) { if (keep) { var now = list.ToArray(); return () => now; } return () => world.ReadMeter(_ => list.ToArray()) ?? list.ToArray(); }
        var (log, charged, landed, pressed) = (Copy(p.Log), Copy(p.Charged), Copy(p.Landed), Copy(p.Pressed));
        if (p.Log.Count > 0) d.Log = log; if (p.Charged.Count > 0) d.Charged = () => Charges.Sum(charged(), log());
        d.Buffs = new Meter.Fighter { Watched = p.Watched, Blind = p.Blind }; foreach (var (id, b) in p.Buffs) d.Buffs.Buffs[id] = new Meter.BuffTime { Seconds = b.Seconds, Stacks = b.Stacks, Times = b.Times, Most = b.Most };
        if (p.Charged.Count > 0 && p.Landed.Count > 0) d.Eaten = at => Charges.Eaten(charged(), landed(), at);
        if (p.Cycled.Count > 0) { var cycled = Copy(p.Cycled); d.Cycles = () => Cycles.Sum(cycled(), landed()); if (p.Class == 1 && p.Landed.Count > 0) 
        {
            // What the others did each second: when nobody hits, the boss cannot be hit. With fewer than three of them it says nothing.
            double[] Others()
            {
                var them = fight.People.Where(o => o.Key != u && o.Value.Damage[0] > 0).Select(o => o.Value.PerSecond).ToArray(); if (test || them.Length < 3) return null; int st = Math.Max(1, fight.Step);
                var sum = new double[them.Max(l => l.Count) * st]; foreach (var l in them) for (int i = 0; i < sum.Length; i++) if (i / st < l.Count) sum[i] += (double)l[i / st] / st; return sum;
            }
            var falls = d.Falls.Select(f => (float)f.At).ToArray(); var others = keep ? Others() : null;
            var signs = Copy(p.Signs); d.Conditions = () => LalaOverlay.Conditions.Sum(signs(), pressed(), ids => d.Skills.Where(k => ids.Contains(k.Id)).Sum(k => k.Damage), d.Seconds);
            var extras = Copy(p.Extras); d.Cuts = () => Cuts.Sum(cycled(), landed(), pressed(), falls, keep ? others : world.ReadMeter(_ => Others()), LalaOverlay.Cuts.Kit.Of(d.Buffs.Buffs.Keys, d.Talents, d.When), extras());
        } }
        if (p.Class == 1 && p.Signs.Count > 0 && p.Pressed.Any(x => x.Skill == Sigils.Ult)) { var spent = Copy(p.Signs); d.Ults = () => Sigils.Casts(spent(), pressed(), log(), d.Talents?.Buffs?.Contains(Sigils.LongFactor) == true ? 20 : 10); }
        if (p.Class == 1 && d.Conditions == null && p.Signs.Count > 0 && p.Log.Count > 0) { var signs = Copy(p.Signs); d.Conditions = () => Moon.Is(pressed()) ? Moon.Sum(signs(), pressed(), log(), d.Seconds) : null; }
        if (p.Class == 3 && p.Signs.Count > 0 && p.Log.Count > 0) { var signs = Copy(p.Signs); d.Conditions = () => Formless.Is(pressed()) ? Formless.Sum(signs(), pressed(), log(), d.Seconds, d.Talents) : null; }
        if (p.Class == 13 && p.Signs.Count > 0 && p.Log.Count > 0) { var signs = Copy(p.Signs); d.Conditions = () => Dissonance.Sum(signs(), log(), d.Seconds); }
        if (p.Log.Count > 0) d.Echo = () => Echoes.Sum(log(), pressed());
        if (test && !testMine) u = testOf; // what is known of them: imagines and gear
        var seenBy = m.Seen.GetValueOrDefault(u);
        var ids = p.Imagines.Keys.Concat(m.Worn(u).Select(i => i.Id)).Distinct().Where(m.Imagines.ContainsKey);
        foreach (var id in ids)
        {
            var hit = p.Imagines.GetValueOrDefault(id); var s = seenBy?.GetValueOrDefault(id);
            d.Imagines.Add((m.Imagines[id].Icon, m.Imagines[id].Name, s?.Tier >= 0 ? s.Tier : hit?.Tier ?? -1, hit?.Damage ?? 0, s == null ? 0 : Math.Clamp(s.Ready - now, 0, 300)));
        }
        // A saved fight has the damage every 2 s: back to one number a second, exact with your own hits, shared out for the others.
        int step = Math.Max(1, fight.Step);
        if (step == 1) d.Series = p.PerSecond.Select(x => (double)x).ToArray();
        else
        {
            d.Series = p.PerSecond.SelectMany(x => Enumerable.Repeat((double)x / step, step)).ToArray();
            if (p.Log.Count > 0 && p.Log.Count < Meter.MostHits && p.Log.Sum(h => (double)h.Value) >= p.Damage[0] * .98) { Array.Clear(d.Series); foreach (var h in p.Log) d.Series[Math.Clamp((int)h.At, 0, d.Series.Length - 1)] += h.Value; }
        }
        if (p.Given.Any(g => !g.Came))
        {
            var uses = p.Given.ToArray(); var fell = d.Falls.Select(f => (float)f.At).ToArray(); var had = d.Skills.Select(k => (k.Id, k.Damage)).ToArray();
            d.Given = () => { var (c, l) = (charged(), landed()); return LalaOverlay.Given.Sum(uses, fell, d.Series, d.Seconds, (a, b) => LalaOverlay.Given.Scythes(c, l, had, a, b)); };
        }
        AddGear(m, u, d, test ? null : p, !test && fight.Saved != null);
        return d;
    }

    /// <summary>Out of a fight: the players around now, with class, power, imagines and gear level; a click opens their gear.</summary>
    void Nearby(Meter m, MeterView v)
    {
        long me = world.Me; world.KnowNear();
        var people = m.Persons.Values.Where(k => k.Name != "" && world.IsNear(k.Uuid)).OrderByDescending(k => k.Uuid == me).ThenByDescending(k => k.Power).ToList();
        v.Nearby = true; v.Empty = people.Count == 0;
        foreach (var k in people)
        {
            (string, string, double, int)[] imgs = null;
            if (m.Worn(k.Uuid) is { Count: > 0 } seen)
                imgs = seen.OrderByDescending(i => i.Tier >= 0).Take(2).Select(i => (m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, Math.Clamp(i.Ready - world.Now, 0, 300), i.Tier)).ToArray();
            var worn = GearOf(m, k.Uuid); long gs = worn.Length == 0 ? 0 : (long)worn.Average(g => PieceLevel(m, k.Uuid, g.Slot, g.Id));
            v.Rows.Add(new(k.Uuid, k.Name, k.Class, k.Power, 0, 0, 0, 0, gs, k.Uuid == me, false, "", imgs) { Season = k.Season, Weapon = WeaponOf(m, k.Uuid) });
        }
    }

    /// <summary>A player only seen around (not in this fight): who they are, their gear and imagines.</summary>
    /// <summary>One normal window (not an overlay) with a player's gear and imagines: scrolls, resizes, and shows whoever was clicked last.</summary>
    Window playerWin; MeterDetail playerView;
    void PlayerWindow(long u)
    {
        var d = world.ReadMeter(m => Seen(m, u));
        if (d == null) return;
        AddMyStats(d);
        if (playerWin == null)
        {
            playerView = new MeterDetail { Tab = 5, ListHeight = double.PositiveInfinity, Width = double.NaN, CornerRadius = new CornerRadius(0), BorderThickness = new Thickness(0) };
            var w = DarkWindow(playerView, 720, 860);
            playerView.Closed = w.Close; playerView.TestClicked = TestOther;
            w.Closed += (_, _) => { playerWin = null; playerView = null; };
            playerWin = w;
        }
        playerView.Tab = 5; playerView.Set(d);
        playerWin.Title = $"{d.Name} — {T("equipo e imagines", "gear and imagines")}";
        if (!playerWin.IsVisible) playerWin.Show();
        playerWin.Activate();
    }

    DetailData Seen(Meter m, long u)
    {
        if (!m.Persons.TryGetValue(u, out var k)) return null;
        var d = new DetailData { Uuid = u, Name = k.Name, Class = k.Class, Power = k.Power, Season = k.Season, Level = k.Level, SeasonLevel = k.SeasonLevel, Me = u == world.Me, GearOnly = true, CanTest = u != world.Me, Rank = 0 };
        d.Talents = TalentsOf(m, u, null, k.Class); AddGear(m, u, d); // the talents first: what the pieces give goes by the spec
        foreach (var (id, tier) in k.Imagines) if (m.Imagines.TryGetValue(id, out var im)) d.Imagines.Add((im.Icon, im.Name, tier, 0, 0));
        return d;
    }
    /// <summary>Your own final stats (the game only sends them for you), as in the character screen.</summary>
    void AddMyStats(DetailData d)
    {
        if (!d.Me) return;
        var v = world.MyStats.Values;
        if (d.Power == 0 && v.TryGetValue(10030, out long pw)) d.Power = pw;
        foreach (var s in Stats.All) if (v.TryGetValue(s.Id, out long x) && (x != 0 || s.Id is 11710 or 11930 or 11780 or 11940 or 11950)) d.MyStats.Add((s.Name, Stats.Format(s, x), s.Color));
        // Your exact gear and emblem, from the character the game sends when you enter the game.
        var (pieces, emblem) = world.MyBuild;
        world.ReadMeter(m =>
        {
            if (pieces is { Count: > 0 })
            {
                // Each attribute id has a range per stat; the roll (0..100) says where in it the piece landed.
                string Exact(World.MyPiece p, int kind) => string.Join(";", p.Attrs.Where(a => a.Kind == kind).SelectMany(a =>
                    ((a.School ? m.SchoolLibs : m.Libs).TryGetValue(a.Id, out var r) ? r : "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x =>
                    {
                        var q = x.Split(':'); if (q.Length < 4) return "";
                        double lo = double.Parse(q[1], CultureInfo.InvariantCulture), hi = double.Parse(q[2], CultureInfo.InvariantCulture), v = Math.Round(lo + (hi - lo) * Math.Clamp(a.Roll, 0, 100) / 100.0);
                        return $"{q[0]}:{v.ToString(CultureInfo.InvariantCulture)}:{v.ToString(CultureInfo.InvariantCulture)}:{q[3]}";
                    })).Where(x => x != ""));
                d.Gear.Clear(); d.Extra.Clear();
                foreach (var p in pieces)
                {
                    if (!m.Gear.TryGetValue(p.Config, out var g)) continue;
                    d.Gear.Add((p.Slot, g.Name, World.MyPiece.Level(p.Slot, g.Gs, p.Raised), g.Quality, Exact(p, 0), Exact(p, 1)));
                    string sigil = p.Sigil == 0 ? "" : (m.ItemNames.TryGetValue(p.Sigil, out var sn) ? sn : $"#{p.Sigil}") + (p.SigilLevel > 0 ? T($" Nv.{p.SigilLevel}", $" Lv.{p.SigilLevel}") : "");
                    d.Extra[p.Slot] = (p.Refine, p.Perfection, p.MaxPerfection, Exact(p, 2), Exact(p, 3), sigil);
                }
                d.ExactGear = d.Gear.Count > 0;
            }
            if (emblem != null) foreach (var f in emblem) d.Emblem.Add(m.ItemNames.TryGetValue(f, out var n) ? n : $"#{f}");
            return 0;
        });
    }

    /// <summary>The talents known of a player: by who they are, or by name in a fight read from disk, which does not keep who they are.</summary>
    static Talents.Seen TalentsOf(Meter m, long u, string name, int cls)
    {
        bool Fits(Talents.Seen s) => cls == 0 || Talents.Of(s.Spec)?.Class == cls;
        if (string.IsNullOrEmpty(name) || u > 0xffff) { if (m.Talents.TryGetValue(u, out var s) && Fits(s)) return s; }
        return string.IsNullOrEmpty(name) ? null : m.Talents.Values.Where(s => s.Name == name && Fits(s)).MaxBy(s => s.When);
    }

    /// <summary>The weapon of a player for their row: its level and its color.</summary>
    (int Level, bool More, int Quality) WeaponOf(Meter m, long u)
    {
        int id = GearOf(m, u).FirstOrDefault(g => g.Slot == 200).Id; if (id == 0 || !m.Gear.TryGetValue(id, out var x)) return default;
        var (level, more) = LevelOf(m, u, 200, id); return (level, more, x.Quality);
    }
    (int Slot, int Id)[] GearOf(Meter m, long u) => world.GearOf(m, u);

    /// <summary>Puts in a detail what the player wears: in a fight that has ended, what they wore then; in those saved without it, what is known of them now, and it says so.</summary>
    void AddGear(Meter m, long u, DetailData d, Meter.Fighter then = null, bool saved = false)
    {
        void Add(int slot, int id, int level, bool more) { d.WeaponMore |= more; d.Gear.Add(m.Gear.TryGetValue(id, out var g) ? (slot, g.Name, level, g.Quality, g.Basic, m.AdvancedOf(id, d.Talents?.Spec ?? 0)) : (slot, $"#{id}", 0, 0, "", "")); }
        if (then?.Worn is { } worn) { foreach (var (slot, id, level, more) in worn) Add(slot, id, level, more); return; }
        if (saved) u = u == -1 ? world.Me : m.Persons.Values.Where(x => x.Name != "" && x.Name == then.Name && x.Class == then.Class).MaxBy(x => x.Seen)?.Uuid ?? 0;
        m.Persons.TryGetValue(u, out var k); if (k != null && d.Season == 0 && !saved) d.Season = k.Season;
        if (saved && k != null && k.Class != 0 && k.Class != then.Class) return; // another class now: that gear says nothing of this fight
        foreach (var (slot, id) in GearOf(m, u)) { var (level, more) = LevelOf(m, u, slot, id); Add(slot, id, level, more); }
        d.GearNow = saved && d.Gear.Count > 0; if (saved && k != null && d.Imagines.Count == 0) foreach (var (id, tier) in k.Imagines) if (m.Imagines.TryGetValue(id, out var im)) d.Imagines.Add((im.Icon, im.Name, tier, 0, 0));
    }

    // ---- The settings page: on the left a preview, on the right the tabs like the meter's own settings. ----

    const int MeterPage = 5;
    int meterTab;
    Action<bool> meterShown;

    UIElement BuildMeter()
    {
        var host = new ContentControl();
        void Fill() => host.Content = MeterSettings(Fill);
        meterShown = on => { if (on) Fill(); else { host.Content = null; IconStore.Release(); } };
        return host;
    }

    /// <summary>A setting of the meter changed: it is kept and seen at once.</summary>
    void MeterSaved() { MeterLook.Save(); World.MeterClearsOnZone = MeterLook.ClearOnZone; World.KeepPlayers = MeterLook.KeepPlayers; foreach (var en in new[] { false, true }) previews.Remove((9, en)); DrawMeter(true); if (meterWin != null) { meterWin.Zoom = MeterLook.Scale; meterWin.Clickable = !MeterLook.Locked; } }
    UIElement MeterSettings(Action again)
    {
        void Saved() { MeterSaved(); again(); }
        var page = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Left };
        var titles = new StackPanel();
        titles.Children.Add(new TextBlock { Text = T("Medidor de daño", "Damage meter"), FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        titles.Children.Add(new TextBlock { Text = T("DPS, daño, curación y daño recibido de cada jugador, pelea por pelea, con sus imagines. Apagado no lee nada ni ocupa memoria.", "DPS, damage, healing and damage taken of each player, fight by fight, with their imagines. Off, it reads nothing and takes no memory."), FontSize = 12.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 20, 0) });
        page.Children.Add(Spread(titles, Switch(MeterLook.On, on => { SetMeter(on); again(); })));
        if (MeterLook.On && !MeterLook.Shown) page.Children.Add(Spread(Txt(T("La ventana está oculta: sigue contando para el historial, la vida del grupo y los avisos.", "The window is hidden: it still counts for the history, the party life and the alerts."), 12, "#F2C230"), MakeButton(T("Mostrar", "Show"), (_, _) => { MeterLook.Shown = true; MeterLook.Save(); again(); })));

        var cols = new Grid { Margin = new Thickness(0, 18, 0, 0) };
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(460) }); cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); cols.ColumnDefinitions.Add(new ColumnDefinition());
        // The preview, with made-up players.
        var left = new StackPanel();
        left.Children.Add(Caption(T("Vista previa", "Preview")));
        left.Children.Add(Segmented(new[] { T("En grupo", "In a party"), T("En raid", "In a raid") }, previewRaid ? 1 : 0, i => { previewRaid = i == 1; again(); }));
        left.Children.Add(new Border { Height = 8 });
        var sample = new MeterPanel { View = previewRaid ? MeterPanel.RaidSample() : MeterPanel.Sample(), Opacity = MeterLook.Opacity, LayoutTransform = new ScaleTransform(1, 1) }; sample.Refresh();
        left.Children.Add(new Border { Child = new Viewbox { Child = sample, StretchDirection = StretchDirection.DownOnly, MaxWidth = 432 }, Background = new LinearGradientBrush(Styles.Parse("#2B3A4A"), Styles.Parse("#3D4A35"), 45), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new TextBlock { Text = T("Datos de ejemplo. En el juego: clic en un jugador para ver sus detalles, clic derecho para venir aquí; arrastra desde arriba para moverlo, y desde el borde derecho o el de abajo para cambiar su tamaño.", "Sample data. In the game: click a player for details, right-click to come here; drag from the top to move it, and from the right or bottom edge to resize it."), FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0) });
        cols.Children.Add(left);

        var right = new StackPanel(); Grid.SetColumn(right, 2);
        string[] tabs = { T("Conteo", "Counting"), T("Columnas", "Columns"), T("Filas", "Rows"), T("Cabecera y pie", "Header and footer"), T("Entre combates", "Between fights"), T("Estilo", "Style"), T("Historial", "History"), T("Jugadores", "Players"), T("Vida y avisos", "Life and alerts"), T("Análisis", "Analysis") };
        var tabRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        for (int i = 0; i < tabs.Length; i++)
        {
            int k = i; bool on = i == meterTab;
            var t = new Border { Padding = new Thickness(10, 5, 10, 6), Margin = new Thickness(0, 0, 4, 4), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = on ? Hex(Styles.AccentDark) : Brushes.Transparent, BorderBrush = Hex(on ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1), Child = new TextBlock { Text = tabs[i], FontSize = 12.5, Foreground = Hex(on ? Styles.Ink : Styles.Soft), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal } };
            t.MouseLeftButtonUp += (_, _) => { meterTab = k; again(); };
            tabRow.Children.Add(t);
        }
        right.Children.Add(tabRow);
        var box = new StackPanel(); right.Children.Add(Card(box));
        Grid Line(string name, UIElement control, string help = null, bool below = false)
        {
            var g = new Grid { Margin = new Thickness(0, 5, 0, 7) };
            if (below)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                g.Children.Add(new TextBlock { Text = name, FontSize = 12.5, Foreground = Hex(Styles.Ink), Margin = new Thickness(0, 0, 0, 6) });
                Grid.SetRow(control, 1); g.Children.Add(control); return g;
            }
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var n = new StackPanel(); n.Children.Add(new TextBlock { Text = name, FontSize = 12.5, Foreground = Hex(Styles.Ink) });
            if (help != null) n.Children.Add(new TextBlock { Text = help, FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 12, 0) });
            g.Children.Add(n); Grid.SetColumn(control, 1); g.Children.Add(control);
            return g;
        }
        UIElement Slide(double min, double max, double value, Func<double, string> text, Action<double> set)
        {
            var label = new TextBlock { Text = text(value), FontSize = 12, Foreground = Hex(Styles.Accent), Width = 50, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = 200, IsSnapToTickEnabled = true, TickFrequency = 1, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            s.ValueChanged += (_, _) => { set(s.Value); label.Text = text(s.Value); };
            s.PreviewMouseLeftButtonUp += (_, _) => Saved();
            var g = new StackPanel { Orientation = Orientation.Horizontal }; g.Children.Add(s); g.Children.Add(label); return g;
        }
        MeterTab(box, meterTab, again, Saved, (n, c, h, b) => Line(n, c, h, b), Slide);
        page.Children.Add(cols); cols.Children.Add(right);
        return page;
    }

    /// <summary>What one tab of the meter's settings has.</summary>
    void MeterTab(StackPanel box, int tab, Action again, Action Saved, Func<string, UIElement, string, bool, Grid> line, Func<double, double, double, Func<double, string>, Action<double>, UIElement> Slide)
    {
        Grid Line(string name, UIElement control, string help = null, bool below = false) => line(name, control, help, below);
        UIElement Flag(bool v, Action<bool> set) => Switch(v, x => { set(x); Saved(); });
        switch (tab)
        {
            case 0:
                box.Children.Add(Line(T("Objetivos", "Targets"), Segmented(new[] { T("Todo", "All"), T("Jefes + élites", "Bosses + elites"), T("Jefes", "Bosses") }, MeterLook.Targets, i => { MeterLook.Targets = i; Saved(); }), T("Qué daño cuenta. Con jefes, el tiempo es el de la pelea con el jefe.", "Which damage counts. With bosses, the time is that of the boss fight.")));
                box.Children.Add(Line(T("Daño de quién", "Whose damage"), Segmented(new[] { T("Yo", "Me"), T("Grupo", "Group"), T("Todos", "Everyone") }, MeterLook.Whose, i => { MeterLook.Whose = i; Saved(); }), T("Grupo: los jugadores que estuvieron cerca de ti en la pelea.", "Group: the players that were near you in the fight.")));
                box.Children.Add(Line(T("Tus habilidades en solitario", "Your skills when alone"), Flag(MeterLook.SoloSkills, x => MeterLook.SoloSkills = x), T("Si solo estás tú, cada fila es una de tus habilidades.", "If it is only you, each row is one of your skills.")));
                box.Children.Add(Caption(T("Detección de combate", "Combat detection"), 10));
                box.Children.Add(Line(T("Estás en combate mientras", "You are in combat while"), Segmented(new[] { T("El juego lo indique", "The game says so"), T("Golpees", "You hit"), T("Tu grupo golpee", "Your group hits") }, MeterLook.Combat, i => { MeterLook.Combat = i; Saved(); }), below: true));
                box.Children.Add(Line(T("Y durante este tiempo después", "And this long after"), Segmented(MeterLook.AfterSeconds.Select(x => $"{x:0} s").ToArray(), MeterLook.After, i => { MeterLook.After = i; Saved(); }), below: true));
                box.Children.Add(Line(T("Trash de mazmorra en una sola pelea", "Dungeon trash as one fight"), Flag(MeterLook.OneWay, x => MeterLook.OneWay = x), T("No se reinicia entre grupos de enemigos: sigue hasta el jefe. Caminar no baja el DPS.", "It does not restart between groups of enemies: it goes on until the boss. Walking does not lower the DPS.")));
                box.Children.Add(new TextBlock { Text = T("Con un jefe vivo y herido la pelea espera más (cambios de fase). Las pausas no cuentan en el DPS.", "With a living, hurt boss the fight waits longer (phase changes). Pauses do not count in the DPS."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -2, 0, 6) });
                box.Children.Add(Caption(T("Historial", "History"), 10));
                box.Children.Add(Line(T("Mantener último combate", "Keep last fight"), Segmented(new[] { "10 s", "30 s", "60 s", "120 s", T("Hasta el siguiente", "Until the next") }, MeterLook.Keep, i => { MeterLook.Keep = i; Saved(); }), below: true));
                box.Children.Add(Line(T("Borrar al cambiar de zona", "Clear when changing zone"), Flag(MeterLook.ClearOnZone, x => MeterLook.ClearOnZone = x), T("Lo de la sesión; las peleas guardadas en disco quedan.", "What is in the session; fights saved on disk stay.")));
                break;
            case 1:
                box.Children.Add(new TextBlock { Text = T("Usa las flechas para cambiar el orden. Si el medidor es angosto, las menos importantes se ocultan solas.", "Use the arrows to change the order. In a narrow meter, the least important ones hide on their own."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
                var columns = new Dictionary<string, (string, Func<bool>, Action<bool>)> { ["power"] = ("Ability Score", () => MeterLook.ShowPower, x => MeterLook.ShowPower = x), ["season"] = (T("Fuerza de temporada", "Season Strength"), () => MeterLook.ShowSeason, x => MeterLook.ShowSeason = x), ["deaths"] = (T("Muertes", "Deaths"), () => MeterLook.ShowDeaths, x => MeterLook.ShowDeaths = x), ["crit"] = (T("Crítico", "Crit"), () => MeterLook.ShowCrit, x => MeterLook.ShowCrit = x), ["luck"] = (T("Suerte", "Lucky"), () => MeterLook.ShowLuck, x => MeterLook.ShowLuck = x), ["dps"] = ("DPS", () => MeterLook.ShowDps, x => MeterLook.ShowDps = x), ["hps"] = (T("Curación por segundo", "Healing per second"), () => MeterLook.ShowHps, x => MeterLook.ShowHps = x), ["share"] = (T("Porcentaje", "Share"), () => MeterLook.ShowShare, x => MeterLook.ShowShare = x), ["total"] = (T("Daño total", "Total damage"), () => MeterLook.ShowTotal, x => MeterLook.ShowTotal = x) };
                for (int i = 0; i < MeterLook.Order.Count; i++)
                {
                    int at = i; var (n, get, set) = columns[MeterLook.Order[i]];
                    UIElement Arrow(string glyph, int to, string tip)
                    {
                        bool can = to >= 0 && to < MeterLook.Order.Count;
                        var a = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Foreground = Hex(can ? Styles.Soft : "#3A3D44"), Padding = new Thickness(6, 5, 6, 5), Cursor = can ? Cursors.Hand : null, VerticalAlignment = VerticalAlignment.Center, ToolTip = can ? tip : null };
                        if (can) a.MouseLeftButtonUp += (_, _) => { var k = MeterLook.Order[at]; MeterLook.Order.RemoveAt(at); MeterLook.Order.Insert(to, k); Saved(); };
                        return a;
                    }
                    var side = new StackPanel { Orientation = Orientation.Horizontal };
                    side.Children.Add(Arrow("\uE70E", at - 1, T("Más a la izquierda", "Further left"))); side.Children.Add(Arrow("\uE70D", at + 1, T("Más a la derecha", "Further right"))); side.Children.Add(new Border { Width = 8 }); side.Children.Add(Flag(get(), set));
                    box.Children.Add(Line(n, side));
                }
                box.Children.Add(new Border { Height = 1, Background = Hex(Styles.Line), Margin = new Thickness(0, 4, 0, 4) });
                box.Children.Add(Line(T("Imagines y su enfriamiento", "Imagines and their cooldown"), Flag(MeterLook.ShowImagines, x => MeterLook.ShowImagines = x)));
                box.Children.Add(Line(T("Voto del Oath Trial", "Oath Trial vow"), Flag(MeterLook.ShowVow, x => MeterLook.ShowVow = x), T("Al lado del nombre, qué atributo eligió cada uno: Crit, Haste, Mastery, Luck o Versatility.", "Next to the name, the attribute each one picked: Crit, Haste, Mastery, Luck or Versatility.")));
                box.Children.Add(Line(T("Nivel del arma en pelea", "Weapon level in a fight"), Flag(MeterLook.ShowWeapon, x => MeterLook.ShowWeapon = x), T("En la lista, al lado del nombre, solo si hay espacio.", "In the list, next to the name, only if there is room.")));
                box.Children.Add(Line(T("Puesto (1, 2, 3…) en raid", "Rank (1, 2, 3…) in raids"), Flag(MeterLook.ShowRank, x => MeterLook.ShowRank = x)));
                break;
            case 2:
                box.Children.Add(Line(T("Filas", "Rows"), Slide(3, 24, MeterLook.Rows, v => $"{v:0}", v => MeterLook.Rows = (int)v)));
                box.Children.Add(Line(T("Alto de fila", "Row height"), Slide(18, 40, MeterLook.RowHeight, v => $"{v:0} px", v => MeterLook.RowHeight = v)));
                box.Children.Add(Line(T("Alto de fila en raid", "Row height in raids"), Slide(14, 40, MeterLook.RaidRowHeight, v => $"{v:0} px", v => MeterLook.RaidRowHeight = v)));
                box.Children.Add(Line(T("Tamaño de letra", "Text size"), Slide(70, 150, MeterLook.TextSize * 100, v => $"{v:0}%", v => MeterLook.TextSize = v / 100)));
                box.Children.Add(Line(T("En raid, mostrar a todos", "In raids, show everybody"), Flag(MeterLook.RaidAll, x => MeterLook.RaidAll = x), T("Los 20 a la vez, sin importar el número de filas.", "All 20 at once, whatever the number of rows.")));
                box.Children.Add(Line(T("Ícono de clase", "Class icon"), Flag(MeterLook.ShowIcon, x => MeterLook.ShowIcon = x)));
                break;
            case 3:
                box.Children.Add(Line(T("Tiempo de pelea", "Fight time"), Flag(MeterLook.ShowTimer, x => MeterLook.ShowTimer = x)));
                box.Children.Add(Line(T("Jefe y su vida", "Boss and its life"), Flag(MeterLook.ShowBoss, x => MeterLook.ShowBoss = x)));
                box.Children.Add(Line(T("Barra de break del jefe", "Boss break bar"), Flag(MeterLook.ShowBreak, x => MeterLook.ShowBreak = x), T("En algunos jefes de raid es tan grande que casi no baja.", "On some raid bosses it is so big that it hardly moves.")));
                box.Children.Add(Line(T("A quién apunta el jefe", "Who the boss is on"), Flag(MeterLook.ShowAim, x => MeterLook.ShowAim = x)));
                box.Children.Add(Line(T("Qué está casteando", "What it is casting"), Flag(MeterLook.ShowCast, x => MeterLook.ShowCast = x), T("Con el tiempo que le queda. En una habilidad nueva, el tiempo aparece desde la segunda vez.", "With the time left. For a new skill, the time shows from the second use on.")));
                box.Children.Add(Line("Ping", Flag(MeterLook.ShowPing, x => MeterLook.ShowPing = x)));
                box.Children.Add(Line(T("FPS del juego", "Game FPS"), Flag(MeterLook.ShowFps, x => MeterLook.ShowFps = x), Fps.Denied ? T("Windows no le da permiso a esta cuenta para leerlos. Abre Lala Overlay como administrador para verlos.", "Windows does not let this account read them. Open Lala Overlay as administrator to see them.") : null));
                box.Children.Add(Line(T("Contador de pulls", "Pull counter"), Segmented(new[] { T("No", "Off"), T("En raid", "In raids"), T("Siempre", "Always") }, MeterLook.Pulls, i => { MeterLook.Pulls = i; Saved(); }), T("Cuántos pulls van con ese jefe, cuántos wipes y si ya murió.", "How many pulls on that boss, how many wipes and whether it died.")));
                box.Children.Add(Line(T("Resumen al terminar contra un jefe", "Summary after a boss fight"), Flag(MeterLook.ShowRecap, x => MeterLook.ShowRecap = x), T("Vida que le quedó, tu DPS contra el pull anterior y quién murió con qué.", "Life it had left, your DPS against the last pull and who fell to what.")));
                box.Children.Add(Line(T("Pie con totales", "Footer with totals"), Flag(MeterLook.ShowFooter, x => MeterLook.ShowFooter = x)));
                break;
            case 4:
                box.Children.Add(Line(T("Cuando no hay pelea", "When there is no fight"), Segmented(new[] { T("Resumen de la sesión", "Session summary"), T("Ocultar", "Hide") }, MeterLook.Between, i => { MeterLook.Between = i; Saved(); }), T("Después del tiempo de \"Mantener último combate\": jefes, combates, tu mejor DPS y el tiempo en combate.", "After the \"Keep last fight\" time: bosses, fights, your best DPS and time in combat.")));
                break;
            case 5:
                box.Children.Add(Line(T("Estilo", "Style"), Segmented(new[] { "Original", T("Sólido", "Solid"), T("Flotante", "Floating"), T("Neón", "Neon") }, MeterLook.Style, i => { MeterLook.Style = i; Saved(); })));
                box.Children.Add(Line(previewRaid ? T("Forma en raid", "Arrangement in raids") : T("Forma en grupo", "Arrangement in a party"), Arrangements(Saved), below: true));
                int shape = previewRaid ? MeterLook.RaidLayout : MeterLook.Layout;
                box.Children.Add(Line(T("Ancho", "Width"), Slide(shape is MeterPanel.Compact or MeterPanel.BarsOnly ? 180 : 300, 1200, MeterLook.Widths[shape], v => $"{v:0} px", v => MeterLook.Widths[shape] = Math.Round(v / 5) * 5)));
                box.Children.Add(Line(T("Escala", "Scale"), Slide(50, 200, MeterLook.Scale * 100, v => $"{v:0}%", v => MeterLook.Scale = v / 100)));
                box.Children.Add(Line(T("Opacidad", "Opacity"), Slide(20, 100, MeterLook.Opacity * 100, v => $"{v:0}%", v => MeterLook.Opacity = v / 100)));
                box.Children.Add(Line(T("Fondo", "Background"), Slide(0, 115, MeterLook.Back * 100, v => $"{v:0}%", v => MeterLook.Back = v / 100)));
                box.Children.Add(Line(T("Color de las barras", "Bar color strength"), Slide(20, 200, MeterLook.Bar * 100, v => $"{v:0}%", v => MeterLook.Bar = v / 100)));
                box.Children.Add(Line(T("Esquinas", "Corners"), Slide(-1, 20, MeterLook.Corner, v => v < 0 ? "Auto" : $"{v:0} px", v => MeterLook.Corner = v)));
                box.Children.Add(Line(T("Frecuencia de actualización", "Update rate"), Segmented(new[] { "50 ms", "100 ms", "250 ms", "500 ms", "1 s" }, MeterLook.Refresh, i => { MeterLook.Refresh = i; Saved(); }), below: true));
                box.Children.Add(new TextBlock { Text = T("Más rápido se ve más fluido; más lento usa menos CPU.", "Faster looks smoother; slower uses less CPU."), FontSize = 11, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, -2, 0, 6) });
                box.Children.Add(Line(T("Bloquear (los clics pasan al juego)", "Lock (clicks go to the game)"), Flag(MeterLook.Locked, x => MeterLook.Locked = x)));
                break;
            case 6: HistoryTab(box, again); break;
            case 8: TeamTab(box, (n, c, h, b) => Line(n, c, h, b), Saved); break;
            case 9: ExtrasTab(box, (n, c, h, b) => Line(n, c, h, b), Saved); break;
            default: PlayersTab(box, again); break;
        }
    }

    bool previewRaid;
    /// <summary>The arrangements to choose from, each one drawn small with the same made-up fight.</summary>
    UIElement Arrangements(Action saved)
    {
        var wrap = new WrapPanel();
        string[] names = { T("Lista completa", "Full list"), T("Por grupos", "By groups"), T("Compacto", "Compact"), T("Solo barras", "Bars only"), T("Tabla", "Table"), T("Línea fina", "Thin line") };
        int now = previewRaid ? MeterLook.RaidLayout : MeterLook.Layout;
        foreach (int i in previewRaid ? new[] { 0, 1, 4, 5, 2, 3 } : new[] { 0, 4, 5, 2, 3 })
        {
            bool on = i == now; int k = i;
            var look = new MeterPanel { Force = i, View = previewRaid ? MeterPanel.RaidSample() : MeterPanel.Sample(), IsHitTestVisible = false }; look.Refresh();
            var pic = new Border { Child = new Viewbox { Child = look, Stretch = Stretch.Uniform }, Width = 112, Height = 78, Background = new LinearGradientBrush(Styles.Parse("#2B3A4A"), Styles.Parse("#3D4A35"), 45), CornerRadius = new CornerRadius(5), Padding = new Thickness(5) };
            var s = new StackPanel(); s.Children.Add(pic); s.Children.Add(new TextBlock { Text = names[i], FontSize = 11.5, Foreground = Hex(on ? Styles.Ink : Styles.Soft), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 1) });
            var card = new Border { Child = s, Padding = new Thickness(4), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), BorderBrush = on ? Hex(Styles.Accent) : Hex(Styles.Line), Background = Hex(on ? Styles.AccentDark : "#1A1B1F"), Cursor = Cursors.Hand };
            System.Windows.Automation.AutomationProperties.SetName(card, names[i]);
            card.MouseLeftButtonUp += (_, _) => { if (previewRaid) MeterLook.RaidLayout = k; else MeterLook.Layout = k; saved(); };
            wrap.Children.Add(card);
        }
        return wrap;
    }

    string playerSearch = "";
    /// <summary>The players seen around (like ZDPS): search one and open their gear and imagines.</summary>
    void PlayersTab(StackPanel box, Action again)
    {
        box.Children.Add(Spread(new TextBlock { Text = T("Guardar los jugadores cercanos", "Keep the players around"), FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center },
            Switch(MeterLook.KeepPlayers, x => { MeterLook.KeepPlayers = x; World.KeepPlayers = x; MeterLook.Save(); again(); })));
        box.Children.Add(new TextBlock { Text = T("Con el medidor encendido, anota a cada jugador que pasa cerca (también fuera de pelea) con su equipo e imagines. Solo en memoria y hasta 400: al cerrar la app se olvidan.", "With the meter on, notes every player that comes near (also out of fights) with their gear and imagines. Only in memory, up to 400: they are forgotten when the app closes."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 10) });
        if (!MeterLook.On) { box.Children.Add(new TextBlock { Text = T("Enciende el medidor para empezar a verlos.", "Turn the meter on to start seeing them."), FontSize = 12, Foreground = Hex(Styles.Soft) }); return; }
        var search = new TextBox { Text = playerSearch, FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 8), Background = Hex("#1C1D21"), Foreground = Hex(Styles.Ink), CaretBrush = Hex(Styles.Ink), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), ToolTip = T("Buscar por nombre", "Search by name") };
        var list = new StackPanel();
        var count = new TextBlock { FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 6) };
        void Fill()
        {
            list.Children.Clear();
            var (all, named) = world.ReadMeter(m => (m.Persons.Count, m.Persons.Values.Count(k => k.Name != "")));
            var people = world.ReadMeter(m => m.Persons.Values.Where(k => k.Name != "" && (playerSearch == "" || k.Name.Contains(playerSearch, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(k => k.Seen).Select(k => (k.Uuid, k.Name, k.Class, k.Power, Gs: k.Gear.Length == 0 ? 0 : k.Gear.Average(g => PieceLevel(m, k.Uuid, g.Slot, g.Id)), k.Seen)).ToList()) ?? new();
            count.Text = T($"Guardados {named} de {Meter.MostPersons}", $"Kept {named} of {Meter.MostPersons}") + (playerSearch != "" ? T($"  ·  {people.Count} coinciden con «{playerSearch}»", $"  ·  {people.Count} match «{playerSearch}»") : "");
            foreach (var k in people)
            {
                var g = new Grid { Background = Brushes.Transparent };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var cb = new SolidColorBrush(MeterPanel.ColorOf(k.Class)); cb.Freeze();
                var em = Emblem(k.Class, cb, 20); em.Margin = new Thickness(0, 0, 8, 0); g.Children.Add(em);
                var t = new StackPanel(); Grid.SetColumn(t, 1);
                t.Children.Add(new TextBlock { Text = k.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = cb });
                t.Children.Add(new TextBlock { Text = (Classes.FirstOrDefault(c => c.Id == k.Class).Name ?? "?") + (k.Power > 0 ? $"  ·  {"Ability Score"} {k.Power:N0}" : "") + $"  ·  {k.Seen:HH:mm}", FontSize = 11, Foreground = Hex(Styles.Soft) });
                g.Children.Add(t);
                var gs = new TextBlock { Text = k.Gs > 0 ? T($"Nv. {k.Gs:0}", $"Lv. {k.Gs:0}") : "", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Accent), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(gs, 2); g.Children.Add(gs);
                var cell = new Border { Child = g, Padding = new Thickness(8, 5, 8, 5), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = T("Ver equipo e imagines", "View gear and imagines") };
                cell.MouseEnter += (_, _) => cell.Background = Hex("#24262B"); cell.MouseLeave += (_, _) => cell.Background = Brushes.Transparent;
                long u = k.Uuid;
                cell.MouseLeftButtonUp += (_, _) => PlayerWindow(u);
                list.Children.Add(cell);
            }
            if (list.Children.Count == 0) list.Children.Add(new TextBlock { Text = T("Nadie todavía. Aparecen al pasar cerca de otros jugadores.", "Nobody yet. They appear when you pass near other players."), FontSize = 12, Foreground = Hex(Styles.Soft) });
        }
        search.TextChanged += (_, _) => { playerSearch = search.Text.Trim(); Fill(); };
        // A hint inside the empty search box.
        var hint = new TextBlock { Text = T("Buscar por nombre…", "Search by name…"), FontSize = 12.5, Foreground = Hex(Styles.Soft), IsHitTestVisible = false, Margin = new Thickness(11, 6, 0, 0), Visibility = playerSearch == "" ? Visibility.Visible : Visibility.Collapsed };
        search.TextChanged += (_, _) => hint.Visibility = search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        var sg = new Grid(); sg.Children.Add(search); sg.Children.Add(hint);
        box.Children.Add(count); box.Children.Add(sg); Fill();
        // The list refreshes itself every few seconds while it is on screen.
        var tick = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        tick.Tick += (_, _) => { if (!list.IsVisible) { tick.Stop(); return; } if (!search.IsKeyboardFocused) Fill(); };
        list.Loaded += (_, _) => tick.Start(); list.Unloaded += (_, _) => tick.Stop();
        box.Children.Add(new ScrollViewer { Content = list, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }

    /// <summary>The buttons that delete saved fights, by age or all: each says how many days it would delete, and asks first.</summary>
    UIElement DeleteFights(Action again)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var (n, d) in new[] { (T("Borrar más de 7 días", "Delete older than 7 days"), 7), (T("Borrar más de 30 días", "Delete older than 30 days"), 30), (T("Borrar todo", "Delete all"), 0) })
        {
            int many = MeterHistory.Older(d); string days = many == 1 ? T("1 día", "1 day") : T($"{many} días", $"{many} days");
            var b = MakeButton(n + (many == 0 ? T("  ·  no hay", "  ·  none") : $"  ·  {days}"), (_, _) =>
            {
                string ask = d == 0 ? T($"¿Borrar todas las peleas guardadas ({days})?", $"Delete all saved fights ({days})?") : T($"¿Borrar las peleas de hace más de {d} días ({days})?", $"Delete the fights older than {d} days ({days})?");
                if (MessageBox.Show(ask + T(" No se puede deshacer.", " It cannot be undone."), "Lala Overlay", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                MeterHistory.Forget(d); pullsRead.Clear(); histDelete = false; ListSaved(); again();
            });
            if (many == 0) { b.IsEnabled = false; b.Opacity = .45; }
            row.Children.Add(b);
        }
        return row;
    }

    /// <summary>The saved fights: how much they take, delete by age or all, and open one in the meter.</summary>
    void HistoryTab(StackPanel box, Action again)
    {
        var (days, bytes) = MeterHistory.Size();
        box.Children.Add(new TextBlock { Text = T($"Peleas guardadas en disco: {days} días, {bytes / 1024.0:0} KB. No ocupan memoria: solo se leen al abrir una.", $"Fights saved on disk: {days} days, {bytes / 1024.0:0} KB. They take no memory: one is only read when opened."), FontSize = 12.5, Foreground = Hex(Styles.Ink), TextWrapping = TextWrapping.Wrap });
        box.Children.Add(DeleteFights(again));
        var save = Switch(World.SaveFights, x => { World.SaveFights = x; MeterLook.SaveFights = x; MeterLook.Save(); });
        box.Children.Add(Spread(new TextBlock { Text = T("Guardar las peleas", "Save fights"), FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center }, save));
        box.Children.Add(Caption(T("Últimas peleas", "Latest fights"), 12));
        var list = new StackPanel();
        foreach (var e in MeterHistory.List(60))
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel();
            t.Children.Add(new TextBlock { Text = FightName(e) + "  ·  " + MeterLook.Clock(e.Seconds), FontSize = 12.5, Foreground = Hex(Styles.Ink) });
            t.Children.Add(new TextBlock { Text = e.When.ToString("g") + (e.Top != "" ? "  ·  " + T("primero: ", "top: ") + e.Top : ""), FontSize = 11, Foreground = Hex(Styles.Soft) });
            g.Children.Add(t);
            var dps = new TextBlock { Text = MeterLook.Short(e.Dps) + " DPS", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Accent), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(dps, 1); g.Children.Add(dps);
            var cell = new Border { Child = g, Padding = new Thickness(8, 5, 8, 5), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, ToolTip = T("Ver en el medidor", "View in the meter") };
            cell.MouseEnter += (_, _) => cell.Background = Hex("#24262B"); cell.MouseLeave += (_, _) => cell.Background = Brushes.Transparent;
            cell.MouseLeftButtonUp += (_, _) => { if (!MeterLook.On) return; opened = MeterHistory.Load(e); detailOf = 0; ShowDetail(); MakeMeterWindows(); DrawMeter(true); meterWin.Show(); };
            list.Children.Add(cell);
        }
        if (list.Children.Count == 0) list.Children.Add(new TextBlock { Text = T("Todavía no hay peleas guardadas.", "No saved fights yet."), FontSize = 12, Foreground = Hex(Styles.Soft) });
        box.Children.Add(new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }

    /// <summary>Test: the meter and the details of the best player as they would look for the biggest fight of a recording.</summary>
    public static void MeterReplayPhoto(World w, string folder)
    {
        var app = (App)Current ?? new App(); Styles.Apply(app); app.world = w;
        w.ChangeMeter(m => { int best = 0; for (int i = 0; i < m.Past.Count; i++) if (m.Past[i].Total(0) > m.Past[best].Total(0)) best = i; if (Environment.GetCommandLineArgs().Contains("--second") && m.Past.Count > 1) best = Enumerable.Range(0, m.Past.Count).OrderByDescending(i => m.Past[i].Total(0)).ElementAt(1); if (Environment.GetCommandLineArgs().Contains("--with-ult") && m.Past.FindIndex(f => f.People.Values.Any(q => q.Pressed.Any(x => x.Skill == Sigils.Ult))) is >= 0 and var wu) best = wu; app.picked = m.Past.Count > 0 && !Environment.GetCommandLineArgs().Contains("--live") ? m.Past[best] : null; });
        if (Environment.GetCommandLineArgs().Contains("--ults"))
        {
            // Each ultimate of the recording, and the same from the fights as they were saved.
            string Ults(Meter m, Meter.Fight f, long u) => string.Join(" ", (app.Details(m, u, f)?.Ults?.Invoke() ?? Array.Empty<Sigils.Cast>()).Select(c => $"{c.At:0.0}s:{c.Count}{(c.AtLeast ? "+" : "")}:{c.Damage}:{c.Best}"));
            w.ReadMeter(m => { File.WriteAllLines(Path.Combine(folder, "ults.txt"), m.Past.Concat(MeterHistory.FolderOverride == null ? Enumerable.Empty<Meter.Fight>() : MeterHistory.List().Select(e => MeterHistory.Load(e)).Where(f => f != null)).SelectMany(f => f.People.Where(q => q.Value.Pressed.Any(x => x.Skill == Sigils.Ult)).Select(q => $"{f.Start:0} {q.Key} {Ults(m, f, q.Key)}"))); return 0; });
        }
        { var ar = Environment.GetCommandLineArgs(); if (Array.IndexOf(ar, "--width") is >= 0 and var wi && wi + 1 < ar.Length) MeterLook.Widths[0] = double.Parse(ar[wi + 1]); if (ar.Contains("--no-gear")) w.ReadMeter(m => { if (m.Persons.TryGetValue(w.Me, out var own)) { own.Gear = Array.Empty<(int, int)>(); own.WeaponLook = 0; } return 0; }); if (ar.Contains("--no-gear")) w.ReloadMine(); } var v = new MeterView(); w.ReadMeter(m => { app.Fill(m, v); return 0; });
        if (Environment.GetCommandLineArgs().Contains("--lost")) MeterDetail.LostOpen = true;
        if (Environment.GetCommandLineArgs().Contains("--waves"))
        {
            // What a Dissonance did in each fight of the recording, and the same from the fights as they were saved.
            string Waves(Meter m, Meter.Fight f, long u) => app.Details(m, u, f)?.Conditions?.Invoke() is not { Waves: { } k } c ? "-" : $"{k.Shots.Length} {k.Shots.Sum(x => x.Had)} {k.Shots.Sum(x => x.Damage)} beat {k.Shots.Count(x => x.By == Dissonance.Beat)} song {k.Shots.Count(x => x.By == Dissonance.Rhapsody)} | " + string.Join(" ", k.Stages.Select(x => $"{x.At:0.0}:{x.Damage}:{x.Waves:0.0}")) + $" out {k.Outside} | " + string.Join(" ", c.Needs.Select(n => $"{n.Met}/{n.Of}:{n.Damage}")) + " | " + string.Join(" ", c.Ups.Select(x => $"{x.Buff}:{x.Share:0.000}"));
            w.ReadMeter(m => { File.WriteAllLines(Path.Combine(folder, "ondas.txt"), m.Past.Select(f => ("now  ", f)).Concat(MeterHistory.FolderOverride == null ? Enumerable.Empty<(string, Meter.Fight)>() : MeterHistory.List().Select(e => MeterHistory.Load(e)).Where(f => f != null).Select(f => ("saved", f))).SelectMany(q => q.Item2.People.Where(o => o.Value.Class == 13).Select(o => $"{q.Item1} {q.Item2.Total(0)} {Waves(m, q.Item2, o.Key)}")).OrderBy(x => x[6..])); return 0; });
        }
        // Ask for the icons first (they load in the background) and give them a moment.
        DetailData top = v.Rows.Count > 0 ? w.ReadMeter(m => app.Details(m, v.Rows[0].Uuid)) : null;
        foreach (var r in v.Rows) foreach (var im in r.Imagines ?? Array.Empty<(string, string, double, int)>()) IconStore.Get(im.Item1);
        if (top != null) foreach (var k in top.Skills) IconStore.Get(k.Item3);
        for (int i = 0; i < 40; i++) { System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background); System.Threading.Thread.Sleep(100); }
        var fall = w.ReadMeter(m => m.Past.SelectMany(f => f.People.Values).SelectMany(q => q.Falls).Where(x => x.Blows.Count(b => !b.Heal) > 0).OrderByDescending(x => string.IsNullOrEmpty(x.By.Name) ? 0 : x.By.How == Meter.Whose.Stack ? 2 : 1).ThenByDescending(x => x.Blows.Count(b => !b.Heal)).Select(x => DeathNotice(m, x, double.MaxValue)).FirstOrDefault());
        var fell = w.ReadMeter(m => m.Past.OrderByDescending(f => f.People.Values.Sum(q => q.Falls.Count(x => !string.IsNullOrEmpty(x.By.Name)))).FirstOrDefault()); if (fell != null) { var all = new StackPanel { Width = 900, Background = Hex("#15181B") }; app.fallOpen = -1; w.ReadMeter(m => { app.histNames = m; app.FallsTab(all, fell, () => { }); return 0; }); SavePhoto(all, Path.Combine(folder, "real-muertes.png")); }
        if (fall != null) { var card = new NoticePanel(); card.Add(fall); SavePhoto(card, Path.Combine(folder, "real-muerte.png")); }
        var p = new MeterPanel { View = v }; p.Refresh(); SavePhoto(p, Path.Combine(folder, "real-medidor.png"));
        w.ReadMeter(m =>
        {
            var f = m.Past.OrderByDescending(x => x.Total(0)).FirstOrDefault(); if (f == null) return 0; string boss = f.BossUuid != 0 ? m.MonsterName(f.Targets[f.BossUuid].Id) : "";
            File.WriteAllText(Path.Combine(folder, "faltan.txt"), string.Join("\n", m.Past.Select(x => FormattableString.Invariant($"{x.Missing * 100:0.00} % · read {x.BytesRead} missed {x.BytesMissed} gaps {x.Gaps} from {x.MissedFrom:0.0} · total {x.Total(0)}"))) + "\n\n" + MissingReport(f, boss));
            SavePhoto(MissingView(f, boss, () => { }), Path.Combine(folder, "faltan-ventana.png")); if (f.Incomplete) SavePhoto(new Border { Width = 900, Child = MissingLine(f, boss) }, Path.Combine(folder, "faltan-historial.png"));
            return 0;
        });
        if (MeterHistory.FolderOverride != null && Directory.Exists(Path.Combine(MeterHistory.Folder, "informes"))) foreach (string file in Directory.GetFiles(Path.Combine(MeterHistory.Folder, "informes"), "*.txt")) SavePhoto(TroubleView(File.ReadAllText(file), () => { }), Path.ChangeExtension(file, ".png"));
        if (v.Missing > 0) { MeterLook.Locked = true; var lk = new MeterPanel { View = v }; lk.Refresh(); SavePhoto(lk, Path.Combine(folder, "faltan-bloqueado.png")); MeterLook.Locked = false; }
        for (int i = 1; i < 6; i++) { var q = new MeterPanel { View = v, Force = i }; q.Refresh(); SavePhoto(q, Path.Combine(folder, $"real-forma-{i}.png")); }
        if (v.Rows.Count > 0) for (int t = 0; t < 8; t++) { var d = new MeterDetail { Tab = t, OpenSkill = t == 0 && top.Skills.Count > 0 ? top.Skills.Any(k => k.Id == Sigils.Ult) ? Sigils.Ult : top.Skills[0].Id : 0 }; if (Environment.GetCommandLineArgs().Contains("--tall")) { d.ListHeight = 3000; d.Width = 620; if (t == 2) d.OnlyHits(Sigils.Ult); } d.Set(top); SavePhoto(d, Path.Combine(folder, $"real-detalle-{t}.png")); }
        // Your own build, as in the gear window: list with the helmet open, and the board.
        long me = w.Me; var mine = me == 0 ? null : w.ReadMeter(m => { w.KnowNear(); return app.Seen(m, me); });
        if (mine != null)
        {
            app.AddMyStats(mine);
            var dl = new MeterDetail { Tab = 5, Width = 720 }; dl.Open(201); dl.ListHeight = 5000; dl.Set(mine); SavePhoto(dl, Path.Combine(folder, "real-mio-lista.png"));
            MeterDetail.GearCards = true; var dc = new MeterDetail { Tab = 5, Width = 720, ListHeight = 5000 }; dc.Set(mine); SavePhoto(dc, Path.Combine(folder, "real-mio-tarjetas.png")); MeterDetail.GearCards = false;
        }
    }
    static void SavePhoto(FrameworkElement e, string file)
    {
        var host = new Border { Child = e, Padding = new Thickness(16), Background = new LinearGradientBrush(Styles.Parse("#2B3A4A"), Styles.Parse("#4A5A3A"), 45) };
        host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); host.Arrange(new Rect(host.DesiredSize)); host.UpdateLayout();
        var r = new RenderTargetBitmap((int)(host.ActualWidth * 1.5), (int)(host.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32); r.Render(host);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(r)); using var o = File.Create(file); enc.Save(o);
    }

    /// <summary>Test: pictures of the meter with made-up data, in each look, and of the details.</summary>
    public static void MeterPhotos(string folder)
    {
        void Save(FrameworkElement e, string name, double pad = 16)
        {
            var host = new Border { Child = e, Padding = new Thickness(pad), Background = new LinearGradientBrush(Styles.Parse("#2B3A4A"), Styles.Parse("#4A5A3A"), 45) };
            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); host.Arrange(new Rect(host.DesiredSize)); host.UpdateLayout();
            var r = new RenderTargetBitmap((int)(host.ActualWidth * 1.5), (int)(host.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32); r.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(r)); using var o = File.Create(Path.Combine(folder, name)); enc.Save(o);
        }
        string[] looks = { "original", "solido", "flotante", "neon" };
        Styles.Apply(Current ?? new App());
        // The icons load from disk in the background: ask for them first and wait a moment.
        foreach (var i in new[] { "resonance_skill/skill_aoyi_skill_icon_100.png", "resonance_skill/skill_aoyi_skill_icon_018.png", "resonance_skill/skill_aoyi_skill_icon_026.png", "resonance_skill/skill_aoyi_skill_icon_099.png", "dutyskill/skill_aoyi_skill_icon_017.png" }) IconStore.Get(i);
        System.Threading.Thread.Sleep(1500); IconStore.Release();
        // The end of a raid pull, with the count of attempts.
        for (int s = 0; s < 3; s++)
        {
            MeterLook.RaidLayout = new[] { 0, 2, 3 }[s]; var end = new MeterPanel { View = MeterPanel.RaidSample() }; var ev = end.View; ev.Live = false; ev.Old = true; ev.Pull = 5; ev.Wipes = 4; ev.BossLife = -1; ev.BossKill = -1; ev.BossEnrage = -1;
            ev.Recap.AddRange(new[] { ("✕ Wipe con el jefe al 23%  ·  tu DPS +6% vs. el pull anterior", "#FF8A7A"), ("☠ 1:21  Rin  ·  Light Spear Explosion 138K (Lampsis)", Styles.Ink), ("☠ 3:02  Taro  ·  Gold Stone Sprout 455K (Lampsis)", Styles.Ink) });
            end.Refresh(); Save(end, $"fin-{s}.png");
        }
        MeterLook.RaidLayout = 0;
        for (int s = 0; s < 4; s++) { MeterLook.Style = s; var p = new MeterPanel { View = MeterPanel.Sample() }; p.Refresh(); Save(p, $"medidor-{looks[s]}.png"); }
        MeterLook.Style = 0;
        { double was = MeterLook.Widths[0]; foreach (double w in new[] { 300.0, 340, 380, 420, 480 }) { MeterLook.Widths[0] = w; var p = new MeterPanel { View = MeterPanel.Sample() }; p.Refresh(); Save(p, $"oath-{w:0}.png"); } MeterLook.Widths[0] = was; }
        // The top line at several widths, with everything that can be on it: nothing may land on anything else.
        {
            double was = MeterLook.Widths[0]; var grid = new WrapPanel { Width = 1330 };
            foreach (double w in new[] { 300.0, 315, 340, 380, 420 }) for (int k = 0; k < 6; k++)
            {
                MeterLook.Widths[0] = w; var v = MeterPanel.Sample(); v.Rows.RemoveRange(1, v.Rows.Count - 1); v.Dps = 12_700_000; v.Total = 607_000_000; v.Seconds = k == 5 ? 754 : 47; v.Ping = k == 1 ? 1114 : 114; v.Fps = 115;
                v.Live = k is 2 or 5; v.Old = !v.Live && k != 4; v.Pull = k == 3 ? 0 : k == 1 ? 12 : 5; v.Won = k is 0; v.Wipes = k is 1 or 5 ? 11 : k == 2 ? 1 : 0; v.Kills = k == 5 ? 2 : 0; if (k == 4) { v.Fight = 0; v.LiveDps = 12_300_000; }
                // Drawn now: the width is shared by all of them.
                var p = new MeterPanel { View = v }; p.Refresh(); p.Measure(new Size(2000, 2000)); p.Arrange(new Rect(p.DesiredSize)); p.UpdateLayout();
                var shot = new RenderTargetBitmap((int)(p.ActualWidth * 1.5), 72, 144, 144, PixelFormats.Pbgra32); shot.Render(p);
                grid.Children.Add(new Image { Source = shot, Width = p.ActualWidth, Height = 48, Margin = new Thickness(0, 0, 10, 8) });
            }
            // The rows at those widths, with the weapon where it fits.
            var lists = new WrapPanel { Width = 1200 };
            foreach (double w in new[] { 300.0, 330, 340, 380, 460 })
            {
                MeterLook.Widths[0] = w; var p = new MeterPanel { View = MeterPanel.Sample() }; p.Refresh(); p.Measure(new Size(2000, 2000)); p.Arrange(new Rect(p.DesiredSize)); p.UpdateLayout();
                var shot = new RenderTargetBitmap((int)(p.ActualWidth * 1.5), (int)(p.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32); shot.Render(p); lists.Children.Add(new Image { Source = shot, Width = p.ActualWidth, Height = p.ActualHeight, Margin = new Thickness(0, 0, 10, 10) });
            }
            Save(lists, "armas.png");
            MeterLook.Widths[0] = was; Save(grid, English ? "cabeceras-en.png" : "cabeceras.png");
        }
        // Each arrangement, with a party and with a raid.
        string[] arrangements = { "lista", "grupos", "compacto", "barras", "tabla", "linea" };
        for (int s = 0; s < 6; s++)
        {
            MeterLook.Layout = MeterLook.RaidLayout = s;
            var one = new MeterPanel { View = MeterPanel.Sample() }; one.Refresh(); Save(one, $"forma-{s}-{arrangements[s]}-5.png");
            var raid = new MeterPanel { View = MeterPanel.RaidSample() }; raid.Refresh(); Save(raid, $"forma-{s}-{arrangements[s]}-raid.png");
        }
        MeterLook.Layout = MeterLook.RaidLayout = 0;
        {
            var near = new MeterPanel { View = new MeterView { Nearby = true, Empty = false } };
            foreach (var (n, cl, pw, gs, t) in new[] { ("Aria", 1, 75848L, 349L, 5), ("Kai", 7, 71864L, 345L, 5), ("Nova", 1, 75477L, 347L, 4), ("Rin", 9, 35164L, 320L, 2) })
                near.View.Rows.Add(new(1, n, cl, pw, 0, 0, 0, 0, gs, n == "Aria", false, "", new[] { ("resonance_skill/skill_aoyi_skill_icon_100.png", "Blaze Purge", 0.0, t), ("resonance_skill/skill_aoyi_skill_icon_018.png", "Blazing Axe", 0.0, 5) }) { Season = 4576, Weapon = n switch { "Aria" => (380, false, 5), "Kai" => (360, true, 5), "Nova" => (340, false, 5), _ => (320, true, 4) } });
            near.Refresh(); Save(near, "medidor-cerca.png");
        }
        for (int s = 0; s < 2; s++) { var lp = new LifePanel(); lp.Set(LifePanel.Sample(s == 1)); if (s == 0) { IconStore.Get(World.HarmOf(881613).Icon); System.Threading.Thread.Sleep(400); } Save(lp, $"vida-{s}.png"); }
        { var al = new NoticePanel(); al.ShowSample(true); Save(al, "avisos.png"); }
        { var br = new MeterPanel { View = MeterPanel.Sample() }; br.View.Doing = new("Lala", 1, true, 0, 0, 0, 0, 3); br.Refresh(); Save(br, "medidor-roto.png"); }
        { var past = new MeterPanel { View = MeterPanel.Sample() }; past.View.Fight = 0; past.View.LiveDps = 12_300_000; past.Refresh(); Save(past, "medidor-anterior.png"); }
        { MeterLook.Locked = true; var lk = new MeterPanel { View = MeterPanel.Sample(), NoticeUntil = long.MaxValue }; lk.Refresh(); Save(lk, "medidor-bloqueado.png");
          for (int s = 0; s < 4; s++) foreach (int form in new[] { 0, 2, 3 }) foreach (string kind in new[] { "pelea", "cerca", "raid" })
          {
              MeterLook.Style = s; MeterLook.Locked = s == 1; var mv = kind == "raid" ? MeterPanel.RaidSample() : MeterPanel.Sample(); if (kind == "cerca") mv.Nearby = true; if (kind == "raid") { mv.Pull = 9; mv.Wipes = 1; }
              var mp = new MeterPanel { Folded = true, Force = form, View = mv }; mp.Refresh(); Save(mp, $"min-{s}-{form}-{kind}.png"); if (s != 0) continue;
              var op = new MeterPanel { Force = form, View = mv }; op.Refresh(); Save(op, $"abierto-{form}-{kind}.png");
          }
          MeterLook.Style = 0; MeterLook.Locked = false; }
        PastTest(folder);
        var h = new MeterPanel { View = MeterPanel.Sample() }; h.View.ShowHistory = true; h.View.Fight = -1;
        h.View.History.AddRange(new[] { ("Lampsis", DateTime.Now.AddMinutes(-4), 222.0, 247300.0, 0, "", ""), ("Lampsis: Polar Night", DateTime.Now.AddMinutes(-11), 114.0, 191200.0, 1, "", ""), ("Lampsis: Midnight Sun", DateTime.Now.AddMinutes(-19), 248.0, 123400.0, 2, "", ""), ("", DateTime.Now.AddMinutes(-25), 42.0, 64700.0, 3, "", "") });
        h.Refresh(); Save(h, "medidor-historial.png");
        var c = new MeterPanel { View = new MeterView { Card = true, Empty = false, Bosses = 8, Fights = 14, BestDps = 141960, InCombat = 2434, MyName = "Aria", MyClass = 2, MyLevel = 60, MySeason = 34, MyPower = 266750, MyGs = 3418, Ping = 42, Fps = 90 } }; c.Refresh(); Save(c, "medidor-resumen.png");
        for (int t = 0; t < 6; t++) { var d = new MeterDetail { Tab = t, OpenSkill = t == 0 ? 1 : 0 }; d.Set(DetailData.Sample()); Save(d, $"detalle-{t}.png"); }
    }
}
