using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Who has food and serum: the panel over the game, the live list in the settings and the page of each fight.</summary>
public partial class App
{
    readonly FoodPanel foodPanel = new(); Overlay foodWin;

    /// <summary>Whether the panel should show now, and with what. Looked at twice a second at most: these last minutes.</summary>
    void PulseFood(int n)
    {
        if (n % (light ? 60 : 15) != 0) return;
        bool show = false;
        if (MeterLook.Food > 0 && world.Reading && GameInFront() && (MeterLook.Food switch { 1 => world.SinceFight > 8, 3 => world.SinceFight < 10, _ => true }))
        {
            var l = world.FoodNow(false); show = l.Count > 0;
            if (show) foodPanel.Set(l, world.Clock());
        }
        if (show && !foodWin.IsVisible) foodWin.Show(); else if (!show && foodWin.IsVisible) foodWin.Hide();
        if (show && n % 60 == 0) foodWin.BringToFront();
    }

    static readonly double[] FoodCols = { 24, 110, 0, 0 };
    static Grid FoodHead()
    {
        var g = Cols(FoodCols); g.Margin = new Thickness(0, 0, 0, 6);
        void At(string s, int c) { var t = Txt(s, 10.5, Styles.Soft, true); Grid.SetColumn(t, c); g.Children.Add(t); }
        At(T("JUGADOR", "PLAYER"), 1); At(T("COMIDA", "FOOD"), 2); At("SERUM", 3); return g;
    }
    /// <summary>One food or serum: the picture, what is known of it and, under it, what it gives.</summary>
    static UIElement FoodCell(string icon, string text, string color, string under)
    {
        var s = Cols(32, 0); s.Margin = new Thickness(0, 0, 10, 0); var pic = GameIcon(icon, 24); pic.HorizontalAlignment = HorizontalAlignment.Left; if (under == "") pic.Opacity = .35; s.Children.Add(pic);
        var w = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; w.Children.Add(new TextBlock { Text = text, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Hex(color), TextWrapping = TextWrapping.Wrap });
        if (under != "") w.Children.Add(new TextBlock { Text = under, FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(w, 1); s.Children.Add(w); return s;
    }
    static Grid FoodRow(int cls, string name, bool me, params UIElement[] cells)
    {
        var g = Cols(FoodCols); g.Margin = new Thickness(0, 5, 0, 5); if (cls != 0) g.Children.Add(ClassPic(cls, 17));
        var n = Txt((name == "" ? "?" : name) + (me ? T("  (tú)", "  (you)") : ""), 12.5, Styles.Ink, true); n.TextTrimming = TextTrimming.CharacterEllipsis; n.Margin = new Thickness(0, 0, 8, 0); Grid.SetColumn(n, 1); g.Children.Add(n);
        for (int i = 0; i < cells.Length; i++) { if (cells[i] == null) continue; Grid.SetColumn(cells[i], 2 + i); if (cells[i] is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(cells[i]); }
        return g;
    }
    /// <summary>A feast or another extra, in its own line under the player.</summary>
    static TextBlock FoodExtra(string gives) => new() { Text = T("También: ", "Also: ") + gives, FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(166, -2, 0, 5) };
    static string Missing(List<string> who) => who.Count == 0 ? "" : string.Join(", ", who.Take(6)) + (who.Count > 6 ? T($" y {who.Count - 6} más", $" and {who.Count - 6} more") : "");
    /// <summary>In words, before the table: who lacks what.</summary>
    static UIElement FoodSays(List<string> noFood, List<string> noSerum, int known)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        void Say(string t, string c) => s.Children.Add(new TextBlock { Text = t, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(c), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) });
        if (known == 0) return s;
        if (noFood.Count + noSerum.Count == 0) Say(T("Todos con comida y serum.", "Everybody has food and serum."), FoodPanel.Good);
        if (noFood.Count > 0) Say(T("Sin comida: ", "No food: ") + Missing(noFood), FoodPanel.Bad); if (noSerum.Count > 0) Say(T("Sin serum: ", "No serum: ") + Missing(noSerum), FoodPanel.Bad);
        return s;
    }

    /// <summary>The live list: your team, or whoever is around when you are alone.</summary>
    internal static UIElement FoodList(List<World.Eater> l, double now)
    {
        var box = new StackPanel(); int known = l.Count(p => p.FoodKnown || p.SerumKnown);
        string Named(World.Eater p) => p.Name == "" ? "?" : p.Name;
        box.Children.Add(FoodSays(l.Where(p => p.FoodKnown && p.Food.Id == 0).Select(Named).ToList(), l.Where(p => p.SerumKnown && p.Serum.Id == 0).Select(Named).ToList(), known));
        box.Children.Add(FoodHead());
        foreach (var p in l)
        {
            UIElement Cell(World.Eaten e, bool sure, string icon, string none) => e.Id == 0 ? sure ? FoodCell(icon, none, FoodPanel.Bad, "") : FoodCell(icon, p.Near ? T("No se sabe todavía", "Not known yet") : T("No se sabe: está lejos", "Not known: far away"), Styles.Soft, "") : FoodCell(icon, T("Quedan ", "") + FoodPanel.Left(e, now) + T("", " left"), FoodPanel.ColorOf(e, now), Food.Of(e.Id).Gives);
            box.Children.Add(FoodRow(p.Class, p.Name, p.Me, Cell(p.Food, p.FoodKnown, Food.FoodIcon, T("Sin comida", "No food")), Cell(p.Serum, p.SerumKnown, Food.SerumIcon, T("Sin serum", "No serum"))));
            if (p.Extra.Id != 0) box.Children.Add(FoodExtra(Food.Of(p.Extra.Id).Gives + T(", quedan ", ", ") + FoodPanel.Left(p.Extra, now) + T("", " left")));
        }
        return box;
    }

    const int FoodPage = 6; Action<bool> foodShown;
    /// <summary>Its own page: it does not need the damage meter.</summary>
    UIElement BuildFood()
    {
        var host = new ContentControl();
        void Fill() => host.Content = FoodSettings(Fill);
        foodShown = on => { if (on) Fill(); else { host.Content = null; IconStore.Release(); } };
        return host;
    }
    UIElement FoodSettings(Action again)
    {
        void Saved() { MeterLook.Save(); previews.Remove((12, false)); previews.Remove((12, true)); again(); }
        var page = new StackPanel { Width = 760, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Heading(T("Comida y serums", "Food and serums")));
        page.Children.Add(new TextBlock { Text = T("Quién de tu grupo o raid tiene comida y serum, qué le da y cuánto le queda. Funciona aunque el medidor de daño esté apagado.", "Who of your party or raid has food and serum, what it gives and how long is left. It works with the damage meter turned off too."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) });
        Grid Line(string name, UIElement control, string help, bool below)
        {
            var g = new Grid { Margin = new Thickness(0, 5, 0, 8) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var n = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; n.Children.Add(new TextBlock { Text = name, FontSize = 12.5, Foreground = Hex(Styles.Ink) });
            if (help != null) n.Children.Add(new TextBlock { Text = help, FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 12, 0) });
            g.Children.Add(n); Grid.SetColumn(control, 1); g.Children.Add(control); return g;
        }
        UIElement Slide(double min, double max, double value, Func<double, string> text, Action<double> set)
        {
            var label = new TextBlock { Text = text(value), FontSize = 12, Foreground = Hex(Styles.Accent), Width = 50, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = 200, IsSnapToTickEnabled = true, TickFrequency = 1, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            s.ValueChanged += (_, _) => { set(s.Value); label.Text = text(s.Value); }; s.PreviewMouseLeftButtonUp += (_, _) => Saved(); s.LostKeyboardFocus += (_, _) => MeterLook.Save();
            var g = new StackPanel { Orientation = Orientation.Horizontal }; g.Children.Add(s); g.Children.Add(label); return g;
        }
        var box = new StackPanel(); FoodTab(box, Line, Slide, Saved); page.Children.Add(Card(box)); return page;
    }

    /// <summary>The panel, and who has what right now.</summary>
    void FoodTab(StackPanel box, Func<string, UIElement, string, bool, Grid> line, Func<double, double, double, Func<double, string>, Action<double>, UIElement> slide, Action saved, bool bare = false)
    {
        box.Children.Add(line(T("Panel sobre el juego", "Panel over the game"), Segmented(new[] { T("No", "Off"), T("Fuera de peleas", "Out of fights"), T("En peleas", "In fights"), T("Siempre", "Always") }, MeterLook.Food switch { 0 => 0, 1 => 1, 3 => 2, _ => 3 }, i => { MeterLook.Food = i switch { 0 => 0, 1 => 1, 2 => 3, _ => 2 }; saved(); }), bare ? null : T("Su lugar y su tamaño se cambian en el Editor de paneles.", "Its place and size are changed in the Panel editor."), false));
        var pic = new FoodPanel(); pic.Set(FoodPanel.Sample(false), 0);
        if (MeterLook.Food > 0)
        {
            box.Children.Add(line(T("Qué da cada uno", "What each one gives"), Switch(MeterLook.FoodTells, x => { MeterLook.FoodTells = x; saved(); }), T("Debajo del tiempo: cuánto ATK, si suma a élites y jefes, defensa, y el tipo de serum.", "Under the time: how much ATK, whether it adds against elites and bosses, defense, and the kind of serum."), false));
            box.Children.Add(line(T("Estilo", "Style"), Segmented(new[] { T("Oscuro", "Dark"), T("Negro", "Black"), T("Flotante", "Floating") }, MeterLook.FoodStyle, i => { MeterLook.FoodStyle = i; saved(); }), null, false));
            box.Children.Add(line(T("Fondo", "Background"), slide(0, 100, MeterLook.FoodBack * 100, v => $"{v:0}%", v => { MeterLook.FoodBack = v / 100; pic.Set(FoodPanel.Sample(false), 0); }), T("100 %: nada de lo que hay detrás se ve.", "100%: nothing behind it shows through."), false));
        }
        if (bare) return;
        box.Children.Add(new Border { Child = new Viewbox { Child = pic, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxHeight = 190, HorizontalAlignment = HorizontalAlignment.Left }, Margin = new Thickness(0, 2, 0, 8), Opacity = MeterLook.Food == 0 ? .35 : 1 });
        box.Children.Add(Caption(T("Ahora mismo", "Right now"), 10)); var now = new Border { Margin = new Thickness(0, 8, 0, 0) }; box.Children.Add(now);
        void Fill()
        {
            var l = world.Reading ? world.FoodNow(true) : new();
            now.Child = l.Count == 0 ? new TextBlock { Text = T("Entra al juego para ver a tu grupo aquí.", "Enter the game to see your party here."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap } : FoodList(l, world.Clock());
        }
        Fill(); var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (_, _) => { if (now.IsVisible) Fill(); };
        now.Loaded += (_, _) => t.Start(); now.Unloaded += (_, _) => t.Stop();
        box.Children.Add(new TextBlock { Text = T("La comida suele durar 30 minutos y el serum 10. Las peleas guardadas también lo dicen: Historial, pestaña Comida y serums.", "Food usually lasts 30 minutes and serums 10. Saved fights tell it too: History, Food and serums tab."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) });
    }

    const int FoodFightTab = 11;
    /// <summary>A saved fight: who had food and serum, which, and for how much of it.</summary>
    internal static UIElement FoodOfFight(IEnumerable<Meter.Fighter> people)
    {
        bool blind = false; var box = new StackPanel(); var all = people.ToList(); var known = all.Where(p => !Food.Unknown(p)).ToList();
        string Named(Meter.Fighter p) => p.Name == "" ? "?" : p.Name;
        box.Children.Add(FoodSays(known.Where(p => Food.In(p, 'F').Items.Count == 0).Select(Named).ToList(), known.Where(p => Food.In(p, 'S').Items.Count == 0).Select(Named).ToList(), known.Count));
        box.Children.Add(FoodHead());
        foreach (var p in all)
        {
            bool me = p.Uuid == -1 || p.Own;
            if (p.Watched <= 0) { box.Children.Add(FoodRow(p.Class, p.Name, me, Txt(T("No se sabe", "Not known"), 12, Styles.Soft))); continue; }
            UIElement Cell(char kind, string icon, string none)
            {
                var (items, share) = Food.In(p, kind); if (items.Count == 0) return Food.Unknown(p) ? FoodCell(icon, T("No se sabe", "Not known"), Styles.Soft, "") : FoodCell(icon, none, FoodPanel.Bad, "");
                return FoodCell(icon, share > .97 ? T("Toda la pelea", "The whole fight") : T($"Solo el {share * 100:0}% de la pelea", $"Only {share * 100:0}% of the fight"), share > .97 ? FoodPanel.Good : FoodPanel.Soon, string.Join("\n", items.Select(i => i.Gives).Distinct()));
            }
            var extra = Food.In(p, 'X').Items; blind |= Food.Unknown(p) && (Food.In(p, 'F').Items.Count == 0 || Food.In(p, 'S').Items.Count == 0);
            box.Children.Add(FoodRow(p.Class, p.Name, me, Cell('F', Food.FoodIcon, T("Sin comida", "No food")), Cell('S', Food.SerumIcon, T("Sin serum", "No serum"))));
            if (extra.Count > 0) box.Children.Add(FoodExtra(string.Join(" · ", extra.Select(i => i.Gives).Distinct())));
        }
        if (blind) box.Children.Add(new TextBlock { Text = T("No se sabe: la app se abrió con esa persona ya a la vista, y el juego solo dice lo que lleva cuando aparece.", "Not known: the app was opened with that person already in sight, and the game only tells what they have on when they appear."), FontSize = 11, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        return box;
    }
    /// <summary>The same for one player, short, for the detail.</summary>
    internal static UIElement FoodOfOne(Meter.Fighter p)
    {
        var s = new StackPanel(); if (p.Watched <= 0) return s;
        foreach (var (kind, icon, none) in new[] { ('F', Food.FoodIcon, T("Sin comida", "No food")), ('S', Food.SerumIcon, T("Sin serum", "No serum")) })
        {
            var (items, share) = Food.In(p, kind);
            var c = (FrameworkElement)FoodCell(icon, items.Count == 0 ? Food.Unknown(p) ? T("No se sabe", "Not known") + (kind == 'F' ? T(" si tenía comida", " if they had food") : T(" si tenía serum", " if they had serum")) : none : string.Join(" · ", items.Select(i => i.Gives).Distinct()) + (share > .97 || items.Count == 0 ? "" : T($"  (el {share * 100:0}% de la pelea)", $"  ({share * 100:0}% of the fight)")), items.Count == 0 ? Food.Unknown(p) ? Styles.Soft : FoodPanel.Bad : share > .97 ? FoodPanel.Good : FoodPanel.Soon, ""); c.Margin = new Thickness(0, 2, 0, 2);
            if (items.Count > 0) ((Grid)c).Children[0].Opacity = 1; s.Children.Add(c);
        }
        return s;
    }
}
