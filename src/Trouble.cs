using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What happened in a fight, second by second (when it began, when the game said you left combat, why the meter closed it), to find out why the meter showed something odd.
/// It stays on this PC; no names of players or accounts, no addresses.
/// </summary>
public static class Trouble
{
    /// <summary>The meter as it closed the fight before, so a fight cut in two can be told.</summary>
    public sealed class Before { public double End; public int? Scene; public int Boss; public double Life; public bool Killed, Wiped; public int People; public List<(double T, string What)> Notes = new(); }
    const int MostNotes = 80;
    public static void Note(Meter.Fight f, double t, string what) { if (f != null && f.Notes.Count < MostNotes) f.Notes.Add((t, what)); }

    static int Players(Meter.Fight f) => f.People.Values.Count(p => p.Hits > 0 && (p.Own || p.Mate));
    static int BossOf(Meter.Fight f) => f.BossUuid == 0 ? 0 : f.Targets[f.BossUuid].Id;
    public static Before Keep(Meter.Fight f, double t) => new() { End = t, Scene = f.Scene, Boss = BossOf(f), Life = f.BossLife, Killed = f.BossKilled, Wiped = f.Wiped, People = Players(f), Notes = f.Notes };

    /// <summary>What was odd in the fight; empty when nothing was.</summary>
    public static List<string> Odd(Meter.Fight f, Before b)
    {
        var odd = new List<string>(); int boss = BossOf(f);
        if (b != null && boss != 0 && b.Scene == f.Scene && !b.Killed && !b.Wiped)
        {
            if (b.Boss == boss && b.Life > 0 && f.FirstLife > 0 && f.FirstLife < .98 && f.FirstLife <= b.Life + .01) odd.Add(T("El medidor volvió a cero en medio del jefe", "The meter went back to zero in the middle of the boss"));
            else if (b.Boss == 0 && b.People >= 10 && f.Start - b.End < 60) odd.Add(T("El medidor volvió a cero justo antes del jefe", "The meter went back to zero right before the boss"));
        }
        if (f.Incomplete) odd.Add(T($"Faltan datos del juego: {App.Percent(f.Missing)}", $"Data of the game is missing: {App.Percent(f.Missing)}"));
        if (boss != 0 && f.Last - f.Start > 60) { int none = f.People.Values.Count(p => p.Mate && !p.Own && p.Hits == 0 && p.Heal == 0 && p.Taken > 0); if (none >= 3) odd.Add(T($"{none} jugadores se quedaron en 0", $"{none} players stayed at 0")); }
        return odd;
    }

    public static string Report(Meter m, Meter.Fight f, Before b)
    {
        var v = Updater.Current; var s = new List<string>(); int boss = BossOf(f); var odd = Odd(f, b);
        s.Add(odd.Count == 0 ? T("Nada raro en esta pelea", "Nothing odd in this fight") : string.Join(" · ", odd));
        s.Add($"Lala Overlay {v.Major}.{v.Minor}.{v.Build} · {f.When:yyyy-MM-dd HH:mm} · {(boss == 0 ? T("sin jefe", "no boss") : m.MonsterName(boss))}" + (f.Scene is { } place ? " · " + T("lugar", "place") + $" {place}" : ""));
        s.Add(T($"{Players(f)} jugadores con daño · datos perdidos: {f.Missing * 100:0.0} %", $"{Players(f)} players with damage · data lost: {f.Missing * 100:0.0} %"));
        if (b != null && f.Start - b.End < 120 && b.Scene == f.Scene)
        {
            s.Add(""); s.Add(T("LA PELEA DE ANTES", "THE FIGHT BEFORE"));
            foreach (var (t, w) in b.Notes.TakeLast(6)) s.Add(At(t - f.Start) + "\t" + w);
        }
        s.Add(""); s.Add(T("ESTA PELEA", "THIS FIGHT"));
        foreach (var (t, w) in f.Notes) s.Add(At(t - f.Start) + "\t" + w);
        s.Add(""); s.Add(T("CÓMO LEE ESTA PC", "HOW THIS PC READS")); s.AddRange(Capture.Health().Split('\n'));
        return string.Join("\n", s);
    }
    static string At(double t) { int s = (int)Math.Round(Math.Abs(t)); return $"{(t < -.5 ? "-" : "")}{s / 60}:{s % 60:00}"; }

    static string FileOf(DateTime when) => Path.Combine(MeterHistory.Folder, "informes", when.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture) + ".txt");
    public static void Save(DateTime when, string report) { try { string file = FileOf(when); Directory.CreateDirectory(Path.GetDirectoryName(file)); for (int i = 2; File.Exists(file); i++) file = FileOf(when)[..^4] + $"-{i}.txt"; File.WriteAllText(file, report); } catch { } } // no room or no permission: the fight itself is kept apart
    /// <summary>The report of a saved fight; null when it has none (saved by an earlier version).</summary>
    public static string Load(DateTime when) { try { string file = FileOf(when); return File.Exists(file) ? File.ReadAllText(file) : null; } catch { return null; } }
    public static bool IsOdd(string report) => report != null && !report.StartsWith("Nada raro") && !report.StartsWith("Nothing odd");
}

public partial class App
{
    Window troubleWin;
    internal static FrameworkElement TroubleView(string report, Action close)
    {
        var lines = report.Split('\n'); var s = new StackPanel { Margin = new Thickness(20, 16, 20, 14) };
        var head = Txt(lines[0], 17, Trouble.IsOdd(report) ? MissingColor : Styles.Ink, true); head.TextWrapping = TextWrapping.Wrap; head.Margin = new Thickness(0, 0, 0, 6); s.Children.Add(head);
        var list = new StackPanel();
        foreach (string l in lines.Skip(1))
        {
            int tab = l.IndexOf('\t');
            if (l == "") { list.Children.Add(new Border { Height = 10 }); continue; }
            if (tab < 0) { bool title = l == l.ToUpperInvariant() && !l.Any(char.IsDigit); var x = Txt(l, title ? 11.5 : 12.5, title ? Styles.Accent : Styles.Soft, title); x.TextWrapping = TextWrapping.Wrap; x.Margin = new Thickness(0, 0, 0, 3); list.Children.Add(x); continue; }
            var g = new Grid { Margin = new Thickness(0, 0, 0, 3) }; g.ColumnDefinitions.Add(new() { Width = new GridLength(52) }); g.ColumnDefinitions.Add(new());
            g.Children.Add(Txt(l[..tab], 12.5, Styles.Soft)); var w = Txt(l[(tab + 1)..], 12.5); w.TextWrapping = TextWrapping.Wrap; Grid.SetColumn(w, 1); g.Children.Add(w); list.Children.Add(g);
        }
        s.Children.Add(new ScrollViewer { Content = list, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var note = Txt(T("Se queda en tu PC. No lleva nombres de jugadores.", "It stays on your PC. It has no names of players."), 11.5, Styles.Soft); note.Margin = new Thickness(0, 10, 0, 10); s.Children.Add(note);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var copy = MakeButton(T("Copiar informe", "Copy report"), (_, _) => { }, true);
        copy.Click += (_, _) => { try { Clipboard.SetText(report); copy.Content = T("Copiado", "Copied"); } catch { copy.Content = T("No se pudo copiar", "Could not copy"); } }; // another program may hold the clipboard
        row.Children.Add(copy); row.Children.Add(MakeButton(T("Cerrar", "Close"), (_, _) => close())); s.Children.Add(row);
        return new Border { Child = s, Background = Hex("#121418"), Width = 518 };
    }
    void ShowTrouble(string report)
    {
        troubleWin?.Close();
        var w = troubleWin = DarkWindow(TroubleView(report, () => troubleWin?.Close()), 520, 0);
        w.MinWidth = 0; w.MinHeight = 0; w.Height = double.NaN; w.SizeToContent = SizeToContent.Height; w.ResizeMode = ResizeMode.NoResize; w.Title = T("Informe de la pelea", "Fight report");
        w.Closed += (_, _) => { if (troubleWin == w) troubleWin = null; };
        w.Show();
    }
    /// <summary>In a saved fight: that something odd happened with the meter.</summary>
    static FrameworkElement TroubleLine(string report)
    {
        var see = MakeButton(T("Ver informe", "See report"), (_, _) => ((App)Current).ShowTrouble(report)); see.Margin = new Thickness(0);
        var t = Txt(report.Split('\n')[0], 13, MissingColor, true); t.VerticalAlignment = VerticalAlignment.Center;
        return new Border { BorderBrush = Hex(MissingColor), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 7, 8, 7), Margin = new Thickness(0, 10, 0, 0), Child = Spread(t, see) };
    }
}
