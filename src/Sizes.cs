using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The general size: of this window, and of every panel over the game at once (each panel keeps its own size on top of it). Saved in tamano.txt.</summary>
public partial class App
{
    static readonly string SizeFile = Path.Combine(SettingsFolder, "tamano.txt");
    double windowScale = 1, windowW = 1210, windowH = 780;

    /// <summary>Light mode: the panels are drawn again as little as possible.</summary>
    static bool light; static readonly string LightFile = Path.Combine(SettingsFolder, "ligero.txt");
    static void SaveLight() { try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(LightFile, light ? "1" : "0"); } catch { } }

    void LoadSizes()
    {
        try { light = File.Exists(LightFile) && File.ReadAllText(LightFile).Trim() == "1"; } catch { }
        try
        {
            var x = File.ReadAllText(SizeFile).Split(';').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            if (x.Length < 4 || x.Any(v => !double.IsFinite(v))) return;
            windowScale = Math.Clamp(x[0], .7, 1.6); Overlay.Everything = Math.Clamp(x[1], .5, 2);
            windowW = Math.Clamp(x[2], 700, 4000); windowH = Math.Clamp(x[3], 480, 3000);
        }
        catch { }
    }
    void SaveSizes()
    {
        try { Directory.CreateDirectory(SettingsFolder); File.WriteAllText(SizeFile, string.Join(";", new[] { windowScale, Overlay.Everything, windowW, windowH }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)))); } catch { }
    }
    void ApplyWindowScale() { if (panel?.Content is FrameworkElement body) body.LayoutTransform = windowScale == 1 ? Transform.Identity : new ScaleTransform(windowScale, windowScale); }
    void ApplyPanelScale() { foreach (var w in Panels) w?.Rescale(); }

    UIElement SizeCard()
    {
        var box = new StackPanel();
        void Row(string name, string help, double min, double max, double value, Action<double> live, Action done)
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var n = new StackPanel { Margin = new Thickness(0, 0, 24, 0) };
            n.Children.Add(new TextBlock { Text = name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
            n.Children.Add(new TextBlock { Text = help, FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            g.Children.Add(n);
            var label = new TextBlock { Text = $"{value * 100:0}%", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Accent), Width = 48, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var s = new Slider { Minimum = min * 100, Maximum = max * 100, Value = value * 100, Width = 220, IsSnapToTickEnabled = true, TickFrequency = 5, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true };
            System.Windows.Automation.AutomationProperties.SetName(s, name);
            s.ValueChanged += (_, _) => { label.Text = $"{s.Value:0}%"; live(s.Value / 100); };
            s.PreviewMouseLeftButtonUp += (_, _) => done(); s.LostKeyboardFocus += (_, _) => done();
            var reset = new TextBlock { Text = "\uE72C", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, Foreground = Hex(Styles.Soft), Cursor = Cursors.Hand, Padding = new Thickness(10, 4, 0, 4), VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Volver al 100%", "Back to 100%") };
            reset.MouseLeftButtonUp += (_, _) => { s.Value = 100; done(); };
            var r = new StackPanel { Orientation = Orientation.Horizontal }; r.Children.Add(s); r.Children.Add(label); r.Children.Add(reset);
            Grid.SetColumn(r, 1); g.Children.Add(r); box.Children.Add(g);
        }
        // The window changes size when the slider is let go: changing it while dragging would move the slider away from the mouse.
        double wanted = windowScale;
        Row(T("Tamaño de esta ventana", "Size of this window"), T("Letras, botones y todo lo demás. También puedes estirar la ventana desde los bordes.", "Text, buttons and everything else. You can also stretch the window from its edges."), .7, 1.6, windowScale, v => wanted = v, () => { if (wanted == windowScale) return;
            // The window grows and shrinks with its contents, as far as the screen allows.
            double by = wanted / windowScale; windowScale = wanted; ApplyWindowScale();
            if (panel.WindowState == WindowState.Normal)
            {
                var screen = SystemParameters.WorkArea; panel.Width = Math.Clamp(panel.ActualWidth * by, panel.MinWidth, screen.Width); panel.Height = Math.Clamp(panel.ActualHeight * by, panel.MinHeight, screen.Height);
                panel.Left = Math.Max(screen.Left, Math.Min(panel.Left, screen.Right - panel.Width)); panel.Top = Math.Max(screen.Top, Math.Min(panel.Top, screen.Bottom - panel.Height));
            }
             SaveSizes(); });
        Row(T("Tamaño de todos los paneles", "Size of every panel"), T("Agranda o achica a la vez todo lo que se ve sobre el juego. Cada panel conserva además su propio tamaño.", "Makes everything shown over the game bigger or smaller at once. Each panel also keeps its own size."), .5, 2, Overlay.Everything, v => { Overlay.Everything = v; ApplyPanelScale(); }, SaveSizes);
        var mode = new Grid { Margin = new Thickness(0, 6, 0, 8) }; mode.ColumnDefinitions.Add(new ColumnDefinition()); mode.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var about = new StackPanel { Margin = new Thickness(0, 0, 24, 0) };
        about.Children.Add(new TextBlock { Text = T("Modo ligero", "Light mode"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Hex(Styles.Ink) });
        about.Children.Add(new TextBlock { Text = T("Los paneles se actualizan menos veces: el medidor lee la pelea dos veces por segundo. Pruébalo si el juego va lento con la app abierta, sobre todo con la generación de fotogramas (DLSS o FSR).", "The panels refresh less often: the meter reads the fight twice a second. Try it if the game runs slowly with the app open, above all with frame generation (DLSS or FSR)."), FontSize = 12, Foreground = Hex(Styles.Soft), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        mode.Children.Add(about);
        var pick = Segmented(new[] { T("Apagado", "Off"), T("Encendido", "On") }, light ? 1 : 0, i => { light = i == 1; SaveLight(); }); if (pick is FrameworkElement pe) pe.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(pick, 1); mode.Children.Add(pick); box.Children.Add(mode);
        return new Border { Child = box, Background = Hex(Styles.Card), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 10, 18, 10), Margin = new Thickness(0, 14, 0, 0) };
    }

    // Void Corruption: the black orbs put it on you and each stack makes you take 1% more damage.
    static readonly int[] VoidIds = { 881613 };
    int voidStacks; readonly List<(int Id, int Stacks, double Ends, double Total)> voidBuffs = new();
    void PulseVoid(int n)
    {
        if (n % 6 != 0 || !world.Reading) return;
        if (!Mechanics.IsOn("denvel") || !Mechanics.IsOn("denvel.void")) { voidStacks = 0; return; }
        world.MyBuffs(voidBuffs); int now = 0;
        foreach (var b in voidBuffs) if (Array.IndexOf(VoidIds, b.Id) >= 0) now = Math.Max(now, b.Stacks);
        if (now > voidStacks && GameInFront()) trackAlerts.Add(now > 1 ? T($"Void Corruption {now} · recibes +{now}% de daño", $"Void Corruption {now} · you take +{now}% damage") : T("Void Corruption: esquiva las bolas negras", "Void Corruption: dodge the black orbs"), now >= 20 ? Brushes.OrangeRed : Brushes.Orange, world.Clock());
        else if (now == 0 && voidStacks > 0 && GameInFront()) trackAlerts.Add(T("Void Corruption: limpio", "Void Corruption: clean"), Brushes.LightGreen, world.Clock());
        voidStacks = now;
    }
    void ShowAlerts(int n)
    {
        trackAlerts.Tick(world.Clock());
        bool show = GameInFront() && showTrackAlerts && trackAlerts.Any;
        if (show && !alertWindow.IsVisible) alertWindow.Show(); else if (!show && alertWindow.IsVisible) alertWindow.Hide();
        if (show && n % 60 == 0) alertWindow.BringToFront();
    }
}
