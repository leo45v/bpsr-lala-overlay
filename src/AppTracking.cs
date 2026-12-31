using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using static LalaOverlay.Language;

namespace LalaOverlay;

// Buff and cooldown tracking: per class, presets of bars over the game, their alerts and the settings page.
public partial class App
{
    /// <summary>The classes in the game's order, each with its color (as in resonance-logs).</summary>
    internal static readonly (int Id, string Name, string Color)[] Classes = { (1, "Stormblade", "#8E63CF"), (2, "Frost Mage", "#4DE3D1"), (3, "Twin Striker", "#E64A19"), (4, "Wind Knight", "#1FA8D8"), (5, "Verdant Oracle", "#7BC21A"), (9, "Heavy Guardian", "#D1A21C"), (11, "Marksman", "#FFE600"), (12, "Shield Knight", "#93B2BA"), (13, "Beat Performer", "#EE2E48") };
    internal static Color ClassColor(int id) => (Color)ColorConverter.ConvertFromString(Classes.FirstOrDefault(c => c.Id == id).Color ?? "#C4C8CF");
    const int MaxBars = Sharing.MaxBars, MaxItems = Sharing.MaxItems, MaxPresets = Sharing.MaxPresets;

    readonly List<(int Id, int Stacks, double Ends, double Total)> myBuffs = new();
    readonly List<(string Who, int Class, int Id, int Stacks, double Ends, double Total)> partyBuffs = new();
    readonly List<(string Who, int Class, Sigils.Now Now)> partySigils = new();
    readonly List<(int Id, int Stacks, double Ends, double Total)> targetBuffs = new();
    readonly Dictionary<int, (int Stacks, double Ends, double Total)> buffNow = new();
    readonly HashSet<int> hadBuff = new(), warnedBuff = new();
    readonly Dictionary<int, int> readyBefore = new();
    readonly HashSet<(char, int)> alerted = new();
    readonly List<(TrackPanel P, Overlay W)> barWins = new();
    int barsSeen = -1, barsClass = -1, barsSpec = -1;
    bool trackPrimed, coolingNow; int statsSeenForCd = -1; double cdReduction, cdBoost;

    int PlayingClass => world.MyClass != 0 ? world.MyClass : Tracking.LastClass != 0 ? Tracking.LastClass : 1;
    /// <summary>The spec you play; while the game has not said it, the last one of that class.</summary>
    int PlayingSpec
    {
        get
        {
            int cls = PlayingClass, spec = world.MySpec;
            if (spec == 0) return Tracking.LastSpec.GetValueOrDefault(cls);
            if (Tracking.LastSpec.GetValueOrDefault(cls) != spec) { Tracking.LastSpec[cls] = spec; Tracking.Save(); }
            return spec;
        }
    }
    List<Tracking.Bar> PlayingBars => Tracking.Of(PlayingClass, PlayingSpec);

    /// <summary>One window per bar of the class you play, made the first time it is needed, placed where that bar was left.</summary>
    void SyncBars()
    {
        int cls = PlayingClass, spec = PlayingSpec;
        if (barsSeen == Tracking.Version && barsClass == cls && barsSpec == spec) return;
        barsSeen = Tracking.Version; barsClass = cls; barsSpec = spec;
        var bars = Tracking.Of(cls, spec);
        double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
        while (barWins.Count < bars.Count)
        {
            int k = barWins.Count; var p = new TrackPanel();
            var w = new Overlay(p, $"Lala bar {k + 1} (overlay)", () => SaveBar(k), () => k < PlayingBars.Count ? PlayingBars[k].Name : "") { Opacity = opacity };
            if (moving) w.ToggleMove(true);
            barWins.Add((p, w));
        }
        for (int k = 0; k < barWins.Count; k++)
        {
            var (p, w) = barWins[k];
            if (k >= bars.Count) { if (w.IsVisible) w.Hide(); continue; }
            var b = bars[k];
            p.Style = b; p.Opacity = b.Opacity;
            if (double.IsNaN(b.Left) || double.IsNaN(b.Top)) { b.Left = sw / 2 - 160 - 60 * (k / 3); b.Top = sh * (.55 + .07 * (k % 3)); }
            w.Left = b.Left; w.Top = b.Top; w.Zoom = b.Zoom;
        }
    }
    /// <summary>A bar was moved or resized over the game: it keeps that place.</summary>
    void SaveBar(int k)
    {
        var bars = PlayingBars;
        if (k >= bars.Count || k >= barWins.Count) return;
        var w = barWins[k].W; bars[k].Left = w.Left; bars[k].Top = w.Top; bars[k].Zoom = w.Zoom;
        Tracking.Save();
    }
    // While something on a bar moves it is drawn with the screen, not with the clock of the app: about 35 times a second, 25 in the light mode.
    bool animating; TimeSpan lastFrame;
    void Animate(bool on)
    {
        if (on == animating) return; animating = on;
        if (on) CompositionTarget.Rendering += Frame; else CompositionTarget.Rendering -= Frame;
    }
    void Frame(object _, EventArgs e)
    {
        var at = ((RenderingEventArgs)e).RenderingTime; if ((at - lastFrame).TotalMilliseconds < (light ? 30 : 24)) return; lastFrame = at;
        foreach (var (p, w) in barWins) if (w.IsVisible && p.Lively) p.InvalidateVisual();
    }
    void HideBars() { Animate(false); foreach (var (_, w) in barWins) if (w.IsVisible) w.Hide(); }

    /// <summary>About 10 times a second while tracking is on and the game is in front; otherwise it only hides the bars.</summary>
    int arrowsLast; double arrowsSeen = double.NegativeInfinity;
    void PulseTracking(int n)
    {
        if (moving)
        {
            Animate(false); SyncBars(); var bs = PlayingBars;
            for (int k = 0; k < bs.Count; k++) { var (p, w) = barWins[k]; p.Set(TrackPanel.Sample(bs[k])); if (bs[k].Visible) { if (!w.IsVisible) w.Show(); } else if (w.IsVisible) w.Hide(); }
            trackAlerts.ShowSample(showTrackAlerts); if (showTrackAlerts && !alertWindow.IsVisible) alertWindow.Show(); else if (!showTrackAlerts && alertWindow.IsVisible) alertWindow.Hide();
            return;
        }
        trackAlerts.ShowSample(false);
        if (!(Tracking.On && world.Reading)) { HideBars(); ShowAlerts(n); trackPrimed = false; return; }
        if (n % 3 != 0) return;
        if (world.MyClass != 0 && world.MyClass != Tracking.LastClass) { Tracking.LastClass = world.MyClass; Tracking.Save(); }
        SyncBars();
        bool front = GameInFront();
        double now = world.Clock();
        int sv = world.StatsVersion;
        if (sv != statsSeenForCd) { statsSeenForCd = sv; var v = world.MyStats.Values; cdReduction = v.GetValueOrDefault(11760) / 10000.0; cdBoost = v.GetValueOrDefault(11960) / 10000.0; }

        world.MyBuffs(myBuffs); buffNow.Clear();
        foreach (var x in myBuffs) { var o = buffNow.GetValueOrDefault(x.Id); buffNow[x.Id] = (Math.Max(o.Stacks, x.Stacks), Math.Max(o.Ends, x.Ends), Math.Max(o.Total, x.Total)); }
        if (buffNow.TryGetValue(TrackPanel.ArrowsOut, out var arrows)) arrowsLast = arrows.Stacks;
        // What you put on the enemy you are hitting, for the items that are not a buff of yours.
        bool target = world.TargetBuffs(targetBuffs);
        foreach (var x in targetBuffs) buffNow.TryAdd(x.Id, (x.Stacks, x.Ends, x.Total));
        var bars = PlayingBars;
        if (bars.Any(b => b.Tracks == 3 && b.Visible)) world.PartyBuffs(partyBuffs); else partyBuffs.Clear();
        if (bars.Any(b => b.Tracks == 3 && b.Visible && b.Items.Any(i => Sigils.Ours(i.Id)))) world.PartySigils(partySigils); else partySigils.Clear();
        alerted.Clear();
        bool fighting = world.SinceFight < 10, anyCooling = false;
        var all = new List<TrackPanel.Cell>[bars.Count]; var cooling = new bool[bars.Count]; // each bar waits only for its own skills: a hidden one, or one of only buffs, does not keep the rest
        for (int k = 0; k < bars.Count; k++)
        {
            var b = bars[k]; var cells = all[k] = new();
            if (b.Tracks == 3)
            {
                // The party: for each player around, the buffs of this bar that they have.
                foreach (var g in partyBuffs.Where(x => b.Only == "" || x.Who == b.Only).GroupBy(x => x.Who))
                    foreach (var it in b.Items)
                    {
                        if (it.IsSkill) continue;
                        if (Sigils.Ours(it.Id))
                        {
                            int at = partySigils.FindIndex(x => x.Who == g.Key); if (at < 0) continue;
                            var ps = partySigils[at]; double gone = now - ps.Now.UltAt; if (it.Id == Sigils.LastId) { cells.Add(Sigils.LastCell(it, ps.Now, b.Bars, g.Key, ClassColor(ps.Class))); continue; } cells.Add(Sigils.Cell(it, ps.Now, gone < Sigils.UltBack ? Sigils.UltBack - gone : 0, true, b.Bars, g.Key, ClassColor(ps.Class))); continue;
                        }
                        var mine = g.Where(x => x.Id == it.Id).ToList();
                        if (mine.Count == 0) { if (b.Only != "" && b.Keep) cells.Add(new(it.Icon, b.Bars ? $"{g.Key} · {it.Shown}" : it.Shown, "", "", 0, false, true, false, false, g.Key, ClassColor(g.First().Class))); continue; }
                        double ends = mine.Max(x => x.Ends), total = mine.Max(x => x.Total), left = ends > 0 ? ends - now : -1; int st = mine.Max(x => x.Stacks);
                        cells.Add(new(it.Icon, b.Bars ? $"{g.Key} · {it.Shown}" : it.Shown, st > 1 ? st.ToString() : "", left >= 0 ? Tracking.Seconds(Math.Max(0, left)) : "", left >= 0 && total > 0 ? Math.Clamp(left / total, 0, 1) : 1, it.WarnBefore > 0 && left >= 0 && left <= it.WarnBefore, false, false, false, g.Key, ClassColor(mine[0].Class), left, total, it.WarnBefore));
                    }
                continue;
            }
            foreach (var it in b.Items)
            {
                if (it.IsSkill ? b.Tracks == 1 : b.Tracks == 0) continue;
                bool first = alerted.Add((it.Kind, it.Id));
                if (it.Id == Sigils.LastId && !it.IsSkill) { cells.Add(Sigils.LastCell(it, world.MySigils(), b.Bars)); continue; }
                if (MoonBars.Ours(it.Id) && !it.IsSkill) { if (MoonBars.Cell(it, world.MyMoon(buffNow), b) is { } mc) cells.Add(mc); continue; }
                if (it.Id == Sigils.Id && !it.IsSkill)
                {
                    var ss = world.MySigils(); double back = world.TryCooldown(Sigils.Ult, out var uc) || world.TryCooldown(Sigils.PlainUlt, out uc) ? Tracking.Cooldown(uc, 1, now, cdReduction, cdBoost, 0).Left : 0;
                    var sc = Sigils.Cell(it, ss, back, false, b.Bars); cells.Add(sc);
                    if (first) { if (trackPrimed && front && it.OnReady && sc.Ready && !hadBuff.Contains(it.Id)) trackAlerts.Add(T($"Ulti lista con {ss.Count} cargas", $"Ultimate ready with {ss.Count} charges"), Hex("#6EE7A0"), now); if (sc.Ready) hadBuff.Add(it.Id); else if (!it.Guides || back > 0 || ss.Count < it.Charges) hadBuff.Remove(it.Id); }
                    continue;
                }
                if (it.Id == TrackPanel.ArrowsBack && !it.IsSkill)
                {
                    double back = buffNow.TryGetValue(it.Id, out var ab) ? Math.Max(0, ab.Ends - now) : 0; if (back > 0) arrowsSeen = now;
                    if (now - arrowsSeen < 60) { cells.Add(TrackPanel.Toned(TrackPanel.Arrows(it, arrowsLast, back, ab.Total), it, b)); continue; }
                    arrowsLast = 0;
                }
                if (!it.IsSkill)
                {
                    bool has = buffNow.TryGetValue(it.Id, out var s), enemy = Tracking.OnEnemy.Contains(it.Id);
                    if (enemy && !target) continue; // nobody to put it on
                    if (first)
                    {
                        bool had = hadBuff.Contains(it.Id);
                        if (trackPrimed && front && has && !had && it.OnGain) trackAlerts.Add(T($"Ganaste {it.Shown}", $"Gained {it.Shown}"), Brushes.White, now);
                        if (trackPrimed && front && !has && had && it.OnLoss) trackAlerts.Add(enemy ? T($"Falta {it.Shown}", $"{it.Shown} is missing") : T($"Perdiste {it.Shown}", $"Lost {it.Shown}"), Hex("#C4C8CF"), now);
                        if (has) hadBuff.Add(it.Id); else hadBuff.Remove(it.Id);
                    }
                    if (!has) { if (first) warnedBuff.Remove(it.Id); if (enemy) cells.Add(Tracking.EnemyCell(it, 0, 0, 0)); else if (b.Keep) cells.Add(TrackPanel.Toned(new(it.Icon, it.Shown, "", "", 0, false, true, false, false), it, b)); continue; }
                    double left = s.Ends > 0 ? s.Ends - now : -1;
                    bool warn = it.WarnBefore > 0 && left >= 0 && left <= it.WarnBefore;
                    if (first)
                    {
                        if (warn && it.SayBefore && warnedBuff.Add(it.Id) && trackPrimed && front) trackAlerts.Add(T($"{it.Shown} se acaba · {Math.Ceiling(left):0} s", $"{it.Shown} ends · {Math.Ceiling(left):0} s"), Hex("#FFB347"), now);
                        if (left > it.WarnBefore) warnedBuff.Remove(it.Id);
                    }
                    if (enemy) { cells.Add(Tracking.EnemyCell(it, s.Stacks, left, s.Total)); continue; }
                    cells.Add(new(it.Icon, it.Shown, s.Stacks > 1 ? s.Stacks.ToString() : "", left >= 0 ? Tracking.Seconds(Math.Max(0, left)) : "", left >= 0 && s.Total > 0 ? Math.Clamp(left / s.Total, 0, 1) : 1, warn, false, false, false, Left: left, Total: s.Total, Last: it.WarnBefore)); cells[^1] = TrackPanel.Toned(cells[^1], it, b);
                }
                else
                {
                    bool known = world.TryCooldown(it.Id, out var c); int most = Tracking.ChargesNow(it.Id, it.Charges, buffNow.ContainsKey, c), ready = Math.Max(1, most); double left = 0, each = 0;
                    if (known) (ready, left, each) = Tracking.Cooldown(c, most, now, cdReduction, cdBoost, 0);
                    if (left > 0) { cooling[k] = true; if (b.Visible) anyCooling = true; }
                    if (first)
                    {
                        int before = readyBefore.GetValueOrDefault(it.Id, ready);
                        if (trackPrimed && front && it.OnReady && ready > before) trackAlerts.Add(T($"{it.Shown} lista", $"{it.Shown} ready"), Hex("#6EE7A0"), now);
                        readyBefore[it.Id] = ready;
                    }
                    if (b.HideOnCooldown && ready == 0) continue;
                    cells.Add(new(it.Icon, it.Shown, most > 1 ? ready.ToString() : "", left > 0 ? Tracking.Seconds(left) : "", each > 0 && left > 0 ? left / each : 0, ready == 0 && it.WarnBefore > 0 && left > 0 && left <= it.WarnBefore, ready == 0, ready > 0, true, Left: left, Total: each));
                }
            }
        }
        coolingNow = anyCooling;
        // When: always, only in fights, or in fights and while a skill comes back.
        for (int k = 0; k < barWins.Count; k++)
        {
            var (p, w) = barWins[k];
            bool when = Tracking.During switch { 1 => fighting, 2 => fighting || k < bars.Count && cooling[k], _ => true };
            bool show = k < bars.Count && front && when && bars[k].Visible && all[k].Count > 0;
            if (show && (!light || !w.IsVisible || n % 15 == 0 || bars[k].Ending != 0 || bars[k].Rings || bars[k].Bars)) p.Set(all[k]);
            if (show && !w.IsVisible) w.Show(); else if (!show && w.IsVisible) w.Hide();
            if (show && n % 60 == 0) w.BringToFront();
        }
        Animate(barWins.Any(b => b.W.IsVisible && b.P.Lively));

        ShowAlerts(n);
        trackPrimed = true;
    }

    void SetTracking(bool on)
    {
        Tracking.On = on; world.Tracking = on; Tracking.Save();
        if (!on) { hadBuff.Clear(); warnedBuff.Clear(); readyBefore.Clear(); trackPrimed = false; if (page != 4) IconStore.Release(); }
    }

    /// <summary>A bar drawn as a picture, for the Panel editor.</summary>
    static BitmapSource BarLook(Tracking.Bar b)
    {
        var p = new TrackPanel { Style = b }; p.Set(TrackPanel.Sample(b), true);
        p.Measure(new Size(p.Width, p.Height)); p.Arrange(new Rect(0, 0, p.Width, p.Height)); p.UpdateLayout();
        var r = new RenderTargetBitmap((int)Math.Max(1, p.Width), (int)Math.Max(1, p.Height), 96, 96, PixelFormats.Pbgra32); r.Render(p); r.Freeze();
        return r;
    }

    // ---- The settings page: class, preset and bar on top; the bar with its preview; what is on it; what to add and its style. ----

    Action<bool> trackShown; Catalog catalog;
    int editClass, editBar, editItem = -1; string trackQuery = "";
    readonly List<(Image Pic, string Icon)> pics = new();

    UIElement BuildTracking()
    {
        var host = new ContentControl();
        var refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        int iconsSeen = -1;
        refresh.Tick += (_, _) => { if (IconStore.Version == iconsSeen) return; iconsSeen = IconStore.Version; foreach (var (p, i) in pics) { p.Source = IconStore.Get(i); NoLetters(p); } previewBar?.Set(TrackPanel.Sample(previewBar.Style), true); foreach (var p in sharePanels) p.Set(TrackPanel.Sample(p.Style), true); };
        void Fill() { pics.Clear(); host.Content = WithPassing(TrackingPage(Fill), Fill); }
        trackShown = on =>
        {
            if (on) { catalog ??= Catalog.Read(); Fill(); ShareForPicture(Fill); refresh.Start(); }
            else
            {
                // Leaving the page: the list, the catalog and its icons go; the bars load from disk only the few they show.
                refresh.Stop(); Cover(null, null); passing = Passing.None; brought = null; copied = false; sharePanels.Clear(); host.Content = null; pics.Clear(); previewBar = null; catalog = null; iconFor = null; iconList = null; IconStore.Release();
                System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(2, GCCollectionMode.Forced, true, true);
            }
        };
        return host;
    }
    TrackPanel previewBar;

    Image Pic(string icon, double size)
    {
        var p = new Image { Width = size, Height = size, Source = IconStore.Get(icon), Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(p, BitmapScalingMode.HighQuality);
        pics.Add((p, icon));
        return p;
    }
    /// <summary>With the picture there, the letters behind it go: they were seen through the clear ones.</summary>
    static void NoLetters(Image p) { if (p.Parent is Grid g && g.Children[0] is TextBlock t) t.Visibility = p.Source == null ? Visibility.Visible : Visibility.Hidden; }
    /// <summary>The icon in a rounded square, with the first letters of the name until it is downloaded.</summary>
    UIElement IconBox(string icon, string name, double size)
    {
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new TextBlock { Text = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0]))), FontSize = size * .32, FontWeight = FontWeights.Bold, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        var pic = Pic(icon, size); g.Children.Add(pic); NoLetters(pic);
        return new Border { Child = g, CornerRadius = new CornerRadius(size * .18), Background = Hex("#24262B"), ClipToBounds = true, BorderBrush = Hex("#34363C"), BorderThickness = new Thickness(1) };
    }
    internal static readonly Dictionary<int, ImageBrush> emblems = new();
    /// <summary>The emblem of a class, painted in one color.</summary>
    internal static FrameworkElement Emblem(int cls, Brush fill, double size)
    {
        if (!emblems.TryGetValue(cls, out var mask))
        {
            try { var b = new BitmapImage(); b.BeginInit(); b.StreamSource = typeof(App).Assembly.GetManifestResourceStream($"clases.c{cls}.png"); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); mask = new ImageBrush(b) { Stretch = Stretch.Uniform }; mask.Freeze(); } catch { }
            emblems[cls] = mask;
        }
        return new System.Windows.Shapes.Rectangle { Width = size, Height = size * 1.1, Fill = fill, OpacityMask = mask, VerticalAlignment = VerticalAlignment.Center };
    }
    /// <summary>A switch like the ones in game overlays: a pill with a knob.</summary>
    Border Switch(bool on, Action<bool> changed, string tip = null)
    {
        var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 0, 3, 0) };
        var pill = new Border { Width = 38, Height = 20, CornerRadius = new CornerRadius(10), Child = knob, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
        void Show() { pill.Background = Hex(on ? Styles.Accent : "#3A3D44"); knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; }
        pill.MouseLeftButtonUp += (_, e) => { on = !on; Show(); changed(on); e.Handled = true; };
        Show(); return pill;
    }
    /// <summary>Joined buttons, one lit: like the choices of game overlays.</summary>
    Border Segmented(string[] names, int chosen, Action<int> pick)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < names.Length; i++)
        {
            int k = i; bool here = i == chosen;
            var t = new Border { Padding = new Thickness(11, 5, 11, 6), Cursor = Cursors.Hand, Background = here ? Hex(Styles.AccentDark) : Brushes.Transparent, BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(i == 0 ? 0 : 1, 0, 0, 0),
                Child = new TextBlock { Text = names[i], FontSize = 12, FontWeight = here ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(here ? Styles.Ink : Styles.Soft) } };
            if (!here) { t.MouseEnter += (_, _) => t.Background = Hex("#24262B"); t.MouseLeave += (_, _) => t.Background = Brushes.Transparent; t.MouseLeftButtonUp += (_, _) => pick(k); }
            row.Children.Add(t);
        }
        return new Border { Child = row, CornerRadius = new CornerRadius(7), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), Background = Hex("#141518"), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
    }
    /// <summary>One moment to warn: lit when chosen.</summary>
    Border Moment(string text, bool on, Action click)
    {
        var b = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 3, 10, 4), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand, BorderThickness = new Thickness(1),
            Background = Hex(on ? Styles.AccentDark : "#1C1D21"), BorderBrush = Hex(on ? Styles.Accent : Styles.Line),
            Child = new TextBlock { Text = text, FontSize = 11.5, Foreground = Hex(on ? Styles.Ink : Styles.Soft) } };
        b.MouseLeftButtonUp += (_, e) => { click(); e.Handled = true; };
        return b;
    }
    Border SmallIcon(string glyph, string tip, Action click, bool danger = false)
    {
        var b = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = tip, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10.5, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        b.MouseEnter += (_, _) => { b.Background = Hex(danger ? "#3A1E22" : "#2A2C31"); ((TextBlock)b.Child).Foreground = Hex(danger ? "#EE6B6B" : Styles.Ink); };
        b.MouseLeave += (_, _) => { b.Background = Brushes.Transparent; ((TextBlock)b.Child).Foreground = Hex(Styles.Soft); };
        b.MouseLeftButtonUp += (_, e) => { click(); e.Handled = true; };
        return b;
    }
    Border Card(UIElement child, Thickness? pad = null) => new() { Child = child, Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = pad ?? new Thickness(14, 12, 14, 12) };
    static TextBlock Caption(string s, double top = 0) => new() { Text = s.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, top, 0, 6) };
    static Grid Spread(UIElement left, UIElement right)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(left); if (right != null) { Grid.SetColumn(right, 1); g.Children.Add(right); }
        return g;
    }

    UIElement TrackingPage(Action again)
    {
        if (editClass == 0) editClass = PlayingClass;
        var prof = Tracking.ProfileOf(editClass);
        var bars = prof.Now.Bars;
        editBar = Math.Clamp(editBar, 0, bars.Count - 1);
        var bar = bars[editBar];
        if (editItem >= bar.Items.Count) editItem = -1;
        void Saved() { Tracking.Save(); again(); }
        var page = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Left };

        // Title, what it does, and the main switch on the right.
        var titles = new StackPanel();
        titles.Children.Add(Heading(T("Buffs y enfriamientos", "Buffs and cooldowns")));
        titles.Children.Add(new TextBlock { Text = T("Barras sobre el juego con tus buffs, lo que le pones a tu objetivo, los enfriamientos de tus skills o los buffs de tu party, y avisos en pantalla sin voz. Cada clase tiene las suyas, y en General van las que salen con todas.", "Bars over the game with your buffs, what you put on your target, your skill cooldowns or your party's buffs, and on-screen alerts with no voice. Each class has its own, and General has the ones for all of them."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -6, 0, 0) });
        var master = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, 4, 0, 0) };
        master.Children.Add(new TextBlock { Text = Tracking.On ? T("Activado", "On") : T("Apagado", "Off"), FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        master.Children.Add(Switch(Tracking.On, x => { SetTracking(x); again(); }, T("Apagado no lee nada ni ocupa memoria", "Off, it reads nothing and takes no memory")));
        page.Children.Add(Spread(titles, master));
        if (!Tracking.On)
            page.Children.Add(new Border { Background = Hex("#1F1A12"), BorderBrush = Hex("#4A3A1C"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 10, 0, 0),
                Child = new TextBlock { Text = T("Está apagado: no lee nada ni ocupa memoria. Actívalo arriba a la derecha para verlo en el juego.", "It is off: it reads nothing and takes no memory. Turn it on at the top right to see it in the game."), FontSize = 12, Foreground = Hex("#F2C230"), TextWrapping = TextWrapping.Wrap } });

        // When they show.
        var when = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        when.Children.Add(new TextBlock { Text = T("Mostrar las barras", "Show the bars"), FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, Width = 150 });
        when.Children.Add(Segmented(new[] { T("En peleas", "In fights"), T("Peleas y enfriamientos", "Fights and cooldowns"), T("Siempre", "Always") }, Tracking.During switch { 1 => 0, 2 => 1, _ => 2 }, i => { Tracking.During = i switch { 0 => 1, 1 => 2, _ => 0 }; Saved(); }));
        when.Children.Add(new TextBlock { Text = T("En pelea: mientras pegas o te pegan, y 10 s después.", "In a fight: while you hit or get hit, and 10 s after."), FontSize = 11.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
        page.Children.Add(when);

        // Classes.
        var classes = new WrapPanel { Margin = new Thickness(0, 16, 0, 4) };
        bool general = editClass == Tracking.General;
        foreach (var (id, n, color) in Classes.Prepend((Id: Tracking.General, Name: "General", Color: "#3FA9F5")))
        {
            int c = id; bool here = id == editClass, playing = id == world.MyClass || id == Tracking.General && Tracking.Profiles.TryGetValue(id, out var gp) && gp.Now.Bars.Any(b => b.Items.Count > 0);
            var tint = (Color)ColorConverter.ConvertFromString(color);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            FrameworkElement em = id == Tracking.General ? new TextBlock { Text = "\uE716", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, Foreground = new SolidColorBrush(here ? Colors.White : tint), VerticalAlignment = VerticalAlignment.Center } : Emblem(id, new SolidColorBrush(here ? Colors.White : tint), 17); em.Margin = new Thickness(0, 0, 7, 0); row.Children.Add(em);
            row.Children.Add(new TextBlock { Text = n, FontSize = 12, FontWeight = here ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(here ? "#FFFFFF" : Styles.Ink), VerticalAlignment = VerticalAlignment.Center });
            if (playing) row.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Hex("#6EE7A0"), Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = id == Tracking.General ? T("Sale con cualquier clase", "Shows with any class") : T("La que juegas ahora", "The one you play now") });
            var chip = new Border { Padding = new Thickness(8, 4, 12, 4), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, BorderThickness = new Thickness(1), Child = row,
                Background = new SolidColorBrush(Color.FromArgb(here ? (byte)0xB0 : (byte)0x22, tint.R, tint.G, tint.B)), BorderBrush = new SolidColorBrush(Color.FromArgb(here ? (byte)0xFF : (byte)0x55, tint.R, tint.G, tint.B)) };
            if (!here) { chip.MouseEnter += (_, _) => chip.BorderBrush = new SolidColorBrush(tint); chip.MouseLeave += (_, _) => chip.BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, tint.R, tint.G, tint.B)); }
            chip.MouseLeftButtonUp += (_, _) => { editClass = c; editBar = 0; editItem = -1; again(); };
            classes.Children.Add(chip);
        }
        page.Children.Add(classes);

        if (general) page.Children.Add(new TextBlock { Text = T("Estas barras salen con cualquier clase, junto con las de la clase que juegas.", "These bars show with any class, together with the ones of the class you play."), FontSize = 12, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 2, 0, 2) });

        // Names are kept as they are typed, and show at once where they are; the page is not made again, or the box would lose the cursor.
        UIElement undone = UndoLine(again);
        void Named(TextBox box, Func<string> now, Action<string> keep, bool mayBeEmpty = false)
        {
            box.MaxLength = 40;
            box.TextChanged += (_, _) => { var v = box.Text.Replace(";", ",").Trim(); if (v == "" && !mayBeEmpty || v == now()) return; keep(v); Tracking.Save(); if (undone != null) undone.Visibility = Visibility.Collapsed; };
            box.LostKeyboardFocus += (_, _) => { if (box.Text != now()) box.Text = now(); }; // left empty: the one it had
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Keyboard.ClearFocus(); };
        }
        TextBlock presetLabel = null, barLabel = null, itemLabel = null;
        // Presets of the class: underlined tabs, and a new one.
        var presets = new WrapPanel { Margin = new Thickness(0, 6, 12, 0) };
        int nowSpec = editClass == PlayingClass ? PlayingSpec : Tracking.LastSpec.GetValueOrDefault(editClass); var inUse = prof.Playing(nowSpec);
        for (int i = 0; i < prof.Presets.Count; i++)
        {
            int k = i; bool here = i == Math.Clamp(prof.Active, 0, prof.Presets.Count - 1);
            var t = new Border { Padding = new Thickness(12, 4, 12, 6), Cursor = Cursors.Hand, BorderBrush = Hex(here ? Styles.Accent : "#00000000"), BorderThickness = new Thickness(0, 0, 0, 2), Background = Brushes.Transparent,
                ToolTip = prof.Presets[i] == inUse ? T("Este preajuste es el que se usa en el juego", "This preset is the one used in the game") : here ? T("Es para otra spec: ahora no se usa", "It is for another spec: not used now") : T("Abrir este preajuste", "Open this preset") };
            var tab = new StackPanel { Orientation = Orientation.Horizontal }; t.Child = tab;
            var its_ = new TextBlock { Text = prof.Presets[i].Name, FontSize = 12.5, FontWeight = here ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(here ? Styles.Ink : Styles.Soft) }; tab.Children.Add(its_); if (here) presetLabel = its_;
            if (Talents.Of(prof.Presets[i].Spec) is { } its) tab.Children.Add(new TextBlock { Text = " · " + Talents.GameName(its), FontSize = 11.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center });
            if (prof.Presets[i] == inUse) tab.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Hex("#6EE7A0"), Margin = new Thickness(7, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            if (!here) t.MouseLeftButtonUp += (_, _) => { prof.Active = k; editBar = 0; editItem = -1; Saved(); };
            presets.Children.Add(t);
        }
        if (prof.Presets.Count < MaxPresets)
        {
            var add = new Border { Padding = new Thickness(12, 4, 12, 6), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = new TextBlock { Text = T("+ Nuevo preajuste", "+ New preset"), FontSize = 12.5, Foreground = Hex(Styles.Soft) } };
            add.MouseLeftButtonUp += (_, _) => { prof.Presets.Add(new Tracking.Preset { Name = T($"Preajuste {prof.Presets.Count + 1}", $"Preset {prof.Presets.Count + 1}") }); prof.Active = prof.Presets.Count - 1; editBar = 0; editItem = -1; Saved(); };
            presets.Children.Add(add);
        }
        // The preset's name, and removing it.
        var presetName = new TextBox { Text = prof.Now.Name, FontSize = 12.5, Width = 170, Padding = new Thickness(8, 4, 8, 4), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Nombre del preajuste", "Preset name") };
        var preset = prof.Now; Named(presetName, () => preset.Name, v => { preset.Name = v; if (presetLabel != null) presetLabel.Text = v; });
        var presetTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        presetTools.Children.Add(presetName);
        var bring = MakeButton(T("Importar", "Import"), (_, _) => OpenImport(null, again)); bring.Margin = new Thickness(0, 0, 8, 0); bring.ToolTip = T("Trae barras con un código que te pasaron", "Brings bars in with a code you were given");
        var pass = MakeButton(T("Compartir", "Share"), (_, _) => { passing = Passing.Share; copied = false; again(); }, true); pass.Margin = new Thickness(0, 0, 14, 0); pass.ToolTip = T("Hace un código de tus barras para pasarlo", "Makes a code of your bars to pass on");
        presetTools.Children.Insert(0, pass); presetTools.Children.Insert(0, bring);
        if (prof.Presets.Count > 1 || bars.Any(b => b.Items.Count > 0)) { var del = SmallIcon("\uE74D", T("Quitar este preajuste", "Remove this preset"), () => RemovePreset(again), true); del.Margin = new Thickness(6, 0, 0, 0); presetTools.Children.Add(del); }
        var presetLine = Spread(presets, presetTools);
        if (undone != null) page.Children.Add(undone);
        page.Children.Add(new Border { Child = presetLine, BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 0, 8), Margin = new Thickness(0, 0, 0, 12) });

        // The spec this preset is for: it loads by itself with it, and not with the others.
        var ofClass = Talents.Specs.Where(s => s.Class == editClass).ToList();
        if (ofClass.Count > 0)
        {
            var forSpec = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            forSpec.Children.Add(new TextBlock { Text = T("Se usa con", "Used with"), FontSize = 12.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            forSpec.Children.Add(Segmented(ofClass.Select(Talents.GameName).Prepend(T("Cualquier spec", "Any spec")).ToArray(), Math.Max(0, ofClass.FindIndex(s => s.Id == prof.Now.Spec) + 1), i => { prof.Now.Spec = i == 0 ? 0 : ofClass[i - 1].Id; Saved(); }));
            string word = prof.Now.Spec == 0 ? T("Se usa en las specs que no tengan un preajuste propio.", "Used with the specs that have no preset of their own.") : T("Se carga solo con esta spec, y no sale en las demás.", "Loads by itself with this spec, and does not show with the others.");
            forSpec.Children.Add(new TextBlock { Text = word, FontSize = 11.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
            page.Children.Add(forSpec);
        }

        // Bars of the preset: a chip each, with how many things it has and an eye to hide it; then a new one.
        var barRow = new WrapPanel();
        for (int i = 0; i < bars.Count; i++)
        {
            int k = i; var b = bars[i]; bool here = i == editBar;
            var r = new StackPanel { Orientation = Orientation.Horizontal };
            var its_ = new TextBlock { Text = b.Name, FontSize = 12.5, FontWeight = here ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(!b.Visible ? "#6A6E76" : here ? Styles.Ink : Styles.Soft), VerticalAlignment = VerticalAlignment.Center }; r.Children.Add(its_); if (here) barLabel = its_;
            r.Children.Add(new TextBlock { Text = $"  {b.Items.Count}", FontSize = 11.5, Foreground = Hex("#7A7E86"), VerticalAlignment = VerticalAlignment.Center });
            var eye = SmallIcon(b.Visible ? "\uE7B3" : "\uED1A", b.Visible ? T("Ocultar esta barra en el juego", "Hide this bar in the game") : T("Mostrar esta barra en el juego", "Show this bar in the game"), () => { b.Visible = !b.Visible; Saved(); });
            eye.Width = eye.Height = 22; eye.Margin = new Thickness(6, 0, -4, 0); r.Children.Add(eye);
            var chip = new Border { Child = r, Padding = new Thickness(12, 4, 8, 4), Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(9), Cursor = Cursors.Hand, BorderThickness = new Thickness(1),
                Background = Hex(here ? Styles.AccentDark : "#1C1D21"), BorderBrush = Hex(here ? Styles.Accent : Styles.Line), Opacity = b.Visible ? 1 : .6 };
            if (!here) chip.MouseLeftButtonUp += (_, _) => { editBar = k; editItem = -1; again(); };
            barRow.Children.Add(chip);
        }
        if (bars.Count < MaxBars)
        {
            var nb = new Border { Padding = new Thickness(10, 6, 12, 6), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = new TextBlock { Text = T("+ Nueva barra", "+ New bar"), FontSize = 12.5, Foreground = Hex(Styles.Soft) } };
            nb.MouseLeftButtonUp += (_, _) => { bars.Add(new Tracking.Bar { Name = T($"Barra {bars.Count + 1}", $"Bar {bars.Count + 1}") }); editBar = bars.Count - 1; editItem = -1; Saved(); };
            barRow.Children.Add(nb);
        }
        var place = MakeButton(moving ? T("Listo, fijar", "Done, lock") : T("Ubicar barras en pantalla", "Place bars on screen"), (_, _) => { ToggleMove(); again(); }, false);
        place.VerticalAlignment = VerticalAlignment.Top; place.ToolTip = T("Muestra las barras sobre el juego para moverlas y cambiarles el tamaño", "Shows the bars over the game to move and resize them");
        page.Children.Add(Spread(barRow, place));

        // The bar: name, what it shows, remove; and how it looks right now.
        var barTop = new StackPanel { Orientation = Orientation.Horizontal };
        var barName = new TextBox { Text = bar.Name, FontSize = 13, Width = 190, Padding = new Thickness(8, 5, 8, 5), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center };
        Named(barName, () => bar.Name, v => { bar.Name = v; if (barLabel != null) barLabel.Text = v; });
        barTop.Children.Add(barName);
        barTop.Children.Add(new TextBlock { Text = T("Muestra", "Tracks"), FontSize = 12.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 10, 0) });
        barTop.Children.Add(Segmented(new[] { T("Enfriamientos", "Cooldowns"), "Buffs", T("Ambos", "Both"), "Party" }, bar.Tracks, i => { bar.Tracks = i; editItem = -1; Saved(); }));
        var removeBar = bars.Count > 1 || bar.Items.Count > 0 ? SmallIcon("\uE74D", T("Quitar esta barra", "Remove this bar"), () => RemoveBar(again), true) : null;
        var barBox = new StackPanel();
        barBox.Children.Add(Spread(barTop, removeBar));
        previewBar = new TrackPanel { Style = bar, Opacity = bar.Opacity }; previewBar.Set(TrackPanel.Sample(bar), true);
        var stage = new Border { Margin = new Thickness(0, 12, 0, 0), MinHeight = 96, CornerRadius = new CornerRadius(8), Padding = new Thickness(12),
            Background = new LinearGradientBrush(Styles.Parse("#2A3340"), Styles.Parse("#15181E"), 90),
            Child = new Viewbox { Child = previewBar, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 900, MaxHeight = 260, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        barBox.Children.Add(stage);
        if (bar.Tracks == 3) barBox.Children.Add(WhoToFollow(bar, Saved));
        if (bar.Tracks == 3)
            barBox.Children.Add(new TextBlock { Text = T("Muestra estos buffs en los jugadores que tienes cerca (tu party en mazmorras y raids). Los enfriamientos de otros jugadores el juego no los manda.", "Shows these buffs on the players near you (your party in dungeons and raids). The game does not send other players' cooldowns."), FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0) });
        var barCard = Card(barBox); barCard.Margin = new Thickness(0, 4, 0, 0);
        page.Children.Add(barCard);

        // What is on the bar: chips to pick (its alerts below), × to take away.
        page.Children.Add(Spread(Caption(T("En esta barra", "On this bar"), 14), new TextBlock { Text = $"{bar.Items.Count} / {MaxItems}", FontSize = 11, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 14, 2, 6) }));
        var on = new WrapPanel();
        for (int i = 0; i < bar.Items.Count; i++)
        {
            int k = i; var it = bar.Items[i]; bool here = i == editItem;
            var r = new StackPanel { Orientation = Orientation.Horizontal };
            r.Children.Add(IconBox(it.Icon, it.Name, 22));
            var its_ = new TextBlock { Text = it.Shown, ToolTip = it.Alias != "" ? it.Name : null, FontSize = 12, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 4, 0), MaxWidth = 190, TextTrimming = TextTrimming.CharacterEllipsis }; r.Children.Add(its_); if (here) itemLabel = its_;
            if (it.OnGain || it.SaysLoss || it.OnReady || it.SayBefore && it.WarnBefore > 0) r.Children.Add(new TextBlock { Text = "\uEA8F", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex("#F2C230"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0), ToolTip = T("Avisa con texto en el centro", "Says it in the middle of the screen") });
            if (it.WarnBefore > 0) r.Children.Add(new TextBlock { Text = $"{it.WarnBefore} s", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex("#FF6058"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 1, 0), ToolTip = T("Se pone rojo con estos segundos", "Turns red with these seconds left") });
            var x = SmallIcon("\uE711", T("Quitar de la barra", "Take off the bar"), () => { bar.Items.RemoveAt(k); editItem = -1; Saved(); }, true); x.Width = x.Height = 20; r.Children.Add(x);
            var chip = new Border { Child = r, Padding = new Thickness(4, 3, 4, 3), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, BorderThickness = new Thickness(1),
                Background = Hex(here ? Styles.AccentDark : "#1C1D21"), BorderBrush = Hex(here ? Styles.Accent : Styles.Line), ToolTip = T("Arrástralo para cambiar su orden. Tócalo para sus avisos.", "Drag it to change its place. Click it for its alerts.") };
            Draggable(chip, bar, k, Saved);
            chip.MouseLeftButtonUp += (_, _) => { editItem = here ? -1 : k; again(); };
            on.Children.Add(chip);
        }
        if (bar.Items.Count == 0) on.Children.Add(new TextBlock { Text = T("Vacía: agrega abajo lo que quieras ver en ella.", "Empty: add below what you want to see on it."), FontSize = 12, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 0, 0, 6) });
        page.Children.Add(on);
        if (editItem >= 0)
        {
            // The one picked: when to warn, and its place on the bar.
            var it = bar.Items[editItem]; int k = editItem;
            var g = new StackPanel { Orientation = Orientation.Horizontal };
            var face = (Border)IconBox(it.Icon, it.Name, 34); face.Cursor = Cursors.Hand; face.ToolTip = T("Cambiar el icono", "Change the icon"); face.MouseEnter += (_, _) => face.BorderBrush = Hex(Styles.Accent); face.MouseLeave += (_, _) => face.BorderBrush = Hex("#34363C"); face.MouseLeftButtonUp += (_, _) => OpenIcons(it, again);
            g.Children.Add(face);
            var words = new StackPanel { Margin = new Thickness(10, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            // Its name can be changed: kept as it is typed; empty, it gets its own back.
            var called = new TextBox { Text = it.Shown, Width = 210, MaxLength = 40, FontSize = 13, FontWeight = FontWeights.SemiBold, Padding = new Thickness(7, 3, 7, 4), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Escribe el nombre que quieras ver. Vacío: vuelve el original.", "Write the name you want to see. Empty: the original one comes back.") };
            var naming = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) }; naming.Children.Add(called);
            var back = SmallIcon("\uE7A7", T($"Volver a «{it.Name}»", $"Back to “{it.Name}”"), () => { it.Alias = ""; Saved(); }); back.Margin = new Thickness(6, 0, 0, 0); naming.Children.Add(back);
            var tip = new TextBlock { Text = T("Cambia el nombre si quieres", "Change the name if you like"), FontSize = 11, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) }; naming.Children.Add(tip);
            void Own() { back.Visibility = it.Alias != "" ? Visibility.Visible : Visibility.Collapsed; tip.Visibility = it.Alias != "" ? Visibility.Collapsed : Visibility.Visible; if (itemLabel != null) { itemLabel.Text = it.Shown; itemLabel.ToolTip = it.Alias != "" ? it.Name : null; } } Own();
            Named(called, () => it.Shown, v => { it.Alias = v == it.Name ? "" : v; Own(); previewBar?.Set(TrackPanel.Sample(bar), true); }, true);
            words.Children.Add(naming);
            words.Children.Add(new TextBlock { Text = MoonBars.Ours(it.Id) ? MoonBars.Help(it.Id) : it.Id == Sigils.LastId ? T("Se queda hasta la siguiente ulti", "It stays until the next ultimate") : it.Id == Sigils.Id ? T("Thunder Sigils gastados en los últimos 10 s (20 s con el factor X2). Abajo: cuándo vencen las siguientes → cuántas quedan 3 s después si paras", "Thunder Sigils spent in the last 10 s (20 s with the factor X2). Below: when the next ones run out → how many are left 3 s later if you stop") : it.IsSkill ? (it.Charges > 1 ? T($"Skill · hasta {it.Charges} cargas · {it.Id}", $"Skill · up to {it.Charges} charges · {it.Id}") : $"Skill · {it.Id}") : $"Buff · {it.Id}", FontSize = 11, Foreground = Hex(Styles.Soft) });
            g.Children.Add(words);
            // Red on the bar and words in the middle are apart: one does not need the other.
            var seconds = new[] { 0, 1, 2, 3, 4, 5, 8, 10 };
            var red = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            if (it.Id == Sigils.Id)
            {
                red.Children.Add(new TextBlock { Text = T("Verde desde", "Green from"), FontSize = 12, Foreground = Hex(Styles.Soft), Width = 130, VerticalAlignment = VerticalAlignment.Center });
                var from = new TextBox { Text = it.Charges > 1 ? it.Charges.ToString() : "", Width = 64, MaxLength = 3, FontSize = 13, TextAlignment = TextAlignment.Center, Padding = new Thickness(6, 4, 6, 4), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center };
                from.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsAsciiDigit);
                // Kept as it is typed, so that it counts even without Enter; the page is not made again, or the box would lose the cursor.
                from.TextChanged += (_, _) =>
                {
                    int v = int.TryParse(from.Text.Trim(), out int typed) && typed > 1 ? typed : 1; if (v == it.Charges) return;
                    it.Charges = v; if (v == 1) it.OnReady = false; Tracking.Save(); previewBar?.Set(TrackPanel.Sample(bar), true);
                };
                from.KeyDown += (_, e) => { if (e.Key == Key.Enter) Keyboard.ClearFocus(); };
                red.Children.Add(from);
                red.Children.Add(new TextBlock { Text = T("cargas o más, con la ulti lista. Vacío: nunca.", "charges or more, with the ultimate ready. Empty: never."), FontSize = 11.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) });
            }
            else red.Children.Add(new TextBlock { Text = it.IsSkill ? T("Rojo cuando falten", "Red when it is back in") : T("Rojo cuando queden", "Red with this left"), FontSize = 12, Foreground = Hex(Styles.Soft), Width = 130, VerticalAlignment = VerticalAlignment.Center });
            if (it.Id != Sigils.Id) red.Children.Add(Segmented(seconds.Select(v => v == 0 ? !it.IsSkill && !bar.Bars && bar.Ending != TrackPanel.Blinks ? "Auto" : "No" : $"{v} s").ToArray(), Array.IndexOf(seconds, it.WarnBefore), i => { it.WarnBefore = seconds[i]; if (it.WarnBefore == 0) it.SayBefore = false; Saved(); }));
            var m = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
            m.Children.Add(new TextBlock { Text = T("Texto en el centro", "Words in the middle"), FontSize = 12, Foreground = Hex(Styles.Soft), Width = 130, VerticalAlignment = VerticalAlignment.Center });
            if (bar.Tracks == 3) m.Children.Add(new TextBlock { Text = T("No hay para la party.", "None for the party."), FontSize = 11.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center });
            else if (it.Id == Sigils.Id) m.Children.Add(Moment(T("Avisar al llegar, con la ulti lista", "Say it when it gets there, with the ultimate ready"), it.OnReady, () => { it.OnReady = !it.OnReady; if (it.OnReady && it.Charges <= 1) it.Charges = Sigils.Usual; Saved(); }));
            else if (it.IsSkill) m.Children.Add(Moment(T("Avisar cuando esté lista", "Alert when ready"), it.OnReady, () => { it.OnReady = !it.OnReady; Saved(); }));
            else
            {
                m.Children.Add(Moment(T("Al ganarlo", "When gained"), it.OnGain, () => { it.OnGain = !it.OnGain; Saved(); }));
                m.Children.Add(Moment(it.WarnBefore > 0 ? T($"{it.WarnBefore} s antes de que acabe", $"{it.WarnBefore} s before it ends") : T("Antes de que acabe", "Before it ends"), it.SayBefore, () => { it.SayBefore = !it.SayBefore; if (it.SayBefore && it.WarnBefore == 0) it.WarnBefore = 2; Saved(); }));
                m.Children.Add(Moment(T("Al perderlo", "When lost"), it.OnLoss, () => { it.OnLoss = !it.OnLoss; Saved(); }));
            }
            WrapPanel extra = null;
            if (it.Id == Sigils.Id)
            {
                extra = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                extra.Children.Add(new TextBlock { Text = T("Tiempos", "Times"), FontSize = 12, Foreground = Hex(Styles.Soft), Width = 130, VerticalAlignment = VerticalAlignment.Center });
                extra.Children.Add(Moment(T("Decir cuándo se vencen", "Say when they run out"), it.Guides, () => { it.Guides = !it.Guides; Saved(); }));
                extra.Children.Add(Moment(T("Mostrar enfriamiento de la ulti", "Show the ultimate's cooldown"), it.ShowsUlt, () => { it.ShowsUlt = !it.ShowsUlt; Saved(); }));
            }
            var order = new StackPanel { Orientation = Orientation.Horizontal }; var other = MakeButton(iconFor == it ? T("Cerrar iconos", "Close icons") : T("Cambiar icono", "Change icon"), (_, _) => OpenIcons(it, again)); other.Margin = new Thickness(0, 0, 8, 0); other.VerticalAlignment = VerticalAlignment.Center; order.Children.Add(other);
            order.Children.Add(SmallIcon("\uE76B", T("Antes", "Earlier"), () => { if (k > 0) { (bar.Items[k], bar.Items[k - 1]) = (bar.Items[k - 1], bar.Items[k]); editItem = k - 1; Saved(); } }));
            order.Children.Add(SmallIcon("\uE76C", T("Después", "Later"), () => { if (k < bar.Items.Count - 1) { (bar.Items[k], bar.Items[k + 1]) = (bar.Items[k + 1], bar.Items[k]); editItem = k + 1; Saved(); } }));
            var whole = new StackPanel(); whole.Children.Add(Spread(g, order)); if (it.Id == Sigils.LastId || MoonBars.Ours(it.Id) && it.Id != MoonBars.Blades) red.Visibility = m.Visibility = Visibility.Collapsed; else if (MoonBars.Ours(it.Id)) m.Visibility = Visibility.Collapsed; whole.Children.Add(red); if (extra != null) whole.Children.Add(extra); whole.Children.Add(m);
            if (!showTrackAlerts && (it.OnGain || it.SaysLoss || it.OnReady || it.SayBefore)) whole.Children.Add(new TextBlock { Text = T("Los textos del centro están apagados: se encienden abajo a la derecha.", "Words in the middle are off: turn them on at the bottom right."), FontSize = 11, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 6, 0, 0) });
            if (iconFor == it) whole.Children.Add(IconArea(it, Saved, again));
            var pick = Card(whole, new Thickness(12, 10, 10, 12)); pick.Margin = new Thickness(0, 2, 0, 0); pick.BorderBrush = Hex(Styles.Accent);
            page.Children.Add(pick);
        }

        // Below: what to add (left) and how it looks (right).
        var cols = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        cols.ColumnDefinitions.Add(new ColumnDefinition()); cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
        var addCard = Card(AddArea(bar, again)); addCard.Margin = new Thickness(0, 0, 12, 0); addCard.VerticalAlignment = VerticalAlignment.Top;
        cols.Children.Add(addCard);
        var right = new StackPanel();
        right.Children.Add(Card(StyleArea(bar, Saved)));
        right.Children.Add(Card(GeneralArea(), new Thickness(14, 10, 14, 10)));
        ((Border)right.Children[1]).Margin = new Thickness(0, 10, 0, 0);
        Grid.SetColumn(right, 1); cols.Children.Add(right);
        page.Children.Add(cols);
        return page;
    }

    /// <summary>A party bar follows everyone around or only one player, chosen among those near.</summary>
    UIElement WhoToFollow(Tracking.Bar bar, Action saved)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 12, 0, 0) };
        row.Children.Add(new TextBlock { Text = T("Seguir a", "Follow"), FontSize = 12.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        var box = new ComboBox { FontSize = 13, Width = 230, Padding = new Thickness(8, 5, 8, 5) };
        var names = new List<string> { "" };
        void Fill()
        {
            names.Clear(); names.Add(""); if (bar.Only != "") names.Add(bar.Only);
            foreach (var (name, _) in world.PlayersNear()) if (!names.Contains(name)) names.Add(name);
            box.ItemsSource = names.Select(x => x == "" ? T("Toda la party", "The whole party") : x).ToArray(); box.SelectedIndex = Math.Max(0, names.IndexOf(bar.Only));
        }
        Fill();
        box.DropDownOpened += (_, _) => Fill();
        box.DropDownClosed += (_, _) => { int i = box.SelectedIndex; if (i >= 0 && i < names.Count && names[i] != bar.Only) { bar.Only = names[i]; saved(); } };
        row.Children.Add(box);
        row.Children.Add(new TextBlock { Text = T("Tiene que estar cerca para aparecer en la lista.", "They have to be near to be on the list."), FontSize = 11.5, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
        return row;
    }

    static bool Matches(Catalog.Entry e, string q) => q == "" || e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Id.ToString() == q || Sigils.Ours(e.Id) && Sigils.Found(q) || MoonBars.Ours(e.Id) && MoonBars.Found(q);

    /// <summary>A search and, as chips with their icon, the skills and buffs to add for the chosen class; a chip already on the bar comes off with a click.</summary>
    UIElement AddArea(Tracking.Bar bar, Action again)
    {
        var all = new StackPanel();
        var cls = Classes.FirstOrDefault(c => c.Id == editClass).Name ?? ""; bool general = editClass == Tracking.General;
        all.Children.Add(Caption(bar.Tracks switch { 0 => T("Agregar skills", "Add skills"), 1 or 3 => T("Agregar buffs", "Add buffs"), _ => T("Agregar skills y buffs", "Add skills and buffs") }));
        var search = new TextBox { Text = trackQuery, FontSize = 13, Padding = new Thickness(8, 6, 8, 6), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink), Margin = new Thickness(0, 0, 0, 4) };
        var hint = new TextBlock { Text = T("Busca por nombre o número…", "Search by name or number…"), FontSize = 13, Foreground = Hex("#5A5E66"), IsHitTestVisible = false, Margin = new Thickness(10, 7, 0, 0) };
        var sg = new Grid(); sg.Children.Add(search); sg.Children.Add(hint);
        all.Children.Add(sg);
        var results = new StackPanel();
        all.Children.Add(results);
        bool skills = bar.Tracks is 0 or 2, buffs = bar.Tracks is 1 or 2 or 3;
        Catalog.Entry Named(int id) => catalog?.Buffs.FirstOrDefault(e => e.Id == id) ?? new Catalog.Entry('B', id, $"Buff {id}", "", 0, 0, 0);
        List<(string, List<Catalog.Entry>)> Find(string q)
        {
            var groups = new List<(string, List<Catalog.Entry>)>();
            var sk = catalog?.Skills ?? new(); var bf = catalog?.Buffs ?? new();
            if (skills)
            {
                groups.Add((T($"Skills de {cls}", $"{cls} skills"), sk.Where(e => (e.Kind is 'S' or 'V') && e.Class == editClass && Matches(e, q)).ToList()));
                groups.Add((T("Skills de rol", "Role skills"), sk.Where(e => e.Kind == 'D' && Matches(e, q)).ToList()));
                if (q != "" || general) groups.Add((T("Imagines", "Imagines"), sk.Where(e => e.Kind == 'F' && Matches(e, q)).Take(30).ToList()));
            }
            if (buffs)
            {
                if (q == "")
                {
                    if (bar.Tracks != 3 && (general || editClass == PlayingClass))
                    {
                        world.MyBuffs(myBuffs);
                        groups.Add((T("Tus buffs ahora", "Your buffs now"), myBuffs.Select(x => x.Id).Distinct().Select(Named).ToList()));
                        world.TargetBuffs(targetBuffs);
                        groups.Add((T("En tu objetivo ahora", "On your target now"), targetBuffs.Select(x => x.Id).Distinct().Select(Named).ToList()));
                    }
                    if (bar.Tracks == 3 && bar.Only != "")
                    {
                        world.PartyBuffs(partyBuffs); // what the one followed has on now
                        groups.Add((T($"{bar.Only} ahora", $"{bar.Only} now"), partyBuffs.Where(x => x.Who == bar.Only).Select(x => x.Id).Distinct().Select(id => bf.FirstOrDefault(e => e.Id == id)).Where(e => e != null && e.Name != "").OrderBy(e => e.Icon == "").Take(40).ToList()));
                    }
                    if (catalog != null && catalog.Suggested.TryGetValue(editClass, out var sug)) groups.Add((T($"Buffs sugeridos de {cls}", $"Suggested {cls} buffs"), sug.Select(id => bf.FirstOrDefault(e => e.Id == id)).Where(e => e != null).ToList()));
                }
                else
                {
                    var found = bf.Where(e => Matches(e, q)).OrderBy(e => !(Sigils.Ours(e.Id) || MoonBars.Ours(e.Id))).ThenBy(e => e.Icon == "").ThenBy(e => e.Name.Length).Take(30).ToList();
                    if (found.Count == 0 && q.Length >= 4 && int.TryParse(q, out int any) && any > 0) found.Add(Named(any)); // an id the game's data has no name for
                    groups.Add((T("Buffs", "Buffs"), found));
                }
            }
            return groups;
        }
        void Show()
        {
            hint.Visibility = search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            results.Children.Clear();
            foreach (var (group, items) in Find(search.Text.Trim()))
            {
                if (items.Count == 0) continue;
                results.Children.Add(Caption(group, 10));
                var wrap = new WrapPanel();
                foreach (var it in items)
                {
                    char kind = it.Kind == 'B' ? 'B' : 'S';
                    int at = bar.Items.FindIndex(x => x.Kind == kind && x.Id == it.Id); bool have = at >= 0;
                    var cp = new StackPanel { Orientation = Orientation.Horizontal };
                    cp.Children.Add(IconBox(it.Icon, it.Name, 22));
                    cp.Children.Add(new TextBlock { Text = it.Name, FontSize = 12, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0), MaxWidth = 190, TextTrimming = TextTrimming.CharacterEllipsis });
                    if (have) cp.Children.Add(new TextBlock { Text = "\uE73E", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex(Styles.Accent), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
                    var chip = new Border { Child = cp, Background = Hex(have ? Styles.AccentDark : "#1C1D21"), BorderBrush = Hex(have ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(4, 3, 10, 3), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand,
                        ToolTip = have ? T($"{it.Name} · {it.Id} · toca para quitarlo", $"{it.Name} · {it.Id} · click to remove") : $"{it.Name} · {it.Id}" };
                    if (!have) { chip.MouseEnter += (_, _) => chip.BorderBrush = Hex(Styles.Accent); chip.MouseLeave += (_, _) => chip.BorderBrush = Hex(Styles.Line); }
                    var x = it;
                    chip.MouseLeftButtonUp += (_, _) =>
                    {
                        trackQuery = search.Text;
                        if (have) bar.Items.RemoveAt(at);
                        else if (bar.Items.Count < MaxItems) bar.Items.Add(new Tracking.Item { Kind = kind, Id = x.Id, Name = x.Name, Icon = x.Icon, Charges = kind == 'S' ? catalog?.Charges.GetValueOrDefault(x.Id, 1) ?? 1 : x.Id == Sigils.Id ? Sigils.Usual : 1 });
                        editItem = -1; Tracking.Save(); again();
                    };
                    wrap.Children.Add(chip);
                }
                results.Children.Add(wrap);
            }
            if (results.Children.Count == 0) results.Children.Add(new TextBlock { Text = search.Text.Trim() == "" ? T("Busca arriba lo que quieras agregar.", "Search above for what to add.") : T("Nada con ese nombre.", "Nothing by that name."), FontSize = 12, Foreground = Hex(Styles.Soft), Margin = new Thickness(2, 8, 0, 0) });
        }
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        wait.Tick += (_, _) => { wait.Stop(); trackQuery = search.Text; Show(); };
        search.TextChanged += (_, _) => { hint.Visibility = search.Text == "" ? Visibility.Visible : Visibility.Collapsed; wait.Stop(); wait.Start(); };
        Show();
        if (trackQuery != "") search.Loaded += (_, _) => { search.Focus(); search.CaretIndex = search.Text.Length; };
        return all;
    }

    /// <summary>The color behind a bar: a palette and its code. Picking one shows it, if there was nothing behind.</summary>
    UIElement BackColor(Tracking.Bar bar, Action saved)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        void Pick(string c) { c = Stats.ValidColor(c); if (c == null || c == bar.Back) return; bar.Back = c; if (bar.Behind == 0) bar.Solid = 70; saved(); }
        var swatch = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(5), Background = Hex(bar.Back), BorderBrush = Hex("#5A5E67"), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = T("Cambiar color", "Change color"), Margin = new Thickness(0, 0, 8, 0) };
        var code = new TextBox { Text = bar.Back, Width = 82, FontSize = 12, FontFamily = new FontFamily("Consolas"), Foreground = Hex(Styles.Ink), Background = Hex("#111214"), BorderBrush = Hex(Styles.Line), CaretBrush = Hex(Styles.Ink), SelectionBrush = Hex(Styles.Accent), Padding = new Thickness(6, 3, 6, 3), VerticalAlignment = VerticalAlignment.Center, MaxLength = 7 };
        code.KeyDown += (_, e) => { if (e.Key == Key.Enter) Pick(code.Text); };
        code.LostKeyboardFocus += (_, _) => { if (Stats.ValidColor(code.Text) == null) code.Text = bar.Back; else Pick(code.Text); };
        var pop = new System.Windows.Controls.Primitives.Popup { PlacementTarget = swatch, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 6 };
        var palette = new WrapPanel { Width = 7 * 28 };
        foreach (var c in new[] { Tracking.Bar.Dark, "#000000", "#334155", "#1E3A5F", "#14532D", "#4C1D95", "#7F1D1D", "#EF4444", "#FB923C", "#FACC15", "#22C55E", "#22D3EE", "#60A5FA", "#A78BFA", "#F472B6", "#94A3B8", "#E8ECF3" })
        {
            var dot = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Hex(c), Margin = new Thickness(3), Cursor = Cursors.Hand, BorderThickness = new Thickness(2), BorderBrush = Hex(c == bar.Back ? "#E8ECF3" : "#3A3D44") };
            dot.MouseLeftButtonUp += (_, _) => { pop.IsOpen = false; Pick(c); };
            palette.Children.Add(dot);
        }
        pop.Child = new Border { Child = palette, Background = Hex("#1C1D21"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(6) };
        swatch.MouseLeftButtonUp += (_, _) => pop.IsOpen = true;
        row.Children.Add(swatch); row.Children.Add(code); row.Children.Add(pop);
        return row;
    }

    /// <summary>An item of the bar that is dragged onto another takes its place: before it on its left half, after it on the right.</summary>
    void Draggable(Border chip, Tracking.Bar bar, int k, Action saved)
    {
        const string Kind = "lala.item"; Point? from = null; var edge = chip.BorderBrush;
        chip.PreviewMouseLeftButtonDown += (_, e) => from = e.GetPosition(chip);
        chip.PreviewMouseLeftButtonUp += (_, _) => from = null;
        chip.MouseMove += (_, e) =>
        {
            if (from is not { } f || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(chip) - f).Length < 6) return;
            from = null; chip.Opacity = .4; DragDrop.DoDragDrop(chip, new DataObject(Kind, k), DragDropEffects.Move); chip.Opacity = 1;
        };
        chip.AllowDrop = true;
        void Mark(bool on, bool after = false) { chip.BorderBrush = on ? Hex(Styles.Accent) : edge; chip.BorderThickness = on ? new Thickness(after ? 1 : 4, 1, after ? 4 : 1, 1) : new Thickness(1); }
        chip.DragOver += (_, e) => { bool mine = e.Data.GetDataPresent(Kind); e.Effects = mine ? DragDropEffects.Move : DragDropEffects.None; if (mine) Mark(true, e.GetPosition(chip).X > chip.ActualWidth / 2); e.Handled = true; };
        chip.DragLeave += (_, _) => Mark(false);
        chip.Drop += (_, e) =>
        {
            Mark(false); if (e.Data.GetData(Kind) is not int was) return; e.Handled = true;
            // The page is drawn again once the drag is over: this chip goes away with it.
            if (Tracking.Move(bar.Items, was, k, e.GetPosition(chip).X > chip.ActualWidth / 2) >= 0) chip.Dispatcher.BeginInvoke(() => { editItem = -1; saved(); });
        };
    }

    /// <summary>How the bar looks: icons or bars, square or round, in a row or a column, size, spacing, opacity.</summary>
    UIElement StyleArea(Tracking.Bar bar, Action saved)
    {
        var all = new StackPanel();
        all.Children.Add(Caption(T("Estilo", "Style")));
        Grid Line(string name, UIElement control, bool enabled = true)
        {
            var g = new Grid { Margin = new Thickness(0, 4, 0, 6), Opacity = enabled ? 1 : .4, IsEnabled = enabled };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = name, FontSize = 12.5, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(control, 1); g.Children.Add(control);
            return g;
        }
        UIElement Slide(double min, double max, double value, Func<double, string> text, Action<double> set)
        {
            var label = new TextBlock { Text = text(value), FontSize = 12, Foreground = Hex(Styles.Accent), Width = 46, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var s = new Slider { Minimum = min, Maximum = max, Value = value, SmallChange = 1, LargeChange = 4, IsSnapToTickEnabled = true, TickFrequency = 1, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            s.ValueChanged += (_, _) => { set(s.Value); label.Text = text(s.Value); previewBar.Opacity = bar.Opacity; previewBar.Set(TrackPanel.Sample(bar), true); };
            s.PreviewMouseLeftButtonUp += (_, _) => saved();
            s.LostKeyboardFocus += (_, _) => Tracking.Save();
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(s); Grid.SetColumn(label, 1); g.Children.Add(label);
            return g;
        }
        all.Children.Add(Line(T("Aspecto", "Look"), Segmented(new[] { T("Íconos", "Icons"), T("Barras", "Bars") }, bar.Bars ? 1 : 0, i => { bar.Bars = i == 1; saved(); })));
        all.Children.Add(Line(T("Forma", "Shape"), Segmented(new[] { T("Cuadrado", "Square"), T("Redondo", "Round") }, bar.Round ? 1 : 0, i => { bar.Round = i == 1; saved(); })));
        var ring = Switch(bar.Rings, x => { bar.Rings = x; saved(); }, T("El tiempo se ve como un aro alrededor del ícono, y la cantidad va en el centro", "The time shows as a ring around the icon, and the count goes in the middle")); ring.HorizontalAlignment = HorizontalAlignment.Left;
        all.Children.Add(Line(T("Aro de tiempo", "Time ring"), ring, !bar.Bars));
        var vertical = Switch(bar.Vertical, x => { bar.Vertical = x; saved(); }); vertical.HorizontalAlignment = HorizontalAlignment.Left;
        all.Children.Add(Line(T("Vertical", "Vertical"), vertical, !bar.Bars && bar.Tracks != 3));
        bool icons = !bar.Bars && bar.Tracks != 3;
        all.Children.Add(Line(bar.Vertical ? T("Filas", "Rows") : T("Columnas", "Columns"), Slide(0, 12, bar.Columns, v => v < 1 ? T("Todas", "All") : $"{v:0}", v => bar.Columns = (int)v), icons));
        all.Children.Add(Line(T("Tiempo", "Time"), Segmented(bar.Rings ? new[] { T("Debajo", "Below"), T("Dentro", "Inside"), T("Solo aro", "Ring only") } : new[] { T("Debajo", "Below"), T("Dentro", "Inside") }, bar.Rings && bar.NoTime ? 2 : bar.Inside ? 1 : 0, i => { bar.Inside = i == 1; bar.NoTime = i == 2; saved(); }), !bar.Bars));
        all.Children.Add(EndingArea(bar, saved, !bar.Bars && bar.Tracks != 0));
        var keep = Switch(bar.Keep, x => { bar.Keep = x; saved(); }, T("Un buff que falta deja su ícono apagado, y los demás no se mueven", "A missing buff leaves its icon dimmed, and the others do not move")); keep.HorizontalAlignment = HorizontalAlignment.Left;
        all.Children.Add(Line(T("Lugar fijo", "Fixed place"), keep, bar.Tracks is 1 or 2 || bar.Tracks == 3 && bar.Only != ""));
        all.Children.Add(Line(T("Tamaño", "Size"), Slide(20, 80, bar.Size, v => $"{v:0} px", v => bar.Size = v)));
        all.Children.Add(Line(T("Espacio", "Spacing"), Slide(0, 24, bar.Spacing, v => $"{v:0} px", v => bar.Spacing = v)));
        all.Children.Add(Line(T("Fondo", "Background"), BackColor(bar, saved)));
        all.Children.Add(Line(T("Fondo, opac.", "Its opacity"), Slide(0, 100, bar.Behind, v => $"{v:0}%", v => bar.Solid = (int)v)));
        all.Children.Add(Line(T("Opacidad", "Opacity"), Slide(20, 100, bar.Opacity * 100, v => $"{v:0}%", v => bar.Opacity = v / 100)));
        var hide = Switch(bar.HideOnCooldown, x => { bar.HideOnCooldown = x; saved(); }, T("Las skills desaparecen mientras vuelven y aparecen cuando están listas", "Skills disappear while they come back and show when ready")); hide.HorizontalAlignment = HorizontalAlignment.Left;
        all.Children.Add(Line(T("Ocultar en CD", "Hide on CD"), hide, bar.Tracks is 0 or 2));
        return all;
    }

    /// <summary>The styles for a buff that runs out, each one moving, to pick by looking.</summary>
    UIElement EndingArea(Tracking.Bar bar, Action saved, bool enabled)
    {
        var all = new StackPanel { Margin = new Thickness(0, 6, 0, 8), Opacity = enabled ? 1 : .4, IsEnabled = enabled };
        all.Children.Add(new TextBlock { Text = T("Cuando se acaba", "When it runs out"), FontSize = 12.5, Foreground = Hex(Styles.Ink), Margin = new Thickness(0, 0, 0, 6) });
        var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; var live = new List<TrackPanel>(); var one = bar.Items.FirstOrDefault(i => !i.IsSkill);
        for (int i = 0; i < TrackPanel.EndingNames.Length; i++)
        {
            int k = i; bool on = bar.Ending == k;
            var p = new TrackPanel { Style = new() { Size = 40, Inside = bar.Inside, Round = bar.Round, Rings = bar.Rings, NoTime = bar.NoTime, Ending = k, Solid = 0 }, HorizontalAlignment = HorizontalAlignment.Center }; p.Set(new() { TrackPanel.Loop(one) }, true); live.Add(p);
            var s = new StackPanel(); s.Children.Add(p); s.Children.Add(new TextBlock { Text = bar.Rings && k == TrackPanel.Ring ? T("Colores", "Colors") : TrackPanel.EndingNames[k], FontSize = 11.5, Foreground = Hex(on ? Styles.Ink : Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            var tile = new Border { Child = s, Padding = new Thickness(4, 7, 4, 6), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, Background = Hex(on ? Styles.AccentDark : "#1C1D21"), BorderBrush = Hex(on ? Styles.Accent : Styles.Line), BorderThickness = new Thickness(1), ToolTip = TrackPanel.EndingHelp[k] };
            tile.MouseLeftButtonUp += (_, _) => { bar.Ending = k; saved(); }; tiles.Children.Add(tile);
        }
        all.Children.Add(tiles);
        all.Children.Add(new TextBlock { Text = TrackPanel.EndingHelp[bar.Ending] + (bar.Ending == TrackPanel.Blinks ? T(" Solo en los buffs con segundos en «Rojo cuando queden».", " Only for buffs with seconds in \"Red with this left\".") : T(" El final son los últimos 3 s, o los que elijas en cada buff.", " The end is the last 3 s, or what you choose in each buff.")), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap });
        var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
        t.Tick += (_, _) => { if (!tiles.IsVisible || panel.WindowState == WindowState.Minimized) return; var c = new List<TrackPanel.Cell> { TrackPanel.Loop(one) }; foreach (var p in live) p.Set(c); };
        tiles.Loaded += (_, _) => { if (enabled) t.Start(); }; tiles.Unloaded += (_, _) => t.Stop();
        return all;
    }

    UIElement GeneralArea()
    {
        var all = new StackPanel();
        var alerts = Switch(showTrackAlerts, x => { showTrackAlerts = x; SaveEditor(); });
        var w = new StackPanel();
        w.Children.Add(new TextBlock { Text = T("Texto en el centro", "Words in the middle"), FontSize = 12.5, Foreground = Hex(Styles.Ink) });
        w.Children.Add(new TextBlock { Text = T("Los avisos que elegiste, unos segundos en el centro. Apagado, el rojo de las barras sigue.", "The alerts you picked, a few seconds in the middle. Turned off, the red on the bars stays."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 12, 0) });
        all.Children.Add(Spread(w, alerts));
        all.Children.Add(new TextBlock { Text = T("Los enfriamientos salen de lo que manda el juego más tu Reducción de CD y tu CD Boost. Si abres la app con el juego ya abierto, cambia de mapa una vez. Nombres e íconos: resonance-logs-cn.", "Cooldowns come from what the game sends plus your Skill CD Reduction and CD Boost. If you open the app with the game already running, change maps once. Names and icons: resonance-logs-cn."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
        return all;
    }
}
