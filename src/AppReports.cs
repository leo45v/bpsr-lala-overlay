using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The page of the reports sent (see <see cref="Outbox"/>): the permission, what goes in one, and each of them with exactly what left this PC.</summary>
public partial class App
{
    const int ReportsPage = 12;
    Action<bool> reportsShown; Action reportsChanged; Grid reportAsk;

    static string[] WhatGoes => new[]
    {
        T("Qué no cuadró y los dos números.", "What did not add up and both numbers."),
        T("El jefe, el lugar, la hora y lo que pasó en la pelea, segundo a segundo.", "The boss, the place, the time and what happened in the fight, second by second."),
        T("Los jugadores de la pelea: nombre, clase y daño.", "The players of the fight: name, class and damage."),
        T("La versión de Lala y cómo lee los datos del juego en tu PC.", "The version of Lala and how it reads the game's data on your PC."),
        T("Cómo tienes el medidor y qué tan ocupada estaba la PC.", "How your meter is set and how busy the PC was."),
    };

    /// <summary>The question, once. Until it is answered nothing is sent.</summary>
    UIElement AskReports(Action done)
    {
        var s = new StackPanel();
        s.Children.Add(Txt(T("¿Quieres enviar un informe cuando los números no cuadren?", "Do you want to send a report when the numbers do not add up?"), 15, bold: true));
        var t = Txt(T("Ayuda a corregir los errores de Lala. Solo se envía si algo salió mal en una pelea, y lleva los nombres de los jugadores de esa pelea. Puedes ver cada informe en el menú, en «Informes enviados», y ahí mismo cambiar tu respuesta cuando quieras.", "It helps to fix the errors of Lala. It is only sent when something went wrong in a fight, and it has the names of the players of that fight. You can see each report in the menu, in “Reports sent”, and change your answer there whenever you want."), 12.5, Styles.Soft);
        t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 5, 0, 11); s.Children.Add(t);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(MakeButton(T("Sí, enviar", "Yes, send"), (_, _) => { Outbox.Permission = Outbox.Will.Yes; done(); }, true)); row.Children.Add(MakeButton("No", (_, _) => { Outbox.Permission = Outbox.Will.No; done(); })); s.Children.Add(row);
        return new Border { Child = s, Padding = new Thickness(16, 13, 16, 12), Margin = new Thickness(0, 0, 0, 14), CornerRadius = new CornerRadius(8), Background = Hex("#1A1B1F"), BorderBrush = Hex(Styles.Accent), BorderThickness = new Thickness(1) };
    }

    /// <summary>The question over the window (not over the game) the first time it opens, until it is answered. The bar at the top stays free, to move or close the window.</summary>
    void AskOnOpening(Grid root)
    {
        reportAsk = null; if (Outbox.Permission != Outbox.Will.NotAsked) return;
        var card = (Border)AskReports(ShowAsk); card.MaxWidth = 520; card.Margin = new Thickness(24); card.VerticalAlignment = VerticalAlignment.Center; card.HorizontalAlignment = HorizontalAlignment.Center;
        reportAsk = new Grid { Background = MeterDetail.Hex("#0B0C0E", .8) }; reportAsk.Children.Add(card);
        Grid.SetRow(reportAsk, 1); Grid.SetColumnSpan(reportAsk, 2); Panel.SetZIndex(reportAsk, 10); root.Children.Add(reportAsk);
    }
    void ShowAsk() { if (reportAsk != null && Outbox.Permission != Outbox.Will.NotAsked) { ((Grid)reportAsk.Parent)?.Children.Remove(reportAsk); reportAsk = null; } }

    /// <summary>Tries again what could not be sent, and listens to what changes.</summary>
    void StartReports()
    {
        Outbox.Changed += () => Dispatcher.BeginInvoke(() => { ShowAsk(); reportsChanged?.Invoke(); });
        var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) }; t.Tick += (_, _) => Outbox.Send(); t.Start(); Task.Run(() => { MeterHistory.Sweep(); Outbox.Clean(); Outbox.Send(); });
    }

    UIElement BuildReports()
    {
        var host = new ContentControl(); void Fill() => host.Content = ReportsContent(Fill);
        reportsShown = on => { reportsChanged = on ? Fill : null; if (on) Fill(); else host.Content = null; };
        return host;
    }

    UIElement ReportsContent(Action again)
    {
        var page = new StackPanel { Width = 760, HorizontalAlignment = HorizontalAlignment.Left }; var will = Outbox.Permission; var all = Outbox.List();
        page.Children.Add(Txt(T("Informes enviados", "Reports sent"), 20, bold: true));
        var about = Txt(T("Al terminar una pelea, Lala revisa que sus números cuadren. Si algo no cuadra, prepara un informe para encontrar la causa.", "When a fight ends, Lala checks that its numbers add up. If something does not, it makes a report to find the cause."), 12.5, Styles.Soft);
        about.TextWrapping = TextWrapping.Wrap; about.Margin = new Thickness(0, 4, 0, 14); page.Children.Add(about);
        if (will == Outbox.Will.NotAsked) page.Children.Add(AskReports(again));
        else page.Children.Add(new Border { Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 14), CornerRadius = new CornerRadius(8), Background = Hex("#1A1B1F"), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1),
            Child = Spread(Txt(T("Enviar informes cuando algo no cuadre", "Send reports when something does not add up"), 13.5), Switch(will == Outbox.Will.Yes, on => { Outbox.Permission = on ? Outbox.Will.Yes : Outbox.Will.No; })) });

        page.Children.Add(Txt(T("Qué lleva un informe", "What a report has"), 13.5, bold: true));
        foreach (string x in WhatGoes) { var l = Txt("•  " + x, 12.5, Styles.Soft); l.TextWrapping = TextWrapping.Wrap; l.Margin = new Thickness(4, 4, 0, 0); page.Children.Add(l); }

        int waiting = all.Count(x => x.State == Outbox.State.Waiting), unsent = all.Count(x => !Outbox.Gone(x.State)), sent = all.Count - unsent;
        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; name.Children.Add(Txt(T("Tus informes", "Your reports"), 13.5, bold: true));
        var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (all.Count > 0)
        {
            double kb = all.Sum(x => { try { return new FileInfo(x.File).Length; } catch { return 0; } }) / 1024.0;
            name.Children.Add(Txt(T($"{all.Count} en tu PC · {Math.Max(1, kb):0} KB", $"{all.Count} on your PC · {Math.Max(1, kb):0} KB"), 12, Styles.Soft));
            void Act(string text, bool main, bool can, Action act) { var b = MakeButton(text, (_, _) => act(), main); b.Margin = new Thickness(8, 0, 0, 0); if (!can) { b.IsEnabled = false; b.Opacity = .45; } acts.Children.Add(b); }
            if (unsent > 0 && will == Outbox.Will.Yes) Act(Outbox.Sending ? T("Enviando...", "Sending...") : T($"Enviar todo ({unsent})", $"Send all ({unsent})"), true, Outbox.Ready && !Outbox.Sending, Outbox.SendNow);
            if (sent > 0 && unsent > 0) Act(T($"Borrar enviados ({sent})", $"Delete sent ({sent})"), false, true, () => Outbox.Clear(false));
            Act(T("Borrar todo", "Delete all"), false, true, () =>
            {
                string ask = T($"¿Borrar los {all.Count} informes de tu PC?", $"Delete the {all.Count} reports from your PC?") + (unsent > 0 ? T($" Hay {unsent} sin enviar.", $" {unsent} were not sent.") : "") + T(" Tus peleas guardadas no se tocan.", " Your saved fights are not touched.");
                if (MessageBox.Show(ask, "Lala Overlay", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes) Outbox.Clear(true);
            });
        }
        var title = Spread(name, acts); title.Margin = new Thickness(0, 18, 0, 8); page.Children.Add(title);
        int keep = Outbox.KeepDays;
        if (all.Count > 0)
        {
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(Txt(T("Borrar cada informe después de", "Delete each report after"), 13));
            words.Children.Add(Txt(T("Cuenta desde que se creó o se envió.", "Counted from when it was made or sent."), 11.5, Styles.Soft));
            var pick = Segmented(Outbox.KeepChoices.Select(d => d == 0 ? T("Nunca", "Never") : T($"{d} días", $"{d} days")).ToArray(), Array.IndexOf(Outbox.KeepChoices, keep), i => Outbox.KeepDays = Outbox.KeepChoices[i]);
            pick.VerticalAlignment = VerticalAlignment.Center;
            page.Children.Add(new Border { Padding = new Thickness(14, 9, 10, 9), Margin = new Thickness(0, 0, 0, 10), CornerRadius = new CornerRadius(8), BorderBrush = Hex(Styles.Line), BorderThickness = new Thickness(1), Child = Spread(words, pick) });
        }
        if (Outbox.Failed && waiting > 0) { var n = Txt(T("No se pudo enviar. Se intenta otra vez en unos minutos.", "Could not send. It will try again in some minutes."), 12.5, MissingColor); n.Margin = new Thickness(0, 0, 0, 8); page.Children.Add(n); }
        if (all.Count == 0) { page.Children.Add(Txt(will == Outbox.Will.No ? T("Está apagado: no se prepara ningún informe.", "It is off: no report is made.") : T("Todavía no hay ninguno.", "None yet."), 12.5, Styles.Soft)); return page; }
        if (waiting > 0 && will == Outbox.Will.Yes && !Outbox.Ready) { var n = Txt(T("El envío todavía no está disponible: por ahora solo se guardan en tu PC.", "Sending is not available yet: for now they are only kept on your PC."), 12.5, MissingColor); n.Margin = new Thickness(0, 0, 0, 8); page.Children.Add(n); }
        foreach (var x in all.Take(100))
        {
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(Txt((x.Boss == "" ? T("Pelea sin jefe", "Fight without a boss") : x.Boss) + "  ·  " + Day(x.When) + ", " + x.When.ToString("HH:mm"), 13, bold: true));
            var what = Txt(x.What, 12, Styles.Soft); what.TextWrapping = TextWrapping.Wrap; what.MaxWidth = 440; what.HorizontalAlignment = HorizontalAlignment.Left; left.Children.Add(what);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var state = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
            state.Children.Add(Txt(Outbox.Name(x.State), 12, x.State is Outbox.State.Sent or Outbox.State.Known ? Good : Styles.Soft, align: TextAlignment.Right));
            if (Outbox.Ends(x, keep) is { } ends) { bool soon = ends <= DateTime.Today; state.Children.Add(Txt(soon ? T("Se borra al volver a abrir Lala", "Deleted when Lala opens again") : T("Se borra el ", "Deleted on ") + ends.ToString(ends.Year == DateTime.Today.Year ? T("d 'de' MMMM", "MMMM d") : T("d 'de' MMMM 'de' yyyy", "MMMM d, yyyy"), English ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("es-ES")), 11.5, soon ? MissingColor : Styles.Soft, align: TextAlignment.Right)); }
            right.Children.Add(state);
            var see = MakeButton(T("Ver", "See"), (_, _) => ShowTrouble(x.Text, Foot(x))); see.Margin = new Thickness(0); right.Children.Add(see);
            page.Children.Add(new Border { Padding = new Thickness(14, 9, 10, 9), Margin = new Thickness(0, 0, 0, 6), CornerRadius = new CornerRadius(8), Background = Hex("#1A1B1F"), Child = Spread(left, right) });
        }
        return page;
    }
    /// <summary>What else goes with the text of a report, so nothing that leaves is hidden.</summary>
    static string Foot(Outbox.Item x)
    {
        var j = System.Text.Json.Nodes.JsonNode.Parse(x.Json);
        return Outbox.Name(x.State) + ". " + T("Además del texto lleva", "Besides the text it has") + $": {j["kinds"]} · {T("jefe", "boss")} {j["boss"]} · {T("lugar", "place")} {j["scene"]} · v{j["version"]} · {j["refresh"]} ms · {j["when"]} · {T("número del informe", "report number")} {((string)j["id"])[..8]}…";
    }

    /// <summary>Test: the page with reports, the question and one report open, and the check of the screen with made-up readings.</summary>
    static void TestReports(string folder)
    {
        MeterHistory.FolderOverride = folder; var app = new App(); Styles.Apply(app); app.panel = null; var log = new List<string>();
        void Check(string name, Func<int, double> shown, bool expected, int every = 50, int hide = -1)
        {
            var c = new ScreenCheck(); var f = new object(); ScreenCheck.Stuck s = null;
            for (int t = 0; t < 60000; t += every) { if (hide >= 0 && t > hide && t < hide + 9000) continue; double real = 1e6 + t * 2e4; s = c.Look(f, real, shown(t), 100000 + t, s); }
            log.Add($"{((s != null) == expected ? "OK " : "BAD")} {name}: {(s == null ? "-" : $"{s.Seconds:0.0} s, {s.Shown:0} of {s.Counted:0}")}");
        }
        double Real(int t) => 1e6 + t * 2e4;
        foreach (int e in new[] { 50, 100, 250, 500, 1000 })
        {
            Check($"moving, {e} ms", t => Real(Math.Max(0, t - 1200)), false, e); Check($"stuck since 20 s, {e} ms", t => Real(Math.Min(t, 20000)), true, e);
            Check($"stuck for 4 s, {e} ms", t => Real(t is > 20000 and < 24000 ? 20000 : t), false, e); Check($"hidden for 9 s, {e} ms", t => Real(t), false, e, 20000);
        }
        Check("not on screen", t => -1, false); Check("always a third", t => Real(t) / 3, true);
        File.WriteAllLines(Path.Combine(folder, "pantalla.txt"), log);
        // --do send|sent|all|old: what the buttons (and the cleaning on opening) do, and what is left
        if (Environment.GetCommandLineArgs() is var ar && Array.IndexOf(ar, "--do") is >= 0 and var at && at + 1 < ar.Length)
        {
            switch (ar[at + 1])
            {
                case "load": // a refresh every 100 ms for 17 seconds, with a stop of 2 seconds and the meter hidden for 3
                    var load = new PcLoad(); long from = Environment.TickCount64; bool slept = false, hid = false; double spent = 0;
                    while (Environment.TickCount64 - from is var gone && gone < 17000) { load.Look(gone / 1000.0, Environment.TickCount64, 90); if (gone > 6000 && !slept) { slept = true; System.Threading.Thread.Sleep(2000); } else if (gone > 11000 && !hid) { hid = true; load.Away(); System.Threading.Thread.Sleep(3000); } else System.Threading.Thread.Sleep(100); spent += 1; }
                    File.WriteAllLines(Path.Combine(folder, "carga.txt"), load.Lines(100, 7)); break;
                case "yes": case "no":
                    var root = new Grid(); app.AskOnOpening(root); int before = root.Children.Count; var card = root.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<Border>()).First();
                    ((StackPanel)card.Child).Children.OfType<StackPanel>().First().Children.OfType<Button>().ElementAt(ar[at + 1] == "yes" ? 0 : 1).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    var again = new Grid(); app.AskOnOpening(again); File.WriteAllText(Path.Combine(folder, "pregunta.txt"), $"asked {before}, after the answer {root.Children.Count}, {Outbox.Permission}, next opening {again.Children.Count}"); break;
                case "send": Outbox.SendNow(); for (int i = 0; i < 100 && Outbox.Sending; i++) System.Threading.Thread.Sleep(100); break; case "sent": Outbox.Clear(false); break; case "all": Outbox.Clear(true); break; case "old": Outbox.Clean(); break; }
            File.WriteAllLines(Path.Combine(folder, "quedan.txt"), Outbox.List().Select(x => $"{x.State} {x.When:yyyy-MM-dd} ends {Outbox.Ends(x, Outbox.KeepDays):yyyy-MM-dd}").Append("failed " + Outbox.Failed));
        }
        SavePhoto(new Border { Child = (FrameworkElement)app.ReportsContent(() => { }), Background = Hex("#17191F"), Padding = new Thickness(24) }, Path.Combine(folder, "pagina.png"));
        if (Outbox.List().FirstOrDefault() is { } x) SavePhoto(TroubleView(x.Text, () => { }, Foot(x)), Path.Combine(folder, "uno.png"));
    }
}
