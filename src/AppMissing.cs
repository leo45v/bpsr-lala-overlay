using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>When part of what the game received never reached the app, the numbers of that fight are too low: it says so, how much, and gives a report to find out why.</summary>
public partial class App
{
    Window missingWin;
    internal static string Percent(double share) => share < .01 ? "<1 %" : $"{share * 100:0} %";

    /// <summary>The report to send: how much was lost, and how this PC reads the network. No names of players or accounts, no addresses.</summary>
    static string MissingReport(Meter.Fight f, string boss)
    {
        var v = Updater.Current; var c = Capture.Health();
        return string.Join("\n", $"Lala Overlay {v.Major}.{v.Minor}.{v.Build}",
            T("Pelea", "Fight") + $": {(boss == "" ? T("sin jefe", "no boss") : boss)} · {f.When:yyyy-MM-dd HH:mm} · {MeterLook.Clock(f.Seconds(Meter.All, f.Last))}",
            T("Datos perdidos", "Data lost") + $": {f.Missing * 100:0.0} % · " + T($"{f.Gaps} cortes · desde {MeterLook.Clock(f.MissedFrom)}", $"{f.Gaps} gaps · from {MeterLook.Clock(f.MissedFrom)}"),
            T("Desde que se abrió Lala:", "Since Lala was opened:"), c);
    }

    static FrameworkElement MissingView(Meter.Fight f, string boss, Action close)
    {
        var s = new StackPanel { Margin = new Thickness(20, 16, 20, 14) };
        s.Children.Add(Txt(T("A Lala le faltaron datos", "Lala missed some data"), 18, bold: true));
        var text = Txt(T("El daño real es mayor que el que ves: falta una parte de lo que mandó el juego. Al juego no le afecta.", "The real damage is higher than what you see: part of what the game sent is missing. The game is not affected."), 12.5, Styles.Soft);
        text.TextWrapping = TextWrapping.Wrap; text.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(text);
        void Line(string a, string b) => s.Children.Add(new Border { Background = Hex("#1D2025"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 7, 12, 8), Margin = new Thickness(0, 0, 0, 5), Child = Spread(Txt(a, 13), Txt(b, 13, bold: true)) });
        Line(T("Datos que faltan", "Data missing"), Percent(f.Missing));
        Line(T("Empezó a faltar", "First missing at"), MeterLook.Clock(f.MissedFrom));
        Line(T("Veces que se cortó", "Times it was cut"), f.Gaps.ToString("N0"));
        var note = Txt(T("El informe ayuda a encontrar la causa. No lleva nombres ni datos personales.", "The report helps to find the cause. It has no names or personal data."), 11.5, Styles.Soft);
        note.TextWrapping = TextWrapping.Wrap; note.Margin = new Thickness(0, 8, 0, 10); s.Children.Add(note);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var copy = MakeButton(T("Copiar informe", "Copy report"), (_, _) => { }, true);
        copy.Click += (_, _) => { try { Clipboard.SetText(MissingReport(f, boss)); copy.Content = T("Copiado", "Copied"); } catch { copy.Content = T("No se pudo copiar", "Could not copy"); } }; // another program may hold the clipboard
        row.Children.Add(copy); row.Children.Add(MakeButton(T("Cerrar", "Close"), (_, _) => close())); s.Children.Add(row);
        return new Border { Child = s, Background = Hex("#121418"), Width = 438 };
    }

    void ShowMissing(Meter.Fight f, string boss)
    {
        if (f == null) return;
        missingWin?.Close();
        var w = missingWin = DarkWindow(MissingView(f, boss, () => missingWin?.Close()), 440, 0);
        w.MinWidth = 0; w.MinHeight = 0; w.Height = double.NaN; w.SizeToContent = SizeToContent.Height; w.ResizeMode = ResizeMode.NoResize; w.Title = T("Faltan datos", "Data missing");
        w.Closed += (_, _) => { if (missingWin == w) missingWin = null; };
        w.Show();
    }

    /// <summary>In a saved fight: that its numbers are too low.</summary>
    static FrameworkElement MissingLine(Meter.Fight f, string boss)
    {
        var see = MakeButton(T("Ver detalle", "See detail"), (_, _) => ((App)Current).ShowMissing(f, boss)); see.Margin = new Thickness(0);
        var t = Txt(T($"Faltan datos: {Percent(f.Missing)}. El daño real es mayor que el que se ve aquí.", $"Data missing: {Percent(f.Missing)}. The real damage is higher than shown here."), 13, MissingColor, true); t.VerticalAlignment = VerticalAlignment.Center;
        return new Border { BorderBrush = Hex(MissingColor), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 7, 8, 7), Margin = new Thickness(0, 10, 0, 0), Child = Spread(t, see) };
    }
    internal const string MissingColor = "#F2C230";
}
