using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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
    public readonly List<(string Name, long Amount)> Wounds = new();
    public readonly List<(string Icon, string Name, float T)> Casts = new();
    public readonly List<(string Icon, string Name, int Tier, long Damage, double Left)> Imagines = new();
    public double[] Series = Array.Empty<double>();
    /// <summary>Gear as the game sends it (slot, name, level, quality); GearOnly: a player seen but not in this fight.</summary>
    public readonly List<(int Slot, string Name, int Gs, int Quality, string Basic, string Advanced)> Gear = new();
    public bool GearOnly;
    public long Level, SeasonLevel;
    /// <summary>Your own build: exact values, and per slot the refine, perfection, reforged and special stats and the sigil; the emblem's factors.</summary>
    public bool ExactGear;
    public readonly Dictionary<int, (int Refine, int Perfection, int MaxPerfection, string Reforged, string Special, string Sigil)> Extra = new();
    public readonly List<string> Emblem = new();
    public readonly List<(string Name, string Value, string Color)> MyStats = new();

    public static DetailData Sample()
    {
        var d = new DetailData { Name = "Lala", Class = 1, Rank = 1, Power = 78410, Season = 4576, Me = true, Seconds = 222, Damage = 13_600_000, Dps = 61300, Share = .29, Active = .91, Hits = 1420, Crits = 610, Lucky = 380, LuckyDamage = 1_900_000, Max = 420_000, Kills = 3, Taken = 240_767, TakenHits = 51, TakenMax = 34_460, TakenCrits = 6, Blocks = 4, Shield = 18_200, Healed = 96_000, Deaths = 0 };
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
public sealed class MeterDetail : Border
{
    public Action Closed;
    public int Tab, OpenSkill;
    /// <summary>How tall the list can get before it scrolls (a normal window lets it grow).</summary>
    public double ListHeight = 330;
    ScrollViewer scroller; long scrolledUuid = -1; int scrolledTab = -1;
    public DetailData Last => last;
    readonly StackPanel body = new();
    DetailData last;

    static Brush Hex(string h, double a = 1) { var c = Styles.Parse(h); c.A = (byte)(255 * a); var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static TextBlock Txt(string s, double size, string color, FontWeight? w = null, TextAlignment al = TextAlignment.Left) => new() { Text = s, FontSize = size, Foreground = Hex(color), FontWeight = w ?? FontWeights.Normal, TextAlignment = al, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    static string Pct(double v) => (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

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
        who.Children.Add(line);
        string cls = App.Classes.FirstOrDefault(x => x.Id == d.Class).Name ?? "?";
        var sub = new TextBlock { FontSize = 11.5, Foreground = Hex(Styles.Soft) };
        sub.Inlines.Add((d.Rank > 0 ? $"#{d.Rank} · " : "") + cls + (d.Level > 0 ? T($" · Nv. {d.Level}", $" · Lv. {d.Level}") + (d.SeasonLevel > 0 ? $" (+{d.SeasonLevel})" : "") : "") + (d.Power > 0 ? $" · {"Ability Score"} {d.Power:N0}" : "") + (d.Season > 0 ? $" · {"Oath Strength"} {d.Season:N0}" : ""));
        if (d.Deaths > 0) sub.Inlines.Add(new System.Windows.Documents.Run($" · {T("MUERTES", "DEATHS")} {d.Deaths}") { Foreground = Hex("#EE6B6B"), FontWeight = FontWeights.Bold });
        who.Children.Add(sub); head.Children.Add(who);
        var x = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(5), Cursor = Cursors.Hand, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Hex(Styles.Soft), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        x.MouseEnter += (_, _) => x.Background = Hex("#2A2C31"); x.MouseLeave += (_, _) => x.Background = Brushes.Transparent; x.MouseLeftButtonDown += (_, e) => { e.Handled = true; Closed?.Invoke(); };
        Grid.SetColumn(x, 2); head.Children.Add(x);
        body.Children.Add(head);

        // Four numbers (not for a player only seen around).
        if (!d.GearOnly) {
        var cards = new UniformGrid4(); cards.Margin = new Thickness(0, 12, 0, 10);
        foreach (var (n, v, col) in new[] { ("DPS", MeterLook.Short(d.Dps), Styles.Ink), (T("Daño", "Damage"), MeterLook.Short(d.Damage), Styles.Ink), (T("Aporte", "Share"), Pct(d.Share), Styles.Ink), (T("Activo", "Active"), Pct(d.Active), Styles.Ink) })
        {
            var s = new StackPanel(); s.Children.Add(Txt(n, 10.5, Styles.Soft)); s.Children.Add(Txt(v, 17, col, FontWeights.Bold));
            cards.Add(new Border { Child = s, Background = Hex("#FFFFFF", .045), CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 6, 9, 7), Margin = new Thickness(0, 0, 6, 0) });
        }
        body.Children.Add(cards);
        } else body.Children.Add(new Border { Height = 10 });

        // Tabs.
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        string[] names = { T("Habilidades", "Skills"), T("Gráfica", "Graph"), T("Golpes", "Hits"), T("Defensa", "Defense"), T("Rotación", "Rotation"), T("Equipo", "Gear") };
        if (d.GearOnly) Tab = 5;
        for (int i = 0; i < names.Length; i++)
        {
            if (d.GearOnly && i != 5) continue;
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
            case 1: content.Children.Add(Txt(T($"DPS en pelea {MeterLook.Short(d.Dps)} · DPS activo {MeterLook.Short(d.Damage / Math.Max(1, d.Active * d.Seconds))}", $"Fight DPS {MeterLook.Short(d.Dps)} · active DPS {MeterLook.Short(d.Damage / Math.Max(1, d.Active * d.Seconds))}"), 11.5, Styles.Soft)); content.Children.Add(new DpsGraph(d.Series, c) { Height = 170, Margin = new Thickness(0, 4, 0, 4) }); Imagines(content, d); break;
            case 2: Hits(content, d); break;
            case 3: Defense(content, d); break;
            default: Rotation(content, d); break;
        }
    }

    static Grid Row(params (UIElement E, double W)[] cols)
    {
        var g = new Grid();
        foreach (var (e, w) in cols) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); Grid.SetColumn(e, g.Children.Count); g.Children.Add(e); }
        return g;
    }
    static UIElement Icon(string icon, string name, double size)
    {
        var g = new Grid { Width = size, Height = size, Margin = new Thickness(0, 0, 7, 0) };
        g.Children.Add(new Border { Background = Hex("#2A2C31"), CornerRadius = new CornerRadius(4) });
        if (IconStore.Get(icon) is { } pic) g.Children.Add(new Image { Source = pic, Stretch = Stretch.UniformToFill, Clip = new RectangleGeometry(new Rect(0, 0, size, size), 4, 4) });
        else g.Children.Add(Txt(Initials(name), size * .36, "#C9D7FF", FontWeights.Bold, TextAlignment.Center)); // letters only when there is no picture
        return g;
    }

    void Skills(StackPanel p, DetailData d)
    {
        p.Children.Add(Row((Txt(T("Habilidad", "Skill"), 10.5, Styles.Soft), 0), (Txt(T("Daño", "Damage"), 10.5, Styles.Soft, al: TextAlignment.Right), 64), (Txt("DPS", 10.5, Styles.Soft, al: TextAlignment.Right), 56), (Txt(T("Crítico", "Crit"), 10.5, Styles.Soft, al: TextAlignment.Right), 50)));
        long top = Math.Max(1, d.Skills.Count > 0 ? d.Skills.Max(s => Math.Max(s.Damage, s.Heal)) : 1);
        foreach (var s in d.Skills)
        {
            long v = s.Damage > 0 ? s.Damage : s.Heal;
            var name = new StackPanel { Orientation = Orientation.Horizontal }; name.Children.Add(Icon(s.Icon, s.Name, 22)); name.Children.Add(Txt(s.Name, 12, s.Damage > 0 ? Styles.Ink : "#5BE08A"));
            var r = Row((name, 0), (Txt(MeterLook.Short(v), 12, Styles.Ink, FontWeights.SemiBold, TextAlignment.Right), 64), (Txt(MeterLook.Short(v / Math.Max(1, d.Seconds)), 12, Styles.Soft, al: TextAlignment.Right), 56), (Txt(s.Hits > 0 ? Pct((double)s.Crits / s.Hits) : "-", 12, Styles.Soft, al: TextAlignment.Right), 50));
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
    }

    /// <summary>The numbers of one skill, under its row when it is clicked.</summary>
    UIElement SkillCard((int Id, string Name, string Icon, long Damage, long Heal, long Hits, long Crits, long Lucky, long Max) s, DetailData d)
    {
        long v = s.Damage > 0 ? s.Damage : s.Heal;
        var g = new UniformGrid4();
        void Add(string name, string value) { var c = new StackPanel { Margin = new Thickness(6, 4, 6, 4) }; c.Children.Add(Txt(name, 10.5, Styles.Soft)); c.Children.Add(Txt(value, 13, Styles.Ink, FontWeights.SemiBold)); g.Add(c); }
        Add(T("Golpes", "Hits"), s.Hits.ToString("N0"));
        Add(T("Crítico", "Crit"), s.Hits > 0 ? Pct((double)s.Crits / s.Hits) : "-");
        Add(T("Suerte", "Lucky"), s.Hits > 0 ? Pct((double)s.Lucky / s.Hits) : "-");
        Add(T("Máximo", "Max"), MeterLook.Short(s.Max));
        Add(T("Promedio", "Average"), s.Hits > 0 ? MeterLook.Short((double)v / s.Hits) : "-");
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
                foreach (var h in x.Top)
                {
                    var line = new Grid { Margin = new Thickness(0, 3, 0, 0) };
                    line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) }); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    line.Children.Add(Txt($"{(int)h.At / 60}:{(int)h.At % 60:00}", 11.5, Styles.Soft));
                    var tags = new StackPanel { Orientation = Orientation.Horizontal }; Grid.SetColumn(tags, 1);
                    if (h.Crit) tags.Children.Add(Tag(T("CRÍTICO", "CRIT"), "#FF7A5C"));
                    if (h.Lucky) tags.Children.Add(Tag(T("SUERTE", "LUCKY"), "#5BE08A"));
                    if (!h.Crit && !h.Lucky) tags.Children.Add(Txt(T("normal", "normal"), 11, Styles.Soft));
                    var val = Txt(h.Value.ToString("N0"), 12.5, h.Crit ? "#FF7A5C" : Styles.Ink, FontWeights.SemiBold); Grid.SetColumn(val, 2);
                    line.Children.Add(tags); line.Children.Add(val); top.Children.Add(line);
                }
                all.Children.Add(top);
            }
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

    static string StatName(string n) => n switch
    {
        "Crit" => T("Crítico", "Crit"), "Haste" => T("Celeridad", "Haste"), "Luck" => T("Suerte", "Luck"), "Mastery" => T("Maestría", "Mastery"), "Versatility" => T("Versatilidad", "Versatility"),
        "Agility" => T("Agilidad", "Agility"), "Strength" => T("Fuerza", "Strength"), "Intellect" => T("Intelecto", "Intellect"), "Endurance" => T("Aguante", "Endurance"), "Armor" => T("Armadura", "Armor"),
        "ATK" => T("ATQ", "ATK"), "MATK" => T("ATQ M", "MATK"), "Oath Strength" => T("Fuerza de juramento", "Oath Strength"), _ => n
    };
    /// <summary>"Crit:5250:8000:0;Mastery:..." → "Crítico 5,250–8,000 · Maestría ...".</summary>
    static string Stats(string s) => string.Join("  ·  ", s.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x =>
    {
        var p = x.Split(':'); if (p.Length < 4) return x;
        double lo = double.Parse(p[1], CultureInfo.InvariantCulture), hi = double.Parse(p[2], CultureInfo.InvariantCulture); bool pct = p[3] == "1";
        string F(double v) => pct ? (v / 100).ToString("0.#", CultureInfo.InvariantCulture) + "%" : v.ToString("N0", CultureInfo.InvariantCulture);
        return StatName(p[0]) + " " + (lo == hi ? F(lo) : F(lo) + "–" + F(hi));
    }));

    static readonly string[] QualityColor = { "#9AA0A8", "#D8DCE2", "#5BE08A", "#4FA3FF", "#B57BFF", "#F2C230", "#EE6B6B" };
    static string SlotName(int slot) => slot switch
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
        if (d.Gear.Count == 0) { p.Children.Add(Txt(T("Todavía no llegó su equipo. Llega cuando el jugador está cerca.", "Their gear has not arrived yet. It comes when the player is near."), 12, Styles.Soft)); return; }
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
        var head = ListRow(Txt(T("Pieza", "Piece"), 10.5, Styles.Soft), Txt(T("Avanzados", "Advanced"), 10.5, Styles.Soft), Txt(T("Juramento", "Oath"), 10.5, Styles.Soft, al: TextAlignment.Right), Txt(T("Nivel", "Level"), 10.5, Styles.Soft, al: TextAlignment.Center), null);
        head.Margin = new Thickness(0, 0, 0, 2); p.Children.Add(head);
        var list = new StackPanel(); 
        foreach (var g in d.Gear.OrderBy(g => g.Slot))
        {
            string col = QualityColor[Math.Clamp(g.Quality, 0, QualityColor.Length - 1)];
            bool open = openSlots.Contains(g.Slot);
            var name = new StackPanel { Orientation = Orientation.Horizontal };
            name.Children.Add(SlotIcon(g.Slot, col, 26)); var nm = Txt(g.Name, 12, col, FontWeights.SemiBold); nm.ToolTip = SlotName(g.Slot) + " · " + g.Name; nm.Margin = new Thickness(8, 0, 0, 0); name.Children.Add(nm);
            var oath = Parse(g.Basic).FirstOrDefault(x => x.Name == "Oath Strength");
            var arrow = Txt(open ? "\uE70E" : "\uE70D", 10, Styles.Soft, al: TextAlignment.Center); arrow.FontFamily = new FontFamily("Segoe MDL2 Assets");
            var chips = Chips(Parse(g.Advanced));
            if (d.Extra.TryGetValue(g.Slot, out var rx))
            {
                // The third stat (reforged) and the sigil, right on the line.
                foreach (var (n, lo, hi, pct) in Parse(rx.Reforged))
                {
                    var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 10, 1), ToolTip = T("Reforjado: ", "Reforged: ") + StatName(n) };
                    one.Children.Add(new Border { Padding = new Thickness(3, 0, 3, 1), Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(3), BorderBrush = Hex("#F2C230", .7), BorderThickness = new Thickness(1), Child = Txt("+" + (StatLook.TryGetValue(n, out var lk) ? lk.Short : n[..Math.Min(3, n.Length)].ToUpperInvariant()), 9, "#F2C230", FontWeights.Bold) });
                    one.Children.Add(Txt(Value(lo, hi, pct), 11.5, "#F2C230", FontWeights.SemiBold));
                    chips.Children.Add(one);
                }
                if (rx.Sigil != "") chips.Children.Add(new Border { Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(0, 1, 0, 1), CornerRadius = new CornerRadius(3), Background = Hex("#7AA2FF", .18), ToolTip = T("Sigilo: ", "Sigil: ") + rx.Sigil, Child = Txt("◆ " + T("Sigilo", "Sigil"), 9.5, "#C9D7FF", FontWeights.Bold) });
            }
            var row = ListRow(name, chips, Txt(oath.Name == null ? "" : Value(oath.Lo, oath.Hi, false), 11.5, Styles.Soft, al: TextAlignment.Right), LevelBadge(g.Gs), arrow);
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

    static Border LevelBadge(int gs) => new() { Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(6, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, CornerRadius = new CornerRadius(4), Background = Hex(Styles.Accent, .22), Child = Txt($"Lv.{gs}", 11, Styles.Ink, FontWeights.SemiBold) };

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
        top.Children.Add(SlotIcon(g.Slot, col, 34));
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
        root.Children.Add(Tile(by, 200, 46, true));
        var right = new StackPanel(); Grid.SetColumn(right, 2);
        var armor = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 8) };
        foreach (int s in new[] { 201, 202, 203, 204 }) armor.Children.Add(Tile(by, s, 34, true));
        var acc = new UniformGrid { Columns = 3 };
        foreach (int s in new[] { 205, 206, 207, 208, 209, 210 }) acc.Children.Add(Tile(by, s, 28, false));
        right.Children.Add(armor); right.Children.Add(acc); root.Children.Add(right);
        return root;
    }

    /// <summary>One piece on the board: its slot name, level and icon over a gradient in its quality color; a click opens its stats.</summary>
    Border Tile(Dictionary<int, (int Slot, string Name, int Gs, int Quality, string Basic, string Advanced)> by, int slot, double icon, bool tall)
    {
        bool has = by.TryGetValue(slot, out var g);
        string col = has ? QualityColor[Math.Clamp(g.Quality, 0, QualityColor.Length - 1)] : Styles.Soft;
        var bg = new LinearGradientBrush(Styles.Parse("#1B1D22"), Color.FromArgb(110, Styles.Parse(col).R, Styles.Parse(col).G, Styles.Parse(col).B), 90); bg.Freeze();
        var sp = new Grid();
        var top = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        top.Children.Add(Txt(SlotName(slot), tall ? 13 : 11.5, "#C8CCD4", FontWeights.SemiBold));
        top.Children.Add(Txt(has ? $"Lv.{g.Gs}" + (last.Extra.TryGetValue(slot, out var tx) && tx.Refine > 0 ? $"  ·  +{tx.Refine}" : "") : "—", 10.5, Styles.Ink, FontWeights.SemiBold));
        sp.Children.Add(top);
        var ic = SlotIcon(slot, col, icon); ic.BorderThickness = new Thickness(0); ic.Background = Brushes.Transparent;
        ic.HorizontalAlignment = tall ? HorizontalAlignment.Center : HorizontalAlignment.Right; ic.VerticalAlignment = tall ? VerticalAlignment.Center : VerticalAlignment.Bottom;
        if (tall) ic.Margin = new Thickness(0, 26, 0, 22);
        sp.Children.Add(ic);
        if (has)
        {
            // The stats right there, no click needed: advanced as colored tags, and the oath strength.
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            if (tall) { var nm = Txt(g.Name, 10, col, FontWeights.SemiBold); nm.ToolTip = g.Name; st.Children.Add(nm); }
            foreach (var (n, lo, hi, pct) in Parse(g.Advanced))
            {
                var (c, sh) = StatLook.TryGetValue(n, out var x) ? x : ("#9A9EA6", n.Length > 3 ? n[..3].ToUpperInvariant() : n);
                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0), ToolTip = StatName(n) };
                line.Children.Add(new Border { Padding = new Thickness(3, 0, 3, 0), Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(3), Background = Hex(c, .25), Child = Txt(sh, 8.5, c, FontWeights.Bold) });
                line.Children.Add(Txt(Value(lo, hi, pct).Replace(" – ", "–"), 10, Styles.Ink, FontWeights.SemiBold));
                st.Children.Add(line);
            }
            var oath = Parse(g.Basic).FirstOrDefault(x => x.Name == "Oath Strength");
            if (oath.Name != null) st.Children.Add(Txt(T("Juramento ", "Oath ") + Value(oath.Lo, oath.Hi, false).Replace(" – ", "–"), 9.5, Styles.Soft));
            sp.Children.Add(st);
            if (!tall) { ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = new Thickness(0, 0, 0, 0); }
            else ic.Margin = new Thickness(0, 30, 0, 0);
            ic.VerticalAlignment = VerticalAlignment.Top;
        }
        bool open = openSlots.Contains(slot);
        var b = new Border { Child = sp, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 6, 6), MinHeight = tall ? (slot == 200 ? 0 : 175) : 96, CornerRadius = new CornerRadius(6), Background = bg,
            BorderBrush = open ? Hex(Styles.Accent) : Hex(col, .55), BorderThickness = new Thickness(open ? 2 : 0, open ? 2 : 0, open ? 2 : 0, open ? 2 : 3), ToolTip = has ? g.Name : null };
        if (has) b.ToolTip = g.Name + "\n" + string.Join("\n", Parse(g.Basic).Select(x => StatName(x.Name) + "  " + Value(x.Lo, x.Hi, x.Pct)));
        return b;
    }

    /// <summary>A drawn icon for each kind of piece, in the quality color (the game's own pictures are not available).</summary>
    static Border SlotIcon(int slot, string color, double size)
    {
        string path = slot switch
        {
            200 => "M13,1 L15,1 L15,3 L7,11 L5,9 Z M4,9 L7,12 L6,13 L5,12 L2,15 L1,14 L4,11 L3,10 Z",
            201 => "M2,11 C2,5 5,2 8,2 C11,2 14,5 14,11 L14,13 L10,13 L10,9 L6,9 L6,13 L2,13 Z",
            202 => "M5,2 L7,4 L9,4 L11,2 L15,5 L13,8 L12,7 L12,15 L4,15 L4,7 L3,8 L1,5 Z",
            203 => "M4,15 L4,7 L5,3 L6,3 L6,7 L7,2 L8,2 L8,7 L9,3 L10,3 L10,8 L11,6 L12,7 L11,11 L10,15 Z",
            204 => "M4,1 L9,1 L9,9 L14,11 L15,15 L4,15 Z",
            205 => "F1 M8,1 A2,2 0 1 1 8,5 A2,2 0 1 1 8,1 Z M8,2 A1,1 0 1 0 8,4 A1,1 0 1 0 8,2 Z M8,6 L11,10 A3,3 0 1 1 5,10 Z",
            206 => "M1,2 L2,2 Q8,11 14,2 L15,2 Q8,13 1,2 Z M8,9 L11,12 L8,15 L5,12 Z",
            207 => "F1 M8,5 A5,5 0 1 1 8,15 A5,5 0 1 1 8,5 Z M8,7 A3,3 0 1 0 8,13 A3,3 0 1 0 8,7 Z M5,1 L11,1 L10,4 L6,4 Z",
            208 or 209 => "F1 M8,3 A7,6 0 1 1 8,15 A7,6 0 1 1 8,3 Z M8,5 A5,4 0 1 0 8,13 A5,4 0 1 0 8,5 Z M7,1 L9,1 L10,4 L6,4 Z",
            _ => "M5,5 L11,5 L13,15 L3,15 Z M6,1 L10,1 L10,4 L6,4 Z",
        };
        var shape = new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Fill = Hex(color), Stretch = Stretch.Uniform, Width = size * .58, Height = size * .58, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .22), Background = Hex(color, .13), BorderBrush = Hex(color, .35), BorderThickness = new Thickness(1), Child = shape, ToolTip = SlotName(slot), VerticalAlignment = VerticalAlignment.Center };
    }

    static Border Card(UIElement child) => new() { Child = child, Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 4, 0, 4), CornerRadius = new CornerRadius(8), Background = Hex("#FFFFFF", .035), BorderBrush = Hex("#FFFFFF", .06), BorderThickness = new Thickness(1) };

    static List<(string Name, double Lo, double Hi, bool Pct)> Parse(string s) => s.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':')).Where(x => x.Length >= 4)
        .Select(x => (x[0], double.Parse(x[1], CultureInfo.InvariantCulture), double.Parse(x[2], CultureInfo.InvariantCulture), x[3] == "1")).ToList();

    static string Value(double lo, double hi, bool pct)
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
        Bars(p, new[] { (T("Crítico", "Critical"), d.Crits / h, "#4A9BE8"), (T("Suerte", "Lucky"), d.Lucky / h, "#3CCB94"), (T("Fallados", "Missed"), d.Misses / h, "#EE6B6B") });
        Pairs(p, new[] { (T("Golpes", "Hits"), d.Hits.ToString("N0")), (T("Golpe máximo", "Biggest hit"), MeterLook.Short(d.Max)), (T("Daño de suerte", "Lucky damage"), MeterLook.Short(d.LuckyDamage)), (T("Enemigos derrotados", "Kills"), d.Kills.ToString()), (T("Curación hecha", "Healing done"), MeterLook.Short(d.Heal)), (T("Tiempo activo", "Active time"), MeterLook.Clock(d.Active * d.Seconds)) });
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

    void Rotation(StackPanel p, DetailData d)
    {
        var w = new WrapPanel();
        // Between uses, the dead time: more than 2 s without using anything shows as a gray block with the seconds lost.
        double lost = 0; float prev = -1;
        foreach (var c in d.Casts)
        {
            if (prev >= 0 && c.T - prev > 2)
            {
                double gap = c.T - prev - 1; lost += gap;
                w.Children.Add(new Border { Height = 28, MinWidth = 28, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(5, 0, 5, 0), CornerRadius = new CornerRadius(4), Background = Hex("#EE6B6B", .14), BorderBrush = Hex("#EE6B6B", .45), BorderThickness = new Thickness(1), ToolTip = T("Tiempo sin usar nada", "Time without using anything"), Child = Txt($"+{gap:0.0}s", 10.5, "#EE9B9B", FontWeights.SemiBold, TextAlignment.Center) });
            }
            prev = c.T;
            var i = Icon(c.Icon, c.Name, 28); ((FrameworkElement)i).Margin = new Thickness(0, 0, 4, 4); ((FrameworkElement)i).ToolTip = $"{MeterLook.Clock(c.T)}  {c.Name}"; w.Children.Add(i);
        }
        if (d.Casts.Count > 0) p.Children.Add(new TextBlock { Text = T($"{d.Casts.Count} usos · tiempo muerto {MeterLook.Clock(lost)} ({lost / Math.Max(1, d.Seconds) * 100:0}%)", $"{d.Casts.Count} uses · dead time {MeterLook.Clock(lost)} ({lost / Math.Max(1, d.Seconds) * 100:0}%)"), FontSize = 11.5, Foreground = Hex(Styles.Soft), Margin = new Thickness(0, 0, 0, 6) });
        if (d.Casts.Count == 0) w.Children.Add(Txt(T("Sin usos todavía", "No uses yet"), 12, Styles.Soft));
        p.Children.Add(w);
    }
}

/// <summary>A row of equal cells (four by default).</summary>
public sealed class UniformGrid4 : System.Windows.Controls.Primitives.UniformGrid
{
    public UniformGrid4(int columns = 4) { Columns = columns; }
    public void Add(UIElement e) => Children.Add(e);
}

/// <summary>The DPS second by second (an average of 5 s), with the average as a line.</summary>
public sealed class DpsGraph : FrameworkElement
{
    readonly double[] series; readonly Color color;
    public DpsGraph(double[] perSecond, Color c) { color = c; series = Smooth(perSecond, 5); }
    static double[] Smooth(double[] s, int w)
    {
        var r = new double[s.Length]; double sum = 0;
        for (int i = 0; i < s.Length; i++) { sum += s[i]; if (i >= w) sum -= s[i - w]; r[i] = sum / Math.Min(i + 1, w); }
        return r;
    }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, left = 38, bottom = 16;
        var soft = new SolidColorBrush(Styles.Parse(Styles.Soft)); soft.Freeze();
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText T(string s) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9.5, soft, dpi);
        if (series.Length < 2) { d.DrawText(T(LalaOverlay.Language.T("Sin datos todavía", "No data yet")), new Point(left, h / 2)); return; }
        double max = Math.Max(1, series.Max()) * 1.1, avg = series.Average();
        var grid = new Pen(new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), 1); grid.Freeze();
        for (int i = 0; i <= 3; i++)
        {
            double y = (h - bottom) * i / 3;
            d.DrawLine(grid, new Point(left, y), new Point(w, y));
            var t = T(MeterLook.Short(max * (3 - i) / 3)); d.DrawText(t, new Point(left - t.Width - 4, Math.Max(0, y - t.Height / 2)));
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
        var a = T(LalaOverlay.Language.T("promedio ", "average ") + MeterLook.Short(avg)); d.DrawText(a, new Point(w - a.Width, Math.Max(0, Y(avg) - a.Height - 1)));
        for (int i = 0; i <= 4; i++) { int s = (series.Length - 1) * i / 4; var t = T(MeterLook.Clock(s)); d.DrawText(t, new Point(Math.Min(w - t.Width, Math.Max(left, X(s) - t.Width / 2)), h - bottom + 2)); }
    }
}
