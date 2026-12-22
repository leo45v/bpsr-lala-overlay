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
    MeterPanel meterPanel; Overlay meterWin; MeterDetail meterDetail; Overlay detailWin;
    DispatcherTimer meterClock;
    int viewFight = -1; bool meterHistory; long detailOf; Meter.Fight opened; // opened: a saved fight being looked at
    double meterDrawnAt; int detailEvery;
    Action<int> openPage;
    IEnumerable<Overlay> MeterWindows => new[] { meterWin, detailWin }.Where(w => w != null);

    /// <summary>Turns the meter on or off. Off, its windows close and what it kept goes.</summary>
    void SetMeter(bool on)
    {
        MeterLook.On = on; MeterLook.Save(); world.MeterOn = on;
        if (!on)
        {
            meterClock?.Stop(); meterClock = null;
            foreach (var w in MeterWindows) w.Close();
            meterWin = detailWin = null; meterPanel = null; meterDetail = null; opened = null; viewFight = -1; meterHistory = false;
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
        meterPanel.RowClicked = u => { detailOf = detailOf == u ? 0 : u; ShowDetail(); };
        meterPanel.HistoryClicked = () => { meterHistory = !meterHistory; DrawMeter(true); };
        meterPanel.FightClicked = i => { viewFight = i; opened = null; meterHistory = false; detailOf = 0; ShowDetail(); DrawMeter(true); };
        meterPanel.LockClicked = () => { MeterLook.Locked = !MeterLook.Locked; MeterLook.Save(); meterWin.Clickable = !MeterLook.Locked; if (detailWin != null) detailWin.Clickable = !MeterLook.Locked; DrawMeter(true); };
        meterPanel.ResetClicked = () => { world.ChangeMeter(m => m.Clear()); viewFight = -1; opened = null; detailOf = 0; ShowDetail(); DrawMeter(true); };
        meterPanel.SettingsClicked = () => { panel.Show(); if (panel.WindowState == WindowState.Minimized) panel.WindowState = WindowState.Normal; panel.Activate(); openPage?.Invoke(MeterPage); };
        meterClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(MeterLook.RefreshMs[MeterLook.Refresh]) };
        meterClock.Tick += (_, _) => DrawMeter(false);
        meterClock.Start();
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
        bool d = show && detailOf != 0 && meterDetail != null;
        if (d && !detailWin.IsVisible) detailWin.Show(); else if (!d && detailWin != null && detailWin.IsVisible) detailWin.Hide();
        if (meterClock.Interval.TotalMilliseconds != MeterLook.RefreshMs[MeterLook.Refresh]) meterClock.Interval = TimeSpan.FromMilliseconds(MeterLook.RefreshMs[MeterLook.Refresh]);
    }

    void DrawMeter(bool now)
    {
        if (meterPanel == null || !meterWin.IsVisible && !now) return;
        var v = new MeterView { ShowHistory = meterHistory };
        world.ReadMeter(m => { world.ExactImagines(m); Fill(m, v); return 0; });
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
        var fight = opened ?? (viewFight >= 0 && viewFight < m.Past.Count ? m.Past[viewFight] : m.Now);
        if (fight == null) return;
        v.Fight = opened != null ? -2 : viewFight;
        v.Empty = false; v.Live = !fight.Ended;
        // After a fight, it stays for the time chosen; then the card of the session (or nothing).
        if (viewFight == -1 && opened == null && fight.Ended && now - fight.Last > MeterLook.KeepSeconds[MeterLook.Keep]) { v.Card = true; return; }
        v.Old = fight.Ended && viewFight == -1 && opened == null;
        int w = MeterLook.Targets;
        v.Seconds = fight.Seconds(w, now);
        if (fight.Saved != null) v.Boss = fight.Saved;
        else { var b = world.BossOf(m, fight); v.Boss = b.Name ?? ""; v.BossLife = fight.Ended ? -1 : b.Life; }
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
            if (p.Imagines.Count > 0)
                imgs = p.Imagines.Values.Where(i => m.Imagines.ContainsKey(i.Id)).OrderByDescending(i => i.Damage).Take(2)
                    .Select(i => (m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, fight.Ended && fight.Saved != null ? 0 : Math.Clamp(i.Ready - now, 0, 300), i.Tier)).ToArray();
            v.Rows.Add(new(p.Uuid, p.Name, p.Class, p.Power, p.Deaths, p.Damage[w] / v.Seconds, p.Heal / fight.Seconds(Meter.All, now), (double)p.Damage[w] / Math.Max(1, total), p.Damage[w], p.Uuid == me || p.Uuid == -1, false, "", imgs));
        }
    }

    void ShowDetail()
    {
        if (detailOf == 0) { if (detailWin != null && detailWin.IsVisible) detailWin.Hide(); return; }
        if (meterDetail == null)
        {
            meterDetail = new MeterDetail(); meterDetail.Closed = () => { detailOf = 0; ShowDetail(); };
            detailWin = new Overlay(meterDetail, "Lala meter details (overlay)", () => { MeterLook.DetailLeft = detailWin.Left; MeterLook.DetailTop = detailWin.Top; MeterLook.Save(); }) { Opacity = opacity, Clickable = !MeterLook.Locked, Zoom = MeterLook.Scale };
            detailWin.Left = double.IsNaN(MeterLook.DetailLeft) ? meterWin.Left + 360 * meterWin.Zoom : MeterLook.DetailLeft; detailWin.Top = double.IsNaN(MeterLook.DetailTop) ? meterWin.Top : MeterLook.DetailTop;
            meterDetail.MouseLeftButtonDown += (_, e) => { if (!MeterLook.Locked && e.GetPosition(meterDetail).Y < 50) try { detailWin.DragMove(); MeterLook.DetailLeft = detailWin.Left; MeterLook.DetailTop = detailWin.Top; MeterLook.Save(); } catch { } };
        }
        var d = world.ReadMeter(m => Details(m, detailOf));
        if (d == null) { detailOf = 0; detailWin.Hide(); return; }
        meterDetail.Set(d);
        if (meterWin.IsVisible && !detailWin.IsVisible) detailWin.Show();
    }

    DetailData Details(Meter m, long u)
    {
        var fight = opened ?? (viewFight >= 0 && viewFight < m.Past.Count ? m.Past[viewFight] : m.Now);
        if (fight == null || !fight.People.TryGetValue(u, out var p)) return null;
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
            d.Skills.Add((k.Id, m.SkillName(k.Id, k.Buff), m.SkillIcon(k.Id), k.Damage[w], k.Heal, k.Hits, k.Crits, k.Lucky, k.Max));
        foreach (var k in p.Wounds.Values.OrderByDescending(k => k.Taken).Take(8)) d.Wounds.Add((m.SkillName(k.Id, k.Buff), k.Taken));
        foreach (var (t, s) in p.Casts) d.Casts.Add((m.Imagines.TryGetValue(s, out var im) ? im.Icon : m.SkillIcon(s), m.SkillName(s, false), t));
        foreach (var i in p.Imagines.Values.Where(i => m.Imagines.ContainsKey(i.Id)).OrderByDescending(i => i.Damage)) d.Imagines.Add((m.Imagines[i.Id].Icon, m.Imagines[i.Id].Name, i.Tier, i.Damage, Math.Max(0, i.Ready - now)));
        d.Series = p.PerSecond.Select(x => (double)x).ToArray();
        return d;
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
        void Saved() { MeterLook.Save(); World.MeterClearsOnZone = MeterLook.ClearOnZone; again(); DrawMeter(true); if (meterWin != null) { meterWin.Zoom = MeterLook.Scale; meterWin.Clickable = !MeterLook.Locked; } }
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
        left.Children.Add(new Border { Child = sample, Background = new LinearGradientBrush(Styles.Parse("#2B3A4A"), Styles.Parse("#3D4A35"), 45), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new TextBlock { Text = T("Datos de ejemplo. En el juego: clic en un jugador para ver sus detalles, clic derecho para venir aquí; arrastra desde arriba para moverlo.", "Sample data. In the game: click a player for details, right-click to come here; drag from the top to move it."), FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0) });
        cols.Children.Add(left);

        var right = new StackPanel(); Grid.SetColumn(right, 2);
        string[] tabs = { T("Conteo", "Counting"), T("Columnas", "Columns"), T("Filas", "Rows"), T("Cabecera y pie", "Header and footer"), T("Entre combates", "Between fights"), T("Estilo", "Style"), T("Historial", "History") };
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
                box.Children.Add(Caption(T("Historial", "History"), 10));
                box.Children.Add(Line(T("Mantener último combate", "Keep last fight"), Segmented(new[] { "10 s", "30 s", "60 s", "120 s", T("Hasta el siguiente", "Until the next") }, MeterLook.Keep, i => { MeterLook.Keep = i; Saved(); }), below: true));
                box.Children.Add(Line(T("Borrar al cambiar de zona", "Clear when changing zone"), Flag(MeterLook.ClearOnZone, x => MeterLook.ClearOnZone = x), T("Lo de la sesión; las peleas guardadas en disco quedan.", "What is in the session; fights saved on disk stay.")));
                break;
            case 1:
                foreach (var (n, get, set) in new (string, Func<bool>, Action<bool>)[] { (T("Poder de combate", "Ability score"), () => MeterLook.ShowPower, x => MeterLook.ShowPower = x), (T("Muertes", "Deaths"), () => MeterLook.ShowDeaths, x => MeterLook.ShowDeaths = x), (T("Imagines y su enfriamiento", "Imagines and their cooldown"), () => MeterLook.ShowImagines, x => MeterLook.ShowImagines = x), ("DPS", () => MeterLook.ShowDps, x => MeterLook.ShowDps = x), (T("Curación por segundo", "Healing per second"), () => MeterLook.ShowHps, x => MeterLook.ShowHps = x), (T("Porcentaje", "Share"), () => MeterLook.ShowShare, x => MeterLook.ShowShare = x), (T("Daño total", "Total damage"), () => MeterLook.ShowTotal, x => MeterLook.ShowTotal = x) })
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
                box.Children.Add(Line(T("Escala", "Scale"), Slide(50, 200, MeterLook.Scale * 100, v => $"{v:0}%", v => MeterLook.Scale = v / 100)));
                box.Children.Add(Line(T("Opacidad", "Opacity"), Slide(20, 100, MeterLook.Opacity * 100, v => $"{v:0}%", v => MeterLook.Opacity = v / 100)));
                box.Children.Add(Line(T("Frecuencia de actualización", "Update rate"), Segmented(new[] { "50 ms", "100 ms", "250 ms", "500 ms", "1 s" }, MeterLook.Refresh, i => { MeterLook.Refresh = i; Saved(); }), below: true));
                box.Children.Add(new TextBlock { Text = T("Más rápido se ve más fluido; más lento usa menos CPU.", "Faster looks smoother; slower uses less CPU."), FontSize = 11, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, -2, 0, 6) });
                box.Children.Add(Line(T("Bloquear (los clics pasan al juego)", "Lock (clicks go to the game)"), Flag(MeterLook.Locked, x => MeterLook.Locked = x)));
                break;
            default: HistoryTab(box, again); break;
        }
        page.Children.Add(cols); cols.Children.Add(right);
        page.Children.Add(new TextBlock { Text = T("El daño se cuenta igual que resonance-logs-cn y ZDPS: cada golpe, el de suerte y el de las invocaciones para quien las llamó. Nombres: ZDPS; jefes y élites: resonance-logs-cn.", "Damage is counted the same way as resonance-logs-cn and ZDPS: every hit, the lucky one, and summons' hits for whoever summoned them. Names: ZDPS; bosses and elites: resonance-logs-cn."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0) });
        return page;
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
        var app = (App)Current ?? new App(); Styles.Apply(app); app.world = w; app.viewFight = 0;
        w.ChangeMeter(m => { int best = 0; for (int i = 0; i < m.Past.Count; i++) if (m.Past[i].Total(0) > m.Past[best].Total(0)) best = i; app.viewFight = best; });
        var v = new MeterView(); w.ReadMeter(m => { app.Fill(m, v); return 0; });
        // Ask for the icons first (they load in the background) and give them a moment.
        DetailData top = v.Rows.Count > 0 ? w.ReadMeter(m => app.Details(m, v.Rows[0].Uuid)) : null;
        foreach (var r in v.Rows) foreach (var im in r.Imagines ?? Array.Empty<(string, string, double, int)>()) IconStore.Get(im.Item1);
        if (top != null) foreach (var k in top.Skills) IconStore.Get(k.Item3);
        for (int i = 0; i < 40; i++) { System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background); System.Threading.Thread.Sleep(100); }
        var p = new MeterPanel { View = v }; p.Refresh(); SavePhoto(p, Path.Combine(folder, "real-medidor.png"));
        if (v.Rows.Count > 0) for (int t = 0; t < 5; t++) { var d = new MeterDetail { Tab = t }; d.Set(top); SavePhoto(d, Path.Combine(folder, $"real-detalle-{t}.png")); }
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
        if (Current != null) Styles.Apply(Current);
        // The icons load from disk in the background: ask for them first and wait a moment.
        foreach (var i in new[] { "resonance_skill/skill_aoyi_skill_icon_100.png", "resonance_skill/skill_aoyi_skill_icon_018.png", "resonance_skill/skill_aoyi_skill_icon_026.png", "resonance_skill/skill_aoyi_skill_icon_099.png", "dutyskill/skill_aoyi_skill_icon_017.png" }) IconStore.Get(i);
        System.Threading.Thread.Sleep(1500); IconStore.Release();
        for (int s = 0; s < 4; s++) { MeterLook.Style = s; var p = new MeterPanel { View = MeterPanel.Sample() }; p.Refresh(); Save(p, $"medidor-{looks[s]}.png"); }
        MeterLook.Style = 0;
        var h = new MeterPanel { View = MeterPanel.Sample() }; h.View.ShowHistory = true; h.View.Fight = -1;
        h.View.History.AddRange(new[] { ("Lampsis", DateTime.Now.AddMinutes(-4), 222.0, 247300.0, 0), ("Lampsis: Polar Night", DateTime.Now.AddMinutes(-11), 114.0, 191200.0, 1), ("Lampsis: Midnight Sun", DateTime.Now.AddMinutes(-19), 248.0, 123400.0, 2), ("", DateTime.Now.AddMinutes(-25), 42.0, 64700.0, 3) });
        h.Refresh(); Save(h, "medidor-historial.png");
        var c = new MeterPanel { View = new MeterView { Card = true, Empty = false, Bosses = 8, Fights = 14, BestDps = 141960, InCombat = 2434 } }; c.Refresh(); Save(c, "medidor-resumen.png");
        for (int t = 0; t < 5; t++) { var d = new MeterDetail { Tab = t }; d.Set(DetailData.Sample()); Save(d, $"detalle-{t}.png"); }
    }
}
