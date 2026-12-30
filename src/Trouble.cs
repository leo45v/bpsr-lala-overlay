using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// What happened in a fight, second by second (when it began, when the game said you left combat, why the meter closed it), to find out why the meter showed something odd.
/// It has no names of players or accounts, no addresses. What is sent, if the player agrees, is made in <see cref="Post"/>.
/// </summary>
public static class Trouble
{
    /// <summary>The meter as it closed the fight before, so a fight cut in two can be told.</summary>
    public sealed class Before { public double End; public int? Scene; public int Boss; public double Life; public bool Killed, Wiped, Quiet; /* Quiet: closed after two minutes with nobody hitting the boss: hitting it later is another fight, not a mistake */ public int People; public List<(double T, string What)> Notes = new(); }
    const int MostNotes = 80;
    public static void Note(Meter.Fight f, double t, string what) { if (f != null && f.Notes.Count < MostNotes) f.Notes.Add((t, what)); }

    static int Players(Meter.Fight f) => f.People.Values.Count(p => p.Hits > 0 && (p.Own || p.Mate));
    static int BossOf(Meter.Fight f) => f.BossUuid == 0 ? 0 : f.Targets[f.BossUuid].Id;
    public static Before Keep(Meter.Fight f, double t) => new() { End = t, Scene = f.Scene, Boss = BossOf(f), Life = f.BossLife, Killed = f.BossKilled, Wiped = f.Wiped, People = Players(f), Notes = f.Notes };

    /// <summary>What was odd in the fight; empty when nothing was.</summary>
    public static List<(string Kind, string What)> Odd(Meter.Fight f, Before b)
    {
        var odd = new List<(string, string)>(); int boss = BossOf(f);
        if (b != null && boss != 0 && b.Scene == f.Scene && !b.Killed && !b.Wiped && !b.Quiet)
        {
            if (b.Boss == boss && b.Life > 0 && f.FirstLife > 0 && f.FirstLife < .98 && f.FirstLife <= b.Life + .01) odd.Add(("reset", T("El medidor volvió a cero en medio del jefe", "The meter went back to zero in the middle of the boss")));
            else if (b.Boss == 0 && b.People >= 10 && f.Start - b.End < 60) odd.Add(("split", T("El medidor volvió a cero justo antes del jefe", "The meter went back to zero right before the boss")));
        }
        if (f.Errors.Count > 0) odd.Add(("error", T("Lala falló por dentro en la pelea", "Lala failed inside during the fight")));
        if (f.Stuck is { } k) odd.Add(("stuck", T($"Los números se quedaron quietos: se veía {MeterLook.Short(k.Shown)} y eran {MeterLook.Short(k.Counted)}", $"The numbers got stuck: {MeterLook.Short(k.Shown)} was shown and it was {MeterLook.Short(k.Counted)}")));
        if (f.Incomplete) odd.Add(("missing", T($"Faltan datos del juego: {App.Percent(f.Missing)}", $"Data of the game is missing: {App.Percent(f.Missing)}")));
        if (Midnight(boss) && Lost(f) is { } lost && Share(f) is > 0 and var share && Math.Abs(lost.Hit / (lost.Life * share) - 1) > .03) odd.Add(("life", T($"El daño no cuadra con la vida del jefe: debía ser {MeterLook.Short(lost.Life * share)} y Lala contó {MeterLook.Short(lost.Hit)}", $"The damage does not match the boss's life: it should be {MeterLook.Short(lost.Life * share)} and Lala counted {MeterLook.Short(lost.Hit)}")));
        if (boss != 0 && f.Last - f.Start > 60) { int none = f.People.Values.Count(p => p.Mate && !p.Own && p.Hits == 0 && p.Heal == 0 && p.Taken > 0); if (none >= 3) odd.Add(("zero", T($"{none} jugadores se quedaron en 0", $"{none} players stayed at 0"))); }
        return odd;
    }

    /// <summary>Midnight Sun, the boss whose damage is known to follow its life all along the fight.</summary>
    static bool Midnight(int boss) => boss is 103500 or 103510; // Hard and Nightmare
    /// <summary>The damage shown for each point of life the boss loses, measured in the fight itself: the middle one of its ten-second stretches. In the raids recorded it was 1.08, 1.4 or 1.8, always the same within a fight. 0: too short to know.</summary>
    static double Share(Meter.Fight f)
    {
        var l = new List<double>(); for (int i = 1; i < f.LifeMarks.Count; i++) { var (_, was, before) = f.LifeMarks[i - 1]; var (_, life, now) = f.LifeMarks[i]; if (was - life > .002) l.Add((now - before) / ((was - life) * f.BossMax)); }
        if (l.Count < 4) return 0; l.Sort(); return l[l.Count / 2];
    }
    /// <summary>The life the boss lost in the fight and the damage counted on it; null when it is not known.</summary>
    static (double Life, double Hit)? Lost(Meter.Fight f)
    {
        if (f.BossUuid == 0 || f.BossMax <= 0 || f.FirstLife <= 0 || f.BossLife < 0 && !f.BossKilled) return null;
        double life = (f.FirstLife - (f.BossKilled ? 0 : f.BossLife)) * f.BossMax; return life < f.BossMax * .05 ? null : (life, f.Targets[f.BossUuid].Damage);
    }

    /// <summary>When something was odd, the report goes to the ones to be sent (see <see cref="Outbox"/>), with the players: their names, class and damage help to compare it with the same fight seen from another PC.</summary>
    public static void Post(Meter m, Meter.Fight f, Before b)
    {
        var odd = Odd(f, b); if (odd.Count == 0) return;
        int boss = BossOf(f); string text = Report(m, f, b) + "\n\n" + T("JUGADORES", "PLAYERS") + "\n" + string.Join("\n", f.People.Values.Where(p => p.Own || p.Mate).OrderByDescending(p => p.Damage[0]).Take(40).Select(p => $"{MeterLook.Short(p.Damage[0])}\t{p.Name} · {App.ClassName(p.Class)} · {p.Hits} " + T("golpes", "hits") + (p.Own ? T(" · yo", " · me") : "") + (p.Hits > 0 ? "" : T($" · recibió {MeterLook.Short(p.Taken)} · a la vista {p.Watched:0} s", $" · took {MeterLook.Short(p.Taken)} · in sight {p.Watched:0} s"))));
        var kinds = odd.Select(x => x.Kind).ToList(); string name = boss == 0 ? "" : m.MonsterName(boss); int scene = f.Scene ?? 0, refresh = App.MeterEvery; var when = f.When;
        if (World.SaveNow) Outbox.Add(when, kinds, boss, name, scene, refresh, text); else Task.Run(() => Outbox.Add(when, kinds, boss, name, scene, refresh, text));
    }

    public static string Report(Meter m, Meter.Fight f, Before b)
    {
        var v = Updater.Current; var s = new List<string>(); int boss = BossOf(f); var odd = Odd(f, b);
        s.Add(odd.Count == 0 ? T("Nada raro en esta pelea", "Nothing odd in this fight") : string.Join(" · ", odd.Select(x => x.What)));
        s.Add($"Lala Overlay {v.Major}.{v.Minor}.{v.Build} · {f.When:yyyy-MM-dd HH:mm} · {(boss == 0 ? T("sin jefe", "no boss") : m.MonsterName(boss))}" + (f.Scene is { } place ? " · " + T("lugar", "place") + $" {place}" : ""));
        s.Add(T($"{Players(f)} jugadores con daño · datos perdidos: {f.Missing * 100:0.0} %", $"{Players(f)} players with damage · data lost: {f.Missing * 100:0.0} %"));
        if (Lost(f) is { } l) s.Add(T($"El jefe perdió {MeterLook.Short(l.Life)} de vida · daño contado: {MeterLook.Short(l.Hit)} ({l.Hit / l.Life * 100:0.0} %)", $"The boss lost {MeterLook.Short(l.Life)} of life · damage counted: {MeterLook.Short(l.Hit)} ({l.Hit / l.Life * 100:0.0} %)"));
        if (b != null && f.Start - b.End < 120 && b.Scene == f.Scene)
        {
            s.Add(""); s.Add(T("LA PELEA DE ANTES", "THE FIGHT BEFORE"));
            foreach (var (t, w) in b.Notes.TakeLast(6)) s.Add(At(t - f.Start) + "\t" + w);
        }
        s.Add(""); s.Add(T("ESTA PELEA", "THIS FIGHT"));
        foreach (var (t, w) in f.Notes) s.Add(At(t - f.Start) + "\t" + w);
        if (f.Errors.Count > 0) { s.Add(""); s.Add(T("FALLAS DE LALA", "FAILURES OF LALA")); s.AddRange(f.Errors); }
        s.Add(""); s.Add(T("QUÉ CONTÓ", "WHAT IT COUNTED")); s.AddRange(Counted(m, f));
        s.Add(""); s.Add(T("CÓMO ESTÁ EL MEDIDOR", "HOW THE METER IS SET")); s.AddRange(Settings(f));
        s.Add(""); s.Add(T("CÓMO ESTABA LA PC", "HOW THE PC WAS")); s.AddRange(f.Load.Lines(App.MeterEvery, f.StuckAt)); if (f.Stuck is { } k) s.Add(T($"Quieto {k.Seconds:0.0} s, desde {At(f.StuckAt)}", $"Stuck for {k.Seconds:0.0} s, from {At(f.StuckAt)}"));
        s.Add(""); s.Add(T("CÓMO LEE ESTA PC", "HOW THIS PC READS")); s.AddRange(Capture.Health().Split('\n'));
        // The moments with the most data lost, in order: all at once is a cut; little by little, a PC or a network that cannot keep up.
        if (f.BytesMissed > 0) s.Add(T("Perdido por momento: ", "Lost by moment: ") + string.Join(", ", f.LostIn.Where(x => x.Value.Missed > 0).OrderByDescending(x => x.Value.Missed).Take(10).OrderBy(x => x.Key).Select(x => $"{At(x.Key * 10)} {100.0 * x.Value.Missed / Math.Max(1, x.Value.Read + x.Value.Missed):0} %")));
        return string.Join("\n", s);
    }
    /// <summary>The same damage counted in the three ways the meter can show it, and what it went to: a boss that is there twice shows here.</summary>
    static IEnumerable<string> Counted(Meter m, Meter.Fight f)
    {
        yield return T("Todo", "All") + $": {MeterLook.Short(f.Total(Meter.All))} · " + T("jefes y élites", "bosses and elites") + $": {MeterLook.Short(f.Total(1))} · " + T("jefes", "bosses") + $": {MeterLook.Short(f.Total(2))} · " + T("duración", "length") + $" {At(f.Last - f.Start)}, " + T("en pausa", "paused") + $" {f.Idle:0} s";
        foreach (var (u, x) in f.Targets.OrderByDescending(x => x.Value.Damage).Take(6)) yield return $"{MeterLook.Short(x.Damage)}\t{m.MonsterName(x.Id)} ({x.Id})" + (u == f.BossUuid ? T(" · el jefe de la pelea", " · the boss of the fight") : "") + (f.Fallen.Contains(u) ? T(" · cayó", " · fell") : "");
        if (f.Targets.Count > 6) yield return T($"Y {f.Targets.Count - 6} más", $"And {f.Targets.Count - 6} more");
    }
    /// <summary>The settings that change the numbers: two meters may differ only because of them.</summary>
    static IEnumerable<string> Settings(Meter.Fight f)
    {
        yield return T("Cuenta", "Counts") + ": " + new[] { T("todo", "all"), T("jefes y élites", "bosses and elites"), T("jefes", "bosses") }[MeterLook.Targets] + " · " + T("de", "of") + " " + new[] { T("mí", "me"), T("mi grupo", "my group"), T("todos", "everyone") }[MeterLook.Whose];
        yield return T("La pelea sigue mientras", "The fight goes on while") + " " + new[] { T("el juego lo dice", "the game says so"), T("yo golpeo", "I hit"), T("mi grupo golpea", "my group hits") }[MeterLook.Combat] + T($" · se cierra a los {Meter.Pause:0} s", $" · it closes after {Meter.Pause:0} s") + (MeterLook.ClearOnZone ? T(" · se borra al cambiar de zona", " · cleared when changing zone") : "");
        int layout = f.Raid ? MeterLook.RaidLayout : MeterLook.Layout; yield return T("Forma", "Layout") + $" {layout} · " + T("ancho", "width") + $" {MeterLook.Widths[layout]:0}" + (f.Raid ? " · raid" : "") + (MeterLook.Folded ? T(" · plegado", " · folded") : "") + (MeterLook.Shown ? "" : T(" · oculto", " · hidden"));
    }
    /// <summary>Notes that something failed inside the app: what and in which part, without its message (it may have a path of this PC).</summary>
    public static void Fail(World w, Exception x)
    {
        try
        {
            while (x.InnerException != null && x is System.Reflection.TargetInvocationException or AggregateException) x = x.InnerException;
            string where = string.Join(" < ", new System.Diagnostics.StackTrace(x, false).GetFrames().Select(s => s.GetMethod()).Where(q => q?.DeclaringType != null).Take(6).Select(q => q.DeclaringType.Name + "." + q.Name)), said = x.GetType().Name + ": " + where;
            w?.ReadMeter(m => { if (m.Now is { Ended: false } f && f.Errors.Count < 5 && !f.Errors.Contains(said)) { f.Errors.Add(said); Note(f, w.Now, T("Lala falla por dentro", "Lala fails inside")); } return 0; });
        }
        catch { } // it is only a note
    }
    internal static string At(double t) { int s = (int)Math.Round(Math.Abs(t)); return $"{(t < -.5 ? "-" : "")}{s / 60}:{s % 60:00}"; }

    static string FileOf(DateTime when) => Path.Combine(MeterHistory.Folder, "informes", when.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture) + ".txt");
    public static void Save(DateTime when, string report) { try { string file = FileOf(when); Directory.CreateDirectory(Path.GetDirectoryName(file)); for (int i = 2; File.Exists(file); i++) file = FileOf(when)[..^4] + $"-{i}.txt"; File.WriteAllText(file, report); } catch { } } // no room or no permission: the fight itself is kept apart
    public static void Forget(DateTime when) { try { File.Delete(FileOf(when)); } catch { } }
    /// <summary>The report of a saved fight; null when it has none (saved by an earlier version).</summary>
    public static string Load(DateTime when) { try { string file = FileOf(when); return File.Exists(file) ? File.ReadAllText(file) : null; } catch { return null; } }
    public static bool IsOdd(string report) => report != null && !report.StartsWith("Nada raro") && !report.StartsWith("Nothing odd");
}

public partial class App
{
    Window troubleWin;
    internal static FrameworkElement TroubleView(string report, Action close, string foot = null)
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
        var note = Txt(foot ?? T("Este texto no lleva nombres de jugadores. Lo que se envía está en «Informes enviados».", "This text has no names of players. What is sent is in “Reports sent”."), 11.5, Styles.Soft); note.TextWrapping = TextWrapping.Wrap; note.Margin = new Thickness(0, 10, 0, 10); s.Children.Add(note);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var copy = MakeButton(T("Copiar informe", "Copy report"), (_, _) => { }, true);
        copy.Click += (_, _) => { try { Clipboard.SetText(report); copy.Content = T("Copiado", "Copied"); } catch { copy.Content = T("No se pudo copiar", "Could not copy"); } }; // another program may hold the clipboard
        row.Children.Add(copy); row.Children.Add(MakeButton(T("Cerrar", "Close"), (_, _) => close())); s.Children.Add(row);
        return new Border { Child = s, Background = Hex("#121418"), Width = 518 };
    }
    void ShowTrouble(string report, string foot = null)
    {
        troubleWin?.Close();
        var w = troubleWin = DarkWindow(TroubleView(report, () => troubleWin?.Close(), foot), 520, 0);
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
