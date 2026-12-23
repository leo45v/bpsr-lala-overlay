using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The training dummy page: set up a test, hit a dummy, and compare tests.</summary>
public partial class App
{
    const int DummyPage = 8;
    Action<bool> dummyShown;
    DispatcherTimer dummyClock;
    // What the next test will be (kept while the app is open).
    string dummyName = ""; int dummyGoal, dummyLimit = 2, dummyTarget = 1; bool dummyOnHit = true;
    static readonly double[] DummyLimits = { 0, 30, 60, 120, 180, 300 };
    static readonly long[] DummyTargets = { 10_000_000, 50_000_000, 100_000_000, 500_000_000, 1_000_000_000 };
    bool dummyOther; long dummyWho; string dummyWhoName = ""; int dummyWhoClass; // whose hits count: yours, or those of the player chosen
    /// <summary>Several at once: those chosen (0: you), up to <see cref="CompareView.Most"/>.</summary>
    bool dummySeveral; readonly List<(long Id, string Name, int Class)> dummyMany = new() { (0, "", 0) };
    readonly List<Dummy.Test> dummyPicked = new(); bool dummyCompare;

    UIElement BuildDummy()
    {
        var host = new ContentControl();
        void Fill() => host.Content = DummyContent(Fill);
        dummyShown = on =>
        {
            dummyClock?.Stop();
            if (!on) { host.Content = null; return; }
            Fill();
        };
        return host;
    }

    /// <summary>Opens the full detail of a finished test: from the fight still in memory, or from the saved ones.</summary>
    bool OpenTest(Dummy.Test x)
    {
        var f = world.ReadMeter(m => m.Past.Prepend(m.Now).Where(f => f != null).Select(f => TestFight.Cut(f, world.Me, x)).FirstOrDefault(c => c != null)) ?? TestFight.Find(x);
        if (f == null) return false;
        testFight = f; testName = x.Name; testOf = x.Who; testMine = x.Mine; testFrozen = false; detailOf = TestDetail; ShowDetail(); if (detailWin != null) { detailWin.Title = x.Name; detailWin.Activate(); }
        return true;
    }

    /// <summary>From somebody's detail: the dummy page, ready to test them.</summary>
    void TestOther(DetailData d)
    {
        dummyOther = true; dummySeveral = false; dummyWho = d.Uuid; dummyWhoName = d.Name; dummyWhoClass = d.Class;
        panel.Show(); if (panel.WindowState == WindowState.Minimized) panel.WindowState = WindowState.Normal; openPage?.Invoke(DummyPage); panel.Activate();
    }
    /// <summary>The name of a test, with whose it is when it is not yours.</summary>
    static string TestName(Dummy.Test x) => x.Mine ? x.Name : $"{x.Name} ({x.WhoName})";

    /// <summary>The players around to choose from: those fighting now first.</summary>
    List<(long Id, string Name, int Class, bool Hitting)> Around() => world.ReadMeter(m =>
    {
        world.KnowNear(); var now = m.Now is { Ended: false } f ? f : null;
        return m.Persons.Values.Where(k => k.Name != "" && k.Uuid != world.Me && world.IsNear(k.Uuid))
            .Select(k => (k.Uuid, k.Name, k.Class, now != null && now.People.TryGetValue(k.Uuid, out var p) && p.Hits > 0 && m.Clock - p.Last < 10))
            .OrderByDescending(k => k.Item4).ThenBy(k => k.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }) ?? new();

    UIElement DummyContent(Action again)
    {
        var page = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(new TextBlock { Text = T("Muñeco de entrenamiento", "Training dummy"), FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        page.Children.Add(new TextBlock { Text = T("Pruebas en un muñeco de entrenamiento, contra el reloj o hasta un objetivo de daño: solo cuenta el daño de una persona, tú o quien elijas. Compara dos pruebas para ver qué cambió.", "Tests on a training dummy, against the clock or up to a damage goal: only one player's damage counts, you or whoever you choose. Compare two tests to see what changed."), FontSize = 12.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) });
        if (!MeterLook.On)
        {
            var on = MakeButton(T("Encender el medidor", "Turn the meter on"), (_, _) => { SetMeter(true); again(); }, true); on.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(new TextBlock { Text = T("Las pruebas usan el medidor de daño: enciéndelo para empezar.", "Tests use the damage meter: turn it on to start."), FontSize = 12.5, Foreground = Hex(Styles.Ink), Margin = new Thickness(0, 0, 0, 8) });
            page.Children.Add(on);
            return page;
        }
        var (running, armed, tests) = world.ReadMeter(m => (m.Dummy.Running, m.Dummy.Armed, m.Dummy.Done.ToList()));
        tests ??= new();
        if (dummyCompare && dummyPicked.Count == 0 && tests.Count >= 2) { dummyPicked.Add(tests[1]); dummyPicked.Add(tests[0]); }
        dummyPicked.RemoveAll(x => !tests.Contains(x));
        if (dummyName == "") dummyName = T($"Prueba {tests.Count + 1}", $"Test {tests.Count + 1}");

        // Setting up the test.
        var setup = new StackPanel();
        var row = new WrapPanel();
        StackPanel Field(string name, UIElement c) { var s = new StackPanel { Margin = new Thickness(0, 0, 14, 8) }; s.Children.Add(new TextBlock { Text = name, FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 5) }); s.Children.Add(c); return s; }
        var name = new TextBox { Text = dummyName, Width = 180, FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5), Background = Hex("#1C1D21"), Foreground = Hex(Styles.Ink), CaretBrush = Hex(Styles.Ink), BorderBrush = Hex(Styles.Line) };
        System.Windows.Automation.AutomationProperties.SetName(name, T("Nombre", "Name"));
        name.TextChanged += (_, _) => dummyName = name.Text;
        row.Children.Add(Field(T("Nombre", "Name"), name));
        row.Children.Add(Field(T("Objetivo", "Goal"), Segmented(new[] { T("Tiempo", "Time"), T("Daño", "Damage") }, dummyGoal, i => { dummyGoal = i; again(); })));
        if (dummyGoal == 0) row.Children.Add(Field(T("Límite de tiempo", "Time limit"), Segmented(DummyLimits.Select(x => x == 0 ? T("Ninguno", "None") : MeterLook.Clock(x)).ToArray(), dummyLimit, i => { dummyLimit = i; again(); })));
        else row.Children.Add(Field(T("Daño a llegar", "Damage to reach"), Segmented(DummyTargets.Select(x => MeterLook.Short(x)).ToArray(), dummyTarget, i => { dummyTarget = i; again(); })));
        bool busy = running || armed;
        row.Children.Add(Field(T("¿De quién?", "Whose?"), Segmented(new[] { T("Yo", "Me"), T("Otro", "Someone else"), T("Varios", "Several") }, dummySeveral ? 2 : dummyOther ? 1 : 0, i => { dummyOther = i >= 1; dummySeveral = i == 2; if (dummySeveral && dummyWho != 0 && dummyMany.Count == 1) dummyMany.Add((dummyWho, dummyWhoName, dummyWhoClass)); again(); })));
        setup.Children.Add(row);
        // Who is around, to choose one.
        const int MostAround = 24; var chips = new WrapPanel(); string around = null;
        void Chips()
        {
            if (!dummyOther || busy) return;
            var all = Around(); string key = dummyWho + "|" + (dummySeveral ? string.Join(',', dummyMany.Select(p => p.Id)) : "") + "|" + string.Join(',', all.Select(p => p.Id + (p.Hitting ? "*" : "") + p.Class)); if (key == around) return; around = key; chips.Children.Clear();
            if (dummySeveral)
            {
                // You first, then those chosen (they stay even if they go away for a moment), then the rest.
                all = dummyMany.Where(p => p.Id != 0 && all.All(q => q.Id != p.Id)).Select(p => (p.Id, p.Name, p.Class, false)).Concat(all).OrderBy(p => dummyMany.Any(q => q.Id == p.Id) ? 0 : 1).ToList();
                all.Insert(0, (0, T("Yo", "Me"), world.MyClass, false));
            }
            else if (dummyWho != 0 && all.All(p => p.Id != dummyWho)) all.Insert(0, (dummyWho, dummyWhoName, dummyWhoClass, false)); // the one chosen stays, even if they go away for a moment
            else if (all.FindIndex(p => p.Id == dummyWho) is var at && at >= MostAround) { var p = all[at]; all.RemoveAt(at); all.Insert(0, p); }
            foreach (var p in all.Take(MostAround))
            {
                bool on = dummySeveral ? dummyMany.Any(q => q.Id == p.Id) : p.Id == dummyWho; var s = new StackPanel { Orientation = Orientation.Horizontal };
                var pic = ClassPic(p.Class, 16); pic.Margin = new Thickness(0, 0, 6, 0); s.Children.Add(pic);
                s.Children.Add(new TextBlock { Text = p.Name, FontSize = 12.5, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Hex(Styles.Ink), VerticalAlignment = VerticalAlignment.Center });
                if (p.Hitting) s.Children.Add(new TextBlock { Text = T("pegando", "hitting"), FontSize = 10.5, Foreground = Hex("#43D17A"), Margin = new Thickness(7, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                var b = new Border { Child = s, Padding = new Thickness(9, 5, 10, 6), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1), BorderBrush = Hex(on ? Styles.Accent : Styles.Line), Background = Hex(on ? Styles.AccentDark : "#1C1D21"), Cursor = Cursors.Hand, Tag = "who" };
                System.Windows.Automation.AutomationProperties.SetName(b, p.Name);
                b.MouseLeftButtonUp += (_, _) => { if (dummySeveral) { if (dummyMany.RemoveAll(q => q.Id == p.Id) == 0 && dummyMany.Count < CompareView.Most) dummyMany.Add((p.Id, p.Id == 0 ? "" : p.Name, p.Class)); again(); return; }
                    dummyWho = p.Id; dummyWhoName = p.Name; dummyWhoClass = p.Class; again(); };
                chips.Children.Add(b);
            }
            string note = all.Count == (dummySeveral ? 1 : 0) ? dummySeveral ? T("No hay nadie más cerca. Acércate a quienes quieres medir.", "Nobody else is near. Get close to those you want to test.") : T("No hay nadie cerca. Acércate a la persona que quieres medir.", "Nobody is near. Get close to the player you want to test.")
                : all.Count > MostAround ? T($"y {all.Count - MostAround} más. Si no está aquí, abre su detalle en el medidor y toca «Medir en muñeco».", $"and {all.Count - MostAround} more. If they are not here, open their detail in the meter and click «Test on a dummy».") : "";
            if (note != "") chips.Children.Add(new TextBlock { Text = note, FontSize = 12, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 5, 0, 8), VerticalAlignment = VerticalAlignment.Center });
        }
        if (dummyOther && !busy)
        {
            Chips(); setup.Children.Add(chips);
            if (dummySeveral) setup.Children.Add(new TextBlock { Text = T($"Marca hasta {CompareView.Most} personas. El tiempo de cada una empieza con su primer golpe, y al terminar todas se abre la comparación.", $"Mark up to {CompareView.Most} players. Each one's time starts with their first hit, and when all have ended the comparison opens."), FontSize = 11.5, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
            setup.Children.Add(new TextBlock { Text = T("Quédate cerca hasta que termine: si te alejas, el juego deja de mandar sus golpes.", "Stay close until it ends: if you go away, the game stops sending their hits."), FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 8) });
        }
        bool ready = busy || !dummyOther || (dummySeveral ? dummyMany.Count > 1 : dummyWho != 0);
        var go = MakeButton(running || armed ? T("Detener", "Stop") : T("Empezar prueba", "Start test"), (_, _) =>
        {
            if (running || armed) world.ReadMeter(m => { m.Dummy.Stop(m.Clock); return 0; });
            else if (!ready) return;
            else
            {
                string n = dummyName.Trim() == "" ? T($"Prueba {tests.Count + 1}", $"Test {tests.Count + 1}") : dummyName.Trim();
                if (dummySeveral) world.ReadMeter(m => { m.Dummy.ArmAll(n, dummyGoal, dummyGoal == 0 ? DummyLimits[dummyLimit] : 0, dummyGoal == 1 ? DummyTargets[dummyTarget] : 0, !dummyOnHit, m.Clock, dummyMany); return 0; });
                else world.ReadMeter(m => { m.Dummy.Arm(n, dummyGoal, dummyGoal == 0 ? DummyLimits[dummyLimit] : 0, dummyGoal == 1 ? DummyTargets[dummyTarget] : 0, !dummyOnHit, m.Clock, dummyOther ? dummyWho : 0, dummyWhoName, dummyWhoClass); return 0; });
                dummyName = "";
            }
            again();
        }, !busy); if (!ready) { go.Opacity = .45; go.ToolTip = dummySeveral ? T("Marca al menos a dos", "Mark at least two") : T("Elige primero a quién medir", "Choose first who to test"); }
        go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 4, 0, 0);
        var onHit = Switch(dummyOnHit, x => dummyOnHit = x);
        var hitRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 10) };
        hitRow.Children.Add(onHit); hitRow.Children.Add(new TextBlock { Text = dummySeveral ? T("Empezar el tiempo de cada uno con su primer golpe a un muñeco", "Start each one's time with their first hit on a dummy") : dummyOther ? T("Empezar la prueba con su primer golpe a un muñeco", "Start the test with their first hit on a dummy") : T("Empezar la prueba con tu primer golpe a un muñeco", "Start the test with your first hit on a dummy"), FontSize = 12.5, Foreground = Hex(Styles.Ink), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        setup.Children.Add(hitRow);
        setup.Children.Add(go);
        // What is going on right now.
        var live = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
        setup.Children.Add(live);
        page.Children.Add(Card(setup, new Thickness(18, 14, 18, 16)));
        int seen = -1;
        void Live()
        {
            Chips();
            var (who, away) = world.ReadMeter(m => ((m.Dummy.Now ?? m.Dummy.Waiting)?.WhoName ?? "", m.Dummy.Of != 0 && !world.IsNear(m.Dummy.Of)));
            var (now, isArmed, version) = world.ReadMeter(m => (m.Dummy.Now is { } x ? (x.Name, x.Seconds, x.Damage, x.Dps, x.Goal, x.Limit, x.Target) : default((string Name, double Seconds, long Damage, double Dps, int Goal, double Limit, long Target)?), m.Dummy.Armed, m.Dummy.Version));
            // Several at once: a line for each.
            var group = world.ReadMeter(m => m.Dummy.Party.Count > 1 && (m.Dummy.Armed || m.Dummy.Running) ? m.Dummy.Party.Select(x => (Name: x.Mine ? T("Tú", "You") : x.WhoName, Step: m.Dummy.IsWaiting(x) ? 0 : m.Dummy.IsRunning(x) ? 1 : 2, x.Seconds, x.Damage, x.Dps, x.Died, Away: x.Who != 0 && !world.IsNear(x.Who))).ToList() : null);
            if (group != null) { live.Text = string.Join("\n", group.Select(x => x.Step == 0 ? $"○ {x.Name}: " + (x.Away ? T("no se le ve, acércate", "out of sight, get closer") : T("esperando su primer golpe", "waiting for their first hit")) : $"{(x.Step == 1 ? "●" : x.Died ? "☠" : "✓")} {x.Name}: {MeterLook.Clock(x.Seconds)} · {MeterLook.Short(x.Damage)} {T("daño", "damage")} · {MeterLook.Short(x.Dps)} DPS")); live.Foreground = Hex(now == null ? Styles.Accent : "#FF7A6B"); }
            else if (now is { } t)
            {
                string left = t.Goal == 0 && t.Limit > 0 ? T($" · quedan {MeterLook.Clock(Math.Max(0, t.Limit - t.Seconds))}", $" · {MeterLook.Clock(Math.Max(0, t.Limit - t.Seconds))} left") : t.Goal == 1 ? $" · {Math.Min(100, 100.0 * t.Damage / Math.Max(1, t.Target)):0}%" : "";
                live.Text = $"● {(who != "" ? who : t.Name)}: {MeterLook.Clock(t.Seconds)}{left} · {MeterLook.Short(t.Damage)} {T("daño", "damage")} · {MeterLook.Short(t.Dps)} DPS"; live.Foreground = Hex("#FF7A6B");
                if (away) live.Text += T("\nYa no se le ve: acércate, sus golpes no están llegando.", "\nThey are out of sight: get closer, their hits are not arriving.");
            }
            else if (isArmed) { live.Text = who == "" ? T("Lista: golpea un muñeco de entrenamiento para empezar.", "Ready: hit a training dummy to start.") : away ? T($"No se ve a {who}: acércate para empezar.", $"{who} is out of sight: get closer to start.") : T($"Lista: esperando a que {who} golpee un muñeco.", $"Ready: waiting for {who} to hit a dummy."); live.Foreground = Hex(Styles.Accent); }
            else live.Text = "";
            live.Visibility = live.Text == "" ? Visibility.Collapsed : Visibility.Visible;
            if (seen != -1 && seen != version && now == null && !isArmed) { dummyClock?.Stop(); again(); return; } // a test just ended: show it in the list
            seen = version;
        }
        Live();
        dummyClock?.Stop();
        dummyClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        dummyClock.Tick += (_, _) => { if (panel == null || !panel.IsVisible || panel.WindowState == WindowState.Minimized) return; Live(); };
        dummyClock.Start();

        TestList(page, tests, again);
        return page;
    }

    /// <summary>The finished tests, each with its detail, and two of them side by side: in the dummy page and in the history.</summary>
    void TestList(StackPanel page, List<Dummy.Test> tests, Action again)
    {
        page.Children.Add(Spread(Caption(T("Pruebas", "Tests"), 18), new TextBlock { Text = T($"Marca de dos a {CompareView.Most} pruebas para compararlas.", $"Mark two to {CompareView.Most} tests to compare them."), FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 18, 2, 6) }));
        if (tests.Count == 0)
        {
            var empty = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 0, 26) };
            empty.Children.Add(new TextBlock { Text = T("Aún no hay ninguna prueba guardada.", "No tests saved yet."), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), HorizontalAlignment = HorizontalAlignment.Center });
            empty.Children.Add(new TextBlock { Text = T("Empieza una prueba y golpea un muñeco de entrenamiento. Las pruebas terminadas se guardan aquí para compararlas.", "Start a test and hit a training dummy. Finished tests are saved here to compare them."), FontSize = 12, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) });
            page.Children.Add(new Border { Child = empty, BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) });
            return;
        }
        var list = new StackPanel();
        var head = TestRow(null, T("Prueba", "Test"), T("Objetivo", "Goal"), T("Tiempo", "Time"), T("Daño", "Damage"), "DPS", T("Crítico", "Crit"), true);
        list.Children.Add(head);
        foreach (var x in tests)
        {
            string goal = x.Goal == 1 ? MeterLook.Short(x.Target) + (x.Reached ? "" : " ✕") : x.Limit > 0 ? MeterLook.Clock(x.Limit) : T("libre", "free");
            list.Children.Add(TestRow(x, x.Name + "\n" + x.When.ToString("dd/MM  HH:mm"), goal, MeterLook.Clock(x.Seconds), MeterLook.Short(x.Damage), MeterLook.Short(x.Dps), x.Hits > 0 ? $"{100.0 * x.Crits / x.Hits:0}%" : "–", false));
        }
        page.Children.Add(Card(list, new Thickness(8, 6, 8, 6)));

        Grid TestRow(Dummy.Test x, string a, string b, string c, string d, string e, string f, bool header)
        {
            var g = new Grid { Margin = new Thickness(0, 1, 0, 1), Background = Brushes.Transparent };
            foreach (var w in new[] { 52.0, 0, 110, 80, 100, 100, 70, 100, 34 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            var ink = Hex(header ? Styles.Soft : Styles.Ink);
            if (x != null)
            {
                var mark = new CheckBox { IsChecked = dummyPicked.Contains(x), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
                System.Windows.Automation.AutomationProperties.SetName(mark, T("Comparar ", "Compare ") + x.Name);
                mark.Click += (_, _) => { if (mark.IsChecked == true) { dummyPicked.Add(x); while (dummyPicked.Count > CompareView.Most) dummyPicked.RemoveAt(0); } else dummyPicked.Remove(x); again(); };
                g.Children.Add(mark);
            }
            var cells = new[] { a, b, c, d, e, f };
            for (int i = 0; i < cells.Length; i++)
            {
                var t = new TextBlock { Text = cells[i], FontSize = header ? 10.5 : 12.5, Foreground = i == 4 && !header ? Hex(Styles.Accent) : ink, FontWeight = header || i == 4 ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right, Margin = new Thickness(i == 0 ? 6 : 0, 5, 0, 5) };
                if (i == 0 && !header) { var lines = cells[0].Split('\n'); t.Inlines.Clear(); t.Inlines.Add(new System.Windows.Documents.Run(lines[0]) { FontWeight = FontWeights.SemiBold }); t.Inlines.Add(new System.Windows.Documents.LineBreak()); 
                    if (!x.Mine)
                    {
                        var pic = ClassPic(x.WhoClass, 13); pic.Margin = new Thickness(0, 0, 4, 0); t.Inlines.Add(new System.Windows.Documents.InlineUIContainer(pic) { BaselineAlignment = BaselineAlignment.Center });
                        t.Inlines.Add(new System.Windows.Documents.Run(x.WhoName + "  ") { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(MeterPanel.ColorOf(x.WhoClass)) });
                    }
                    t.Inlines.Add(new System.Windows.Documents.Run(lines[1]) { FontSize = 11, Foreground = Hex(Styles.Soft) });
                    if (x.Died) t.Inlines.Add(new System.Windows.Documents.Run(T($"  ☠ murió en {MeterLook.Clock(x.Seconds)}", $"  ☠ died at {MeterLook.Clock(x.Seconds)}")) { FontSize = 11, Foreground = Hex("#FF7A6B") });
                }
                Grid.SetColumn(t, i + 1); g.Children.Add(t);
            }
            if (x != null)
            {
                var del = new TextBlock { Text = "\uE74D", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, Foreground = Hex("#6E737C"), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Quitar esta prueba", "Remove this test") };
                del.MouseLeftButtonUp += (_, _) =>
                {
                    if (MessageBox.Show(T($"¿Quitar la prueba «{x.Name}»?", $"Remove the test «{x.Name}»?"), "Lala Overlay", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    if (!world.ReadMeter(m => { m.Dummy.Forget(x); return true; })) new Dummy().Forget(x); dummyPicked.Remove(x); again();
                };
                Grid.SetColumn(del, 8); g.Children.Add(del);
                var see = new TextBlock { Text = T("Ver detalle", "See detail"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Accent), Background = Brushes.Transparent, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 6, 8, 6), ToolTip = T("Gráfica, golpe por golpe, rotación...", "Graph, hit by hit, rotation...") };
                see.MouseLeftButtonUp += (_, _) => { if (!OpenTest(x)) { see.Text = T("No guardado", "Not saved"); see.Foreground = Hex(Styles.Soft); see.ToolTip = T("La pelea de esta prueba ya no está en el historial. Marca dos pruebas para verlas por habilidad.", "The fight of this test is not in the history any more. Mark two tests to see them skill by skill."); } };
                Grid.SetColumn(see, 7); g.Children.Add(see);
                g.MouseEnter += (_, _) => g.Background = Hex("#1F2125"); g.MouseLeave += (_, _) => g.Background = Brushes.Transparent;
            }
            else { var line = new Border { Height = 1, Background = Hex(Styles.Line), VerticalAlignment = VerticalAlignment.Bottom }; Grid.SetColumnSpan(line, 9); g.Children.Add(line); }
            return g;
        }

        if (dummyPicked.Count > 1)
        {
            Button deep = null; deep = MakeButton(T($"Comparar a fondo ({dummyPicked.Count})", $"Compare in depth ({dummyPicked.Count})"), (_, _) => { if (!CompareTests(dummyPicked.ToList())) { deep.Content = T("Sus peleas ya no están guardadas", "Their fights are no longer saved"); deep.IsEnabled = false; } }, true);
            deep.HorizontalAlignment = HorizontalAlignment.Left; deep.Margin = new Thickness(0, 12, 0, 0); page.Children.Add(deep);
        }
        // Two tests side by side.
        if (dummyPicked.Count == 2)
        {
            var (A, B) = (dummyPicked[0], dummyPicked[1]);
            var cmp = new StackPanel();
            cmp.Children.Add(new TextBlock { Text = $"{TestName(A)}  →  {TestName(B)}", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), Margin = new Thickness(0, 0, 0, 8) });
            var tiles = new UniformGrid { Columns = 6, Margin = new Thickness(0, 0, 0, 10) };
            void Tile(string n, double a, double b, Func<double, string> show, bool lowerBetter = false)
            {
                var s = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
                s.Children.Add(new TextBlock { Text = n, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Soft) });
                s.Children.Add(new TextBlock { Text = show(b), FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink), Margin = new Thickness(0, 2, 0, 0) });
                double ch = a == 0 ? 0 : (b - a) / a * 100; bool good = lowerBetter ? ch < 0 : ch > 0;
                s.Children.Add(new TextBlock { Text = $"{show(a)}  ·  {(ch >= 0 ? "+" : "")}{ch:0.0}%", FontSize = 11, Foreground = Hex(Math.Abs(ch) < .05 ? Styles.Soft : good ? "#43D17A" : "#FF7A6B") });
                tiles.Children.Add(new Border { Child = s, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 6, 0), CornerRadius = new CornerRadius(8), Background = Hex("#1C1D21") });
            }
            Tile("DPS", A.Dps, B.Dps, v => MeterLook.Short(v));
            Tile(T("DAÑO", "DAMAGE"), A.Damage, B.Damage, v => MeterLook.Short(v));
            Tile(T("TIEMPO", "TIME"), A.Seconds, B.Seconds, v => MeterLook.Clock(v), A.Goal == 1 && B.Goal == 1);
            Tile(T("CRÍTICO", "CRIT"), A.Hits > 0 ? 100.0 * A.Crits / A.Hits : 0, B.Hits > 0 ? 100.0 * B.Crits / B.Hits : 0, v => $"{v:0.0}%");
            Tile(T("SUERTE", "LUCKY"), A.Hits > 0 ? 100.0 * A.Lucky / A.Hits : 0, B.Hits > 0 ? 100.0 * B.Lucky / B.Hits : 0, v => $"{v:0.0}%");
            Tile(T("MÁXIMO", "MAX HIT"), A.Max, B.Max, v => MeterLook.Short(v));
            cmp.Children.Add(tiles);
            // Skill by skill: DPS of each in both tests.
            var skills = A.Skills.Keys.Union(B.Skills.Keys).Select(id => (id, a: A.Skills.GetValueOrDefault(id), b: B.Skills.GetValueOrDefault(id)))
                .OrderByDescending(s => Math.Max(s.a?.Damage ?? 0, s.b?.Damage ?? 0)).Take(20).ToList();
            var sg = new Grid();
            foreach (var w in new[] { 0.0, 90, 90, 80, 70, 70 }) sg.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            string Of(Dummy.Test x) => A.WhoName == B.WhoName ? x.Name : x.Mine ? T("YO", "ME") : x.WhoName; int r = 0;
            void Cell(string s, int col, Brush b, bool bold = false, double size = 12) { var t = new TextBlock { Text = s, FontSize = size, Foreground = b, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment = col == 0 ? TextAlignment.Left : TextAlignment.Right, Margin = new Thickness(0, 3, 0, 3), TextTrimming = TextTrimming.CharacterEllipsis }; Grid.SetRow(t, r); Grid.SetColumn(t, col); sg.Children.Add(t); }
            sg.RowDefinitions.Add(new RowDefinition());
            foreach (var (h, c) in new[] { (T("HABILIDAD", "SKILL"), 0), ("DPS " + Of(A), 1), ("DPS " + Of(B), 2), (T("CAMBIO", "CHANGE"), 3), (T("APORTE", "SHARE"), 4), (T("CRÍTICO", "CRIT"), 5) }) Cell(h, c, Hex(Styles.Soft), true, 10.5);
            foreach (var (id, a, b) in skills)
            {
                r++; sg.RowDefinitions.Add(new RowDefinition());
                double da = (a?.Damage ?? 0) / Math.Max(1, A.Seconds), db = (b?.Damage ?? 0) / Math.Max(1, B.Seconds), ch = da == 0 ? double.NaN : (db - da) / da * 100;
                Cell((b ?? a).Name, 0, Hex(Styles.Ink));
                Cell(a == null ? "–" : MeterLook.Short(da), 1, Hex(Styles.Soft));
                Cell(b == null ? "–" : MeterLook.Short(db), 2, Hex(Styles.Ink), true);
                Cell(double.IsNaN(ch) ? T("nueva", "new") : $"{(ch >= 0 ? "+" : "")}{ch:0}%", 3, Hex(double.IsNaN(ch) || ch > 0.5 ? "#43D17A" : ch < -0.5 ? "#FF7A6B" : Styles.Soft));
                Cell(b == null ? "–" : $"{100.0 * b.Damage / Math.Max(1, B.Damage):0.0}%", 4, Hex(Styles.Soft));
                Cell(b == null || b.Hits == 0 ? "–" : $"{100.0 * b.Crits / b.Hits:0}%", 5, Hex(Styles.Soft));
            }
            cmp.Children.Add(sg);
            page.Children.Add(Caption(T("Comparación", "Comparison"), 18));
            page.Children.Add(Card(cmp, new Thickness(16, 14, 16, 14)));
        }
    }
}
