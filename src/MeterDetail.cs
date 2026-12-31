using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>What the details of one player show, copied out of the fight.</summary>
public sealed class DetailData
{
    public long Uuid; public string Name = ""; public int Class, Rank; public long Power, Season, Deaths, Damage, Heal, Taken; public bool Me; public double Dps, Share, Active, Seconds;
    public long Hits, Crits, Lucky, LuckyDamage, Misses, Max, Kills, TakenHits, TakenMax, TakenCrits, Blocks, Shield, Healed;
    public readonly List<(int Id, string Name, string Icon, long Damage, long Heal, long Hits, long Crits, long Lucky, long Max)> Skills = new();
    /// <summary>More about each skill: critical and lucky damage, strongest critical and normal hit, weakest, and its strongest hits.</summary>
    public readonly Dictionary<int, (long CritDamage, long LuckyDamage, long MaxCrit, long MaxNormal, long Min, (double At, long Value, bool Crit, bool Lucky)[] Top)> SkillMore = new();
    /// <summary>Extra blows luck gave with each skill; and your hits one by one (null for others: they are not kept).</summary>
    public readonly Dictionary<int, long> Strikes = new(), SkillBoth = new(); public long Both = -1; public Func<Meter.HitMark[]> Log;
    /// <summary>What made your skills come out (null: nothing known for this class or player).</summary>
    public Func<List<Charges.Summary>> Charged;
    /// <summary>The counters of the class (see <see cref="LalaOverlay.Cycles"/>).</summary>
    public Func<List<Cycles.Summary>> Cycles;
    /// <summary>What an Iaido lost (null: another class).</summary>
    public Func<Cuts.Summary> Cuts;
    /// <summary>What an Iaido has that needs something to work (null inside: the fight did not keep it).</summary>
    public Func<Conditions.Summary> Conditions; public Func<Sigils.Cast[]> Ults;
    /// <summary>The skills whose buff never came (null: every one came).</summary>
    public Func<Given.Summary> Given;
    /// <summary>Times each of those skills landed, on one enemy or on many (null: a saved fight that did not keep it).</summary>
    public Dictionary<int, long> Landed; public Func<Echoes.Summary> Echo; public Func<float[], float[]> Eaten;
    /// <summary>The name of the finished dummy test it shows, frozen as it ended ("": a fight).</summary>
    public string Test = "";
    /// <summary>The enemy whose damage it shows, and only that ("": all of it).</summary>
    public string Foe = ""; public bool FoeBoss;
    public readonly List<(string Name, long Amount)> Wounds = new();
    public readonly List<(string Icon, string Name, float T)> Casts = new();
    /// <summary>The role skills used, and when.</summary>
    public readonly List<(string Icon, string Name, float[] At)> Roles = new();
    public readonly List<(string Icon, string Name, int Tier, long Damage, double Left)> Imagines = new();
    public double[] Series = Array.Empty<double>();
    /// <summary>Each time they fell, with what happened before; and their buffs, a copy of that moment. Names: where the names come from.</summary>
    public Meter.Fall[] Falls = Array.Empty<Meter.Fall>(); public Meter.Fighter Buffs; public Meter Names;
    /// <summary>Gear as the game sends it (slot, name, level, quality); GearOnly: a player seen but not in this fight.</summary>
    public readonly List<(int Slot, string Name, int Gs, int Quality, string Basic, string Advanced)> Gear = new();
    public bool GearOnly;
    /// <summary>Their talents (null: the game did not send them), and when the fight was (null: no fight).</summary>
    public Talents.Seen Talents; public DateTime? When;
    /// <summary>Somebody else who is here now: a dummy test can be made of them.</summary>
    public bool CanTest;
    /// <summary>There is somebody else in that fight to compare them with.</summary>
    public bool CanCompare;
    public long Level, SeasonLevel;
    /// <summary>Your own build: exact values, and per slot the refine, perfection, reforged and special stats and the sigil; the emblem's factors.</summary>
    public bool ExactGear, WeaponMore, GearNow; // GearNow: the fight was saved without it, this is what they wear now
    public readonly Dictionary<int, (int Refine, int Perfection, int MaxPerfection, string Reforged, string Special, string Sigil)> Extra = new();
    public readonly List<string> Emblem = new();
    public readonly List<(string Name, string Value, string Color)> MyStats = new();

    public static DetailData Sample()
    {
        var d = new DetailData { Name = "Lala", Class = 1, Rank = 1, Power = 78410, Season = 4576, Me = true, Seconds = 222, Damage = 13_600_000, Dps = 61300, Share = .29, Active = .91, Hits = 1420, Crits = 610, Lucky = 380, Both = 163, LuckyDamage = 1_900_000, Max = 420_000, Kills = 3, Taken = 240_767, TakenHits = 51, TakenMax = 34_460, TakenCrits = 6, Blocks = 4, Shield = 18_200, Healed = 96_000, Deaths = 0 };
        var sk = new (string, long, long)[] { ("Divine Sickle", 4_200_000, 18), ("Moonstrike", 3_100_000, 160), ("Thundercut - Stage 1", 2_400_000, 619), ("Blade - Luck", 1_900_000, 0), ("Thunderstrike", 1_100_000, 186), ("Scythe Wheel", 900_000, 74) };
        int k = 0; foreach (var (n, dmg, hits) in sk) d.Skills.Add((k++, n, "", dmg, 0, hits, hits / 2, hits / 4, dmg / Math.Max(1, hits) * 2));
        d.Wounds.Add(("Polar Strike", 120_000)); d.Wounds.Add(("Dark Orb", 80_000)); d.Wounds.Add(("Black Hole", 40_767));
        d.Imagines.Add(("resonance_skill/skill_aoyi_skill_icon_100.png", "Stunt! Blaze Purge", 5, 820_000, 0)); d.Imagines.Add(("resonance_skill/skill_aoyi_skill_icon_018.png", "Arcane! Blazing Axe", 5, 640_000, 47));
        var r = new Random(4); d.Series = Enumerable.Range(0, 222).Select(i => 52000 + 18000 * Math.Sin(i / 9.0) + r.Next(-9000, 9000) + (i % 60 < 8 ? 40000 : 0)).ToArray();
        float tt = 0; for (int i = 0; i < 70; i++) { tt += i % 17 == 9 ? 6.5f : 1.6f + (float)r.NextDouble(); d.Casts.Add(("", sk[r.Next(sk.Length)].Item1, tt)); }
        foreach (var (slot, n, gs, q) in new[] { (200, "Eternal Radiance: Flit - Replica", 380, 5), (201, "Agility Symbiotic Astral Crown", 360, 4), (202, "Agility Symbiotic Astral Robe", 360, 4), (203, "Agility Symbiotic Spellbands", 360, 4), (204, "Lethal Symbiotic Astral Boots", 360, 4), (205, "Agility Starwave Covenant Earrings", 360, 4), (206, "Lethal Starwave Covenant Necklace", 360, 4), (207, "Agility Starwave Covenant Ring", 360, 4), (208, "Lightchase Tether", 360, 4), (209, "Lightchase Return - Replica", 340, 4), (210, "Agility Azurefeather Pact Charm", 340, 4) }) d.Gear.Add((slot, n, gs, q, "Oath Strength:168:300:0;Agility:559:650:0;Endurance:2515:2925:0", slot == 200 ? "Crit:17500:17500:0;Mastery:17500:17500:0" : "Haste:6250:13500:0;Luck:3125:6750:0"));
        return d;
    }
}

/// <summary>The details of one player, like the panel that opens on a row of game meters: numbers, skills, hits, a graph, defense and rotation.</summary>
public sealed partial class MeterDetail : Border
{
    public Action Closed; public Action<DetailData> TestClicked, CompareClicked;
    public int Tab, OpenSkill;
    /// <summary>How tall the list can get before it scrolls (a normal window lets it grow).</summary>
    public double ListHeight = 330;
    /// <summary>Test pictures: the list of hits with one skill only.</summary>
    public void OnlyHits(int skill) => hitLog.Only(skill);
    ScrollViewer scroller; long scrolledUuid = -1; int scrolledTab = -1;
    public DetailData Last => last;
    readonly StackPanel body = new(); readonly HitLog hitLog = new(); readonly DpsGraph graph = new() { Margin = new Thickness(0, 4, 0, 8) };
    DetailData last;

    internal static Brush Hex(string h, double a = 1) { var c = Styles.Parse(h); c.A = (byte)(255 * a); var b = new SolidColorBrush(c); b.Freeze(); return b; }
    internal static TextBlock Txt(string s, double size, string color, FontWeight? w = null, TextAlignment al = TextAlignment.Left) => new() { Text = s, FontSize = size, Foreground = Hex(color), FontWeight = w ?? FontWeights.Normal, TextAlignment = al, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    internal static string Pct(double v) => (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    public MeterDetail()
    {
        Width = 440; CornerRadius = new CornerRadius(10); Background = Hex("#121418", .94); BorderBrush = Hex("#FFFFFF", .09); BorderThickness = new Thickness(1); Padding = new Thickness(14, 12, 14, 12);
        Child = body;
    }

    public void Set(DetailData d)
    {
        // Refreshing keeps the place in the list when it is the same player and tab.
        double keep = scroller != null && d != null && d.Uuid == scrolledUuid && Tab == scrolledTab ? scroller.VerticalOffset : 0;
        last = d; body.Children.Clear();
        if (d == null) return;
        var c = MeterPanel.ColorOf(d.Class); var cb = new SolidColorBrush(c); cb.Freeze();
        // Who: emblem, name in the class color, rank, class, power, deaths; and the close button.
        var head = new Grid(); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var em = App.Emblem(d.Class, cb, 30); em.Margin = new Thickness(0, 0, 10, 0); head.Children.Add(em);
        var who = new StackPanel(); Grid.SetColumn(who, 1);
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(new TextBlock { Text = d.Name, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = cb });
        if (d.Me) line.Children.Add(new Border { Background = Hex(Styles.Accent, .25), CornerRadius = new CornerRadius(3), Padding = new Thickness(5, 0, 5, 1), Margin = new Thickness(8, 3, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Txt(T("YO", "ME"), 10, Styles.Accent, FontWeights.Bold) });
        if (d.Test != "") line.Children.Add(new Border { Background = Hex("#F2C230", .18), CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 0, 6, 1), Margin = new Thickness(6, 3, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Txt(T($"{d.Test} · {MeterLook.Clock(d.Seconds)} · terminada", $"{d.Test} · {MeterLook.Clock(d.Seconds)} · finished"), 10, "#F2C230", FontWeights.Bold) });
        if (d.Foe != "") { string fc = d.FoeBoss ? "#D9434E" : Styles.Accent; line.Children.Add(new Border { Background = Hex(fc, .28), CornerRadius = new CornerRadius(3), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(8, 3, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Txt(T("Daño a: ", "Damage to: ") + d.Foe, 11, Styles.Ink, FontWeights.SemiBold) }); }
        who.Children.Add(line);
        string cls = App.Classes.FirstOrDefault(x => x.Id == d.Class).Name ?? "?";
        var sub = new TextBlock { FontSize = 11.5, Foreground = Hex(Styles.Soft) };
        sub.Inlines.Add((d.Rank > 0 ? $"#{d.Rank} · " : "") + cls + (d.Level > 0 ? T($" · Nv. {d.Level}", $" · Lv. {d.Level}") + (d.SeasonLevel > 0 ? $" (+{d.SeasonLevel})" : "") : "") + (d.Power > 0 ? $" · {"Ability Score"} {d.Power:N0}" : "") + (d.Season > 0 ? $" · {T("Fuerza de temporada", "Season Strength")} {d.Season:N0}" : ""));
        if (d.Deaths > 0 && d.Falls.Length == 0) sub.Inlines.Add(new System.Windows.Documents.Run($" · {T("MUERTES", "DEATHS")} {d.Deaths}") { Foreground = Hex("#EE6B6B"), FontWeight = FontWeights.Bold });
        who.Children.Add(sub); head.Children.Add(who);
        var x = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(5), Cursor = Cursors.Hand, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        x.MouseEnter += (_, _) => x.Background = Hex("#2A2C31"); x.MouseLeave += (_, _) => x.Background = Brushes.Transparent; x.MouseLeftButtonDown += (_, e) => { e.Handled = true; Closed?.Invoke(); };
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top }; Grid.SetColumn(right, 2); head.Children.Add(right);
        void Button(string text, string tip, string tag, Action click)
        {
            var b = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = Hex(Styles.Line), Background = Brushes.Transparent, Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, Tag = tag, Child = Txt(text, 11.5, Styles.Ink), ToolTip = tip };
            b.MouseEnter += (_, _) => b.Background = Hex("#2A2C31"); b.MouseLeave += (_, _) => b.Background = Brushes.Transparent; b.MouseLeftButtonDown += (_, e) => e.Handled = true; b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
            right.Children.Add(b);
        }
        if (d.CanCompare && CompareClicked != null) Button(T("Comparar", "Compare"), T("Ponerlo al lado de otros de la misma pelea", "Put them next to others of the same fight"), "compare", () => CompareClicked(d));
        if (d.CanTest && TestClicked != null) Button(T("Medir en muñeco", "Test on a dummy"), T("Hacer una prueba en el muñeco con los golpes de esta persona", "Make a dummy test with this player's hits"), "test", () => TestClicked(d));
        right.Children.Add(x);
        body.Children.Add(head);

        // Four numbers (not for a player only seen around).
        if (!d.GearOnly) {
        var cards = new UniformGrid4(); cards.Margin = new Thickness(0, 12, 0, 10);
        foreach (var (n, v, col) in new[] { ("DPS", MeterLook.Short(d.Dps), Styles.Ink), (T("Daño", "Damage"), MeterLook.Short(d.Damage), Styles.Ink), (T("Aporte", "Share"), Pct(d.Share), Styles.Ink), (T("Activo", "Active"), (d.Foe != "" && d.Hits == 0 ? "–" : Pct(d.Active)), Styles.Ink) })
        {
            var s = new StackPanel(); s.Children.Add(Txt(n, 10.5, Styles.Soft)); s.Children.Add(Txt(v, 17, col, FontWeights.Bold));
            cards.Add(new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 6, 9, 7), Margin = new Thickness(0, 0, 6, 0) });
        }
        body.Children.Add(cards);
        } else body.Children.Add(new Border { Height = 10 });

        // Tabs.
        var tabs = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        string[] names = { T("Habilidades", "Skills"), T("Gráfica", "Graph"), T("Golpes", "Hits"), T("Defensa", "Defense"), T("Rotación", "Rotation"), T("Equipo", "Gear"), T("Muertes", "Deaths") + (d.Falls.Length > 0 ? $" · {d.Falls.Length}" : ""), "Buffs", T("Talentos", "Talents"), T("Emblema", "Emblem") };
        if (d.GearOnly && Tab is not (8 or 9)) Tab = 5; if (d.Foe != "" && !OfFoe(d, Tab)) Tab = 0;
        foreach (int i in new[] { 0, 1, 2, 3, 4, 5, 8, 9, 6, 7 }) // talents and emblem next to the gear
        {
            if (d.GearOnly && i is not (5 or 8 or 9) || d.Foe != "" && !OfFoe(d, i)) continue;
            int k = i; bool on = i == Tab;
            var t = new Border { Padding = new Thickness(0, 4, 0, 5), Margin = new Thickness(0, 0, 16, 0), BorderBrush = on ? Hex(Styles.Accent) : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = Txt(names[i], 12.5, on ? Styles.Ink : Styles.Soft, on ? FontWeights.SemiBold : FontWeights.Normal) };
            t.MouseLeftButtonUp += (_, e) => { Tab = k; Set(last); e.Handled = true; };
            tabs.Children.Add(t);
        }
        body.Children.Add(tabs);
        var content = new StackPanel();
        // In a window the header stays on top and the rest fills the window and scrolls.
        if (double.IsInfinity(ListHeight))
        {
            scroller = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            var frame = new Grid(); frame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); frame.RowDefinitions.Add(new RowDefinition());
            if (Child == body) Child = null;
            if (body.Parent is Grid old) old.Children.Remove(body);
            frame.Children.Add(body); Grid.SetRow(scroller, 1); frame.Children.Add(scroller); Child = frame;
        }
        else { scroller = new ScrollViewer { Content = content, MaxHeight = ListHeight, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; body.Children.Add(scroller); }
        scrolledUuid = d.Uuid; scrolledTab = Tab;
        if (keep > 0 && scroller != null) { var sv = scroller; sv.Loaded += (_, _) => sv.ScrollToVerticalOffset(keep); }
        switch (Tab)
        {
            case 0: Skills(content, d); break;
            case 5: GearTab(content, d); break;
            case 8: Talents.Tab(content, d.Talents, d.Class, d.Me, d.When); break;
            case 9: Emblems.Tab(content, d.Talents, d.Class, d.Me, d.When); break;
            case 6:
                if (d.Falls.Length == 0) content.Children.Add(Txt(T("No murió en esta pelea.", "Did not die in this fight."), 12, Styles.Soft));
                foreach (var f in d.Falls.Reverse())
                {
                    var s = new StackPanel(); var top = Txt($"☠ {MeterLook.Clock(f.At)}  ·  {App.Killer(d.Names, f)}", 13, "#EE6B6B", FontWeights.SemiBold); top.Margin = new Thickness(0, 0, 0, 5); s.Children.Add(top);
                    s.Children.Add(App.FallTable(d.Names, f, true)); content.Children.Add(Card(s));
                }
                break;
            case 7: if (d.Buffs != null) content.Children.Add(Card(App.FoodOfOne(d.Buffs))); if (d.Buffs != null) content.Children.Add(App.BuffTable(d.Buffs, false, 90, true)); break;
            case 1: content.Children.Add(Txt(T($"DPS en pelea {MeterLook.Short(d.Dps)} · DPS activo {MeterLook.Short(d.Damage / Math.Max(1, d.Active * d.Seconds))}", $"Fight DPS {MeterLook.Short(d.Dps)} · active DPS {MeterLook.Short(d.Damage / Math.Max(1, d.Active * d.Seconds))}"), 11.5, Styles.Soft)); (graph.Parent as Panel)?.Children.Remove(graph); graph.Show(d, c); content.Children.Add(graph); Imagines(content, d); break;
            case 2: Hits(content, d); if (d.Foe == "") EachHit(content, d); break;
            case 3: Defense(content, d); break;
            default: Rotation(content, d); break;
        }
    }

    /// <summary>With one enemy chosen: the pages that say something of it, and what the player wears. An old fight did not keep its hits nor its graph.</summary>
    static bool OfFoe(DetailData d, int tab) => tab is 0 or 5 or 8 or 9 || tab == 1 && d.Series.Length > 1 || tab == 2 && d.Hits > 0;

    internal static Grid Row(params (UIElement E, double W)[] cols)
    {
        var g = new Grid();
        foreach (var (e, w) in cols) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); Grid.SetColumn(e, g.Children.Count); g.Children.Add(e); }
        return g;
    }
    internal static UIElement Icon(string icon, string name, double size)
    {
        var g = new Grid { Width = size, Height = size, Margin = new Thickness(0, 0, 7, 0) };
        g.Children.Add(new Border { Background = Hex("#2A2C31"), CornerRadius = new CornerRadius(4) });
        if (IconStore.Get(icon) is { } pic) g.Children.Add(new Image { Source = pic, Stretch = Stretch.UniformToFill, Clip = new RectangleGeometry(new Rect(0, 0, size, size), 4, 4) });
        else g.Children.Add(Txt(Initials(name), size * .36, "#C9D7FF", FontWeights.Bold, TextAlignment.Center)); // letters only when there is no picture
        return g;
    }

    /// <summary>Whether the damage lost is open; it stays as you left it while the app runs.</summary>
    public static bool LostOpen;
    /// <summary>The button that opens and closes the damage lost, with how much it was; and the card under it when open.</summary>
    void LostButton(StackPanel p, DetailData d)
    {
        if (LossOf(d) is not { } x) return;
        long lost = x.Total; string color = lost == 0 ? "#5BE08A" : "#EE6B6B";
        var l = new StackPanel { Orientation = Orientation.Horizontal };
        l.Children.Add(Txt(T("Daño perdido", "Damage lost"), 11.5, Styles.Ink, FontWeights.SemiBold));
        var much = Txt(lost == 0 ? "0" : "− " + MeterLook.Short(lost), 11.5, color, FontWeights.Bold); much.Margin = new Thickness(8, 0, 8, 0); l.Children.Add(much);
        l.Children.Add(new TextBlock { Text = LostOpen ? "\uE70E" : "\uE70D", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 9, Foreground = Hex(Styles.Soft), VerticalAlignment = VerticalAlignment.Center });
        var b = new Border { Child = l, Tag = "lost", Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(11, 4, 11, 5), Margin = new Thickness(0, 0, 6, 8), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = Hex(color, LostOpen ? .55 : .3), Background = Hex(color, LostOpen ? .16 : .07) };
        b.MouseEnter += (_, _) => b.Background = Hex(color, .22); b.MouseLeave += (_, _) => b.Background = Hex(color, LostOpen ? .16 : .07);
        b.MouseLeftButtonUp += (_, e) => { LostOpen = !LostOpen; Set(last); e.Handled = true; };
        p.Children.Add(b);
        if (LostOpen && LostCard(d) is Border card) { card.Margin = new Thickness(0, 0, 6, 14); p.Children.Add(card); }
    }

    void Skills(StackPanel p, DetailData d)
    {
        LostButton(p, d);
        p.Children.Add(Row((Txt(T("Habilidad", "Skill"), 10.5, Styles.Soft), 0), (Txt(T("Daño", "Damage"), 10.5, Styles.Soft, al: TextAlignment.Right), 64), (Txt("DPS", 10.5, Styles.Soft, al: TextAlignment.Right), 56), (Txt(T("Golpes", "Hits"), 10.5, Styles.Soft, al: TextAlignment.Right), 52), (Txt(T("Crítico", "Crit"), 10.5, Styles.Soft, al: TextAlignment.Right), 50), (Txt(T("Con suerte", "Lucky"), 10.5, Styles.Soft, al: TextAlignment.Right), 92), (Txt(T("Mínimo", "Lowest"), 10.5, Styles.Soft, al: TextAlignment.Right), 54), (Txt(T("Máximo", "Highest"), 10.5, Styles.Soft, al: TextAlignment.Right), 54)));
        ((FrameworkElement)p.Children[^1]).Margin = new Thickness(3, 0, 6, 0); // in line with the rows
        long top = Math.Max(1, d.Skills.Count > 0 ? d.Skills.Max(s => Math.Max(s.Damage, s.Heal)) : 1);
        foreach (var s in d.Skills)
        {
            long v = s.Damage > 0 ? s.Damage : s.Heal, low = d.SkillMore.TryGetValue(s.Id, out var more) ? more.Min : 0;
            var name = new StackPanel { Orientation = Orientation.Horizontal }; name.Children.Add(Icon(s.Icon, s.Name, 22)); name.Children.Add(Txt(s.Name, 12, s.Damage > 0 ? Styles.Ink : "#5BE08A"));
            var r = Row((name, 0), (Txt(MeterLook.Short(v), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 64), (Txt(MeterLook.Short(v / Math.Max(1, d.Seconds)), 12, Styles.Soft, al: TextAlignment.Right), 56), (Txt((d.Foe != "" && s.Hits == 0 ? "-" : (s.Hits + d.Strikes.GetValueOrDefault(s.Id)).ToString("N0")), 12, Styles.Ink, al: TextAlignment.Right), 52), (Txt(s.Hits > 0 ? Pct((double)s.Crits / s.Hits) : "-", 12, Styles.Soft, al: TextAlignment.Right), 50), (LuckyCell(s.Hits, s.Lucky), 92), (Txt(low > 0 && low < long.MaxValue ? MeterLook.Short(low) : "-", 12, Styles.Soft, al: TextAlignment.Right), 54), (Txt(s.Max > 0 ? MeterLook.Short(s.Max) : "-", 12, Styles.Ink, al: TextAlignment.Right), 54));
            var bar = new Border { Background = Hex(s.Damage > 0 ? Styles.Accent : "#5BE08A", .16), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left };
            var cell = new Grid { Margin = new Thickness(0, 2, 0, 0), Height = 28 };
            cell.Children.Add(bar); cell.Children.Add(r); r.Margin = new Thickness(3, 0, 6, 0);
            cell.SizeChanged += (_, e) => bar.Width = e.NewSize.Width * v / top;
            int id = s.Id; bool open = OpenSkill == id;
            cell.Cursor = Cursors.Hand; cell.Background = Brushes.Transparent;
            cell.MouseLeftButtonUp += (_, e) => { OpenSkill = OpenSkill == id ? 0 : id; Set(last); e.Handled = true; };
            if (open) bar.Background = Hex(s.Damage > 0 ? Styles.Accent : "#5BE08A", .32);
            p.Children.Add(cell);
            if (open) p.Children.Add(SkillCard(s, d));
        }
        if (d.Roles.Count == 0) return;
        var title = Txt("Role skills", 12, Styles.Ink, FontWeights.SemiBold); title.Margin = new Thickness(3, 14, 0, 4); p.Children.Add(title);
        foreach (var s in d.Roles)
        {
            var said = new StackPanel(); said.Children.Add(Txt(s.Name, 12, Styles.Ink));
            var when = Txt(string.Join("  ·  ", s.At.Select(t => MeterLook.Clock(t))), 11, Styles.Soft); when.TextWrapping = TextWrapping.Wrap; said.Children.Add(when);
            var r = Row((Icon(s.Icon, s.Name, 28), 38), (said, 0), (Txt(T(s.At.Length == 1 ? "1 uso" : $"{s.At.Length} usos", s.At.Length == 1 ? "1 use" : $"{s.At.Length} uses"), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 64)); r.Margin = new Thickness(3, 5, 6, 0); p.Children.Add(r);
        }
    }

    /// <summary>How many of its hits were lucky, and their share (a Lucky Strike is the extra blow itself: it has none).</summary>
    static TextBlock LuckyCell(long hits, long lucky)
    {
        var t = Txt("", 12, Styles.Soft, al: TextAlignment.Right); if (hits == 0) { t.Text = "-"; return t; }
        t.Inlines.Add(new System.Windows.Documents.Run(lucky.ToString("N0")) { Foreground = Hex(lucky > 0 ? "#5BE08A" : Styles.Soft), FontWeight = FontWeights.SemiBold }); t.Inlines.Add("  " + Pct((double)lucky / hits)); return t;
    }

    /// <summary>The numbers of one skill, under its row when it is clicked.</summary>
    UIElement SkillCard((int Id, string Name, string Icon, long Damage, long Heal, long Hits, long Crits, long Lucky, long Max) s, DetailData d)
    {
        long v = s.Damage > 0 ? s.Damage : s.Heal;
        var g = new UniformGrid4();
        void Add(string name, string value) { var c = new StackPanel { Margin = new Thickness(6, 4, 6, 4) }; c.Children.Add(Txt(name, 10.5, Styles.Soft)); c.Children.Add(Txt(value, 13, Styles.Ink, FontWeights.SemiBold)); g.Add(c); }
        long strikes = d.Strikes.GetValueOrDefault(s.Id), blows = s.Hits > 0 ? s.Hits : strikes; // a skill that is only luck's extra blow has no hits of its own
        Add(T("Golpes", "Hits"), blows.ToString("N0"));
        Add(T("Críticos en total", "Crits in total"), s.Hits > 0 ? $"{s.Crits:N0}  ·  {Pct((double)s.Crits / s.Hits)}" : "-");
        Add(T("Suerte en total", "Lucky in total"), s.Hits > 0 ? $"{s.Lucky:N0}  ·  {Pct((double)s.Lucky / s.Hits)}" : "-");
        if (s.Hits > 0 && s.Damage > 0 && d.SkillBoth.TryGetValue(s.Id, out long both)) Add(T("Ambos a la vez", "Both at once"), $"{both:N0}  ·  {Pct((double)both / s.Hits)}");
        Add(T("Máximo", "Max"), MeterLook.Short(s.Max));
        Add(T("Promedio", "Average"), blows > 0 ? MeterLook.Short((double)v / blows) : "-");
        Add(s.Damage > 0 ? "DPS" : "HPS", MeterLook.Short(v / Math.Max(1, d.Seconds)));
        Add(T("Del total", "Of total"), Pct((double)s.Damage / Math.Max(1, d.Damage)));
        Add(T("Curación", "Healing"), s.Heal > 0 ? MeterLook.Short(s.Heal) : "-");
        var all = new StackPanel(); all.Children.Add(g);
        if (d.SkillMore.TryGetValue(s.Id, out var x))
        {
            Add(T("Mayor crítico", "Top crit"), x.MaxCrit > 0 ? MeterLook.Short(x.MaxCrit) : "-");
            Add(T("Mayor normal", "Top normal"), x.MaxNormal > 0 ? MeterLook.Short(x.MaxNormal) : "-");
            Add(T("Más débil", "Lowest"), x.Min > 0 && x.Min < long.MaxValue ? MeterLook.Short(x.Min) : "-");
            Add(T("Daño en críticos", "Crit damage"), s.Damage > 0 ? Pct((double)x.CritDamage / s.Damage) : "-");
            Add(T("Daño con suerte", "Lucky damage"), x.LuckyDamage > 0 ? MeterLook.Short(x.LuckyDamage) : "-");
            Add(T("Promedio crítico", "Avg crit"), s.Crits > 0 ? MeterLook.Short((double)x.CritDamage / s.Crits) : "-");
            if (x.Top.Length > 0)
            {
                // Its strongest hits: when, how much, and whether they were critical or lucky.
                var top = new StackPanel { Margin = new Thickness(8, 6, 8, 6) };
                top.Children.Add(Txt(T("GOLPES MÁS FUERTES", "STRONGEST HITS"), 10, Styles.Soft, FontWeights.SemiBold));
                var casts = s.Id == Sigils.Ult ? d.Ults?.Invoke() : null;
                foreach (var h in x.Top)
                {
                    var line = new Grid { Margin = new Thickness(0, 3, 0, 0) };
                    line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) }); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    line.Children.Add(Txt($"{(int)h.At / 60}:{(int)h.At % 60:00}", 11.5, Styles.Soft));
                    var tags = new StackPanel { Orientation = Orientation.Horizontal }; Grid.SetColumn(tags, 1);
                    if (h.Crit) tags.Children.Add(Tag(T("CRÍTICO", "CRIT"), "#FF7A5C"));
                    if (h.Lucky) tags.Children.Add(Tag(T("SUERTE", "LUCKY"), "#5BE08A"));
                    if (!h.Crit && !h.Lucky) tags.Children.Add(Txt(T("normal", "normal"), 11, Styles.Soft));
                    if (Sigils.Behind(casts, s.Id, h.At, h.Value) is { } charges) tags.Children.Add(Tag(charges, "#F2C230"));
                    var val = Txt(h.Value.ToString("N0"), 12.5, h.Crit ? "#FF7A5C" : Styles.Ink, FontWeights.SemiBold); Grid.SetColumn(val, 2);
                    line.Children.Add(tags); line.Children.Add(val); top.Children.Add(line);
                }
                all.Children.Add(top);
            }
        }
        int place = 1; // right under the figures, before its strongest hits
        if (d.Charged != null && Charges.All.Any(r => r.Gives.Contains(s.Id) || r.Sources.Contains(s.Id)))
            foreach (var c in d.Charged().Where(c => c.Rule.Gives.Contains(s.Id) || c.Rule.Sources.Contains(s.Id))) all.Children.Insert(place++, ChargeCard(c, d, s.Id));
        if (d.Log != null && Procs.All.Any(r => r.Stages.Contains(s.Id) || r.Sources.Any(f => f.Contains(s.Id))) && Procs.Sum(d.Log()) is { } proc)
        {
            if (!proc.Known) { }
            else if (proc.Rule.Stages.Contains(s.Id)) { var pc = ProcCard(proc, d); ((FrameworkElement)pc).Margin = new Thickness(6, 4, 6, 6); all.Children.Insert(place, pc); }
            else if (proc.BySkill.TryGetValue(s.Id, out var mine)) all.Children.Insert(place, SetOff(proc, mine, d));
        }
        if (d.Echo != null && Echoes.About(s.Id) && d.Echo() is { } echo) { var ec = EchoCard(echo, d); ec.Margin = new Thickness(6, 4, 6, 6); all.Children.Insert(place, ec); }
        if (d.Log != null && s.Damage > 0)
        {
            var see = Txt(T("Ver todos sus golpes  ›", "See all its hits  ›"), 12, Styles.Accent, FontWeights.SemiBold); see.Cursor = Cursors.Hand; see.HorizontalAlignment = HorizontalAlignment.Left; see.Margin = new Thickness(8, 2, 8, 8);
            see.MouseLeftButtonUp += (_, e) => { e.Handled = true; Tab = 2; hitLog.Only(s.Id); Set(last); }; all.Children.Add(see);
        }
        return new Border { Child = all, Background = Hex("#FFFFFF", .04), BorderBrush = Hex(Styles.Accent, .35), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 2, 0, 4), Padding = new Thickness(2) };
    }

    /// <summary>For a skill with no picture: the first letters of its words, leaving out what is in brackets ("Moonblade (Whirling)" → "MB").</summary>
    public static string Initials(string name)
    {
        var words = System.Text.RegularExpressions.Regex.Replace(name, @"\(.*?\)", " ").Split(new[] { ' ', '-', ':' }, StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetter(w[0])).ToList();
        if (words.Count == 0) return "?";
        if (words.Count == 1) { var w = words[0]; var caps = w.Skip(1).Where(char.IsUpper).Take(1); return (char.ToUpperInvariant(w[0]) + string.Concat(caps.Any() ? caps : w.Skip(1).Take(1).Select(char.ToLowerInvariant))); }
        return string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
    }

    static Border Tag(string text, string color) => new() { Padding = new Thickness(5, 0, 5, 1), Margin = new Thickness(0, 0, 5, 0), CornerRadius = new CornerRadius(3), Background = Hex(color, .18), Child = Txt(text, 9.5, color, FontWeights.Bold) };

    internal static string StatName(string n) => n switch
    {
        "Crit" => T("Crítico", "Crit"), "Haste" => T("Celeridad", "Haste"), "Luck" => T("Suerte", "Luck"), "Mastery" => T("Maestría", "Mastery"), "Versatility" => T("Versatilidad", "Versatility"),
        "Agility" => T("Agilidad", "Agility"), "Strength" => T("Fuerza", "Strength"), "Intellect" => T("Intelecto", "Intellect"), "Endurance" => T("Aguante", "Endurance"), "Armor" => T("Armadura", "Armor"),
        "ATK" => T("ATQ", "ATK"), "MATK" => T("ATQ M", "MATK"), "Oath Strength" => T("Fuerza de temporada", "Season Strength") /* its name in the game changes each season */, _ => n
    };
    /// <summary>"Crit:5250:8000:0;Mastery:..." → "Crítico 5,250–8,000 · Maestría ...".</summary>
    static string Stats(string s) => string.Join("  ·  ", s.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x =>
    {
        var p = x.Split(':'); if (p.Length < 4) return x;
        double lo = double.Parse(p[1], CultureInfo.InvariantCulture), hi = double.Parse(p[2], CultureInfo.InvariantCulture); bool pct = p[3] == "1";
        string F(double v) => pct ? (v / 100).ToString("0.#", CultureInfo.InvariantCulture) + "%" : v.ToString("N0", CultureInfo.InvariantCulture);
        return StatName(p[0]) + " " + (lo == hi ? F(lo) : F(lo) + "–" + F(hi));
    }));

    internal static readonly string[] QualityColor = { "#9AA0A8", "#D8DCE2", "#5BE08A", "#4FA3FF", "#B57BFF", "#F2C230", "#EE6B6B" };
    internal static string SlotName(int slot) => slot switch
    {
        200 => T("Arma", "Weapon"), 201 => T("Cabeza", "Head"), 202 => T("Pecho", "Chest"), 203 => T("Manos", "Hands"), 204 => T("Botas", "Boots"),
        205 => T("Aretes", "Earring"), 206 => T("Collar", "Necklace"), 207 => T("Anillo", "Ring"), 208 => T("Brazal izq.", "Bracelet L"), 209 => T("Brazal der.", "Bracelet R"), 210 => T("Amuleto", "Charm"), _ => "?"
    };

    /// <summary>What the player wears and their imagines, like the game's inspect.</summary>
    void GearTab(StackPanel p, DetailData d)
    {
        if (d.Imagines.Count > 0)
        {
            p.Children.Add(Txt(T("IMAGINES", "IMAGINES"), 10.5, Styles.Soft, FontWeights.SemiBold));
            var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            foreach (var im in d.Imagines)
            {
                var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 4) };
                var ic = new Grid { Margin = new Thickness(0, 0, 7, 0) }; var pic = Icon(im.Icon, im.Name, 30); ((FrameworkElement)pic).Margin = new Thickness(0); ic.Children.Add(pic);
                if (im.Tier >= 0) ic.Children.Add(new Border { Background = Hex("#F2C230"), CornerRadius = new CornerRadius(2), Padding = new Thickness(3, 0, 3, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -3, -3), Child = Txt(im.Tier.ToString(), 10, "#1A1300", FontWeights.Bold) });
                one.Children.Add(ic); var nm = Txt(im.Name, 12, Styles.Ink); nm.VerticalAlignment = VerticalAlignment.Center; one.Children.Add(nm);
                row.Children.Add(one);
            }
            p.Children.Add(row);
        }
        if (d.MyStats.Count > 0)
        {
            // Yours: the final stats, exact, like the character screen.
            p.Children.Add(Txt(T("TUS STATS", "YOUR STATS"), 10.5, Styles.Soft, FontWeights.SemiBold));
            var grid = new UniformGrid { Columns = 2 };
            foreach (var (n, v, c) in d.MyStats)
            {
                var sr = new Grid { Margin = new Thickness(0, 1, 14, 1) }; sr.ColumnDefinitions.Add(new ColumnDefinition()); sr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                sr.Children.Add(Txt(n, 11.5, Styles.Soft)); var t = Txt(v, 11.5, c, FontWeights.SemiBold, TextAlignment.Right); Grid.SetColumn(t, 1); sr.Children.Add(t);
                grid.Children.Add(sr);
            }
            p.Children.Add(Card(grid)); ((FrameworkElement)p.Children[^1]).Margin = new Thickness(0, 4, 0, 12);
        }
        if (d.Emblem.Count > 0)
        {
            // Your emblem: the factors of its active area.
            p.Children.Add(Txt(T("EMBLEMA · FACTORES ACTIVOS", "EMBLEM · ACTIVE FACTORS"), 10.5, Styles.Soft, FontWeights.SemiBold));
            var wrap = new WrapPanel();
            foreach (var f in d.Emblem) wrap.Children.Add(new Border { Padding = new Thickness(8, 3, 8, 4), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(5), Background = Hex("#7AA2FF", .14), BorderBrush = Hex("#7AA2FF", .35), BorderThickness = new Thickness(1), Child = Txt(f, 11.5, "#C9D7FF", FontWeights.SemiBold) });
            p.Children.Add(Card(wrap)); ((FrameworkElement)p.Children[^1]).Margin = new Thickness(0, 4, 0, 12);
        }
        if (d.Gear.Count == 0) { p.Children.Add(Txt(d.When is { } day && DateTime.Now - day > TimeSpan.FromHours(3) ? T("Esta pelea se guardó sin el equipo.", "This fight was saved without the gear.") : T("Todavía no llegó su equipo. Llega cuando el jugador está cerca.", "Their gear has not arrived yet. It comes when the player is near."), 12, Styles.Soft)); return; }
        if (d.GearNow) { var now = Txt(T("Esta pelea se guardó sin el equipo: este es el último que se conoce, no el de ese día.", "This fight was saved without the gear: this is the latest known, not the one of that day."), 12, "#F2C230"); now.TextWrapping = TextWrapping.Wrap; now.Margin = new Thickness(0, 0, 0, 10); p.Children.Add(now); }
        // A summary first: what all the pieces add up to (a range, because the game does not send the exact rolls of others).
        var all = d.Gear.SelectMany(g => Parse(g.Advanced)).GroupBy(x => x.Name).Select(x => (x.Key, x.Sum(y => y.Lo), x.Sum(y => y.Hi), x.First().Pct)).OrderByDescending(x => x.Item3).ToList();
        var basic = d.Gear.SelectMany(g => Parse(g.Basic)).GroupBy(x => x.Name).Select(x => (x.Key, x.Sum(y => y.Lo), x.Sum(y => y.Hi), x.First().Pct)).OrderByDescending(x => x.Item3).ToList();
        p.Children.Add(Txt(T($"TOTAL DEL EQUIPO · {d.Gear.Count} piezas · nivel medio {d.Gear.Average(g => g.Gs):0}", $"GEAR TOTAL · {d.Gear.Count} pieces · average level {d.Gear.Average(g => g.Gs):0}"), 10.5, Styles.Soft, FontWeights.SemiBold));
        var sum = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        sum.ColumnDefinitions.Add(new ColumnDefinition()); sum.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); sum.ColumnDefinitions.Add(new ColumnDefinition());
        var l = StatList(T("Avanzados", "Advanced"), all, Styles.Accent); var r = StatList(T("Básicos", "Basic"), basic, Styles.Ink); Grid.SetColumn(r, 2);
        sum.Children.Add(l); sum.Children.Add(r);
        p.Children.Add(Card(sum));
        p.Children.Add(Txt(d.ExactGear ? T("ⓘ Valores exactos de tu equipo", "ⓘ Exact values of your gear") : T("ⓘ Rangos de las tablas del juego · la tirada real no se conoce", "ⓘ Game-table ranges · actual rolls unknown"), 10.5, d.ExactGear ? "#5BE08A" : Styles.Soft));
        ((TextBlock)p.Children[^1]).TextWrapping = TextWrapping.Wrap; ((TextBlock)p.Children[^1]).Margin = new Thickness(2, 0, 0, 12);

        if (d.Talents == null && d.Gear.Any(g => g.Gs > 0 && g.Advanced == "")) { var why = Txt(T("El arma y las piezas de raid dan stats distintos en cada spec, y todavía no llegaron sus talentos.", "The weapon and the raid pieces give different stats to each spec, and their talents have not arrived yet."), 12, "#F2C230"); why.TextWrapping = TextWrapping.Wrap; why.Margin = new Thickness(2, 0, 0, 12); p.Children.Add(why); }
        // The pieces, as a list (one line each, open for the detail) or as cards.
        var bar = new Grid { Margin = new Thickness(0, 4, 0, 6) };
        bar.ColumnDefinitions.Add(new ColumnDefinition()); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.Children.Add(Txt(T($"PIEZAS · {d.Gear.Count}", $"PIECES · {d.Gear.Count}"), 10.5, Styles.Soft, FontWeights.SemiBold));
        var modes = new StackPanel { Orientation = Orientation.Horizontal }; Grid.SetColumn(modes, 1);
        foreach (var (label, cards) in new[] { (T("Lista", "List"), false), (T("Tarjetas", "Cards"), true) })
        {
            bool on = GearCards == cards;
            var bt = new Border { Padding = new Thickness(10, 3, 10, 4), Margin = new Thickness(4, 0, 0, 0), CornerRadius = new CornerRadius(5), Cursor = Cursors.Hand, Background = on ? Hex(Styles.Accent, .22) : Hex("#FFFFFF", .04), Child = Txt(label, 11.5, on ? Styles.Ink : Styles.Soft, FontWeights.SemiBold) };
            bt.MouseLeftButtonUp += (_, e) => { GearCards = cards; Set(last); e.Handled = true; };
            modes.Children.Add(bt);
        }
        bar.Children.Add(modes); p.Children.Add(bar);
        if (GearCards)
        {
            p.Children.Add(GearBoard(d)); p.Children.Add(Txt(T("Pasa el mouse por una pieza para ver sus básicos.", "Hover a piece to see its basic stats."), 10.5, Styles.Soft));
            return;
        }
        var head = ListRow(Txt(T("Pieza", "Piece"), 10.5, Styles.Soft), Txt(T("Avanzados", "Advanced"), 10.5, Styles.Soft), Txt(T("Temporada", "Season"), 10.5, Styles.Soft, al: TextAlignment.Right), Txt(T("Nivel", "Level"), 10.5, Styles.Soft, al: TextAlignment.Center), null);
        head.Margin = new Thickness(0, 0, 0, 2); p.Children.Add(head);
        var list = new StackPanel(); 
        foreach (var g in d.Gear.OrderBy(g => g.Slot))
        {
            string col = QualityColor[Math.Clamp(g.Quality, 0, QualityColor.Length - 1)];
            bool open = openSlots.Contains(g.Slot);
            var name = new StackPanel { Orientation = Orientation.Horizontal };
            name.Children.Add(SlotIcon(g.Slot, col, 28)); var nm = Txt(g.Name, 12, col, FontWeights.SemiBold); nm.ToolTip = SlotName(g.Slot) + " · " + g.Name; nm.Margin = new Thickness(8, 0, 0, 0); name.Children.Add(nm);
            var oath = Parse(g.Basic).FirstOrDefault(x => x.Name == "Oath Strength");
            var arrow = Txt(open ? "\uE70E" : "\uE70D", 10, Styles.Soft, al: TextAlignment.Center); arrow.FontFamily = new FontFamily("Segoe MDL2 Assets");
            var chips = Chips(Parse(g.Advanced));
            if (d.Extra.TryGetValue(g.Slot, out var rx))
            {
                // The third stat (reforged) and the sigil, right on the line.
                foreach (var (n, lo, hi, pct) in Parse(rx.Reforged))
                {
                    var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 10, 1), ToolTip = T("Reforjado: ", "Reforged: ") + StatName(n) };
                    one.Children.Add(new Border { Padding = new Thickness(3, 0, 3, 1), Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(3), BorderBrush = Hex("#F2C230", .7), BorderThickness = new Thickness(1), Child = Txt("+" + (!English && StatLook.TryGetValue(n, out var lk) ? lk.Short : n[..Math.Min(3, n.Length)].ToUpperInvariant()), 9, "#F2C230", FontWeights.Bold) });
                    one.Children.Add(Txt(Value(lo, hi, pct), 11.5, "#F2C230", FontWeights.SemiBold));
                    chips.Children.Add(one);
                }
                if (rx.Sigil != "") chips.Children.Add(new Border { Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(0, 1, 0, 1), CornerRadius = new CornerRadius(3), Background = Hex("#7AA2FF", .18), ToolTip = T("Sigilo: ", "Sigil: ") + rx.Sigil, Child = Txt("◆ " + T("Sigilo", "Sigil"), 9.5, "#C9D7FF", FontWeights.Bold) });
            }
            var row = ListRow(name, chips, Txt(oath.Name == null ? "" : Value(oath.Lo, oath.Hi, false), 11.5, Styles.Soft, al: TextAlignment.Right), LevelBadge(g.Gs, !d.ExactGear && d.WeaponMore && g.Slot == 200), arrow);
            var cell = new Border { Child = row, Padding = new Thickness(6, 6, 6, 6), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = open ? Hex("#FFFFFF", .05) : Brushes.Transparent, BorderBrush = Hex("#FFFFFF", .05), BorderThickness = new Thickness(0, 0, 0, 1) };
            int slot = g.Slot;
            cell.MouseEnter += (_, _) => { if (!openSlots.Contains(slot)) cell.Background = Hex("#FFFFFF", .03); }; cell.MouseLeave += (_, _) => { if (!openSlots.Contains(slot)) cell.Background = Brushes.Transparent; };
            cell.MouseLeftButtonUp += (_, e) => { if (!openSlots.Remove(slot)) openSlots.Add(slot); Set(last); e.Handled = true; };
            list.Children.Add(cell);
            if (open) list.Children.Add(PieceDetail(g, d.Extra.TryGetValue(g.Slot, out var ex) ? ex : null));
        }
        p.Children.Add(list);
    }

    public static bool GearCards;
    readonly HashSet<int> openSlots = new();
    public void Open(int slot) => openSlots.Add(slot);

    /// <summary>The columns of the list: piece, advanced stats, oath strength, level, arrow.</summary>
    static Grid ListRow(UIElement piece, UIElement adv, UIElement oath, UIElement level, UIElement arrow)
    {
        var g = new Grid();
        foreach (var w in new[] { new GridLength(1.25, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(70), new GridLength(66), new GridLength(20) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        int i = 0; foreach (var e in new[] { piece, adv, oath, level, arrow }) { if (e != null) { Grid.SetColumn(e, i); if (e is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(e); } i++; }
        return g;
    }

    static Border LevelBadge(int gs, bool more = false) => new() { Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(6, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, CornerRadius = new CornerRadius(4), Background = Hex(Styles.Accent, .22), Child = Txt($"Lv.{gs}{(more ? "+" : "")}", 11, Styles.Ink, FontWeights.SemiBold) };

    static readonly Dictionary<string, (string Color, string Short)> StatLook = new()
    {
        ["Crit"] = ("#FF7A5C", "CRI"), ["Haste"] = ("#F2C230", "CEL"), ["Luck"] = ("#5BE08A", "SUE"), ["Mastery"] = ("#B48CFF", "MAE"), ["Versatility"] = ("#4FC3F7", "VER"),
    };

    /// <summary>Advanced stats as small colored chips: a tag in the stat's color and its value.</summary>
    static WrapPanel Chips(List<(string Name, double Lo, double Hi, bool Pct)> stats)
    {
        var w = new WrapPanel();
        foreach (var (n, lo, hi, pct) in stats)
        {
            var (c, sh) = StatLook.TryGetValue(n, out var x) ? x : ("#9A9EA6", n.Length > 3 ? n[..3].ToUpperInvariant() : n);
            var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 10, 1), ToolTip = StatName(n) };
            one.Children.Add(new Border { Padding = new Thickness(3, 0, 3, 1), Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(3), Background = Hex(c, .2), Child = Txt(LalaOverlay.Language.T(sh, n.Length > 3 ? n[..3].ToUpperInvariant() : n), 9, c, FontWeights.Bold) });
            one.Children.Add(Txt(Value(lo, hi, pct).Replace(" – ", "–"), 11.5, Styles.Ink, FontWeights.SemiBold));
            w.Children.Add(one);
        }
        return w;
    }

    /// <summary>The open piece: basic and advanced stats in two columns.</summary>
    static Border PieceDetail((int Slot, string Name, int Gs, int Quality, string Basic, string Advanced) g, (int Refine, int Perfection, int MaxPerfection, string Reforged, string Special, string Sigil)? ex)
    {
        var all = new StackPanel { Margin = new Thickness(40, 6, 26, 10) };
        if (ex is { } e)
        {
            // Yours: refine, perfection and sigil on one line.
            var parts = new List<string>();
            if (e.Refine > 0) parts.Add(T($"Refinado +{e.Refine}", $"Refine +{e.Refine}"));
            if (e.MaxPerfection > 0) parts.Add(T($"Perfección {e.Perfection}/{e.MaxPerfection}", $"Perfection {e.Perfection}/{e.MaxPerfection}"));
            if (e.Sigil != "") parts.Add(T("Sigilo: ", "Sigil: ") + e.Sigil);
            if (parts.Count > 0) { var info = Txt(string.Join("  ·  ", parts), 11, "#F2C230", FontWeights.SemiBold); info.TextWrapping = TextWrapping.Wrap; info.Margin = new Thickness(0, 0, 0, 6); all.Children.Add(info); }
        }
        var cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition()); cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); cols.ColumnDefinitions.Add(new ColumnDefinition());
        var bl = StatList(T("Básicos", "Basic"), Parse(g.Basic), Styles.Ink);
        var right = new StackPanel(); Grid.SetColumn(right, 2);
        right.Children.Add(StatList(T("Avanzados", "Advanced"), Parse(g.Advanced), Styles.Accent));
        if (ex is { } x2 && x2.Reforged != "") { var rf = StatList(T("Reforjado", "Reforged"), Parse(x2.Reforged), "#F2C230"); rf.Margin = new Thickness(0, 6, 0, 0); right.Children.Add(rf); }
        if (ex is { } x3 && x3.Special != "") { var sp = StatList(T("Especial", "Special"), Parse(x3.Special), "#EE6B6B"); sp.Margin = new Thickness(0, 6, 0, 0); right.Children.Add(sp); }
        cols.Children.Add(bl); cols.Children.Add(right);
        all.Children.Add(cols);
        return new Border { Child = all, Background = Hex("#FFFFFF", .025), CornerRadius = new CornerRadius(0, 0, 6, 6) };
    }

    Border GearCardView((int Slot, string Name, int Gs, int Quality, string Basic, string Advanced) g)
    {
        string col = QualityColor[Math.Clamp(g.Quality, 0, QualityColor.Length - 1)];
        var sp = new StackPanel();
        var top = new Grid(); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); top.ColumnDefinitions.Add(new ColumnDefinition()); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.Children.Add(SlotIcon(g.Slot, col, 36));
        var who = new StackPanel { Margin = new Thickness(8, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(who, 1);
        who.Children.Add(Txt(SlotName(g.Slot).ToUpperInvariant(), 9.5, Styles.Soft, FontWeights.SemiBold));
        var nm = Txt(g.Name, 12, col, FontWeights.SemiBold); nm.ToolTip = g.Name; who.Children.Add(nm);
        top.Children.Add(who);
        var lv = LevelBadge(g.Gs); lv.VerticalAlignment = VerticalAlignment.Top; Grid.SetColumn(lv, 2); top.Children.Add(lv);
        sp.Children.Add(top);
        var adv = Chips(Parse(g.Advanced)); adv.Margin = new Thickness(0, 8, 0, 4); sp.Children.Add(adv);
        foreach (var (n, lo, hi, pct) in Parse(g.Basic)) { var r = new Grid(); r.ColumnDefinitions.Add(new ColumnDefinition()); r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); r.Children.Add(Txt(StatName(n), 10.5, Styles.Soft)); var v = Txt(Value(lo, hi, pct), 10.5, Styles.Ink, al: TextAlignment.Right); Grid.SetColumn(v, 1); r.Children.Add(v); sp.Children.Add(r); }
        var b = Card(sp); b.Margin = new Thickness(0, 0, 6, 6); b.BorderBrush = Hex(col, .25); return b;
    }

    /// <summary>The gear laid out like the game's screen: the weapon tall on the left, the four armor pieces on top, the six accessories below.</summary>
    Grid GearBoard(DetailData d)
    {
        var by = d.Gear.GroupBy(g => g.Slot).ToDictionary(x => x.Key, x => x.First());
        var root = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) }); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        root.Children.Add(Tile(by, 200, 176, true));
        var right = new StackPanel(); Grid.SetColumn(right, 2);
        var armor = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 8) };
        foreach (int s in new[] { 201, 202, 203, 204 }) armor.Children.Add(Tile(by, s, 106, true));
        var acc = new UniformGrid { Columns = 3 };
        foreach (int s in new[] { 205, 206, 207, 208, 209, 210 }) acc.Children.Add(Tile(by, s, 72, false));
        right.Children.Add(armor); right.Children.Add(acc); root.Children.Add(right);
        return root;
    }

    /// <summary>One piece on the board: its icon lit in its quality color over a dark card, with its level, name and stats.</summary>
    Border Tile(Dictionary<int, (int Slot, string Name, int Gs, int Quality, string Basic, string Advanced)> by, int slot, double icon, bool tall)
    {
        bool has = by.TryGetValue(slot, out var g), open = openSlots.Contains(slot);
        string col = has ? QualityColor[Math.Clamp(g.Quality, 0, QualityColor.Length - 1)] : Styles.Soft;
        var c = Styles.Parse(col); string pale = $"#{(c.R * 2 + 255) / 3:X2}{(c.G * 2 + 255) / 3:X2}{(c.B * 2 + 255) / 3:X2}";
        Color Tint(byte a) => Color.FromArgb(a, c.R, c.G, c.B);
        Color Dark(double k) => Color.FromRgb((byte)(16 + c.R * k), (byte)(17 + c.G * k), (byte)(22 + c.B * k));
        // The card: dark, with the light of the piece behind its icon.
        var card = new Grid();
        card.Children.Add(new Border { CornerRadius = new CornerRadius(7), Background = new LinearGradientBrush(Dark(.05), Dark(.20), 90) });
        if (has)
        {
            var center = tall ? new Point(.5, slot == 200 ? .40 : .42) : new Point(.84, .42);
            var light = new RadialGradientBrush { Center = center, GradientOrigin = center, RadiusX = tall ? .85 : .5, RadiusY = slot == 200 ? .42 : tall ? .6 : .95 };
            light.GradientStops.Add(new GradientStop(Tint(120), 0)); light.GradientStops.Add(new GradientStop(Tint(45), .5)); light.GradientStops.Add(new GradientStop(Tint(0), 1));
            card.Children.Add(new Border { CornerRadius = new CornerRadius(7), Background = light });
        }
        var art = new Image { Source = GearArt(slot, col, has, tall), Width = icon, Height = icon, Stretch = Stretch.Uniform, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
        art.HorizontalAlignment = tall ? HorizontalAlignment.Center : HorizontalAlignment.Right; art.VerticalAlignment = slot == 200 ? VerticalAlignment.Center : VerticalAlignment.Top;
        art.Margin = slot == 200 ? new Thickness(-20, 0, -20, 70) : tall ? new Thickness(-10, 20, -10, 0) : new Thickness(0, 2, -2, 0);
        card.Children.Add(art);
        var sp = new Grid { Margin = new Thickness(9, 7, 9, 8) };
        var top = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        top.Children.Add(Txt(SlotName(slot), tall ? 13 : 12, "#F1F3F7", FontWeights.Bold));
        top.Children.Add(Txt(has ? $"Lv.{g.Gs}" + (last.Extra.TryGetValue(slot, out var tx) && tx.Refine > 0 ? $"  ·  +{tx.Refine}" : "") : "—", 10.5, pale, FontWeights.Bold));
        sp.Children.Add(top);
        if (has)
        {
            // The stats right there, no click needed: advanced as colored tags, and the oath strength.
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            if (tall) { var nm = Txt(g.Name, 10.5, pale, FontWeights.Bold); nm.ToolTip = g.Name; st.Children.Add(nm); }
            foreach (var (n, lo, hi, pct) in Parse(g.Advanced))
            {
                var (sc, sh) = StatLook.TryGetValue(n, out var x) ? x : ("#9A9EA6", n.Length > 3 ? n[..3].ToUpperInvariant() : n);
                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0), ToolTip = StatName(n) };
                line.Children.Add(new Border { Padding = new Thickness(3, 0, 3, 0), Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(3), Background = Hex(sc, .25), Child = Txt(sh, 8.5, sc, FontWeights.Bold) });
                line.Children.Add(Txt(Value(lo, hi, pct).Replace(" – ", "–"), 10, Styles.Ink, FontWeights.SemiBold));
                st.Children.Add(line);
            }
            var oath = Parse(g.Basic).FirstOrDefault(x => x.Name == "Oath Strength");
            if (oath.Name != null) st.Children.Add(Txt(T("Temporada ", "Season ") + Value(oath.Lo, oath.Hi, false).Replace(" – ", "–"), 9.5, "#B9BDC7"));
            sp.Children.Add(st);
        }
        card.Children.Add(sp);
        // A thin edge that fades upwards, and a bright line below.
        var edge = new LinearGradientBrush(Tint(has ? (byte)70 : (byte)40), Tint(has ? (byte)200 : (byte)60), 90);
        card.Children.Add(new Border { CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(open ? 2 : 1), BorderBrush = open ? Hex(Styles.Accent) : edge, IsHitTestVisible = false });
        if (has)
        {
            var shine = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            shine.GradientStops.Add(new GradientStop(Tint(0), 0)); shine.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(c.R + (255 - c.R) / 2), (byte)(c.G + (255 - c.G) / 2), (byte)(c.B + (255 - c.B) / 2)), .5)); shine.GradientStops.Add(new GradientStop(Tint(0), 1));
            card.Children.Add(new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 8, 0), Background = shine, IsHitTestVisible = false });
        }
        var b = new Border { Child = card, Margin = new Thickness(0, 0, 6, 6), MinHeight = tall ? (slot == 200 ? 0 : 204) : 98, Background = Brushes.Transparent, ToolTip = null };
        if (has) b.ToolTip = g.Name + "\n" + string.Join("\n", Parse(g.Basic).Select(x => StatName(x.Name) + "  " + Value(x.Lo, x.Hi, x.Pct)));
        return b;
    }

    static readonly Dictionary<(int, string, bool), ImageSource> arts = new();
    /// <summary>The icon of a piece as a small emblem: metal from white to its color, with its glow, over a diamond with rays. Painted once and kept, so the panel stays light.</summary>
    static ImageSource GearArt(int slot, string color, bool lit, bool framed)
    {
        if (arts.TryGetValue((slot, color, lit), out var made)) return made;
        const double S = 128; var c = Styles.Parse(color); Color A(byte a) => Color.FromArgb(a, c.R, c.G, c.B);
        var box = new Grid { Width = S, Height = S };
        if (lit)
        {
            var fade = new RadialGradientBrush(Colors.White, Colors.Transparent); fade.GradientStops.Insert(1, new GradientStop(Color.FromArgb(150, 255, 255, 255), .45));
            var rays = new Grid { OpacityMask = fade }; var fan = new StreamGeometry();
            using (var o = fan.Open())
                for (int i = 0; i < 12; i++)
                {
                    double a = i * Math.PI / 6 + .13, w = i % 2 == 0 ? .10 : .045;
                    o.BeginFigure(new Point(S / 2, S / 2), true, true); o.LineTo(new Point(S / 2 + Math.Cos(a - w) * S / 2, S / 2 + Math.Sin(a - w) * S / 2), true, false); o.LineTo(new Point(S / 2 + Math.Cos(a + w) * S / 2, S / 2 + Math.Sin(a + w) * S / 2), true, false);
                }
            rays.Children.Add(new System.Windows.Shapes.Path { Data = fan, Fill = new SolidColorBrush(A(105)) }); box.Children.Add(rays);
        }
        if (lit && framed)
        {
            Border Diamond(double size, Brush fill, Brush line, double thick) => new() { Width = size, Height = size, Background = fill, BorderBrush = line, BorderThickness = new Thickness(thick), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(45) };
            var sides = new LinearGradientBrush(A(40), A(255), 45);
            box.Children.Add(Diamond(76, new LinearGradientBrush(Color.FromArgb(200, 14, 15, 20), A(110), 45), sides, 1.6));
            box.Children.Add(Diamond(68, null, new LinearGradientBrush(A(20), A(120), 45), .8));
        }
        double side = framed ? 74 : 92;
        var metal = new LinearGradientBrush(lit ? Colors.White : A(120), lit ? c : A(120), 90); if (lit) metal.GradientStops.Insert(1, new GradientStop(Color.FromRgb((byte)(c.R + (255 - c.R) * .55), (byte)(c.G + (255 - c.G) * .55), (byte)(c.B + (255 - c.B) * .55)), .5));
        var shape = new Border { Width = side, Height = side, Background = metal };
        if (KindOf(slot) is { } pic) { var mask = new ImageBrush(pic) { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(mask, BitmapScalingMode.HighQuality); shape.OpacityMask = mask; } else shape.Visibility = Visibility.Hidden;
        var near = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; near.Children.Add(shape);
        if (lit) near.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = c, BlurRadius = 9, ShadowDepth = 0, Opacity = 1 };
        var far = new Grid(); far.Children.Add(near);
        if (lit) far.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = c, BlurRadius = 26, ShadowDepth = 0, Opacity = .9 };
        box.Children.Add(far);
        box.Measure(new Size(S, S)); box.Arrange(new Rect(0, 0, S, S)); box.UpdateLayout();
        var r = new RenderTargetBitmap(320, 320, 96 * 320 / S, 96 * 320 / S, PixelFormats.Pbgra32); r.Render(box); r.Freeze();
        return arts[(slot, color, lit)] = r;
    }

    static readonly Dictionary<int, ImageSource> kinds = new();
    /// <summary>The game's own icon of each kind of piece (white, to be tinted).</summary>
    static ImageSource KindOf(int slot)
    {
        if (!kinds.TryGetValue(slot, out var pic))
            try { var b = new BitmapImage(); b.BeginInit(); b.StreamSource = typeof(App).Assembly.GetManifestResourceStream($"equipo.{slot}.png"); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); kinds[slot] = pic = b; } catch { kinds[slot] = null; }
        return pic;
    }
    /// <summary>The icon of each kind of piece in a small box, in the quality color.</summary>
    static Border SlotIcon(int slot, string color, double size)
    {
        var pic = KindOf(slot);
        var shape = new Border { Background = Hex(color), Width = size * .82, Height = size * .82, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (pic != null) { var mask = new ImageBrush(pic) { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(mask, BitmapScalingMode.HighQuality); shape.OpacityMask = mask; } else shape.Visibility = Visibility.Hidden;
        return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .22), Background = Hex(color, .13), BorderBrush = Hex(color, .35), BorderThickness = new Thickness(1), Child = shape, ToolTip = SlotName(slot), VerticalAlignment = VerticalAlignment.Center };
    }

    internal static Border Card(UIElement child) => new() { Child = child, Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 4, 0, 4), CornerRadius = new CornerRadius(8), Background = Hex("#FFFFFF", .035), BorderBrush = Hex("#FFFFFF", .06), BorderThickness = new Thickness(1) };

    internal static List<(string Name, double Lo, double Hi, bool Pct)> Parse(string s) => s.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':')).Where(x => x.Length >= 4)
        .Select(x => (x[0], double.Parse(x[1], CultureInfo.InvariantCulture), double.Parse(x[2], CultureInfo.InvariantCulture), x[3] == "1")).ToList();

    internal static string Value(double lo, double hi, bool pct)
    {
        string F(double v) => pct ? (v / 100).ToString("0.#", CultureInfo.InvariantCulture) + "%" : v.ToString("N0", CultureInfo.InvariantCulture);
        return lo == hi ? F(lo) : F(lo) + " – " + F(hi);
    }

    /// <summary>A small titled list: stat name on the left, value on the right.</summary>
    static StackPanel StatList(string title, List<(string Name, double Lo, double Hi, bool Pct)> items, string color)
    {
        var sp = new StackPanel();
        sp.Children.Add(Txt(title.ToUpperInvariant(), 9.5, Styles.Soft, FontWeights.SemiBold));
        if (items.Count == 0) sp.Children.Add(Txt("—", 11.5, Styles.Soft));
        foreach (var (n, lo, hi, pct) in items)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Txt(StatName(n), 11.5, Styles.Soft));
            var v = Txt(Value(lo, hi, pct), 11.5, color, FontWeights.SemiBold, TextAlignment.Right); Grid.SetColumn(v, 1); v.Margin = new Thickness(6, 0, 0, 0); g.Children.Add(v);
            sp.Children.Add(g);
        }
        return sp;
    }

    void Imagines(StackPanel p, DetailData d)
    {
        if (d.Imagines.Count == 0) return;
        p.Children.Add(Txt(T("IMAGINES", "IMAGINES"), 10.5, Styles.Soft, FontWeights.SemiBold)); 
        foreach (var im in d.Imagines)
        {
            var name = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = new Grid { Margin = new Thickness(0, 0, 7, 0) }; var pic = Icon(im.Icon, im.Name, 26); ((FrameworkElement)pic).Margin = new Thickness(0); ic.Children.Add(pic);
            if (im.Tier >= 0) ic.Children.Add(new Border { Background = Hex("#F2C230"), CornerRadius = new CornerRadius(2), Padding = new Thickness(3, 0, 3, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -3, -3), Child = Txt(im.Tier.ToString(), 10, "#1A1300", FontWeights.Bold) });
            name.Children.Add(ic); name.Children.Add(Txt(im.Name, 12, Styles.Ink));
            p.Children.Add(Row((name, 0), (Txt(MeterLook.Short(im.Damage), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 64), (Txt(im.Left > 0 ? $"{Math.Ceiling(im.Left):0} s" : T("lista", "ready"), 12, im.Left > 0 ? Styles.Soft : "#5BE08A", al: TextAlignment.Right), 70)));
            ((FrameworkElement)p.Children[^1]).Margin = new Thickness(0, 4, 0, 0);
        }
    }

    static void Bars(StackPanel p, (string Name, double Value, string Color)[] bars)
    {
        foreach (var (n, v, col) in bars)
        {
            var cell = new Grid { Height = 24, Margin = new Thickness(0, 0, 0, 3) };
            var bar = new Border { Background = Hex(col, .55), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
            cell.Children.Add(new Border { Background = Hex("#FFFFFF", .04), CornerRadius = new CornerRadius(3) }); cell.Children.Add(bar);
            var r = Row((Txt(n, 12, Styles.Ink), 0), (Txt(Pct(v), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 60)); r.Margin = new Thickness(7, 0, 7, 0); cell.Children.Add(r);
            cell.SizeChanged += (_, e) => bar.Width = e.NewSize.Width * Math.Clamp(v, 0, 1);
            p.Children.Add(cell);
        }
    }
    static void Pairs(StackPanel p, (string Name, string Value)[] items)
    {
        var g = new Grid { Margin = new Thickness(0, 8, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); g.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < items.Length; i++)
        {
            if (i % 2 == 0) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
            var r = Row((Txt(items[i].Name, 11.5, Styles.Soft), 0), (Txt(items[i].Value, 11.5, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 90));
            Grid.SetRow(r, i / 2); Grid.SetColumn(r, i % 2 * 2); g.Children.Add(r);
        }
        p.Children.Add(g);
    }

    void Hits(StackPanel p, DetailData d)
    {
        double h = Math.Max(1, d.Hits);
        // Each hit is in one box only, so the four add up to the total; the totals of critical and lucky go under them with their sum.
        string N(long v) => v.ToString("N0"); bool known = d.Both >= 0; long both = Math.Max(0, d.Both), onlyCrit = d.Crits - both, onlyLucky = d.Lucky - both, normal = d.Hits - onlyCrit - onlyLucky - both;
        var line = new WrapPanel { Margin = new Thickness(1, 0, 0, 7) };
        line.Children.Add(Txt(N(d.Hits), 20, Styles.Ink, FontWeights.Bold)); var what = Txt(known ? T("golpes en total, repartidos así:", "hits in total, made of:") : T("golpes en total", "hits in total"), 12, Styles.Soft); what.Margin = new Thickness(7, 9, 0, 0); line.Children.Add(what); p.Children.Add(line);
        if (known)
        {
            var kinds = new UniformGrid4 { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var (n, count, col) in new[] { (T("Normales", "Normal"), normal, Styles.Ink), (T("Solo crítico", "Only crit"), onlyCrit, "#FF7A5C"), (T("Solo suerte", "Only lucky"), onlyLucky, "#5BE08A"), (T("Crítico y suerte", "Crit and lucky"), both, "#F2C230") })
            {
                var s = new StackPanel(); s.Children.Add(Txt(n, 10.5, Styles.Soft)); s.Children.Add(Txt(N(count), 17, col, FontWeights.Bold)); s.Children.Add(Txt(Pct(count / h), 10.5, Styles.Soft));
                kinds.Add(new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 6, 9, 7), Margin = new Thickness(0, 0, 6, 0) });
            }
            p.Children.Add(kinds);
        }
        string Total(string name, long all, long only) => $"{name}:  {N(all)}" + (known && both > 0 ? $"   ({N(only)} + {N(both)})" : "");
        if (d.Foe != "")
        {
            Bars(p, new[] { (Total(T("Críticos en total", "Crits in total"), d.Crits, 0), d.Crits / h, "#4A9BE8"), (Total(T("Suerte en total", "Lucky in total"), d.Lucky, 0), d.Lucky / h, "#3CCB94") });
            Pairs(p, new[] { (T("Golpe máximo", "Biggest hit"), MeterLook.Short(d.Max)), (T("Tiempo activo", "Active time"), MeterLook.Clock(d.Active * d.Seconds)) }); return;
        }
        Bars(p, new[] { (Total(T("Críticos en total", "Crits in total"), d.Crits, onlyCrit), d.Crits / h, "#4A9BE8"), (Total(T("Suerte en total", "Lucky in total"), d.Lucky, onlyLucky), d.Lucky / h, "#3CCB94"), (T("Fallados", "Missed") + $":  {N(d.Misses)}", d.Misses / h, "#EE6B6B") });
        Pairs(p, new[] { ("Lucky Strikes", d.Strikes.Count == 0 && d.Lucky > 0 ? "-" : d.Strikes.Values.Sum().ToString("N0")), (T("Golpe máximo", "Biggest hit"), MeterLook.Short(d.Max)), (T("Daño de suerte", "Lucky damage"), MeterLook.Short(d.LuckyDamage)), (T("Enemigos derrotados", "Kills"), d.Kills.ToString()), (T("Curación hecha", "Healing done"), MeterLook.Short(d.Heal)), (T("Tiempo activo", "Active time"), MeterLook.Clock(d.Active * d.Seconds)) });
    }

    /// <summary>Under the summary: each hit. The list is the same one from one refresh to the next, so it keeps its place.</summary>
    void EachHit(StackPanel p, DetailData d)
    {
        var title = Txt(T("GOLPE POR GOLPE", "HIT BY HIT"), 10.5, Styles.Soft, FontWeights.SemiBold); title.Margin = new Thickness(0, 14, 0, 7); p.Children.Add(title);
        if (d.Log == null)
        {
            p.Children.Add(new TextBlock { Text = d.Me ? T("Esta pelea no tiene los golpes guardados uno por uno.", "This fight does not have its hits saved one by one.") : T("De otros jugadores, los golpes uno por uno se guardan en Stormblade, Twin Striker y Wind Knight. Esta pelea no los tiene.", "For other players, hit by hit is saved for Stormblade, Twin Striker and Wind Knight. This fight does not have it."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap });
            return;
        }
        (hitLog.Parent as Panel)?.Children.Remove(hitLog); hitLog.Ults = d.Ults?.Invoke(); hitLog.Show(d.Log(), d.Names); p.Children.Add(hitLog);
    }

    void Defense(StackPanel p, DetailData d)
    {
        var top = new UniformGrid4(2);
        foreach (var (n, v, col) in new[] { (T("Daño recibido", "Damage taken"), d.Taken.ToString("N0"), Styles.Ink), (T("Golpe más alto recibido", "Biggest hit taken"), d.TakenMax.ToString("N0"), Styles.Ink), (T("Escudo absorbido", "Shield absorbed"), d.Shield.ToString("N0"), "#4A9BE8"), (T("Curación recibida", "Healing received"), d.Healed.ToString("N0"), "#5BE08A") })
        {
            var s = new StackPanel(); s.Children.Add(Txt(n, 10.5, Styles.Soft)); s.Children.Add(Txt(v, 15, col, FontWeights.Bold));
            top.Add(new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 6, 9, 7), Margin = new Thickness(0, 0, 6, 6) });
        }
        p.Children.Add(top);
        Pairs(p, new[] { (T("Golpes recibidos", "Hits taken"), d.TakenHits.ToString()), (T("Críticos recibidos", "Crits taken"), $"{d.TakenCrits} · {(d.TakenHits > 0 ? Pct((double)d.TakenCrits / d.TakenHits) : "0%")}"), (T("Bloqueados", "Blocked"), d.Blocks.ToString()), (T("Muertes", "Deaths"), d.Deaths.ToString()) });
        if (d.Wounds.Count == 0) return;
        p.Children.Add(new TextBlock { Text = T("DAÑO RECIBIDO", "DAMAGE TAKEN"), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 10, 0, 4) });
        long most = Math.Max(1, d.Wounds.Max(w => w.Amount));
        Bars(p, d.Wounds.Select(w => ($"{w.Name}  ·  {MeterLook.Short(w.Amount)}", (double)w.Amount / most, "#B3343F")).ToArray());
    }

    /// <summary>A skill that comes out by itself: how many times, what filled its counter and after which skill it came out.</summary>
    static UIElement ChargeCard(Charges.Summary c, DetailData d, int looking = 0)
    {
        var s = new StackPanel(); string icon = d.Names?.SkillIcon(c.Rule.Gives[0]) ?? "";
        var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(icon, c.Rule.Name, 20)); head.Children.Add(Txt(c.Rule.Name, 13, Styles.Ink, FontWeights.SemiBold));
        var times = Txt((c.Rule.Spends > 0 ? T($"salió {c.Times} {(c.Times == 1 ? "vez" : "veces")}", $"came out {c.Times}×") : T($"se cargó {c.Times} {(c.Times == 1 ? "vez" : "veces")}", $"got ready {c.Times}×")) + (c.Times > 1 ? T($"  ·  cada {d.Seconds / c.Times:0.0} s", $"  ·  every {d.Seconds / c.Times:0.0} s") : ""), 12.5, Styles.Accent, FontWeights.SemiBold);
        times.Margin = new Thickness(10, 0, 0, 0); times.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(times); s.Children.Add(head);
        s.Children.Add(new TextBlock { Text = T(c.Rule.HowEs, c.Rule.HowEn), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 5) });
        if (c.Rule.Lands && c.Times > 0) s.Children.Add(Landed(c, d));
        string Named(int id) => id == 0 ? (c.Rule.LuckyOnly ? T("Sin identificar", "Not identified") : T("Sin golpe visto", "No hit seen")) : d.Names?.SkillName(id, false) ?? "#" + id;
        s.Children.Add(Row((Txt(T("Lo cargó", "Charged by"), 10.5, Styles.Soft), 0), (Txt(c.Rule.LuckyOnly ? T("Con suerte", "Lucky hits") : T("Golpes", "Hits"), 10.5, Styles.Soft, al: TextAlignment.Right), 74), (Txt(T("Cargas", "Charges"), 10.5, Styles.Soft, al: TextAlignment.Right), 60), (Txt("%", 10.5, Styles.Soft, al: TextAlignment.Right), 52), (Txt(c.Rule.Spends > 0 ? T("Salió tras", "Came after") : "", 10.5, Styles.Soft, al: TextAlignment.Right), 74)));
        foreach (int id in c.From.Select(f => f.Skill).Union(c.After.Select(a => a.Skill)).OrderBy(i => i == 0))
        {
            var f = c.From.FirstOrDefault(x => x.Skill == id); int a = c.After.FirstOrDefault(x => x.Skill == id).Times; string ink = id == 0 ? Styles.Soft : id == looking ? Styles.Accent : Styles.Ink;
            var line = Row((Txt(Named(id), 12, ink), 0), (Txt(id == 0 ? "-" : f.Hits.ToString("N0"), 12, "#5BE08A", al: TextAlignment.Right), 74), (Txt(f.Charges.ToString("N0"), 12, ink, FontWeights.SemiBold, TextAlignment.Right), 60), (Txt(Pct((double)f.Charges / Math.Max(1, c.Total)), 12, Styles.Soft, al: TextAlignment.Right), 52), (Txt(c.Rule.Spends > 0 ? a.ToString("N0") : "", 12, Styles.Ink, al: TextAlignment.Right), 74));
            line.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(line);
        }
        return new Border { Child = s, Background = Hex("#FFFFFF", .035), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 8, 10, 9), Margin = looking != 0 ? new Thickness(6, 4, 6, 6) : new Thickness(0, 0, 0, 8) };
    }

    /// <summary>Hits that landed, those thrown, all of them counting every enemy, and the damage the missing ones would have done: their own, and the extra blows of luck they would have given.</summary>
    static (long Did, long Should, long All, long Hits, long Luck) Lost(Charges.Summary c, DetailData d)
    {
        var mine = d.Skills.Where(k => c.Rule.Gives.Contains(k.Id)).ToList();
        long all = mine.Sum(k => k.Hits), did = d.Landed != null ? c.Rule.Gives.Sum(id => d.Landed.GetValueOrDefault(id)) : all;
        long should = Math.Max(Charges.Thrown(c, d.Charged()), Math.Min(did, 2L * c.Times)); if (did > should) should = did; long missing = should - did;
        if (missing == 0 || all == 0) return (did, should, all, 0, 0);
        // Each lucky hit gives one extra blow: only the skills that are nothing but that blow say how much it is worth.
        var extra = d.Skills.Where(k => k.Hits == 0 && d.Strikes.GetValueOrDefault(k.Id) > 0).ToList(); double blows = extra.Sum(k => (double)d.Strikes[k.Id]);
        double blow = blows > 0 ? extra.Sum(k => (double)k.Damage) / blows : 0;
        return (did, should, all, (long)((double)missing * mine.Sum(k => k.Damage) / all), (long)(missing * ((double)mine.Sum(k => k.Lucky) / all) * blow));
    }

    /// <summary>Damage lost: hits done and those there should be, the damage of the missing ones, and what else they would have brought.</summary>
    internal sealed record Loss(int Skill, string Name, long Did, long Should, long Hits, long More, Charges.Summary Charge, List<Gone> Rows, Echoes.Summary Echo = null, Cuts.Summary Cuts = null, Conditions.Summary Conditions = null, Given.Summary Given = null)
    {
        /// <summary>An Iaido's conditions are already in More.</summary>
        public long Unmet => Cuts == null ? Conditions?.Damage ?? 0 : 0;
        public long Total => Hits + More + Unmet + (Given?.Damage ?? 0);
        /// <summary>Of this class only the buffs that did not come are known.</summary>
        public bool Only => Given != null && Rows.Count == 0;
    }
    /// <summary>Hits the game ate, of one skill: how many of those there should be, their damage and when.</summary>
    internal sealed record Gone(int Skill, long Should, long Missing, long Damage, float[] When);
    internal static Loss LossOf(DetailData d)
    {
        var known = HitsLost(d); if (d.Damage <= 0 || d.Given?.Invoke() is not { } x) return known; if (known != null) return known with { Given = x };
        return new(x.Rows[0].Rule.Skill, string.Join(" + ", x.Rows.Select(r => r.Rule.Name)), x.Uses - x.Gone, x.Uses, 0, 0, null, new(), Given: x);
    }
    static Loss HitsLost(DetailData d)
    {
        if (d.Damage <= 0) return null;
        if (d.Charged?.Invoke().FirstOrDefault(x => x.Rule.Lands && x.Times > 0) is { } c) { var (did, should, _, hits, luck) = Lost(c, d); return did == 0 ? null : new(c.Rule.Gives[0], c.Rule.Name, did, should, hits, luck, c, new() { new(c.Rule.Gives[0], should, should - did, hits + luck, d.Eaten?.Invoke(c.At) ?? Array.Empty<float>()) }, Conditions: d.Cuts == null && d.Conditions?.Invoke() is { Sickles: not null } met ? met : null); }
        if (d.Log?.Invoke() is { Length: > 0 } log && Procs.Sum(log) is { Halves.Count: > 0 } p)
        {
            var (own, added) = p.Lost(); long all = p.Halves.Sum(h => 2L * h.Uses);
            return new(p.Rule.Twice[0], StageName(d, p.Rule.Twice[0]), all - p.Missing, all, own, added, null, p.Halves.Select(h => { var s = p.BySkill.GetValueOrDefault(h.Skill); return new Gone(h.Skill, 2L * h.Uses, h.Missing, s.Hits > 0 ? (long)((double)h.Missing * (s.Own + s.Added) / s.Hits) : 0, h.When); }).ToList(), Conditions: d.Conditions?.Invoke() is { Uses: not null } met ? met : null);
        }
        if (d.Echo?.Invoke() is { } e) { long all = e.Parts.Sum(x => (long)x.Should); return new(e.Rule.Echo, Named(d, e.Rule.Echo), all - e.Missing, all, e.Lost, 0, null, e.Parts.Select(x => new Gone(x.Skill, x.Should, x.Missing, x.Lost, x.When)).ToList(), e); }
        return CutLoss(d) ?? WaveLoss(d);
    }
    /// <summary>A skill's name without what goes in brackets.</summary>
    internal static string Named(DetailData d, int id) => System.Text.RegularExpressions.Regex.Replace(d.Names?.SkillName(id, false) ?? "#" + id, @"\s*(\((Talent|Leap|Crash Down)\)|- Scorching Impact)$", "");
    static string StageName(DetailData d, int id) => System.Text.RegularExpressions.Regex.Replace(d.Names?.SkillName(id, false) ?? "#" + id, @"\s*-\s*Stage \d+$", "");

    /// <summary>The damage lost with the hits that reached nobody, and the DPS there would be with them.</summary>
    static UIElement LostCard(DetailData d)
    {
        if (LossOf(d) is not { } loss) return null; if (loss.Only) return GivenCard(d, loss); if (loss.Cuts != null) return CutCard(d, loss);
        var c = loss.Charge; long did = loss.Did, should = loss.Should, hits = loss.Hits, luck = loss.More, missing = should - did, lost = loss.Total;
        const string bad = "#EE6B6B", soft = "#EE9B9B", good = "#5BE08A"; bool clean = missing == 0, none = lost == 0; double gain = (double)lost / d.Damage;
        var s = new StackPanel();
        // Title, and the damage lost at the right.
        var head = new Grid(); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; title.Children.Add(Icon(d.Names?.SkillIcon(loss.Skill) ?? "", loss.Name, 26));
        var names = new StackPanel(); names.Children.Add(Txt(none ? d.Me ? T("No perdiste daño", "No damage lost") : T("No perdió daño", "No damage lost") : d.Me ? T("Daño que perdiste", "Damage you lost") : T("Daño que perdió", "Damage lost"), 14, Styles.Ink, FontWeights.SemiBold));
        names.Children.Add(Txt(loss.Unmet > 0 ? clean ? T("Condiciones que no se cumplieron", "Conditions that were not met") : T("Golpes que faltaron y condiciones que fallaron", "Missing hits and conditions not met") : loss.Echo != null ? clean ? T("Salieron todos sus golpes extra", "Every extra blow came out") : T("Golpes extra que no salieron", "Extra blows that did not come out") : clean ? T($"Pegaron todos: {loss.Name}", $"Every {loss.Name} landed") : c != null ? T($"{loss.Name} que salieron y no pegaron", $"{loss.Name} thrown that hit nobody") : T($"Segundos golpes de {loss.Name} que no salieron", $"Second hits of {loss.Name} that did not come"), 11, Styles.Soft)); title.Children.Add(names); head.Children.Add(title);
        var big = Txt(none ? "0" : "− " + MeterLook.Short(lost), 22, none ? good : bad, FontWeights.Bold, TextAlignment.Right); big.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(big, 1); head.Children.Add(big); s.Children.Add(head);
        // The DPS there was, an arrow, and the DPS without losing them.
        if (!none)
        {
            var g = new Grid { Margin = new Thickness(0, 10, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            Border Side(string name, string value, string color, string more)
            {
                var b = new StackPanel(); b.Children.Add(Txt(name, 10.5, Styles.Soft)); var l = new StackPanel { Orientation = Orientation.Horizontal }; l.Children.Add(Txt(value, 19, color, FontWeights.Bold));
                if (more != "") l.Children.Add(new Border { Background = Hex(good, .16), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(9, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Txt(more, 11, good, FontWeights.SemiBold) });
                b.Children.Add(l); return new Border { Child = b, Background = Hex("#FFFFFF", .05), CornerRadius = new CornerRadius(7), Padding = new Thickness(11, 7, 11, 8) };
            }
            g.Children.Add(Side(d.Me ? T("Tu DPS", "Your DPS") : T("Su DPS", "Their DPS"), MeterLook.Short(d.Dps), Styles.Ink, ""));
            var arrow = new TextBlock { Text = "\uE72A", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 13, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(arrow, 1); g.Children.Add(arrow);
            var then = Side(T("Sin perder nada", "Losing nothing"), "≈ " + MeterLook.Short((long)(d.Dps * (1 + gain))), good, $"+{Pct(gain)}"); Grid.SetColumn(then, 2); g.Children.Add(then); s.Children.Add(g);
        }
        // What the game ate and what the conditions took, each with its own: the first is not up to the player.
        if (loss.Conditions != null)
        {
            void Part(string what, long much, double top) { var l = Row((Txt(what, 12, Styles.Ink), 0), (Txt(much == 0 ? "0" : "− " + MeterLook.Short(much), 12, much == 0 ? good : soft, FontWeights.SemiBold, TextAlignment.Right), 90)); l.Margin = new Thickness(0, top, 0, 0); s.Children.Add(l); }
            Part(T($"{loss.Name} que se comió el juego", $"{loss.Name} eaten by the game"), hits + luck, 10); Part(T("Condiciones que no se cumplieron", "Conditions that were not met"), loss.Unmet, 3); if (loss.Given is { } ate) Part(T("Buffs que se comió el juego", "Buffs the game ate"), ate.Damage, 3);
        }
        // Of the hits thrown, those that landed.
        var bar = new Grid { Height = 9, Margin = new Thickness(0, 11, 0, 5) }; bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(did, GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(missing, GridUnitType.Star) });
        bar.Children.Add(new Border { Background = Hex(good, .85), CornerRadius = clean ? new CornerRadius(4.5) : new CornerRadius(4.5, 0, 0, 4.5) });
        if (!clean) { var red = new Border { Background = Hex(bad, .9), CornerRadius = new CornerRadius(0, 4.5, 4.5, 0), Margin = new Thickness(2, 0, 0, 0) }; Grid.SetColumn(red, 1); bar.Children.Add(red); }
        s.Children.Add(bar);
        s.Children.Add(Row((Txt(T($"{did:N0} pegaron", $"{did:N0} landed"), 11.5, good, FontWeights.SemiBold), 0), (Txt(clean ? "" : T($"{missing:N0} no pegaron · {Pct((double)missing / should)}", $"{missing:N0} missed · {Pct((double)missing / should)}"), 11.5, soft, FontWeights.SemiBold, TextAlignment.Right), 200)));
        if (!clean)
        {
            var from = Txt(T($"Por el golpe {MeterLook.Short(hits)}", $"From the hit {MeterLook.Short(hits)}") + (luck > 0 ? c == null ? T($"  ·  por los Formless Flame Slash que habrían disparado {MeterLook.Short(luck)}", $"  ·  from the Formless Flame Slash they would have set off {MeterLook.Short(luck)}") : T($"  ·  por los Lucky Strike que habrían dado {MeterLook.Short(luck)}", $"  ·  from the Lucky Strikes they would have given {MeterLook.Short(luck)}") : "") + T(".  Calculado con el golpe promedio.", ".  Worked out with the average hit."), 11, Styles.Soft);
            from.TextWrapping = TextWrapping.Wrap; from.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(from);
        }
        // The charges for the next skill: they come with each one thrown, so missing does not lose any; what can be lost is a whole one, ready and not used in time.
        if (!clean)
        {
            s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 11, 0, 8) });
            TextBlock Col(string t, string color, double size = 12) => Txt(t, size, color, size > 11 ? FontWeights.SemiBold : null, TextAlignment.Right);
            s.Children.Add(Row((Txt(T("Lo que se comió el juego", "What the game ate"), 10.5, Styles.Soft), 0), (Col(T("Salieron", "Came out"), Styles.Soft, 10.5), 100), (Col(T("Faltaron", "Missing"), Styles.Soft, 10.5), 80), (Col(T("Daño", "Damage"), Styles.Soft, 10.5), 80)));
            foreach (var h in loss.Rows)
            {
                var l = Row((Txt(c != null ? loss.Name : Named(d, h.Skill), 12, Styles.Ink), 0), (Txt(T($"{h.Should - h.Missing:N0} de {h.Should:N0}", $"{h.Should - h.Missing:N0} of {h.Should:N0}"), 12, Styles.Soft, al: TextAlignment.Right), 100), (Col(h.Missing == 0 ? "0" : h.Missing.ToString("N0"), h.Missing == 0 ? good : soft), 80), (Col(h.Missing == 0 ? "-" : "− " + MeterLook.Short(h.Damage), h.Missing == 0 ? Styles.Soft : soft), 80));
                l.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(l);
                if (h.When.Length == 0) continue;
                // The moments, so they can be found in a video or in the graph.
                var at = h.When.GroupBy(t => MeterLook.Clock(t)).Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key).ToList(); const int most = 24;
                var when = Txt(string.Join("   ", at.Take(most)) + (at.Count > most ? T($"   y {at.Count - most} más", $"   and {at.Count - most} more") : ""), 11, Styles.Soft); when.TextWrapping = TextWrapping.Wrap; when.Margin = new Thickness(0, 2, 0, 3); s.Children.Add(when);
            }
            var why = Txt(T("A veces el juego se come golpes aunque uses bien la habilidad; los jugadores lo achacan al lag del servidor. No es un error de rotación.", "The game sometimes eats hits even when the skill is used well; players put it down to server lag. It is not a rotation mistake."), 11, Styles.Soft); why.TextWrapping = TextWrapping.Wrap; why.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(why);
        }
        if (c != null && d.Charged().FirstOrDefault(x => x.Rule != c.Rule && x.Rule.Sources.SequenceEqual(c.Rule.Gives)) is { } next)
        {
            string name = d.Names?.SkillName(next.Rule.Gives[0], false) ?? next.Rule.Name; int wasted = Charges.Wasted(next.At, d.Casts.Where(x => x.Name == name).Select(x => x.T));
            s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 11, 0, 9) });
            var g = new Grid(); foreach (double w in new[] { 1.0, 1, 1 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
            void Cell(int at, string label, string value, string color) { var b = new StackPanel(); b.Children.Add(Txt(label, 10.5, Styles.Soft)); b.Children.Add(Txt(value, 15, color, FontWeights.Bold)); Grid.SetColumn(b, at); g.Children.Add(b); }
            Cell(0, T($"Cargas de {name}", $"{name} charges"), (next.Total + next.Times).ToString("N0"), Styles.Ink);
            Cell(1, T("Cargas perdidas", "Charges lost"), wasted == 0 ? "0" : (wasted * 21).ToString("N0"), wasted == 0 ? good : bad);
            Cell(2, T($"{name} perdidos", $"{name} lost"), T($"{wasted} de {next.Times}", $"{wasted} of {next.Times}"), wasted == 0 ? good : bad); s.Children.Add(g);
            var why = Txt(wasted == 0 ? T("Los que no pegan también dan su carga.", "Those that miss give their charge too.") : T($"Se cargó otro sin haber tirado el anterior: solo se guarda uno.", "Another got ready before the last one was used: only one is kept."), 11, Styles.Soft); why.TextWrapping = TextWrapping.Wrap; why.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(why);
        }
        GivenRows(s, loss.Given);
        if (loss.Conditions != null) ConditionRows(s, d, loss.Conditions);
        string edge = none ? good : bad;
        return new Border { Child = s, Margin = new Thickness(0, 14, 0, 4), Padding = new Thickness(13, 11, 13, 12), CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), BorderBrush = Hex(edge, .35),
            Background = new LinearGradientBrush(((SolidColorBrush)Hex(edge, .13)).Color, ((SolidColorBrush)Hex(edge, .03)).Color, 0) };
    }

    /// <summary>What it did against what it should have done: the hits it threw are known by the charges they give to the next skill, even when they reach nobody.</summary>
    static UIElement Landed(Charges.Summary c, DetailData d)
    {
        var (did, should, all, hits, luck) = Lost(c, d); long missing = should - did;
        const string bad = "#EE9B9B", good = "#5BE08A";
        var s = new StackPanel(); var top = new UniformGrid4 { Margin = new Thickness(0, 0, 0, 6) };
        void Box(string name, string value, string color) { var b = new StackPanel(); b.Children.Add(Txt(name, 10.5, Styles.Soft)); b.Children.Add(Txt(value, 15, color, FontWeights.Bold)); top.Add(b); }
        Box(d.Me ? T("Hiciste", "You did") : T("Hizo", "Did"), did.ToString("N0"), Styles.Ink); Box(d.Me ? T("Debiste hacer", "Should be") : T("Debió hacer", "Should be"), should.ToString("N0"), Styles.Ink);
        Box(T("Faltaron", "Missing"), missing == 0 ? "0" : $"{missing:N0} · {Pct((double)missing / should)}", missing == 0 ? good : bad);
        Box(T("Daño que faltó", "Damage missed"), missing == 0 || did == 0 ? "-" : "≈ " + MeterLook.Short(hits + luck), missing == 0 ? Styles.Soft : bad);
        s.Children.Add(top);
        long twice = should - c.Times, once = c.Times - twice; // with its buff it throws two, without it one
        void Line(string name, string value, string color) { var l = Row((Txt(name, 12, Styles.Ink), 0), (Txt(value, 12, color, al: TextAlignment.Right), 160)); l.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(l); }
        Line(T("Con Stormflash salen 2", "With Stormflash, 2 come out"), T($"{twice:N0} veces = {twice * 2:N0}", $"{twice:N0}× = {twice * 2:N0}"), Styles.Ink);
        Line(T("Sin Stormflash sale 1", "Without Stormflash, 1 comes out"), T($"{once:N0} veces = {once:N0}", $"{once:N0}× = {once:N0}"), Styles.Ink);
        if (d.Landed != null ? all > did : did > should) s.Children.Add(new TextBlock { Text = d.Landed != null ? T($"Uno que pega a varios enemigos a la vez cuenta una sola vez. Contando a todos fueron {all:N0} golpes.", $"One that reaches several enemies at once counts once. Counting them all, {all:N0} hits.") : T("Pegó a varios enemigos a la vez, por eso hay más golpes que salidas.", "It hit several enemies at once, so there are more hits than times it came out."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        return new Border { Child = s, Background = Hex("#FFFFFF", .04), CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 7, 9, 8), Margin = new Thickness(0, 2, 0, 8) };
    }

    /// <summary>For one skill: how often its hits set the blow off, what that added, and the hits it lost.</summary>
    static UIElement SetOff(Procs.Summary c, Procs.Source m, DetailData d)
    {
        const string good = "#5BE08A", bad = "#EE9B9B"; var s = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(d.Names?.SkillIcon(c.Rule.Stages[0]) ?? "", c.Rule.Name, 20)); head.Children.Add(Txt(T($"Dispara {c.Rule.Name}", $"Sets off {c.Rule.Name}"), 13, Styles.Ink, FontWeights.SemiBold)); s.Children.Add(head);
        var top = new UniformGrid4 { Margin = new Thickness(0, 7, 0, 0) }; void Box(string name, string value, string color) { var b = new StackPanel(); b.Children.Add(Txt(name, 10.5, Styles.Soft)); b.Children.Add(Txt(value, 14, color, FontWeights.Bold)); top.Add(b); }
        Box(T("Lo disparó", "Set it off"), T($"{m.Fired:N0} de {m.Hits:N0}", $"{m.Fired:N0} of {m.Hits:N0}"), good); Box("%", Pct((double)m.Fired / Math.Max(1, m.Hits)), Styles.Ink);
        Box(T("Daño que sumó", "Damage added"), MeterLook.Short(m.Added), Styles.Ink); Box(T("Con su daño propio", "With its own damage"), $"{MeterLook.Short(m.Own + m.Added)} · {Pct((double)(m.Own + m.Added) / Math.Max(1, d.Damage))}", Styles.Ink); s.Children.Add(top);
        if (c.Halves.FirstOrDefault(h => h.Skill == m.Skill) is { Uses: > 0 } h2)
        {
            s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 9, 0, 6) });
            s.Children.Add(Row((Txt(T($"Segundos golpes que no salieron, en {h2.Uses:N0} usos", $"Second hits that did not come, in {h2.Uses:N0} uses"), 12, Styles.Ink), 0), (Txt(h2.Missing.ToString("N0"), 12, h2.Missing == 0 ? good : bad, FontWeights.SemiBold, TextAlignment.Right), 80)));
        }
        return new Border { Child = s, Background = Hex("#FFFFFF", .035), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(6, 4, 6, 6) };
    }

    /// <summary>A blow other hits set off: how many, with how many blades, and what each skill got from it.</summary>
    static UIElement ProcCard(Procs.Summary c, DetailData d)
    {
        const string good = "#5BE08A", bad = "#EE9B9B"; var s = new StackPanel(); string Named(int id) => System.Text.RegularExpressions.Regex.Replace(d.Names?.SkillName(id, false) ?? "#" + id, @"\s*-\s*Stage \d+$", "");
        var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(d.Names?.SkillIcon(c.Rule.Stages[0]) ?? "", c.Rule.Name, 20)); head.Children.Add(Txt(c.Rule.Name, 13, Styles.Ink, FontWeights.SemiBold));
        var times = Txt(T($"salió {c.Fired:N0} veces  ·  cada {d.Seconds / c.Fired:0.0} s", $"came out {c.Fired:N0}×  ·  every {d.Seconds / c.Fired:0.0} s"), 12, good, FontWeights.SemiBold); times.Margin = new Thickness(10, 0, 0, 0); times.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(times); s.Children.Add(head);
        s.Children.Add(new TextBlock { Text = T(c.Rule.HowEs, c.Rule.HowEn), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 6) });
        var top = new UniformGrid4(); void Box(string name, string value, string color) { var b = new StackPanel(); b.Children.Add(Txt(name, 10.5, Styles.Soft)); b.Children.Add(Txt(value, 15, color, FontWeights.Bold)); top.Add(b); }
        Box(d.Me ? T("De tu daño", "Of your damage") : T("De su daño", "Of their damage"), Pct((double)c.Damage / Math.Max(1, d.Damage)), Styles.Ink);
        for (int i = 0; i < 3; i++) Box(T(i == 0 ? "Con 1 golpe" : $"Con {i + 1} golpes", i == 0 ? "With 1 hit" : $"With {i + 1} hits"), $"{c.ByStage[i]:N0} · {(double)c.ByStage[i] / c.Fired * 100:0}%", Styles.Ink);
        s.Children.Add(new Border { Child = top, Background = Hex("#FFFFFF", .04), CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 7, 9, 8), Margin = new Thickness(0, 0, 0, 7) });
        TextBlock Cell(string t, string color, double size = 12, FontWeight? w = null) => Txt(t, size, color, w, TextAlignment.Right);
        s.Children.Add(Row((Txt(T("Lo disparó", "Set off by"), 10.5, Styles.Soft), 0), (Cell(T("Golpes", "Hits"), Styles.Soft, 10.5), 58), (Cell(T("Dispararon", "Set it off"), Styles.Soft, 10.5), 72), (Cell("%", Styles.Soft, 10.5), 52), (Cell(T("Daño propio", "Own damage"), Styles.Soft, 10.5), 82), (Cell(T("Daño que sumó", "Damage added"), Styles.Soft, 10.5), 96)));
        foreach (var f in c.From)
        {
            var line = Row((Txt(Named(f.Skill), 12, Styles.Ink), 0), (Cell(f.Hits.ToString("N0"), Styles.Ink), 58), (Cell(f.Fired.ToString("N0"), good, 12, FontWeights.SemiBold), 72), (Cell($"{(double)f.Fired / f.Hits * 100:0}%", Styles.Soft), 52), (Cell(MeterLook.Short(f.Own), Styles.Soft), 82), (Cell(MeterLook.Short(f.Added), Styles.Ink, 12, FontWeights.SemiBold), 96));
            line.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(line);
        }
        // What may be lost: blades that did not come.
        s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 9, 0, 6) });
        void Line(string name, string value, string color) { var l = Row((Txt(name, 12, Styles.Ink), 0), (Txt(value, 12, color, FontWeights.SemiBold, TextAlignment.Right), 160)); l.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(l); }
        Line(T("Golpes que no llegaron", "Hits that did not come"), c.Short == 0 ? "0" : T($"{c.Short:N0} de {c.Blades + c.Short:N0}", $"{c.Short:N0} of {c.Blades + c.Short:N0}"), c.Short == 0 ? good : bad);
        return new Border { Child = s, Background = Hex("#FFFFFF", .035), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 0, 0, 8) };
    }

    /// <summary>A blow that repeats the strong hit of another: how many came out, those that did not, and which skill before makes it hit hardest.</summary>
    static Border EchoCard(Echoes.Summary c, DetailData d)
    {
        const string good = "#5BE08A", bad = "#EE9B9B"; var s = new StackPanel(); string name = Named(d, c.Rule.Echo), strong = Named(d, c.Rule.Strong); int gone = c.Should - c.Fired;
        var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Icon(d.Names?.SkillIcon(c.Rule.Strong) ?? "", name, 20)); head.Children.Add(Txt(name, 13, Styles.Ink, FontWeights.SemiBold));
        var times = Txt(T($"salió {c.Fired:N0} veces  ·  cada {d.Seconds / Math.Max(1, c.Fired):0.0} s", $"came out {c.Fired:N0}×  ·  every {d.Seconds / Math.Max(1, c.Fired):0.0} s"), 12, good, FontWeights.SemiBold); times.Margin = new Thickness(10, 0, 0, 0); times.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(times); s.Children.Add(head);
        s.Children.Add(new TextBlock { Text = T(c.Rule.HowEs, c.Rule.HowEn), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 6) });
        var top = new UniformGrid4(); void Box(string n, string value, string color) { var b = new StackPanel(); b.Children.Add(Txt(n, 10.5, Styles.Soft)); b.Children.Add(Txt(value, 15, color, FontWeights.Bold)); top.Add(b); }
        Box(d.Me ? T("De tu daño", "Of your damage") : T("De su daño", "Of their damage"), Pct((double)c.Damage / Math.Max(1, d.Damage)), Styles.Ink); Box(T("Debió salir", "Should be"), c.Should.ToString("N0"), Styles.Ink);
        Box(T("Faltaron", "Missing"), gone == 0 ? "0" : $"{gone:N0} · {Pct((double)gone / c.Should)}", gone == 0 ? good : bad); Box(T("Daño que faltó", "Damage missing"), gone == 0 ? "0" : "≈ " + MeterLook.Short(c.Parts[0].Lost), gone == 0 ? good : bad);
        s.Children.Add(new Border { Child = top, Background = Hex("#FFFFFF", .04), CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 7, 9, 8), Margin = new Thickness(0, 0, 0, 7) });
        TextBlock Cell(string t, string color, double size = 12, FontWeight? w = null) => Txt(t, size, color, w, TextAlignment.Right);
        if (c.Before.Any(b => b.Skill != 0))
        {
            s.Children.Add(Row((Txt(T($"{strong} usado justo después de", $"{strong} used right after"), 10.5, Styles.Soft), 0), (Cell(T("Veces", "Times"), Styles.Soft, 10.5), 60), (Cell(T("Golpe fuerte", "Strong hit"), Styles.Soft, 10.5), 96), (Cell(T("Con su copia", "With its repeat"), Styles.Soft, 10.5), 100)));
            foreach (var b in c.Before)
            {
                var line = Row((Txt(b.Skill == 0 ? T("Sin identificar", "Not known") : Named(d, b.Skill), 12, b.Skill == 0 ? Styles.Soft : Styles.Ink), 0), (Cell(b.Times.ToString("N0"), Styles.Soft), 60), (Cell(MeterLook.Short(b.Own / b.Times), Styles.Ink), 96), (Cell(MeterLook.Short((b.Own + b.Added) / b.Times), good, 12, FontWeights.SemiBold), 100));
                line.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(line);
            }
        }
        if (c.Parts.Count > 1)
        {
            s.Children.Add(new Border { Height = 1, Background = Hex("#FFFFFF", .08), Margin = new Thickness(0, 9, 0, 6) });
            foreach (var x in c.Parts.Skip(1)) { var l = Row((Txt(T($"{Named(d, x.Skill)}: sale una con cada uso", $"{Named(d, x.Skill)}: one with each use"), 12, Styles.Ink), 0), (Txt(T($"{x.Should - x.Missing:N0} de {x.Should:N0}", $"{x.Should - x.Missing:N0} of {x.Should:N0}"), 12, x.Missing == 0 ? good : bad, FontWeights.SemiBold, TextAlignment.Right), 110)); l.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(l); }
        }
        return new Border { Child = s, Background = Hex("#FFFFFF", .035), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 0, 0, 8) };
    }

    /// <summary>The skills that are pressed: without the blows that come out by themselves.</summary>
    internal static List<(string Icon, string Name, float T)> Uses(DetailData d, Echoes.Summary echo, Procs.Summary proc)
    {
        var alone = (echo?.Rule.Alone ?? Array.Empty<int>()).Concat(proc == null ? Array.Empty<int>() : proc.Rule.Stages.Concat(proc.Rule.Alone)).Select(id => d.Names?.SkillName(id, false)).ToHashSet();
        return alone.Count == 0 ? d.Casts : d.Casts.Where(x => !alone.Contains(x.Name)).ToList();
    }

    void Rotation(StackPanel p, DetailData d)
    {
        if (d.Charged != null) foreach (var c in d.Charged()) p.Children.Add(ChargeCard(c, d));
        var echo = d.Echo?.Invoke(); var proc = d.Log?.Invoke() is { Length: > 0 } log ? Procs.Sum(log) : null;
        CycleCards(p, d);
        if (echo != null) p.Children.Add(EchoCard(echo, d));
        if (proc is { Known: true }) p.Children.Add(ProcCard(proc, d));
        var casts = Uses(d, echo, proc);
        var w = new WrapPanel();
        // Between uses, the dead time: more than 2 s without using anything shows as a gray block with the seconds lost.
        double lost = 0; float prev = -1;
        foreach (var c in casts)
        {
            if (prev >= 0 && c.T - prev > 2)
            {
                double gap = c.T - prev - 1; lost += gap;
                w.Children.Add(new Border { Height = 28, MinWidth = 28, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(5, 0, 5, 0), CornerRadius = new CornerRadius(4), Background = Hex("#EE6B6B", .14), BorderBrush = Hex("#EE6B6B", .45), BorderThickness = new Thickness(1), ToolTip = T("Tiempo sin usar nada", "Time without using anything"), Child = Txt($"+{gap:0.0}s", 10.5, "#EE9B9B", FontWeights.SemiBold, TextAlignment.Center) });
            }
            prev = c.T;
            var i = Icon(c.Icon, c.Name, 28); ((FrameworkElement)i).Margin = new Thickness(0, 0, 4, 4); ((FrameworkElement)i).ToolTip = $"{MeterLook.Clock(c.T)}  {c.Name}"; w.Children.Add(i);
        }
        if (casts.Count > 0) p.Children.Add(new TextBlock { Text = T($"{casts.Count} usos · tiempo muerto {MeterLook.Clock(lost)} ({lost / Math.Max(1, d.Seconds) * 100:0}%)", $"{casts.Count} uses · dead time {MeterLook.Clock(lost)} ({lost / Math.Max(1, d.Seconds) * 100:0}%)"), FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 6) });
        if (casts.Count == 0) w.Children.Add(Txt(T("Sin usos todavía", "No uses yet"), 12, Styles.Soft));
        p.Children.Add(w);
    }
}

/// <summary>A row of equal cells (four by default).</summary>
public sealed class UniformGrid4 : System.Windows.Controls.Primitives.UniformGrid
{
    public UniformGrid4(int columns = 4) { Columns = columns; }
    public void Add(UIElement e) => Children.Add(e);
}

/// <summary>
/// The DPS second by second (an average of 5 s), with the average as a line. Under it, the moment the pointer is on: its DPS and what hit in those 5 s
/// (for other players, whose hits are not kept, what they used). Without the pointer, the best moment. It is the same one from one refresh to the next, so the pointer is not lost.
/// </summary>
public sealed class DpsGraph : FrameworkElement
{
    const double Plot = 170, Line = 22; const int Span = 5, Most = 6;
    double[] series = Array.Empty<double>(); Color color; Meter.HitMark[] log = Array.Empty<Meter.HitMark>(); DetailData data; double pointer = -1;
    public DpsGraph()
    {
        MouseMove += (_, e) => { var p = e.GetPosition(this); Point(p.Y <= Plot ? p.X : -1); };
        // A refresh takes it out and puts it back: only a pointer that is really away counts.
        MouseLeave += (_, _) => Dispatcher.BeginInvoke(() => { if (!IsMouseOver) Point(-1); }, System.Windows.Threading.DispatcherPriority.Input);
    }
    internal void Point(double x) { if (x == pointer) return; pointer = x; InvalidateVisual(); }
    public void Show(DetailData d, Color c)
    {
        if (data != null && data.Uuid != d.Uuid) pointer = -1;
        data = d; color = c; series = Smooth(d.Series, Span); log = d.Log?.Invoke() ?? Array.Empty<Meter.HitMark>();
        Height = Plot + 14 + 24 + Most * Line; InvalidateVisual();
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);

    /// <summary>The second being looked at.</summary>
    int Moment(double left, double w) => pointer >= 0 ? (int)Math.Round(Math.Clamp((pointer - left) / Math.Max(1, w - left), 0, 1) * (series.Length - 1)) : Array.IndexOf(series, series.Max());

    void DrawMoment(DrawingContext d, int at, double w, double dpi)
    {
        SolidColorBrush B(string c, byte a = 255) { var x = Styles.Parse(c); var b = new SolidColorBrush(Color.FromArgb(a, x.R, x.G, x.B)); b.Freeze(); return b; }
        var ink = B(Styles.Ink); var soft = B(Styles.Soft); double y = Plot + 10;
        FormattedText F(string s, double size, Brush b, bool strong = false, double room = 0) { var t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, strong ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, dpi); if (room > 0) { t.MaxTextWidth = room; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; } return t; }
        double Put(FormattedText t, double x, double top, double h, bool right = false) { d.DrawText(t, new Point(right ? x - t.Width : x, top + (h - t.Height) / 2)); return t.Width; }
        int from = Math.Max(0, at - Span + 1);
        d.DrawRoundedRectangle(B("#FFFFFF", 11), null, new Rect(0, y, w, Height - y), 7, 7);
        double tx = 10; tx += Put(F($"{MeterLook.Clock(from)} – {MeterLook.Clock(at)}", 12.5, ink, true), tx, y + 3, 20) + 10; tx += Put(F(MeterLook.Short(series[at]) + " DPS", 12.5, B(Styles.Accent), true), tx, y + 3, 20) + 10;
        Put(F(pointer >= 0 ? T($"{MeterLook.Short(data.Series.Skip(from).Take(at - from + 1).Sum())} de daño", $"{MeterLook.Short(data.Series.Skip(from).Take(at - from + 1).Sum())} damage") : T("mejor momento · pasa el cursor por la gráfica", "best moment · move over the graph"), 11.5, soft, false, Math.Max(20, w - tx - 10)), tx, y + 3, 20);
        y += 26;
        if (log.Length > 0)
        {
            var here = log.Where(h => h.At >= from && h.At < at + 1).GroupBy(h => (h.Skill, h.Buff)).Select(g => (g.Key.Skill, g.Key.Buff, Sum: g.Sum(h => (long)h.Value), N: g.Count(), Crit: g.Count(h => h.Crit), Lucky: g.Count(h => h.Lucky))).OrderByDescending(g => g.Sum).ToList();
            if (here.Count == 0) { Put(F(T("Ningún golpe en esos segundos.", "No hits in those seconds."), 11.5, soft), 10, y, Line); return; }
            long all = Math.Max(1, here.Sum(g => g.Sum)), top = Math.Max(1, here[0].Sum); int shown = here.Count > Most ? Most - 1 : here.Count;
            for (int i = 0; i < shown; i++, y += Line)
            {
                var g = here[i]; d.DrawRoundedRectangle(B(Styles.Accent, 30), null, new Rect(6, y + 1, Math.Max(2, (w - 12) * g.Sum / top), Line - 3), 3, 3);
                if (IconStore.Get(data.Names?.SkillIcon(g.Skill) ?? "") is { } pic) d.DrawImage(pic, new Rect(10, y + 2, 16, 16));
                Put(F($"{100.0 * g.Sum / all:0}%", 11.5, soft), w - 12, y, Line - 1, true); Put(F(MeterLook.Short(g.Sum), 12, ink, true), w - 48, y, Line - 1, true);
                // How many hits, and how many of them critical and lucky, each in its color.
                double x = w - 108; void Say(string s, string c) { x -= Put(F(s, 11, B(c)), x, y, Line - 1, true) + 8; }
                if (g.Lucky > 0) Say(T($"{g.Lucky} suerte", $"{g.Lucky} lucky"), "#5BE08A"); if (g.Crit > 0) Say(T($"{g.Crit} crít.", $"{g.Crit} crit"), "#FF7A5C"); Say(g.N == 1 ? T("1 golpe", "1 hit") : T($"{g.N} golpes", $"{g.N} hits"), Styles.Soft);
                Put(F(data.Names?.SkillName(g.Skill, g.Buff) ?? "", 12, ink, false, Math.Max(30, x - 36)), 32, y, Line - 1);
            }
            if (shown < here.Count) Put(F(T($"y {here.Count - shown} más · {MeterLook.Short(here.Skip(shown).Sum(g => g.Sum))}", $"and {here.Count - shown} more · {MeterLook.Short(here.Skip(shown).Sum(g => g.Sum))}"), 11.5, soft), 32, y, Line - 1);
            return;
        }
        var used = data.Casts.Where(c => c.T >= from && c.T < at + 1).ToList();
        if (used.Count == 0) { Put(F(T("Sin habilidades nuevas en esos segundos.", "No new skills in those seconds."), 11.5, soft), 10, y, Line); return; }
        foreach (var c in used.Take(Most))
        {
            if (IconStore.Get(c.Icon) is { } pic) d.DrawImage(pic, new Rect(10, y + 2, 16, 16));
            Put(F(MeterLook.Clock(c.T), 11.5, soft), w - 12, y, Line - 1, true); Put(F(T("usó ", "used ") + c.Name, 12, ink, false, w - 90), 32, y, Line - 1); y += Line;
        }
    }
    static string T(string es, string en) => LalaOverlay.Language.T(es, en);
    internal static double[] Smooth(double[] s, int w)
    {
        var r = new double[s.Length]; double sum = 0;
        for (int i = 0; i < s.Length; i++) { sum += s[i]; if (i >= w) sum -= s[i - w]; r[i] = sum / Math.Min(i + 1, w); }
        return r;
    }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = Plot, left = 38, bottom = 16;
        var soft = new SolidColorBrush(Styles.Parse(Styles.Soft)); soft.Freeze();
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Small(string s) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9.5, soft, dpi);
        if (series.Length < 2) { d.DrawText(Small(T("Sin datos todavía", "No data yet")), new Point(left, h / 2)); return; }
        double max = Math.Max(1, series.Max()) * 1.1, avg = series.Average();
        var grid = new Pen(new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), 1); grid.Freeze();
        for (int i = 0; i <= 3; i++)
        {
            double y = (h - bottom) * i / 3;
            d.DrawLine(grid, new Point(left, y), new Point(w, y));
            var t = Small(MeterLook.Short(max * (3 - i) / 3)); d.DrawText(t, new Point(left - t.Width - 4, Math.Max(0, y - t.Height / 2)));
        }
        double X(int i) => left + (w - left) * i / (series.Length - 1);
        double Y(double v) => (h - bottom) * (1 - v / max);
        var line = new StreamGeometry(); var area = new StreamGeometry();
        using (var g = line.Open()) { g.BeginFigure(new Point(X(0), Y(series[0])), false, false); for (int i = 1; i < series.Length; i++) g.LineTo(new Point(X(i), Y(series[i])), true, true); }
        using (var g = area.Open()) { g.BeginFigure(new Point(X(0), h - bottom), true, true); for (int i = 0; i < series.Length; i++) g.LineTo(new Point(X(i), Y(series[i])), true, true); g.LineTo(new Point(X(series.Length - 1), h - bottom), true, true); }
        line.Freeze(); area.Freeze();
        var fill = new LinearGradientBrush(Color.FromArgb(110, color.R, color.G, color.B), Color.FromArgb(10, color.R, color.G, color.B), 90); fill.Freeze();
        d.DrawGeometry(fill, null, area);
        d.DrawGeometry(null, new Pen(new SolidColorBrush(color), 1.6), line);
        var dash = new Pen(new SolidColorBrush(Styles.Parse(Styles.Accent)), 1) { DashStyle = DashStyles.Dash }; dash.Freeze();
        d.DrawLine(dash, new Point(left, Y(avg)), new Point(w, Y(avg)));
        var a = Small(T("promedio ", "average ") + MeterLook.Short(avg)); d.DrawText(a, new Point(w - a.Width, Math.Max(0, Y(avg) - a.Height - 1)));
        for (int i = 0; i <= 4; i++) { int s = (series.Length - 1) * i / 4; var t = Small(MeterLook.Clock(s)); d.DrawText(t, new Point(Math.Min(w - t.Width, Math.Max(left, X(s) - t.Width / 2)), h - bottom + 2)); }
        // The moment being looked at.
        int at = Moment(left, w); var mark = new SolidColorBrush(Color.FromArgb((byte)(pointer >= 0 ? 200 : 90), 255, 255, 255)); mark.Freeze();
        int first = Math.Max(0, at - Span + 1); d.DrawRectangle(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)), null, new Rect(X(first), 0, Math.Max(1, X(at) - X(first)), h - bottom));
        d.DrawLine(new Pen(mark, 1), new Point(X(at), 0), new Point(X(at), h - bottom)); d.DrawEllipse(Brushes.White, new Pen(new SolidColorBrush(color), 2), new Point(X(at), Y(series[at])), 4, 4);
        DrawMoment(d, at, w, dpi);
    }
}
