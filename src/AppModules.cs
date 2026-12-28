using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The modules page: what you want on the left, which modules to change on the right.</summary>
public partial class App
{
    const int ModulesPage = 7; Action<bool> modulesShown;
    static readonly string GoalsFile = Path.Combine(SettingsFolder, "modulos.txt");
    const string MustColor = "#B794FF", TryColor = "#5CC0FF", HaveColor = "#5FE0A0", IgnoreColor = "#FFC46B", Up = "#62E6A4", Down = "#FF97A3", SoftText = "#C9CEDA";
    /// <summary>Test pictures: add, edit, search, all.</summary>
    static string modulesDo;

    static readonly Dictionary<int, ImageSource> modulePics = new();
    static ImageSource ModulePic(int effect)
    {
        int id = Modules.Effects[effect].Id; if (modulePics.TryGetValue(id, out var i)) return i;
        try { using var s = typeof(App).Assembly.GetManifestResourceStream($"modulos.{id}.png"); var b = new BitmapImage(); b.BeginInit(); b.StreamSource = s; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); i = b; } catch { }
        return modulePics[id] = i;
    }
    static Image EffectIcon(int effect, double size) { var i = new Image { Source = ModulePic(effect), Width = size, Height = size, ToolTip = Modules.Effects[effect].Name, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return i; }
    static string LevelColor(int l) => l >= 6 ? "#FFC94D" : l >= 5 ? "#C08BFF" : l >= 3 ? "#4DB8FF" : "#53D8A5";
    static string WantColor(Modules.Want w) => w switch { Modules.Want.Must => MustColor, Modules.Want.Try => TryColor, Modules.Want.Have => HaveColor, _ => IgnoreColor };
    static string WantName(Modules.Want w) => w switch { Modules.Want.Must => T("Obligatorio", "Required"), Modules.Want.Try => T("Si se puede", "If possible"), Modules.Want.Have => T("Solo tenerlo", "Just have it"), _ => T("No priorizar", "Low priority") };
    static ImageSource KindPic(int config) { if (modulePics.TryGetValue(-config, out var i)) return i; try { using var s = typeof(App).Assembly.GetManifestResourceStream($"modulos.{config}.png"); var b = new BitmapImage(); b.BeginInit(); b.StreamSource = s; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); i = b; } catch { } return modulePics[-config] = i; }
    static string RankColor(int r) => r >= 3 ? "#FFC94D" : r == 2 ? "#C08BFF" : "#4DB8FF";
    static string RankName(int r) => r switch { >= 4 => T("Legendario EXT", "Legendary EXT"), 3 => T("Legendario", "Legendary"), 2 => T("Épico", "Epic"), _ => T("Raro", "Rare") };
    static string RoleColor(int r) => r switch { 1 => "#FF9292", 2 => "#5FE0A0", _ => "#74C4FF" };
    static string RoleName(int r) => r switch { 1 => "DPS", 2 => "Heal", _ => T("Tanque", "Tank") };
    static readonly Geometry[] roleShapes = new[]
    {
        "M14,0 L10,0 L4,7 L2.6,5.6 L1.4,6.8 L3.4,8.8 L0,12.2 L1.8,14 L5.2,10.6 L7.2,12.6 L8.4,11.4 L7,10 L14,4 Z",
        "M4.7,0 H9.3 V4.7 H14 V9.3 H9.3 V14 H4.7 V9.3 H0 V4.7 H4.7 Z",
        "M7,0 L13,2 V7 C13,10.5 10.5,12.8 7,14 C3.5,12.8 1,10.5 1,7 V2 Z",
    }.Select(s => { var g = Geometry.Parse(s); g.Freeze(); return g; }).ToArray();
    static System.Windows.Shapes.Path RoleIcon(int role, double size) => new() { Data = roleShapes[Math.Clamp(role, 1, 3) - 1], Fill = Hex(RoleColor(role)), Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
    static string Lv(int l) => T("Nv.", "Lv.") + l;

    static Modules.First LoadOrder() { try { if (World.ModulesFrom != null) return Modules.First.Score; var l = File.ReadAllLines(GoalsFile); return l.Contains("orden\tlista") ? Modules.First.List : l.Contains("orden\tefectos") ? Modules.First.Points : Modules.First.Score; } catch { return Modules.First.Score; } }
    static List<Modules.Goal> LoadGoals()
    {
        var l = new List<Modules.Goal>();
        try { foreach (var x in File.ReadAllLines(GoalsFile).Select(s => s.Split('\t'))) if (x.Length == 3 && Modules.IndexOf(int.Parse(x[0])) is >= 0 and var e && Enum.TryParse<Modules.Want>(x[1], out var w) && w != Modules.Want.None) l.Add(new(e, w, Math.Clamp(int.Parse(x[2]), 1, 6))); } catch { }
        return l;
    }

    UIElement BuildModules()
    {
        var host = new ContentControl { HorizontalAlignment = HorizontalAlignment.Left, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        var goals = LoadGoals(); List<Modules.Result> found = null; int option = 0, turn = -1, run = 0; var by1 = LoadOrder(); bool scoreOnly = false, busy = false, all = false, many = false; int filter = -1, role = 0, rank = 0;
        (int Effect, Modules.Want Want, int Level, bool Editing)? dialog = null; Modules.Want? adding = null; List<Modules.Goal> before = null;
        Modules.Goal carried = null; bool moved = false; var ghost = new Border { Background = Hex("#31343E"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 5, 8, 5), Visibility = Visibility.Collapsed, IsHitTestVisible = false }; var air = new Canvas { IsHitTestVisible = false }; air.Children.Add(ghost); CancellationTokenSource stop = null;

        // Loading them again: the game only sends them on changing maps, so it waits for that and says what came.
        List<Modules.Module> bag = null; DateTime? asked = null; bool already = false; HashSet<long> had = null; (int All, int New, int Gone)? came = null; DateTime cameAt = default; bool gameOpen = false;
        void Load()
        {
            already = world.ModulesFollowed; if (already) { came = (world.MyModules.All?.Count ?? 0, 0, 0); cameAt = DateTime.Now; Fill(); return; }
            asked = DateTime.Now; came = null; had = world.MyModules.All?.Select(m => m.Uuid).ToHashSet() ?? new(); gameOpen = capture?.GameRunning ?? false; Fill();
        }
        bool Arrived()
        {
            if (asked is not { } since || world.ModulesAt <= since) return false;
            var now = world.MyModules.All.Select(m => m.Uuid).ToHashSet(); came = (now.Count, now.Count(u => !had.Contains(u)), had.Count(u => !now.Contains(u))); cameAt = DateTime.Now; asked = null; return true;
        }
        UIElement Loading()
        {
            Border Note(string color, UIElement body, UIElement side) => new() { Child = Ends(body, side), Background = Hex("#22252C"), BorderBrush = Hex(color), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 9, 10, 10), Margin = new Thickness(0, 0, 0, 12) };
            StackPanel Two(string a, string color, string b) { var s = new StackPanel(); s.Children.Add(Say(a, 14.5, color, true)); if (b != null) s.Children.Add(At(Say(b, 13, "#DDE1EA"), 0, 2, 0, 0)); return s; }
            if (came is { } c && already) return Note(Up, Two(T($"✓ Ya están al día: {c.All} módulos", $"✓ Already up to date: {c.All} modules"), Up, T("Si consigues uno nuevo o te cambias los puestos, aparece aquí solo.", "If you get a new one or change the ones you wear, it shows up here on its own.")), null);
            if (came is { } c1)
            {
                c = c1;
                string what = !(c.New > 0 || c.Gone > 0) ? T("Son los mismos de antes.", "They are the same as before.") : string.Join(", ", new[] { c.New > 0 ? c.New == 1 ? T("1 nuevo", "1 new") : T($"{c.New} nuevos", $"{c.New} new") : null, c.Gone > 0 ? T($"{c.Gone} que ya no tienes", $"{c.Gone} you no longer have") : null }.Where(x => x != null)) + ".";
                return Note(Up, Two(T($"✓ Listo, {c.All} módulos cargados", $"✓ Done, {c.All} modules loaded"), Up, what), null);
            }
            if (asked == null) return null;
            var seen = world.ModulesAt; string old = seen == default ? null : T($" Los que ves son {When(seen)}.", $" The ones you see are {When(seen)}.");
            return Note(TryColor, gameOpen ? Two(T("Cambia de mapa una vez y se cargan solos", "Change maps once and they load on their own"), "#FFFFFF", T("Solo hace falta si abriste Lala con el juego ya abierto. Después se actualizan al instante.", "Only needed if you opened Lala with the game already open. After that they update at once.") + old)
                : Two(T("Abre el juego y entra con tu personaje", "Open the game and enter with your character"), "#FFFFFF", T("Se cargan solos al entrar.", "They load on their own as you enter.") + old), Small(T("Cancelar", "Cancel"), () => { asked = null; Fill(); }));
        }
        static string When(DateTime t) => t.Date == DateTime.Today ? T("de las ", "from ") + t.ToString("HH:mm") : T("del ", "from ") + t.ToString(English ? "MMM d, HH:mm" : "d/M, HH:mm");
        static Border Small(string s, Action f) { var b = Hot(new Border { Child = Say(s, 13, "#FFFFFF", true), CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 5, 12, 6), VerticalAlignment = VerticalAlignment.Center }, f, "#3A3E4A", "#525869"); return b; }

        double width = 940, height = 620, leftAt = 0, rightAt = 0; ScrollViewer view = null, leftBar = null, rightBar = null; string where = null; UIElement fixedTop = null; int shown = 30; Action onBottom = null;
        // What the options shown were searched with. Changing the list only marks it: nothing is searched until the button is pressed.
        // The order of the list only counts with something that is tried.
        Modules.First Going() => by1 == Modules.First.List && (scoreOnly || !goals.Any(g => g.Want == Modules.Want.Try)) ? Modules.First.Score : by1;
        string searched = null; bool foundAny = false, foundPoints = false, foundList = false, newBag = false; List<Modules.Goal> foundGoals = new();
        string Request() => $"{scoreOnly} {Going()} " + (scoreOnly ? "" : string.Join(" ", (Going() == Modules.First.List ? goals.OrderBy(g => g.Want).ThenBy(g => g.Want == Modules.Want.Try ? 0 : g.Effect) : goals.OrderBy(g => g.Effect)).Select(g => $"{g.Effect}:{g.Want}:{g.Level}")));
        bool Waiting() => found != null && !busy && (newBag || searched != Request());

        void SaveGoals() { if (World.ModulesFrom != null) return; try { Directory.CreateDirectory(SettingsFolder); File.WriteAllLines(GoalsFile, goals.Select(g => $"{Modules.Effects[g.Effect].Id}\t{g.Want}\t{g.Level}").Append(by1 switch { Modules.First.List => "orden\tlista", Modules.First.Points => "orden\tefectos", _ => "orden\tas" })); } catch { } }
        async void Find(bool onlyScore)
        {
            var mine = world.MyModules; if (mine.All == null) return;
            stop?.Cancel(); var mark = stop = new CancellationTokenSource(); int now = ++run; scoreOnly = onlyScore; busy = true; Fill();
            string request = Request(); newBag = false; var by = Going(); var ask = onlyScore ? new List<Modules.Goal>() : goals.ToList(); List<Modules.Result> r = null;
            try { r = await Task.Run(() => Modules.Find(mine.All, ask, mine.Worn, mark.Token, by: by)); } catch (Exception) { }
            if (now != run) return; // another search began
            busy = false; found = r; searched = request; foundAny = onlyScore; foundPoints = by == Modules.First.Points; foundList = by == Modules.First.List; foundGoals = ask; option = 0; many = false; shown = 30; Fill();
        }
        void Mode(bool score) { if (score == scoreOnly) return; scoreOnly = score; Fill(); }
        void Order(Modules.First by) { if (by == by1) return; by1 = by; SaveGoals(); Fill(); }
        void Changed() { SaveGoals(); Fill(); }
        void Set(int effect, Modules.Want want, int level) { int at = goals.FindIndex(g => g.Effect == effect); if (at >= 0) goals.RemoveAt(at); if (want != Modules.Want.None) goals.Insert(at >= 0 ? at : goals.Count, new(effect, want, level)); Changed(); }

        static TextBlock Say(string s, double size, string color = Styles.Ink, bool bold = false) => new() { Text = s, FontSize = size, Foreground = Hex(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        static Border Panel(UIElement e, Thickness? m = null) => new() { Child = e, Background = Hex("#191B20"), CornerRadius = new CornerRadius(12), Padding = new Thickness(15, 12, 15, 13), Margin = m ?? new Thickness(0) };
        static Border Hot(Border b, Action click, string normal, string over) { b.Cursor = Cursors.Hand; b.Background = Hex(normal); b.MouseEnter += (_, _) => b.Background = Hex(over); b.MouseLeave += (_, _) => b.Background = Hex(normal); b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); }; return b; }
        static Grid Ends(UIElement left, UIElement right) { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.Children.Add(left); if (right != null) { Grid.SetColumn(right, 1); g.Children.Add(right); } return g; }
        static StackPanel Row(params UIElement[] l) { var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var e in l) if (e != null) s.Children.Add(e); return s; }
        static T1 At<T1>(T1 e, double l, double t, double r, double b) where T1 : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        Button Main(string s, Action f, double size = 15) { var b = MakeButton(s, (_, _) => f(), true); b.FontSize = size; b.Margin = new Thickness(0); b.Padding = new Thickness(18, 10, 18, 11); b.Content = new TextBlock { Text = s, HorizontalAlignment = HorizontalAlignment.Center }; return b; }
        // A button that is seen as one, in the color of the app.
        static Border Press(string s, Action f) { var t = Say(s, 13.5, "#FFFFFF", true); t.HorizontalAlignment = HorizontalAlignment.Center; return Hot(new Border { Child = t, CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 7, 16, 8), BorderBrush = Hex(Styles.Accent), BorderThickness = new Thickness(1.5) }, f, Styles.AccentDark, "#3A3F4B"); }
        Border Tile(Modules.Module m, string back = "#22252C", string edge = "#343843", bool mark = false)
        {
            // Above, whose it is and how good.
            var top = Ends(Row(RoleIcon(m.Role, 13), At(Say(RoleName(m.Role), 13, RoleColor(m.Role), true), 6, 0, 0, 1), mark ? At(Say(T("✓ Puesto", "✓ Worn"), 12, HaveColor, true), 10, 0, 0, 1) : null), At(Say(RankName(m.Rank), 12.5, RankColor(m.Rank), true), 0, 0, 5, 1));
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Rows = 1 };
            foreach (var (e, p) in m.Parts.OrderByDescending(x => x.Points)) g.Children.Add(Row(EffectIcon(e, 25), At(Say("+" + p, 13.5, "#FFFFFF", true), 2, 0, 0, 1)));
            var box = new StackPanel(); box.Children.Add(top); g.Margin = new Thickness(0, 4, 0, 0); box.Children.Add(g);
            // The module itself, as in the game, big and with nothing around; the color of its rarity fades from it to the other side.
            var pic = new Image { Source = KindPic(m.Config), Width = 62, Height = 62, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = m.GameName }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            var all = new Grid { MinHeight = 66 }; all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(71) }); all.ColumnDefinitions.Add(new ColumnDefinition());
            box.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(box, 1); all.Children.Add(pic); all.Children.Add(box);
            // One plain color and an edge of the same tone; the rarity is in its word.
            return new Border { Child = all, Background = Hex(back), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 5, 8, 5), BorderBrush = Hex(edge), BorderThickness = new Thickness(1.5) };
        }

        // Taking an effect from one group to another: a copy follows the mouse and the group where it would go lights up.
        void Carry(FrameworkElement row, Modules.Goal g)
        {
            Point? from = null; row.PreviewMouseLeftButtonDown += (_, e) => from = e.GetPosition(host); row.MouseLeave += (_, _) => { if (Mouse.LeftButton != MouseButtonState.Pressed) from = null; };
            row.PreviewMouseMove += (_, e) =>
            {
                if (from is not { } a || e.LeftButton != MouseButtonState.Pressed) return;
                var p = e.GetPosition(host); if (Math.Abs(p.X - a.X) < 5 && Math.Abs(p.Y - a.Y) < 5) return;
                from = null; carried = g; row.Opacity = .4;
                ghost.Child = Row(EffectIcon(g.Effect, 25), At(Say(Modules.Effects[g.Effect].Name, 13.5, "#FFFFFF", true), 8, 0, 4, 0)); ghost.BorderBrush = Hex(WantColor(g.Want)); Follow(p); ghost.Visibility = Visibility.Visible;
                try { DragDrop.DoDragDrop(row, "lala-module", DragDropEffects.Move); } catch { }
                ghost.Visibility = Visibility.Collapsed; ghost.Child = null; row.Opacity = 1; carried = null;
                if (moved) { moved = false; Changed(); }
            };
        }
        void Follow(Point p) { Canvas.SetLeft(ghost, p.X + 12); Canvas.SetTop(ghost, p.Y + 8); }
        void Receive(Border group, Modules.Want to)
        {
            group.AllowDrop = true; bool Fits() => carried != null && carried.Want != to; var usual = group.Background;
            void Over(object _, DragEventArgs e) { e.Effects = carried != null ? DragDropEffects.Move : DragDropEffects.None; if (Fits()) { group.Background = MeterDetail.Hex(WantColor(to), .22); ghost.BorderBrush = Hex(WantColor(to)); } e.Handled = false; }
            group.DragEnter += Over; group.DragOver += Over; group.DragLeave += (_, _) => { group.Background = usual; if (carried != null) ghost.BorderBrush = Hex(WantColor(carried.Want)); };
            group.Drop += (_, e) => { group.Background = usual; if (!Fits()) return; MoveTo(carried, to); moved = true; e.Handled = true; };
        }
        void MoveTo(Modules.Goal g, Modules.Want to) { goals.RemoveAll(x => x.Effect == g.Effect); goals.Add(g with { Want = to, Level = g.Want is Modules.Want.Must or Modules.Want.Try ? g.Level : 6 }); }
        static Border Drop(Action f) { var t = Say("✕", 12, "#FFB3BC", true); t.HorizontalAlignment = HorizontalAlignment.Center; return Hot(At(new Border { Child = t, Width = 19, Height = 21, CornerRadius = new CornerRadius(5) }, 5, 0, 0, 0), f, "#3A3E4A", "#525869"); }
        static string Means(Modules.Want w) => w switch { Modules.Want.Must => T("Tiene que llegar a ese nivel.", "It has to reach that level."), Modules.Want.Try => T("Lo intenta, pero no lo exige.", "It tries, but does not insist."), Modules.Want.Have => T("Que esté, en cualquier nivel.", "That it is there, at any level."), _ => T("No suma al elegir, pero no se descarta.", "It does not count when choosing, but is not left out.") };
        static T1 Tip<T1>(T1 e, string s) where T1 : FrameworkElement { e.ToolTip = s; return e; }
        static UIElement Numbered(int n) { var t = Say($"{n}", 13.5, TryColor, true); t.Width = 14; return t; }
        // Over another one that is tried: a line says whether it would go before or after it. Sorting them by hand is asking for that order.
        void Place(Border line, Modules.Goal g)
        {
            line.AllowDrop = true; line.BorderBrush = Hex(TryColor); bool below = false; bool Fits() => carried != null && carried.Effect != g.Effect;
            void Off() { line.BorderThickness = new Thickness(0); line.Padding = new Thickness(7, 4, 6, 4); }
            void Over(object _, DragEventArgs e) { if (!Fits()) return; below = e.GetPosition(line).Y > line.ActualHeight / 2; line.BorderThickness = new Thickness(0, below ? 0 : 3, 0, below ? 3 : 0); line.Padding = new Thickness(7, below ? 4 : 1, 6, below ? 1 : 4); }
            line.DragEnter += Over; line.DragOver += Over; line.DragLeave += (_, _) => Off();
            line.Drop += (_, e) => { Off(); if (!Fits()) return; Beside(carried, g.Effect, below); moved = true; e.Handled = true; };
        }
        void Beside(Modules.Goal g, int other, bool below)
        {
            var old = string.Join(",", goals.Where(x => x.Want == Modules.Want.Try).Select(x => x.Effect)); bool same = g.Want == Modules.Want.Try; MoveTo(g, Modules.Want.Try); var it = goals[^1]; goals.RemoveAt(goals.Count - 1); goals.Insert(goals.FindIndex(x => x.Effect == other) + (below ? 1 : 0), it);
            if (same && old != string.Join(",", goals.Where(x => x.Want == Modules.Want.Try).Select(x => x.Effect))) by1 = Modules.First.List;
        }
        UIElement Goals(Modules.Result shownNow)
        {
            var box = new StackPanel(); box.Children.Add(Say(T("¿Cómo busco?", "How to search?"), 15.5, "#FFFFFF", true));
            var modes = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-3, 6, -3, 10) };
            Panel order3 = null; // three in a row: a little smaller
            void Choice(Panel into, bool on, string s, Action pick)
            {
                var t = Say(s, 13.5, "#FFFFFF", true); t.HorizontalAlignment = HorizontalAlignment.Center;
                if (into == order3) t.FontSize = 12.5; into.Children.Add(Hot(new Border { Child = t, CornerRadius = new CornerRadius(9), Padding = new Thickness(into == order3 ? 0 : 4, 6, into == order3 ? 0 : 4, 7), Margin = new Thickness(3, 0, 3, 0), BorderThickness = new Thickness(2), BorderBrush = Hex(on ? Styles.Accent : "#3A3E49") }, pick, on ? Styles.AccentDark : "#262931", on ? Styles.AccentDark : "#32363F"));
            }
            Choice(modes, !scoreOnly, T("Con mi lista", "With my list"), () => Mode(false)); Choice(modes, scoreOnly, T("Cualquier efecto", "Any effect"), () => Mode(true));
            box.Children.Add(modes);
            box.Children.Add(Ends(Say(T("¿Qué va primero?", "What goes first?"), 15.5, "#FFFFFF", true), Tip(Say(Going() != Modules.First.Score ? T("Empate: más AS", "Tie: higher AS") : T("Empate: más efectos", "Tie: more effects"), 12, SoftText), T("Si dos opciones empatan en lo primero, gana la que tiene más de lo otro. Si siguen iguales, la que cambia menos módulos.", "When two options tie on what goes first, the one with more of the other wins. If still equal, the one that changes fewer modules."))));
            var order = new System.Windows.Controls.Primitives.UniformGrid { Columns = scoreOnly ? 2 : 3, Margin = new Thickness(-3, 6, -3, 11) };
            if (!scoreOnly) order3 = order; var picked = scoreOnly ? Going() : by1;
            Choice(order, picked == Modules.First.Score, T("AS más alto", "Highest AS"), () => Order(Modules.First.Score)); Choice(order, picked == Modules.First.Points, T("Más efectos", "Most effects"), () => Order(Modules.First.Points));
            if (!scoreOnly) Choice(order, picked == Modules.First.List, T("Mi orden", "My order"), () => Order(Modules.First.List)); box.Children.Add(order);
            var go = Main(busy ? T("Buscando...", "Searching...") : T("Buscar", "Search"), () => Find(scoreOnly)); go.IsEnabled = !busy;
            // The button stays in sight; what is above it moves on its own if it does not fit.
            UIElement Whole()
            {
                var foot = new StackPanel(); if (Waiting()) { var t = At(Say(newBag ? T("Tus módulos cambiaron. Toca Buscar.", "Your modules changed. Press Search.") : T("Hiciste cambios. Toca Buscar.", "You made changes. Press Search."), 13, "#FFD27A", true), 0, 11, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; foot.Children.Add(t); }
                go.Margin = new Thickness(0, foot.Children.Count > 0 ? 6 : 12, 0, 0); foot.Children.Add(go); if (width < 780) { box.Children.Add(foot); return Panel(box); }
                var d = new DockPanel(); DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot); d.Children.Add(leftBar = Bar(box, leftAt)); return Panel(d);
            }
            if (scoreOnly)
            {
                box.Children.Add(Say(by1 == Modules.First.Points ? T("Busca la mayor suma de efectos que puedes tener, sean cuales sean.", "Finds the most effect points you can have, whichever they are.") : T("Busca el ability score más alto que puedes tener, con cualquier efecto.", "Finds the highest ability score you can have, with any effect."), 13, "#DDE1EA"));
                if (goals.Count > 0) box.Children.Add(At(Say(T("Tu lista sigue guardada, pero aquí no cuenta.", "Your list is still saved, but it does not count here."), 12.5, SoftText), 0, 7, 0, 0));
                return Whole();
            }
            box.Children.Add(Say(T("Lo que quiero", "What I want"), 15.5, "#FFFFFF", true));
            box.Children.Add(At(Say(goals.Count == 0 ? T("Agrega los efectos que quieres y toca Buscar.", "Add the effects you want and press Search.") : T("Arrastra un efecto para pasarlo a otro grupo.", "Drag an effect to take it to another group."), 12.5, SoftText), 0, 2, 0, 0));
            foreach (var want in new[] { Modules.Want.Must, Modules.Want.Try, Modules.Want.Have, Modules.Want.Ignore })
            {
                var l = goals.Where(g => g.Want == want).ToList();
                var part = new StackPanel(); part.Children.Add(Ends(Tip(Say(WantName(want), 13.5, WantColor(want), true), Means(want)), Hot(new Border { Child = Say(T("+ Agregar", "+ Add"), 12.5, "#FFFFFF", true), CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 3, 9, 4) }, () => { adding = want; before = goals.ToList(); Fill(); }, "#3A3E4A", "#525869")));
                if (l.Count == 0) part.Children.Add(At(Say(Means(want), 12, SoftText), 0, 3, 0, 0));
                bool ranked = want == Modules.Want.Try && l.Count > 1, numbers = ranked && by1 == Modules.First.List;
                if (ranked) part.Children.Add(At(Say(numbers ? T("El 1 va primero. Arrastra para cambiar el orden.", "1 goes first. Drag to change the order.") : T("Arrastra para darles prioridad: el de arriba va primero.", "Drag to give them priority: the top one goes first."), 12, SoftText), 0, 3, 0, 0));
                Panel into = part; if (want == Modules.Want.Ignore) { into = At(new WrapPanel(), 0, 5, 0, 0); part.Children.Add(into); }
                foreach (var g in l)
                {
                    void Edit() { dialog = (g.Effect, g.Want, g.Level, true); Fill(); }
                    if (want == Modules.Want.Ignore) { into.Children.Add(Hot(At(new Border { Child = Row(EffectIcon(g.Effect, 24), Drop(() => Set(g.Effect, Modules.Want.None, 0))), CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 5, 5, 5) }, 0, 0, 6, 5), Edit, "#262931", "#32363F")); Carry((FrameworkElement)into.Children[^1], g); continue; }
                    var shown = foundGoals.Contains(g) ? shownNow : null; bool ok = shown != null && Modules.Meets(g, shown.Totals); int reached = shown == null ? 0 : Modules.LevelOf(shown.Totals[g.Effect]);
                    Border Small(string s, Action f, bool can, string color = "#FFFFFF") { var t = Say(s, 14, can ? color : "#6B7080", true); t.HorizontalAlignment = HorizontalAlignment.Center; var b = new Border { Child = t, Width = 22, Height = 24, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center }; if (can) return Hot(b, f, "#3A3E4A", "#525869"); b.Background = Hex("#2C2F38"); b.MouseLeftButtonUp += (_, e) => e.Handled = true; return b; }
                    StackPanel level = null;
                    if (want != Modules.Want.Have)
                    {
                        var n = Say($"{g.Level}", 14.5, "#FFFFFF", true); n.Width = 19; n.TextAlignment = TextAlignment.Center;
                        level = Row(Small("−", () => Set(g.Effect, g.Want, g.Level - 1), g.Level > 1), n, Small("+", () => Set(g.Effect, g.Want, g.Level + 1), g.Level < 6)); level.ToolTip = T("Nivel que quieres", "Level you want");
                    }
                    var off = At(Small("✕", () => Set(g.Effect, Modules.Want.None, 0), true, "#FFB3BC"), 7, 0, 0, 0); off.ToolTip = T("Quitar de la lista", "Remove from the list"); var right = Row(level, off);
                    // Under the name, whether the set on the right reaches it.
                    StackPanel Called() { var s = At(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, 7, 0, 4, 0); s.Children.Add(Say(Modules.Effects[g.Effect].Name, 13, "#FFFFFF", true)); if (shown != null) s.Children.Add(Say(ok ? T("✓ cumple", "✓ reached") : reached == 0 ? T("✕ no lo tiene", "✕ not there") : T("✕ llega a ", "✕ reaches ") + reached, 11.5, ok ? Up : Down)); return s; }
                    var line = Hot(At(new Border { Child = Ends(Row(numbers ? Numbered(l.IndexOf(g) + 1) : null, EffectIcon(g.Effect, 25), Called()), right), CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 4, 6, 4), MinHeight = 38 }, 0, 5, 0, 0), Edit, "#262931", "#32363F");
                    Carry(line, g); into.Children.Add(line); if (want == Modules.Want.Try) Place(line, g);
                }
                var group = new Border { Child = part, Background = Brushes.Transparent, BorderBrush = Hex(WantColor(want)), BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(10, 3, 0, 4), Margin = new Thickness(0, 9, 0, 0) }; Receive(group, want); box.Children.Add(group);
            }
            return Whole();
        }

        UIElement Options(Modules.Result wear)
        {
            var all3 = new StackPanel(); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(-5, 0, -5, 0) }; all3.Children.Add(g);
            // Three at a time; the third is the chosen one when it comes from the long list.
            var show = many ? Enumerable.Range(0, Math.Min(shown, found.Count)) : found.Count <= 3 || option < 3 ? Enumerable.Range(0, Math.Min(3, found.Count)) : new[] { 0, 1, option };
            void Card(int i)
            {
                int k = i; var r = found[i]; bool on = i == option;
                static TextBlock Fat(string t, double size) => new() { Text = t, FontSize = size, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
                // Few colors: the icons have theirs, the numbers are white and the difference goes soft, its sign says enough. One text per line, so that big and small letters stand on the same line.
                static TextBlock Line(string name, int v, double size, int d)
                {
                    var t = new TextBlock { TextAlignment = TextAlignment.Right, HorizontalAlignment = HorizontalAlignment.Right };
                    t.Inlines.Add(new System.Windows.Documents.Run(name + " ") { FontSize = 12.5, Foreground = Hex(SoftText) }); t.Inlines.Add(new System.Windows.Documents.Run($"{v}") { FontSize = size, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
                    t.Inlines.Add(new System.Windows.Documents.Run(d == 0 ? "  =" : (d > 0 ? " +" : " ") + d) { FontSize = 12.5, Foreground = Hex(SoftText) }); return t;
                }
                var box = new StackPanel(); var title = Fat(i == 0 ? T("La mejor", "The best") : T("Opción ", "Option ") + (i + 1), 13); title.VerticalAlignment = VerticalAlignment.Center;
                // What goes first, big.
                TextBlock As(double size) => Line("AS", r.Score, size, r.Score - wear.Score); TextBlock Points(double size) => Line(T("Efectos", "Effects"), r.Points, size, r.Points - wear.Points);
                box.Children.Add(Ends(title, foundPoints ? Points(17.5) : As(21))); box.Children.Add(foundPoints ? As(14) : Points(14));
                var tops = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0) };
                foreach (var e in Modules.Effects.Where(e => Modules.LevelOf(r.Totals[e.Index]) >= 3).OrderByDescending(e => r.Totals[e.Index]).Take(4)) { int lv = Modules.LevelOf(r.Totals[e.Index]); var n = Fat($"{lv}", 14.5); n.Foreground = Hex(lv >= 6 ? "#FFFFFF" : SoftText); n.Margin = new Thickness(3, 0, 6, 1); n.VerticalAlignment = VerticalAlignment.Center; tops.Children.Add(Row(EffectIcon(e.Index, 22), n)); }
                box.Children.Add(tops);
                g.Children.Add(Hot(new Border { Child = box, CornerRadius = new CornerRadius(12), Padding = new Thickness(13, 7, 13, 10), Margin = new Thickness(5, 0, 5, many ? 9 : 0), BorderThickness = new Thickness(2), BorderBrush = Hex(on ? Styles.Accent : "#191B20") }, () => { option = k; many = false; Fill(); }, on ? Styles.AccentDark : "#191B20", on ? Styles.AccentDark : "#23262D"));
            }
            foreach (int i in show) Card(i);
            // The rest of a long list comes as one goes down.
            if (many) onBottom = () => { for (int to = Math.Min(shown + 30, found.Count); shown < to; shown++) Card(shown); };
            // What order they are in, so that it is not a guess.
            bool some = foundGoals.Any(g => g.Want != Modules.Want.Ignore); string by = foundList ? T("en el orden de tu lista", "in the order of your list") : foundPoints ? T("de más a menos efectos", "from most to fewest effects") : T("de mayor a menor AS", "from highest to lowest AS"); if (foundGoals.Any(g => g.Want == Modules.Want.Ignore)) by += T(", sin contar lo que no priorizas", ", not counting what is low priority");
            var why = Say(some && Modules.Short(foundGoals, found[0].Totals) > 0 ? T("Ninguna llega a todo lo obligatorio: primero las que quedan más cerca.", "None reaches all that is required: the closest ones go first.") : some ? foundGoals.Any(g => g.Want is Modules.Want.Must or Modules.Want.Have) ? T($"{found.Count} opciones con todo lo obligatorio, {by}.", $"{found.Count} options with all that is required, {by}.") : T($"{found.Count} opciones según tu lista, {by}.", $"{found.Count} options for your list, {by}.") : T($"Las {found.Count} mejores, {by}.", $"The best {found.Count}, {by}."), 12.5, SoftText); why.Margin = new Thickness(2, 0, 0, 8);
            if (many) fixedTop = why; else all3.Children.Insert(0, why);
            if (found.Count > 3)
            {
                var more = Press(many ? T("← Ver solo la elegida", "← See only the chosen one") : T($"Ver las {found.Count} opciones", $"See the {found.Count} options"), () => { many = !many; Fill(); });
                if (many) { more.Margin = new Thickness(0, 0, 0, 10); var both = new StackPanel(); both.Children.Add(more); both.Children.Add(why); fixedTop = both; } else { more.Margin = new Thickness(0, 9, 0, 0); all3.Children.Add(more); }
            }
            return all3;
        }

        // What could not be reached, and a button to ask for it more gently.
        UIElement Missing(Modules.Result r)
        {
            var l = foundGoals.Where(goals.Contains).Where(g => g.Want is Modules.Want.Must or Modules.Want.Have && !Modules.Meets(g, r.Totals)).ToList(); if (foundAny || l.Count == 0) return null;
            var box = new StackPanel(); box.Children.Add(Say(T("Con tus módulos no se llega a todo. Esto es lo más cerca:", "Your modules cannot reach all of it. This is the closest:"), 14, "#FFB3BC", true));
            foreach (var g in l)
            {
                int lv = Modules.LevelOf(r.Totals[g.Effect]); var b = MakeButton(g.Want == Modules.Want.Must ? T("Pasar a «si se puede»", "Make it \"if possible\"") : T("Quitar", "Remove"), (_, _) => Set(g.Effect, g.Want == Modules.Want.Must ? Modules.Want.Try : Modules.Want.None, g.Level)); b.Margin = new Thickness(0); b.Padding = new Thickness(11, 4, 11, 5);
                box.Children.Add(At(Ends(Row(EffectIcon(g.Effect, 25), At(Say(Modules.Effects[g.Effect].Name, 13.5, "#FFFFFF", true), 8, 0, 14, 0), Say(g.Want == Modules.Want.Must ? T($"Pediste Nv.{g.Level}, llega a Nv.{lv}", $"You asked for Lv.{g.Level}, it reaches Lv.{lv}") : T("No lo tienes en ningún módulo", "None of your modules has it"), 13, Down)), b), 0, 7, 0, 0));
            }
            return Panel(box, new Thickness(0, 11, 0, 0));
        }

        UIElement Changes(Modules.Result r, List<Modules.Module> wearing, Modules.Result wear)
        {
            bool In5(IEnumerable<Modules.Module> l, Modules.Module m) => l.Any(x => x.Uuid == m.Uuid);
            var take = wearing.Where(m => !In5(r.Set, m)).ToList(); var put = r.Set.Where(m => !In5(wearing, m)).ToList(); var stay = r.Set.Where(m => In5(wearing, m)).ToList();
            var box = new StackPanel(); box.Children.Add(Ends(Say(put.Count == 0 ? T("Ya llevas la mejor combinación", "You already wear the best set") : put.Count == 1 ? T("Cambia 1 módulo", "Change 1 module") : T($"Cambia {put.Count} módulos", $"Change {put.Count} modules"), 15.5, "#FFFFFF", true), Say(T($"Ahora llevas AS {wear.Score} y {wear.Points} efectos", $"Now you wear AS {wear.Score} and {wear.Points} effects"), 12.5, SoftText)));
            Grid Pair(UIElement a, UIElement mid, UIElement b, double under) { var g = new Grid { Margin = new Thickness(0, 0, 0, under) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); g.ColumnDefinitions.Add(new ColumnDefinition()); void In(UIElement e, int c) { if (e == null) return; Grid.SetColumn(e, c); g.Children.Add(e); } In(a, 0); In(mid, 1); In(b, 2); return g; }
            if (put.Count > 0) box.Children.Add(At(Pair(Say(T("✕ Quita estos", "✕ Take these off"), 14, Down, true), null, Say(T("✓ Pon estos", "✓ Put these on"), 14, Up, true), 5), 0, 8, 0, 5));
            for (int i = 0; i < Math.Max(put.Count, take.Count); i++)
            {
                var arrow = Say("→", 19, "#C9CEDA"); arrow.HorizontalAlignment = HorizontalAlignment.Center;
                box.Children.Add(Pair(i < take.Count ? Tile(take[i], "#2D2329", "#8C4A57") : At(Say(T("Espacio libre", "Free slot"), 13, SoftText), 10, 0, 0, 0), arrow, i < put.Count ? Tile(put[i], "#1E2B27", "#35805F") : null, 8));
            }
            if (put.Count == 0) box.Children.Add(new Border { Height = 10 });
            for (int i = 0; i < stay.Count; i += put.Count == 0 ? 2 : 1) box.Children.Add(Pair(Tile(stay[i], "#22252C"), null, put.Count == 0 ? i + 1 < stay.Count ? Tile(stay[i + 1], "#23262D") : null : Say(T("Este se queda", "This one stays"), 13, SoftText), 8));
            return Panel(box, new Thickness(0, 11, 0, 0));
        }

        UIElement UpDown(Modules.Result r, Modules.Result wear)
        {
            var box = new StackPanel(); var l = Modules.Effects.Select(e => (E: e.Index, A: Modules.LevelOf(wear.Totals[e.Index]), B: Modules.LevelOf(r.Totals[e.Index]))).Where(x => x.A != x.B && Math.Max(x.A, x.B) > 1).ToList(); if (l.Count == 0) return null;
            foreach (bool up in new[] { true, false })
            {
                var part = l.Where(x => x.B > x.A == up).OrderByDescending(x => Math.Max(x.A, x.B)).ToList(); if (part.Count == 0) continue;
                var w = new WrapPanel(); foreach (var x in part) w.Children.Add(new Border { Child = Row(EffectIcon(x.E, 20), At(Say(Modules.Effects[x.E].Name, 12.5), 5, 0, 7, 0), Say($"{x.A} → {x.B}", 12.5, up ? Up : Down, true)), Background = Hex("#262931"), CornerRadius = new CornerRadius(7), Padding = new Thickness(5, 3, 9, 3), Margin = new Thickness(0, 0, 6, 6) });
                var g = new Grid { Margin = new Thickness(0, box.Children.Count > 0 ? 4 : 0, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) }); g.ColumnDefinitions.Add(new ColumnDefinition());
                var t = At(Say(up ? T("Suben", "Up") : T("Bajan", "Down"), 13.5, up ? Up : Down, true), 0, 4, 0, 0); t.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(t); Grid.SetColumn(w, 1); g.Children.Add(w); box.Children.Add(g);
            }
            return Panel(box, new Thickness(0, 11, 0, 0));
        }

        // Before searching: what is worn and what it gives.
        UIElement Wearing(List<Modules.Module> wearing, Modules.Result wear)
        {
            var box = new StackPanel(); box.Children.Add(Ends(Say(T("Llevas ahora", "You wear now"), 15.5, "#FFFFFF", true), Row(Say("AS", 12.5, SoftText), At(Say($"{wear.Score}", 19, "#FFFFFF", true), 6, 0, 16, 0), Say(T("Efectos", "Effects"), 12.5, SoftText), At(Say($"{wear.Points}", 19, "#FFFFFF", true), 6, 0, 0, 0))));
            if (wearing.Count == 0) { box.Children.Add(At(Say(T("No llevas ningún módulo puesto.", "You wear no modules."), 13, SoftText), 0, 8, 0, 0)); return Panel(box); }
            var g = new Grid { Margin = new Thickness(0, 10, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel(); foreach (var m in wearing) left.Children.Add(At(Tile(m, "#22252C"), 0, 0, 0, 8)); g.Children.Add(left);
            var right = new StackPanel(); foreach (var e in Modules.Effects.Where(e => wear.Totals[e.Index] > 0).OrderByDescending(e => wear.Totals[e.Index]).Take(9))
            {
                int p = wear.Totals[e.Index], lv = Modules.LevelOf(p); var bar = new Grid { Height = 8, Width = 74, Margin = new Thickness(0, 0, 10, 0) }; bar.Children.Add(new Border { Background = Hex("#2C2F38"), CornerRadius = new CornerRadius(4) }); bar.Children.Add(new Border { Background = Hex(LevelColor(lv)), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Width = 74 * Math.Min(1, p / 20.0) });
                var n = Say(Lv(lv), 13, LevelColor(lv), true); n.Width = 34; right.Children.Add(At(Ends(Row(EffectIcon(e.Index, 23), At(Say(e.Name, 13), 7, 0, 0, 0)), Row(bar, n)), 0, 0, 0, 7));
            }
            Grid.SetColumn(right, 2); g.Children.Add(right); box.Children.Add(g); return Panel(box);
        }

        // Straight to one group: every effect touched goes in or out, until it is done.
        UIElement Adding()
        {
            var to = adding.Value; var box = new StackPanel { Width = 580 };
            void Done() { adding = null; if (!goals.SequenceEqual(before)) Changed(); else Fill(); }
            box.Children.Add(Row(Say(T("Agregar a ", "Add to "), 15.5, "#FFFFFF", true), Say(WantName(to), 15.5, WantColor(to), true)));
            box.Children.Add(At(Say(T("Toca los que quieras. Tócalo otra vez para quitarlo.", "Click the ones you want. Click again to remove one."), 13, "#DDE1EA"), 0, 3, 0, 0));
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7, Margin = new Thickness(-3, 9, -3, 9) };
            foreach (var e in Modules.Effects)
            {
                int k = e.Index; int at = goals.FindIndex(y => y.Effect == k); bool on = at >= 0 && goals[at].Want == to;
                var s = new StackPanel(); s.Children.Add(EffectIcon(k, 28)); var t = At(Say(e.Name, 11.5), 0, 3, 0, 0); t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.Height = 31; t.VerticalAlignment = VerticalAlignment.Top; s.Children.Add(t);
                var cell = new Grid(); cell.Children.Add(s); if (on) { var ok = Say("✓", 14, WantColor(to), true); ok.HorizontalAlignment = HorizontalAlignment.Right; ok.VerticalAlignment = VerticalAlignment.Top; ok.Margin = new Thickness(0, -4, 5, 0); cell.Children.Add(ok); }
                var b = new Border { Child = cell, CornerRadius = new CornerRadius(9), Padding = new Thickness(2, 6, 2, 1), Margin = new Thickness(3), BorderThickness = new Thickness(2), BorderBrush = Hex(at >= 0 ? WantColor(goals[at].Want) : "#24262D") };
                if (at >= 0 && !on) b.ToolTip = T("Ahora está en ", "Now in ") + WantName(goals[at].Want);
                g.Children.Add(Hot(b, () => { if (on) goals.RemoveAt(at); else { int level = at >= 0 && goals[at].Want is Modules.Want.Must or Modules.Want.Try ? goals[at].Level : 6; if (at >= 0) goals.RemoveAt(at); goals.Add(new(k, to, level)); } Fill(); }, on ? "#3A3D48" : "#24262D", on ? "#444854" : "#30333C"));
            }
            box.Children.Add(g); box.Children.Add(Main(T("Listo", "Done"), Done, 14)); return Float(box, Done);
        }

        UIElement Dialog()
        {
            var (sel, want, level, editing) = dialog.Value; var box = new StackPanel { Width = 580 };
            void Again(int e, Modules.Want w, int l) { dialog = (e, w, l, editing); Fill(); }
            void Close() { dialog = null; Fill(); }
            var x = At(Say("✕", 15, SoftText), 10, 0, 0, 0); x.Cursor = Cursors.Hand; x.MouseLeftButtonUp += (_, e) => { e.Handled = true; Close(); };
            box.Children.Add(Ends(Say(editing ? T("Cambiar efecto", "Change effect") : T("¿Qué efecto quieres agregar?", "Which effect do you want to add?"), 15.5, "#FFFFFF", true), x));
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7, Margin = new Thickness(-3, 9, -3, 9) };
            foreach (var e in Modules.Effects)
            {
                int k = e.Index; var has = goals.FirstOrDefault(y => y.Effect == k); bool on = k == sel;
                var s = new StackPanel(); s.Children.Add(EffectIcon(k, 28)); var t = At(Say(e.Name, 11.5), 0, 3, 0, 0); t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.Height = 31; t.VerticalAlignment = VerticalAlignment.Top; s.Children.Add(t);
                g.Children.Add(Hot(new Border { Child = s, CornerRadius = new CornerRadius(9), Padding = new Thickness(2, 6, 2, 1), Margin = new Thickness(3), BorderThickness = new Thickness(2), BorderBrush = Hex(on ? "#FFFFFF" : has != null ? WantColor(has.Want) : "#24262D") }, () => { editing = has != null; Again(k, has?.Want ?? (want == Modules.Want.None ? Modules.Want.Must : want), has?.Level ?? level); }, on ? "#3A3D48" : "#24262D", on ? "#3A3D48" : "#30333C"));
            }
            box.Children.Add(g);
            if (sel >= 0)
            {
                var how = new StackPanel(); how.Children.Add(At(Row(EffectIcon(sel, 25), At(Say(T($"¿Cómo quieres {Modules.Effects[sel].Name}?", $"How do you want {Modules.Effects[sel].Name}?"), 15, "#FFFFFF", true), 8, 0, 0, 0)), 0, 0, 0, 7));
                foreach (var w in new[] { Modules.Want.Must, Modules.Want.Try, Modules.Want.Have, Modules.Want.Ignore })
                {
                    bool on = w == want; var name = At(Say(WantName(w), 14, WantColor(w), true), 10, 0, 0, 0); name.Width = 104;
                    var help = Say(w switch { Modules.Want.Must => T("Tiene que llegar a ese nivel.", "It has to reach that level."), Modules.Want.Try => T("Lo intenta, pero no lo exige.", "It tries, but does not insist."), Modules.Want.Have => T("Que esté, en cualquier nivel.", "That it is there, at any level."), _ => T("No suma al elegir. Ningún módulo se descarta por tenerlo.", "It does not count when choosing. No module is left out for having it.") }, 12.5, "#DDE1EA"); help.MaxWidth = 380;
                    var dot = new System.Windows.Shapes.Ellipse { Width = 16, Height = 16, Stroke = Hex(on ? WantColor(w) : "#8A90A0"), StrokeThickness = on ? 5 : 2, VerticalAlignment = VerticalAlignment.Center };
                    how.Children.Add(Hot(new Border { Child = Row(dot, name, help), CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 7, 9, 8) }, () => Again(sel, w, level), on ? "#31343E" : "#202228", on ? "#31343E" : "#292C34"));
                    if (!on || w is Modules.Want.Have or Modules.Want.Ignore) continue;
                    var levels = At(Row(At(Say(T("Nivel", "Level"), 13), 0, 0, 14, 0)), 35, 7, 0, 7);
                    for (int i = 1; i <= 6; i++) { int k = i; var n = Say($"{i}", 14, i == level ? "#17181C" : "#FFFFFF", true); n.HorizontalAlignment = HorizontalAlignment.Center; levels.Children.Add(Hot(new Border { Child = n, Width = 38, Height = 32, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 6, 0) }, () => Again(sel, w, k), i == level ? "#FFC94D" : "#31343E", i == level ? "#FFC94D" : "#3E424E")); }
                    how.Children.Add(levels);
                }
                var foot = new Grid { Margin = new Thickness(0, 11, 0, 0) }; foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); foot.ColumnDefinitions.Add(new ColumnDefinition());
                if (editing) { var off = MakeButton(T("Quitar", "Remove"), (_, _) => { dialog = null; Set(sel, Modules.Want.None, 0); }); off.Margin = new Thickness(0, 0, 9, 0); off.Padding = new Thickness(20, 9, 20, 10); off.Foreground = Hex("#FFB3BC"); foot.Children.Add(off); }
                var save = Main(editing ? T("Guardar", "Save") : T("Agregar", "Add"), () => { dialog = null; Set(sel, want, level); }, 14); Grid.SetColumn(save, 1); foot.Children.Add(save); how.Children.Add(foot);
                box.Children.Add(new Border { Child = how, Background = Hex("#202228"), CornerRadius = new CornerRadius(11), Padding = new Thickness(13, 11, 13, 13) });
            }
            return Float(box, Close);
        }
        static UIElement Float(UIElement box, Action close)
        {
            var card = new Border { Child = Bar(box, 0), Background = Hex("#17181C"), BorderBrush = Hex("#4A4E5C"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), Padding = new Thickness(17, 14, 17, 16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 14, 0, 14) };
            card.MouseLeftButtonUp += (_, e) => e.Handled = true;
            var veil = new Border { Child = card, Background = MeterDetail.Hex("#0B0C0E", .82) }; veil.MouseLeftButtonUp += (_, _) => close(); return veil;
        }

        UIElement Everything(List<Modules.Module> mine, List<long> worn, double width)
        {
            var box = new StackPanel(); box.Children.Add(At(Say(T("Toca un tipo, una rareza o un efecto para ver solo esos módulos.", "Click a kind, a rarity or an effect to see only those modules."), 13, SoftText), 0, 0, 0, 8));
            // By whose they are and by rarity.
            var kinds = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            void Kind(string name, string color, UIElement icon, int n, bool on, Action f, double after) => kinds.Children.Add(Hot(new Border { Child = Row(icon, At(Say(name, 13.5, color, true), icon == null ? 0 : 6, 0, 8, 1), Say($"{n}", 13, "#FFFFFF", true)), CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 6, 12, 7), Margin = new Thickness(0, 0, after, 6), BorderThickness = new Thickness(1.5), BorderBrush = Hex(on ? color : "#262931") }, () => { f(); Fill(); }, on ? "#333743" : "#262931", "#3A3F4B"));
            for (int i = 1; i <= 3; i++) { int k = i, n = mine.Count(m => m.Role == k); if (n > 0) Kind(RoleName(k), RoleColor(k), RoleIcon(k, 13), n, role == k, () => role = role == k ? 0 : k, i == 3 ? 20 : 6); }
            for (int i = 4; i >= 1; i--) { int k = i, n = mine.Count(m => m.Rank == k); if (n > 0) Kind(RankName(k), RankColor(k), null, n, rank == k, () => rank = rank == k ? 0 : k, 6); }
            box.Children.Add(kinds);
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var e in Modules.Effects)
            {
                int k = e.Index, n = mine.Count(m => m.Parts.Any(p => p.Effect == k)); if (n == 0) continue; bool on = filter == k;
                chips.Children.Add(Hot(new Border { Child = Row(EffectIcon(k, 21), At(Say(e.Name, 12.5), 5, 0, 7, 0), Say($"{n}", 12.5, "#FFFFFF", true)), CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 4, 10, 4), Margin = new Thickness(0, 0, 6, 6), BorderThickness = new Thickness(1.5), BorderBrush = Hex(on ? Styles.Accent : "#22252C") }, () => { filter = on ? -1 : k; Fill(); }, on ? Styles.AccentDark : "#22252C", on ? Styles.AccentDark : "#2E323B"));
            }
            box.Children.Add(chips);
            var list = new System.Windows.Controls.Primitives.UniformGrid { Columns = Math.Max(2, (int)(width / 272)), Margin = new Thickness(-4, 0, -4, 0) };
            foreach (var m in mine.Where(m => (role == 0 || m.Role == role) && (rank == 0 || m.Rank == rank)).Where(m => filter < 0 || m.Parts.Any(p => p.Effect == filter)).OrderByDescending(m => worn.Contains(m.Uuid)).ThenByDescending(m => filter < 0 ? m.Sum : m.Parts.First(p => p.Effect == filter).Points).ThenByDescending(m => m.Sum))
            {
                bool on = worn.Contains(m.Uuid); var t = on ? Tile(m, "#1E2B27", "#35805F", true) : Tile(m); t.Margin = new Thickness(4); list.Children.Add(t);
            }
            box.Children.Add(list); return box;
        }

        static ScrollViewer Bar(UIElement what, double at) { var s = new ScrollViewer { Content = what, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; if (at > 0) s.Loaded += (_, _) => s.ScrollToVerticalOffset(at); return s; }
        // The part that moves, and a button to go back up that shows once it is far down.
        Grid Long(UIElement what)
        {
            var room = new StackPanel(); room.Children.Add(what); room.Children.Add(new Border { Height = 56 }); // so that the button never covers the last one
            var g = new Grid(); var s = rightBar = Bar(room, rightAt); g.Children.Add(s);
            var up = Press(T("↑ Subir", "↑ To the top"), () => s.ScrollToTop()); up.HorizontalAlignment = HorizontalAlignment.Right; up.VerticalAlignment = VerticalAlignment.Bottom; up.Margin = new Thickness(0, 0, 24, 14); up.Visibility = Visibility.Collapsed; up.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = .6 };
            s.ScrollChanged += (_, _) => { up.Visibility = s.VerticalOffset > 150 ? Visibility.Visible : Visibility.Collapsed; if (s.ScrollableHeight > 0 && s.VerticalOffset > s.ScrollableHeight - 400) onBottom?.Invoke(); }; g.Children.Add(up); return g;
        }
        void Fill()
        {
            var (mine, worn, now) = world.MyModules; // Putting on or taking off modules leaves the options as they are: only what is left to change moves.
            if (now != turn) { if (turn >= 0 && found != null && !ReferenceEquals(bag, mine)) { var have = mine?.Select(m => m.Uuid).ToHashSet() ?? new(); if (found.All(x => x.Set.All(m => have.Contains(m.Uuid)))) newBag = true; else { found = null; run++; busy = false; } } turn = now; bag = mine; }
            leftAt = leftBar?.VerticalOffset ?? leftAt; string place = $"{all} {many} {option} {searched} {filter} {role} {rank}"; rightAt = place == where ? rightBar?.VerticalOffset ?? 0 : 0; where = place; leftBar = rightBar = null; fixedTop = null; onBottom = null;
            var page = new DockPanel { Width = width }; host.Content = null; host.Height = height; void Top(UIElement e) { DockPanel.SetDock(e, Dock.Top); page.Children.Add(e); }
            var head = Heading(T("Módulos", "Modules")); UIElement side = null;
            var load = At(Press(asked != null ? T("Esperando al juego...", "Waiting for the game...") : T("↻ Cargar mis módulos", "↻ Load my modules"), () => { if (asked == null) Load(); }), 0, 0, 0, 9); side = load;
            if (mine != null) { var link = At(Press(all ? T("← Volver al buscador", "← Back to the search") : T("Ver todos mis módulos", "See all my modules"), () => { all = !all; Fill(); }), 0, 0, 0, 9); side = Row(width < 780 ? null : At(Say(T($"{mine.Count} módulos, ", $"{mine.Count} modules, ") + (world.ModulesFollowed ? T("al día", "up to date") : When(world.ModulesAt)), 13, SoftText), 0, 0, 14, 9), load, At(link, 8, 0, 0, 9)); }
            Top(Ends(head, side)); if (Loading() is { } note) Top(note);
            if (mine == null)
            {
                Top(Panel(Say(T("Todavía no vi tus módulos. Toca «Cargar mis módulos», o cambia de mapa una vez con Lala abierta, y aparecen aquí.", "Your modules have not been seen yet. Press \"Load my modules\", or change maps once with Lala open, and they show up here."), 13.5, "#DDE1EA"))); page.LastChildFill = false; host.Content = page; return;
            }
            if (all) { page.Children.Add(Long(Everything(mine, worn, width - 14))); host.Content = page; return; }
            var wearing = mine.Where(m => worn.Contains(m.Uuid)).ToList(); var wear = Modules.Measure(wearing); var r = found is { Count: > 0 } ? found[Math.Min(option, found.Count - 1)] : null;
            var right = new StackPanel(); void Add(UIElement e) { if (e != null) right.Children.Add(e); }
            if (r == null) Add(Wearing(wearing, wear)); else { Add(Options(wear)); if (!many) { Add(Missing(r)); Add(Changes(r, wearing, wear)); Add(UpDown(r, wear)); } }
            var left = Goals(foundAny ? null : r); var body = new Grid(); bool narrow = width < 780;
            if (narrow) { body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Grid.SetRow(right, 1); right.Margin = new Thickness(0, 12, 0, 0); if (fixedTop != null) right.Children.Insert(0, fixedTop); }
            else { body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) }); body.ColumnDefinitions.Add(new ColumnDefinition()); ((FrameworkElement)left).VerticalAlignment = VerticalAlignment.Top; }
            body.Children.Add(left);
            if (narrow) { body.Children.Add(right); page.Children.Add(Long(body)); }
            else
            {
                var side2 = new DockPanel { Margin = new Thickness(13, 0, 0, 0) }; if (fixedTop != null) { DockPanel.SetDock(fixedTop, Dock.Top); side2.Children.Add(fixedTop); }
                side2.Children.Add(Long(right)); Grid.SetColumn(side2, 1); body.Children.Add(side2); page.Children.Add(body);
            }
            if (dialog == null && adding == null) { (air.Parent as Panel)?.Children.Remove(air); var ground = new Grid(); ground.Children.Add(page); ground.Children.Add(air); host.Content = ground; return; }
            var over = new Grid(); over.Children.Add(page); over.Children.Add(adding != null ? Adding() : Dialog()); host.Content = over;
        }
        void Fit()
        {
            if (view == null) return; // This page moves inside, so the bar of the window is not needed.
            view.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled; double room = view.ActualWidth - 48, w = Math.Clamp(room, 520, 1120), h = Math.Max(300, view.ActualHeight - 14 - 20 - (room < 520 ? 14 : 0)); if (Math.Abs(w - width) < 2 && Math.Abs(h - height) < 2) return; bool only = Math.Abs(w - width) < 2; width = w; height = h; if (only) host.Height = h; else Fill();
        }
        host.AllowDrop = true; host.PreviewDragOver += (_, e) => { if (carried == null) return; Follow(e.GetPosition(host)); if (leftBar == null) return; double y = e.GetPosition(leftBar).Y; if (y < 28) leftBar.ScrollToVerticalOffset(leftBar.VerticalOffset - 9); else if (y > leftBar.ActualHeight - 28 && y < leftBar.ActualHeight + 60) leftBar.ScrollToVerticalOffset(leftBar.VerticalOffset + 9); }; host.DragOver += (_, e) => { if (carried != null) { e.Effects = DragDropEffects.Move; e.Handled = true; } };
        // The notice goes away by itself, and the one that waits follows whether the game is open.
        bool Stale() { if (came != null && DateTime.Now - cameAt > TimeSpan.FromSeconds(20)) { came = null; return true; } if (asked != null && (capture?.GameRunning ?? false) != gameOpen) { gameOpen = !gameOpen; return true; } return false; }
        var look = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) }; look.Tick += (_, _) => { if (host.IsVisible && dialog == null && adding == null && carried == null && (Arrived() | world.MyModules.Turn != turn | Stale())) Fill(); };
        host.Loaded += (_, _) => { for (DependencyObject o = host; o != null && view == null; o = VisualTreeHelper.GetParent(o)) if (o is ScrollViewer v) { view = v; v.SizeChanged += (_, _) => { if (host.IsVisible) Fit(); }; } Fit(); };
        modulesShown = on =>
        {
            if (view != null) view.VerticalScrollBarVisibility = on ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            if (!on) { look.Stop(); stop?.Cancel(); if (busy) { busy = false; run++; } dialog = null; if (adding != null) { adding = null; SaveGoals(); } host.Content = null; modulePics.Clear(); return; }
            look.Start(); Fill();
            if (modulesDo == null) return;
            string what = modulesDo; modulesDo = null; Dispatcher.BeginInvoke(() => Pose(what)); // test pictures
        };
        void Pose(string what)
        {
            int E(string n) => Modules.Effects.First(e => e.Name == n).Index;
            goals = new() { new(E("Agility Boost"), Modules.Want.Must, 6), new(E("DMG Stack"), Modules.Want.Must, 6), new(E("Elite Strike"), what == "missing" ? Modules.Want.Must : Modules.Want.Try, 6), new(E("Life Wave"), what == "missing" ? Modules.Want.Must : Modules.Want.Have, 6) };
            foreach (var n in new[] { "Healing Boost", "Healing Enhance", "Armor", "Resistance" }) goals.Add(new(E(n), Modules.Want.Ignore, 1));
            if (what is "points" or "anypoints") by1 = Modules.First.Points;
            if (what is "prio" or "prio0") { goals = new() { new(E("DMG Stack"), Modules.Want.Must, 6), new(E("Attack SPD"), Modules.Want.Try, 6), new(E("Elite Strike"), Modules.Want.Try, 6), new(E("Agility Boost"), Modules.Want.Try, 6), new(E("Life Wave"), Modules.Want.Try, 6) }; if (what == "prio") { Beside(goals[4], goals[1].Effect, false); if (by1 != Modules.First.List || goals[1].Effect != E("Life Wave")) throw new InvalidOperationException(); } Find(false); }
            if (what is "yours" or "manydown") { by1 = Modules.First.Points; goals = new() { new(E("DMG Stack"), Modules.Want.Must, 6), new(E("Life Wave"), Modules.Want.Must, 6), new(E("Strength Boost"), Modules.Want.Try, 6), new(E("Elite Strike"), Modules.Want.Try, 6) }; }
            if (what == "empty") { goals.Clear(); Fill(); } else if (what is "all" or "alldown") { all = true; Fill(); } else if (what == "wear") Fill(); else if (what is "score" or "anypoints") Find(true); else Find(false);
            if (what is "alldown" or "manydown") { var later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(what == "manydown" ? 1 : 1.4) }; int step = 0; later.Tick += (_, _) => { if (what == "manydown" && (busy || found == null)) return; if (what == "manydown" && step++ == 0) { many = true; Fill(); return; } later.Stop(); rightBar?.ScrollToVerticalOffset(4200); }; later.Start(); }
            if (what is "many" or "pick") { var later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) }; later.Tick += (_, _) => { later.Stop(); if (what == "many") many = true; else option = Math.Min(11, (found?.Count ?? 1) - 1); Fill(); }; later.Start(); }
            if (what == "add") dialog = (E("Special Attack"), Modules.Want.Try, 6, false); if (what == "edit") dialog = (E("Healing Boost"), Modules.Want.Ignore, 1, true); if (what is "add" or "edit") Fill(); if (what == "load") { Load(); gameOpen = true; Fill(); } if (what == "changed") { var later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) }; later.Tick += (_, _) => { later.Stop(); Set(E("Strength Boost"), Modules.Want.Try, 6); Order(Modules.First.Points); }; later.Start(); } if (what == "already") { already = true; came = (337, 0, 0); cameAt = DateTime.Now; Fill(); } if (what == "came") { came = (339, 3, 1); cameAt = DateTime.Now; Fill(); } if (what == "into") { adding = Modules.Want.Ignore; before = goals.ToList(); Fill(); }
        }
        return host;
    }
}
