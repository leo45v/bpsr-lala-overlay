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
    IEnumerable<Overlay> MeterWindows => new[] { meterWin }.Where(w => w != null);

    /// <summary>Turns the meter on or off. Off, its windows close and what it kept goes.</summary>
    void SetMeter(bool on)
    {
        MeterLook.On = on; MeterLook.Save(); world.MeterOn = on;
        if (!on)
        {
            meterClock?.Stop(); meterClock = null;
            foreach (var w in MeterWindows) w.Close();
            detailWin?.Close();
            meterWin = null; detailWin = null; meterPanel = null; meterDetail = null; opened = null; picked = null; meterHistory = false;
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
        meterPanel.Drag = () => { if (!MeterLook.Locked) try { meterWin.DragMove(); SaveMeterPlace(); } catch { } };
        meterPanel.RowClicked = u => { if (meterPanel.View.Nearby) PlayerWindow(u); else { detailOf = detailOf == u ? 0 : u; ShowDetail(); } };
        meterPanel.SkillClicked = id =>
        {
            long mine = world.ReadMeter(m => (opened ?? picked ?? m.Now)?.People.Keys.FirstOrDefault(k => k == world.Me || k == -1) ?? 0);
            if (mine == 0) return;
            detailOf = mine; ShowDetail();
            if (meterDetail != null) { meterDetail.Tab = 0; meterDetail.OpenSkill = id; meterDetail.Set(meterDetail.Last); }
        };
        meterPanel.HistoryClicked = () => { meterHistory = !meterHistory; DrawMeter(true); };
        meterPanel.FightClicked = i => { picked = i < 0 ? null : world.ReadMeter(m => i < m.Past.Count ? m.Past[i] : null); opened = null; meterHistory = false; detailOf = 0; ShowDetail(); DrawMeter(true); };
        meterPanel.LockClicked = () => { MeterLook.Locked = !MeterLook.Locked; MeterLook.Save(); meterWin.Clickable = !MeterLook.Locked; meterPanel.NoticeUntil = Environment.TickCount64 + 2500; DrawMeter(true); };
        meterPanel.BackClicked = () => { picked = null; opened = null; detailOf = 0; ShowDetail(); DrawMeter(true); };
        meterPanel.ResetClicked = () => { world.ChangeMeter(m => m.Clear()); picked = null; opened = null; detailOf = 0; ShowDetail(); DrawMeter(true); };
        meterPanel.SettingsClicked = () => { panel.Show(); if (panel.WindowState == WindowState.Minimized) panel.WindowState = WindowState.Normal; panel.Activate(); openPage?.Invoke(MeterPage); };
        meterClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(MeterLook.RefreshMs[MeterLook.Refresh]) };
        meterClock.Tick += (_, _) => DrawMeter(false);
        var pingClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
        pingClock.Tick += (_, _) => { if (meterWin == null) pingClock.Stop(); else PingServer(); };
        pingClock.Start();
        meterClock.Start();
    }
    /// <summary>The meter's window for the panel editor (made even with the meter off, so it can be placed; it only shows when on).</summary>
    Overlay MeterEditorWindow() { MakeMeterWindows(); return meterWin; }
    /// <summary>Your character on the session card: name, class, level, ability score and gear level.</summary>
    void Profile(Meter m, MeterView v)
    {
        if (!m.Persons.TryGetValue(world.Me, out var k) || k.Name == "") return;
        v.MyName = k.Name; v.MyClass = k.Class; v.MyPower = k.Power; v.MyLevel = k.Level; v.MySeason = k.SeasonLevel;
        if (k.Gear.Length > 0) v.MyGs = k.Gear.Sum(g => m.Gear.TryGetValue(g.Id, out var x) ? x.Gs : 0);
    }

    // The ping to the game server, every 5 s while the meter is on screen (a plain echo, like the ping command).
    int meterPing = -1; bool pinging;
    async void PingServer()
    {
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
        bool show = moving || world.Reading && GameInFront();
        var v = meterPanel.View;
        if (show && !moving && v.Card && MeterLook.Between == 1) show = false; // between fights: hidden
        if (show && !meterWin.IsVisible) { DrawMeter(true); meterWin.Show(); } else if (!show && meterWin.IsVisible) meterWin.Hide();
        // Locked, the clicks go to the game, all but the lock: the window takes the mouse only while it is over the lock.
        if (MeterLook.Locked && show && !moving && GetCursorPos(out var cur))
        {
            bool over = false;
            try { var a = meterPanel.PointToScreen(meterPanel.LockSpot.TopLeft); var b = meterPanel.PointToScreen(meterPanel.LockSpot.BottomRight); over = cur.X >= a.X - 2 && cur.X <= b.X + 2 && cur.Y >= a.Y - 2 && cur.Y <= b.Y + 2; } catch (InvalidOperationException) { }
            if (meterWin.Clickable != over) meterWin.Clickable = over;
        }
        if (meterClock.Interval.TotalMilliseconds != MeterLook.RefreshMs[MeterLook.Refresh]) meterClock.Interval = TimeSpan.FromMilliseconds(MeterLook.RefreshMs[MeterLook.Refresh]);
    }

    void DrawMeter(bool now)
    {
        if (meterPanel == null || !meterWin.IsVisible && !now) return;
        var v = new MeterView { ShowHistory = meterHistory, Ping = meterPing };
        try { world.ReadMeter(m => { world.ExactImagines(m); Fill(m, v); return 0; }); }
        catch (Exception x)
        {
            // An error in one refresh must not leave the meter stuck: note it (once a minute at most), go back to the live fight and go on.
            if (Environment.TickCount64 - meterErrorAt > 60000) { meterErrorAt = Environment.TickCount64; try { File.AppendAllText(Path.Combine(SettingsFolder, "errores.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} v{Updater.Current} meter\n{x}\n\n"); } catch { } }
            picked = null; opened = null; return;
        }
        meterPanel.View = v; meterPanel.Opacity = MeterLook.Opacity; meterPanel.Refresh();
        if (detailOf != 0 && ++detailEvery % Math.Max(1, 1000 / MeterLook.RefreshMs[MeterLook.Refresh]) == 0) ShowDetail();
    }

    /// <summary>Copies what the meter shows out of the fight being looked at.</summary>
    void Fill(Meter m, MeterView v)
    {
        double now = world.Now;
        long me = world.Me;
        foreach (var (f, i) in m.Past.Select((f, i) => (f, i)))
        {
            string boss = f.Saved ?? (f.BossUuid != 0 ? m.MonsterName(f.Targets[f.BossUuid].Id) : "");
            v.History.Add((boss, f.When, f.Seconds(Meter.All, now), f.Total(Meter.All) / f.Seconds(Meter.All, now), i));
        }
        v.Fights = m.Past.Count; v.Bosses = m.Past.Count(f => f.BossUuid != 0);
        foreach (var f in m.Past) { v.InCombat += f.Seconds(Meter.All, now); if (f.People.TryGetValue(me, out var mine)) v.BestDps = Math.Max(v.BestDps, mine.Damage[0] / f.Seconds(Meter.All, now)); }
        var fight = opened ?? picked ?? m.Now;
        if (fight == null) { if (MeterLook.KeepPlayers) Nearby(m, v); return; }
        if ((picked != null || opened != null) && m.Now != null && !m.Now.Ended && m.Now != fight) v.LiveDps = m.Now.Total(Meter.All) / m.Now.Seconds(Meter.All, now);
        v.Fight = opened != null ? -2 : picked != null ? Math.Max(0, m.Past.IndexOf(picked)) : -1;
        v.Empty = false; v.Live = !fight.Ended;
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
        }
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
            if (fight.Saved == null && m.Seen.TryGetValue(p.Uuid, out var seen) && seen.Count > 0)
                imgs = seen.Values.OrderByDescending(i => i.Tier >= 0).Take(2).Select(i => (m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, Math.Clamp(i.Ready - now, 0, 300), i.Tier)).ToArray();
            else if (p.Imagines.Count > 0)
                imgs = p.Imagines.Values.Where(i => m.Imagines.ContainsKey(i.Id)).Take(2).Select(i => (m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, 0.0, i.Tier)).ToArray();
            v.Rows.Add(new(p.Uuid, p.Name, p.Class, p.Power, p.Deaths, p.Damage[w] / v.Seconds, p.Heal / fight.Seconds(Meter.All, now), (double)p.Damage[w] / Math.Max(1, total), p.Damage[w], p.Uuid == me || p.Uuid == -1, false, "", imgs));
        }
    }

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
        if (detailOf == 0) { detailWin?.Close(); return; }
        var d = world.ReadMeter(m => Details(m, detailOf));
        if (d == null) { detailOf = 0; detailWin?.Close(); return; }
        AddMyStats(d);
        if (detailWin == null)
        {
            meterDetail = new MeterDetail { ListHeight = double.PositiveInfinity, Width = double.NaN, CornerRadius = new CornerRadius(0), BorderThickness = new Thickness(0) };
            var w = DarkWindow(meterDetail, 720, 820);
            if (!double.IsNaN(MeterLook.DetailLeft)) { w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = MeterLook.DetailLeft; w.Top = MeterLook.DetailTop; }
            w.LocationChanged += (_, _) => { MeterLook.DetailLeft = w.Left; MeterLook.DetailTop = w.Top; };
            meterDetail.Closed = w.Close;
            w.Closed += (_, _) => { MeterLook.Save(); detailWin = null; meterDetail = null; detailOf = 0; };
            detailWin = w;
        }
        meterDetail.Set(d);
        detailWin.Title = $"{d.Name} — {T("detalle de la pelea", "fight detail")}";
        if (!detailWin.IsVisible) detailWin.Show();
    }

    /// <summary>A dark normal window: no white title bar, resizable from the edges, moved by dragging its top.</summary>
    Window DarkWindow(MeterDetail view, double width, double height)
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

    DetailData Details(Meter m, long u)
    {
        var fight = opened ?? picked ?? m.Now;
        if (fight == null || !fight.People.TryGetValue(u, out var p)) return Seen(m, u);
        double now = world.Now; int w = MeterLook.Targets; double secs = fight.Seconds(w, now);
        long total = fight.People.Values.Sum(x => x.Damage[w]);
        var d = new DetailData
        {
            Uuid = u, Name = p.Name, Class = p.Class, Power = p.Power, Season = p.Season, Deaths = p.Deaths, Damage = p.Damage[w], Heal = p.Heal, Taken = p.Taken, Me = u == world.Me || u == -1, Seconds = secs,
            Dps = p.Damage[w] / secs, Share = (double)p.Damage[w] / Math.Max(1, total), Active = Math.Clamp(p.Active / fight.Seconds(Meter.All, now), 0, 1),
            Hits = p.Hits, Crits = p.Crits, Lucky = p.Lucky, LuckyDamage = p.LuckyDamage, Misses = p.Misses, Max = p.Max, Kills = p.Kills,
            TakenHits = p.TakenHits, TakenMax = p.TakenMax, TakenCrits = p.TakenCrits, Blocks = p.Blocks, Shield = p.Shield, Healed = p.Healed,
            Rank = 1 + fight.People.Values.Count(x => x.Damage[w] > p.Damage[w]),
        };
        foreach (var k in p.Skills.Values.Where(k => k.Damage[w] > 0 || k.Heal > 0).OrderByDescending(k => k.Damage[w]).ThenByDescending(k => k.Heal))
        {
            d.Skills.Add((k.Id, m.SkillName(k.Id, k.Buff), m.SkillIcon(k.Id), k.Damage[w], k.Heal, k.Hits, k.Crits, k.Lucky, k.Max));
            d.SkillMore[k.Id] = (k.CritDamage, k.LuckyDamage, k.MaxCrit, k.MaxNormal, k.Min, k.Top.ToArray());
        }
        foreach (var k in p.Wounds.Values.OrderByDescending(k => k.Taken).Take(8)) d.Wounds.Add((m.SkillName(k.Id, k.Buff), k.Taken));
        foreach (var (t, s) in p.Casts) d.Casts.Add((m.Imagines.TryGetValue(s, out var im) ? im.Icon : m.SkillIcon(s), m.SkillName(s, false), t));
        var seenBy = m.Seen.GetValueOrDefault(u);
        var ids = p.Imagines.Keys.Concat(seenBy?.Keys ?? Enumerable.Empty<int>()).Distinct().Where(m.Imagines.ContainsKey);
        foreach (var id in ids)
        {
            var hit = p.Imagines.GetValueOrDefault(id); var s = seenBy?.GetValueOrDefault(id);
            d.Imagines.Add((m.Imagines[id].Icon, m.Imagines[id].Name, s?.Tier >= 0 ? s.Tier : hit?.Tier ?? -1, hit?.Damage ?? 0, s == null ? 0 : Math.Clamp(s.Ready - now, 0, 300)));
        }
        d.Series = p.PerSecond.Select(x => (double)x).ToArray();
        AddGear(m, u, d);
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
            if (m.Seen.TryGetValue(k.Uuid, out var seen) && seen.Count > 0)
                imgs = seen.Values.OrderByDescending(i => i.Tier >= 0).Take(2).Select(i => (m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, Math.Clamp(i.Ready - world.Now, 0, 300), i.Tier)).ToArray();
            long gs = k.Gear.Length == 0 ? 0 : (long)k.Gear.Average(g => m.Gear.TryGetValue(g.Id, out var x) ? x.Gs : 0);
            v.Rows.Add(new(k.Uuid, k.Name, k.Class, k.Power, 0, 0, 0, 0, gs, k.Uuid == me, false, "", imgs));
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
            playerView.Closed = w.Close;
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
        var d = new DetailData { Uuid = u, Name = k.Name, Class = k.Class, Power = k.Power, Season = k.Season, Level = k.Level, SeasonLevel = k.SeasonLevel, Me = u == world.Me, GearOnly = true, Rank = 0 };
        AddGear(m, u, d);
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
                    d.Gear.Add((p.Slot, g.Name, g.Gs, g.Quality, Exact(p, 0), Exact(p, 1)));
                    string sigil = p.Sigil == 0 ? "" : (m.ItemNames.TryGetValue(p.Sigil, out var sn) ? sn : $"#{p.Sigil}") + (p.SigilLevel > 0 ? T($" Nv.{p.SigilLevel}", $" Lv.{p.SigilLevel}") : "");
                    d.Extra[p.Slot] = (p.Refine, p.Perfection, p.MaxPerfection, Exact(p, 2), Exact(p, 3), sigil);
                }
                d.ExactGear = d.Gear.Count > 0;
            }
            if (emblem != null) foreach (var f in emblem) d.Emblem.Add(m.ItemNames.TryGetValue(f, out var n) ? n : $"#{f}");
            return 0;
        });
    }

    static void AddGear(Meter m, long u, DetailData d)
    {
        if (!m.Persons.TryGetValue(u, out var k)) return;
        if (d.Season == 0) d.Season = k.Season;
        foreach (var (slot, id) in k.Gear)
            d.Gear.Add(m.Gear.TryGetValue(id, out var g) ? (slot, g.Name, g.Gs, g.Quality, g.Basic, g.Advanced) : (slot, $"#{id}", 0, 0, "", ""));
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

    UIElement MeterSettings(Action again)
    {
        void Saved() { MeterLook.Save(); World.MeterClearsOnZone = MeterLook.ClearOnZone; World.KeepPlayers = MeterLook.KeepPlayers; again(); DrawMeter(true); if (meterWin != null) { meterWin.Zoom = MeterLook.Scale; meterWin.Clickable = !MeterLook.Locked; } }
        var page = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Left };
        var titles = new StackPanel();
        titles.Children.Add(new TextBlock { Text = T("Medidor de daño", "Damage meter"), FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        titles.Children.Add(new TextBlock { Text = T("DPS, daño, curación y daño recibido de cada jugador, pelea por pelea, con sus imagines. Apagado no lee nada ni ocupa memoria.", "DPS, damage, healing and damage taken of each player, fight by fight, with their imagines. Off, it reads nothing and takes no memory."), FontSize = 12.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 20, 0) });
        page.Children.Add(Spread(titles, Switch(MeterLook.On, on => { SetMeter(on); again(); })));

        var cols = new Grid { Margin = new Thickness(0, 18, 0, 0) };
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(460) }); cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); cols.ColumnDefinitions.Add(new ColumnDefinition());
        // The preview, with made-up players.
        var left = new StackPanel();
        left.Children.Add(Caption(T("Vista previa", "Preview")));
        var sample = new MeterPanel { View = MeterPanel.Sample(), Opacity = MeterLook.Opacity, LayoutTransform = new ScaleTransform(1, 1) }; sample.Refresh();
        left.Children.Add(new Border { Child = new Viewbox { Child = sample, StretchDirection = StretchDirection.DownOnly, MaxWidth = 432 }, Background = new LinearGradientBrush(Styles.Parse("#2B3A4A"), Styles.Parse("#3D4A35"), 45), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new TextBlock { Text = T("Datos de ejemplo. En el juego: clic en un jugador para ver sus detalles, clic derecho para venir aquí; arrastra desde arriba para moverlo.", "Sample data. In the game: click a player for details, right-click to come here; drag from the top to move it."), FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0) });
        cols.Children.Add(left);

        var right = new StackPanel(); Grid.SetColumn(right, 2);
        string[] tabs = { T("Conteo", "Counting"), T("Columnas", "Columns"), T("Filas", "Rows"), T("Cabecera y pie", "Header and footer"), T("Entre combates", "Between fights"), T("Estilo", "Style"), T("Historial", "History"), T("Jugadores", "Players") };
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
        UIElement Flag(bool v, Action<bool> set) => Switch(v, x => { set(x); Saved(); });
        UIElement Slide(double min, double max, double value, Func<double, string> text, Action<double> set)
        {
            var label = new TextBlock { Text = text(value), FontSize = 12, Foreground = Hex(Styles.Accent), Width = 50, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = 200, IsSnapToTickEnabled = true, TickFrequency = 1, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            s.ValueChanged += (_, _) => { set(s.Value); label.Text = text(s.Value); };
            s.PreviewMouseLeftButtonUp += (_, _) => Saved();
            var g = new StackPanel { Orientation = Orientation.Horizontal }; g.Children.Add(s); g.Children.Add(label); return g;
        }
        switch (meterTab)
        {
            case 0:
                box.Children.Add(Line(T("Objetivos", "Targets"), Segmented(new[] { T("Todo", "All"), T("Jefes + élites", "Bosses + elites"), T("Jefes", "Bosses") }, MeterLook.Targets, i => { MeterLook.Targets = i; Saved(); }), T("Qué daño cuenta. Con jefes, el tiempo es el de la pelea con el jefe.", "Which damage counts. With bosses, the time is that of the boss fight.")));
                box.Children.Add(Line(T("Daño de quién", "Whose damage"), Segmented(new[] { T("Yo", "Me"), T("Grupo", "Group"), T("Todos", "Everyone") }, MeterLook.Whose, i => { MeterLook.Whose = i; Saved(); }), T("Grupo: los jugadores que estuvieron cerca de ti en la pelea.", "Group: the players that were near you in the fight.")));
                box.Children.Add(Line(T("Tus habilidades en solitario", "Your skills when alone"), Flag(MeterLook.SoloSkills, x => MeterLook.SoloSkills = x), T("Si solo estás tú, cada fila es una de tus habilidades.", "If it is only you, each row is one of your skills.")));
                box.Children.Add(Caption(T("Detección de combate", "Combat detection"), 10));
                box.Children.Add(Line(T("Estás en combate mientras", "You are in combat while"), Segmented(new[] { T("El juego lo indique", "The game says so"), T("Golpees", "You hit"), T("Tu grupo golpee", "Your group hits") }, MeterLook.Combat, i => { MeterLook.Combat = i; Saved(); }), below: true));
                box.Children.Add(Line(T("Y durante este tiempo después", "And this long after"), Segmented(MeterLook.AfterSeconds.Select(x => $"{x:0} s").ToArray(), MeterLook.After, i => { MeterLook.After = i; Saved(); }), below: true));
                box.Children.Add(new TextBlock { Text = T("Con un jefe vivo y herido la pelea espera más (cambios de fase). Las pausas no cuentan en el DPS.", "With a living, hurt boss the fight waits longer (phase changes). Pauses do not count in the DPS."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -2, 0, 6) });
                box.Children.Add(Caption(T("Historial", "History"), 10));
                box.Children.Add(Line(T("Mantener último combate", "Keep last fight"), Segmented(new[] { "10 s", "30 s", "60 s", "120 s", T("Hasta el siguiente", "Until the next") }, MeterLook.Keep, i => { MeterLook.Keep = i; Saved(); }), below: true));
                box.Children.Add(Line(T("Borrar al cambiar de zona", "Clear when changing zone"), Flag(MeterLook.ClearOnZone, x => MeterLook.ClearOnZone = x), T("Lo de la sesión; las peleas guardadas en disco quedan.", "What is in the session; fights saved on disk stay.")));
                break;
            case 1:
                foreach (var (n, get, set) in new (string, Func<bool>, Action<bool>)[] { ("Ability Score", () => MeterLook.ShowPower, x => MeterLook.ShowPower = x), (T("Muertes", "Deaths"), () => MeterLook.ShowDeaths, x => MeterLook.ShowDeaths = x), (T("Imagines y su enfriamiento", "Imagines and their cooldown"), () => MeterLook.ShowImagines, x => MeterLook.ShowImagines = x), ("DPS", () => MeterLook.ShowDps, x => MeterLook.ShowDps = x), (T("Curación por segundo", "Healing per second"), () => MeterLook.ShowHps, x => MeterLook.ShowHps = x), (T("Porcentaje", "Share"), () => MeterLook.ShowShare, x => MeterLook.ShowShare = x), (T("Daño total", "Total damage"), () => MeterLook.ShowTotal, x => MeterLook.ShowTotal = x) })
                    box.Children.Add(Line(n, Flag(get(), set)));
                break;
            case 2:
                box.Children.Add(Line(T("Filas", "Rows"), Slide(3, 24, MeterLook.Rows, v => $"{v:0}", v => MeterLook.Rows = (int)v)));
                box.Children.Add(Line(T("Alto de fila", "Row height"), Slide(18, 40, MeterLook.RowHeight, v => $"{v:0} px", v => MeterLook.RowHeight = v)));
                box.Children.Add(Line(T("Ícono de clase", "Class icon"), Flag(MeterLook.ShowIcon, x => MeterLook.ShowIcon = x)));
                break;
            case 3:
                box.Children.Add(Line(T("Tiempo de pelea", "Fight time"), Flag(MeterLook.ShowTimer, x => MeterLook.ShowTimer = x)));
                box.Children.Add(Line(T("Jefe y su vida", "Boss and its life"), Flag(MeterLook.ShowBoss, x => MeterLook.ShowBoss = x)));
                box.Children.Add(Line(T("Pie con totales", "Footer with totals"), Flag(MeterLook.ShowFooter, x => MeterLook.ShowFooter = x)));
                break;
            case 4:
                box.Children.Add(Line(T("Cuando no hay pelea", "When there is no fight"), Segmented(new[] { T("Resumen de la sesión", "Session summary"), T("Ocultar", "Hide") }, MeterLook.Between, i => { MeterLook.Between = i; Saved(); }), T("Después del tiempo de \"Mantener último combate\": jefes, combates, tu mejor DPS y el tiempo en combate.", "After the \"Keep last fight\" time: bosses, fights, your best DPS and time in combat.")));
                break;
            case 5:
                box.Children.Add(Line(T("Estilo", "Style"), Segmented(new[] { "Original", T("Sólido", "Solid"), T("Flotante", "Floating"), T("Neón", "Neon") }, MeterLook.Style, i => { MeterLook.Style = i; Saved(); })));
                box.Children.Add(Line(T("Ancho", "Width"), Slide(300, 800, MeterLook.Width, v => $"{v:0} px", v => MeterLook.Width = Math.Round(v / 10) * 10)));
                box.Children.Add(Line(T("Escala", "Scale"), Slide(50, 200, MeterLook.Scale * 100, v => $"{v:0}%", v => MeterLook.Scale = v / 100)));
                box.Children.Add(Line(T("Opacidad", "Opacity"), Slide(20, 100, MeterLook.Opacity * 100, v => $"{v:0}%", v => MeterLook.Opacity = v / 100)));
                box.Children.Add(Line(T("Frecuencia de actualización", "Update rate"), Segmented(new[] { "50 ms", "100 ms", "250 ms", "500 ms", "1 s" }, MeterLook.Refresh, i => { MeterLook.Refresh = i; Saved(); }), below: true));
                box.Children.Add(new TextBlock { Text = T("Más rápido se ve más fluido; más lento usa menos CPU.", "Faster looks smoother; slower uses less CPU."), FontSize = 11, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, -2, 0, 6) });
                box.Children.Add(Line(T("Bloquear (los clics pasan al juego)", "Lock (clicks go to the game)"), Flag(MeterLook.Locked, x => MeterLook.Locked = x)));
                break;
            case 6: HistoryTab(box, again); break;
            default: PlayersTab(box, again); break;
        }
        page.Children.Add(cols); cols.Children.Add(right);
        return page;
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
                .OrderByDescending(k => k.Seen).Select(k => (k.Uuid, k.Name, k.Class, k.Power, Gs: k.Gear.Length == 0 ? 0 : k.Gear.Average(g => m.Gear.TryGetValue(g.Id, out var x) ? x.Gs : 0), k.Seen)).ToList()) ?? new();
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

    /// <summary>The saved fights: how much they take, delete by age or all, and open one in the meter.</summary>
    void HistoryTab(StackPanel box, Action again)
    {
        var (days, bytes) = MeterHistory.Size();
        box.Children.Add(new TextBlock { Text = T($"Peleas guardadas en disco: {days} días, {bytes / 1024.0:0} KB. No ocupan memoria: solo se leen al abrir una.", $"Fights saved on disk: {days} days, {bytes / 1024.0:0} KB. They take no memory: one is only read when opened."), FontSize = 12.5, Foreground = Hex(Styles.Ink), TextWrapping = TextWrapping.Wrap });
        var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 6) };
        foreach (var (n, d) in new[] { (T("Borrar más de 7 días", "Delete older than 7 days"), 7), (T("Más de 30 días", "Older than 30 days"), 30), (T("Borrar todo", "Delete all"), 0) })
        {
            var b = new Button { Content = n, Margin = new Thickness(0, 0, 8, 6), Padding = new Thickness(10, 4, 10, 5) };
            b.Click += (_, _) =>
            {
                if (d == 0 && MessageBox.Show(T("¿Borrar todas las peleas guardadas? No se puede deshacer.", "Delete all saved fights? It cannot be undone."), "Lala Overlay", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                MeterHistory.Forget(d); again();
            };
            row.Children.Add(b);
        }
        box.Children.Add(row);
        var save = Switch(World.SaveFights, x => { World.SaveFights = x; MeterLook.SaveFights = x; MeterLook.Save(); });
        box.Children.Add(Spread(new TextBlock { Text = T("Guardar las peleas", "Save fights"), FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center }, save));
        box.Children.Add(Caption(T("Últimas peleas", "Latest fights"), 12));
        var list = new StackPanel();
        foreach (var e in MeterHistory.List(60))
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel();
            t.Children.Add(new TextBlock { Text = (e.Boss == "" ? T("Combate", "Fight") : e.Boss) + "  ·  " + MeterLook.Clock(e.Seconds), FontSize = 12.5, Foreground = Hex(Styles.Ink) });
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
        w.ChangeMeter(m => { int best = 0; for (int i = 0; i < m.Past.Count; i++) if (m.Past[i].Total(0) > m.Past[best].Total(0)) best = i; app.picked = m.Past.Count > 0 ? m.Past[best] : null; });
        var v = new MeterView(); w.ReadMeter(m => { app.Fill(m, v); return 0; });
        // Ask for the icons first (they load in the background) and give them a moment.
        DetailData top = v.Rows.Count > 0 ? w.ReadMeter(m => app.Details(m, v.Rows[0].Uuid)) : null;
        foreach (var r in v.Rows) foreach (var im in r.Imagines ?? Array.Empty<(string, string, double, int)>()) IconStore.Get(im.Item1);
        if (top != null) foreach (var k in top.Skills) IconStore.Get(k.Item3);
        for (int i = 0; i < 40; i++) { System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background); System.Threading.Thread.Sleep(100); }
        var p = new MeterPanel { View = v }; p.Refresh(); SavePhoto(p, Path.Combine(folder, "real-medidor.png"));
        if (v.Rows.Count > 0) for (int t = 0; t < 6; t++) { var d = new MeterDetail { Tab = t, OpenSkill = t == 0 && top.Skills.Count > 0 ? top.Skills[0].Id : 0 }; d.Set(top); SavePhoto(d, Path.Combine(folder, $"real-detalle-{t}.png")); }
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
        for (int s = 0; s < 4; s++) { MeterLook.Style = s; var p = new MeterPanel { View = MeterPanel.Sample() }; p.Refresh(); Save(p, $"medidor-{looks[s]}.png"); }
        MeterLook.Style = 0;
        {
            var near = new MeterPanel { View = new MeterView { Nearby = true, Empty = false } };
            foreach (var (n, cl, pw, gs, t) in new[] { ("Aria", 1, 75848L, 349L, 5), ("Kai", 7, 71864L, 345L, 5), ("Nova", 1, 75477L, 347L, 4), ("Rin", 9, 35164L, 320L, 2) })
                near.View.Rows.Add(new(1, n, cl, pw, 0, 0, 0, 0, gs, n == "Aria", false, "", new[] { ("resonance_skill/skill_aoyi_skill_icon_100.png", "Blaze Purge", 0.0, t), ("resonance_skill/skill_aoyi_skill_icon_018.png", "Blazing Axe", 0.0, 5) }));
            near.Refresh(); Save(near, "medidor-cerca.png");
        }
        { var past = new MeterPanel { View = MeterPanel.Sample() }; past.View.Fight = 0; past.View.LiveDps = 12_300_000; past.Refresh(); Save(past, "medidor-anterior.png"); }
        { MeterLook.Locked = true; var lk = new MeterPanel { View = MeterPanel.Sample(), NoticeUntil = long.MaxValue }; lk.Refresh(); Save(lk, "medidor-bloqueado.png"); MeterLook.Locked = false; }
        var h = new MeterPanel { View = MeterPanel.Sample() }; h.View.ShowHistory = true; h.View.Fight = -1;
        h.View.History.AddRange(new[] { ("Lampsis", DateTime.Now.AddMinutes(-4), 222.0, 247300.0, 0), ("Lampsis: Polar Night", DateTime.Now.AddMinutes(-11), 114.0, 191200.0, 1), ("Lampsis: Midnight Sun", DateTime.Now.AddMinutes(-19), 248.0, 123400.0, 2), ("", DateTime.Now.AddMinutes(-25), 42.0, 64700.0, 3) });
        h.Refresh(); Save(h, "medidor-historial.png");
        var c = new MeterPanel { View = new MeterView { Card = true, Empty = false, Bosses = 8, Fights = 14, BestDps = 141960, InCombat = 2434, MyName = "Aria", MyClass = 2, MyLevel = 60, MySeason = 34, MyPower = 266750, MyGs = 3418, Ping = 42 } }; c.Refresh(); Save(c, "medidor-resumen.png");
        for (int t = 0; t < 6; t++) { var d = new MeterDetail { Tab = t, OpenSkill = t == 0 ? 1 : 0 }; d.Set(DetailData.Sample()); Save(d, $"detalle-{t}.png"); }
    }
}
