using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// The reports of fights where something did not add up, to be sent to who makes the app. Nothing leaves this PC unless the player said yes.
/// Each one is kept in a file with exactly what is sent, so it can be read before and after.
/// </summary>
public static class Outbox
{
    /// <summary>Where they are sent. Empty: they wait here.</summary>
    const string Mailbox = "https://lala-buzon.lala-overlay.workers.dev";
    public enum Will { NotAsked, Yes, No }
    /// <summary>Waiting, sent, already known (it only added one to the count), kept here because the player said no, refused by the mailbox.</summary>
    public enum State { Waiting, Sent, Known, Kept, Refused }
    public sealed record Item(string File, State State, DateTime When, string Boss, string What, string Text, string Json, DateTime Since);
    const int MostWaiting = 40, MostText = 11000;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture; static readonly object writing = new();
    public static string Folder => Path.Combine(MeterHistory.FolderOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo"), "enviados");
    static string WillFile => Path.Combine(Folder, "permiso.txt");
    /// <summary>Something changed in the list.</summary>
    public static event Action Changed;

    public static Will Permission
    {
        get { try { return File.ReadAllText(WillFile).Trim() switch { "si" => Will.Yes, "no" => Will.No, _ => Will.NotAsked }; } catch { return Will.NotAsked; } }
        set
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllText(WillFile, value == Will.Yes ? "si" : "no"); } catch { return; }
            // What was waiting for the answer is not sent later, if they change their mind: that is only for new ones.
            if (value == Will.No) foreach (var x in List()) if (x.State == State.Waiting) Mark(x, State.Kept);
            Changed?.Invoke(); if (value == Will.Yes) Send();
        }
    }

    /// <summary>The address: the one of the app or, for tests, the one in a file; only a secure one or this same PC.</summary>
    static string Address
    {
        get
        {
            string a = Mailbox; try { string f = Path.Combine(Folder, "buzon.txt"); if (File.Exists(f)) a = File.ReadAllText(f).Trim(); } catch { }
            return Uri.TryCreate(a, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http" && u.IsLoopback) ? a.TrimEnd('/') : "";
        }
    }
    public static bool Ready => Address != "";

    /// <summary>Notes a fight where something was odd.</summary>
    public static void Add(DateTime when, IReadOnlyList<string> kinds, int boss, string bossName, int scene, int refresh, string text)
    {
        if (kinds.Count == 0 || Permission == Will.No) return;
        try
        {
            var v = Updater.Current; if (text.Length > MostText) text = text[..MostText] + "\n…";
            var j = new JsonObject { ["id"] = Guid.NewGuid().ToString("N"), ["kinds"] = string.Join("+", kinds.Distinct().OrderBy(x => x, StringComparer.Ordinal)), ["boss"] = boss, ["bossName"] = bossName, ["scene"] = scene, ["version"] = $"{v.Major}.{v.Minor}.{v.Build}", ["refresh"] = refresh, ["when"] = when.ToString("yyyy-MM-dd HH:mm:ss", Inv), ["text"] = text };
            lock (writing)
            {
                Directory.CreateDirectory(Folder); if (List().Count(x => x.State == State.Waiting) >= MostWaiting) return;
                string name = Path.Combine(Folder, when.ToString("yyyy-MM-dd_HHmmss", Inv)), file = name + ".txt"; for (int i = 2; File.Exists(file); i++) file = $"{name}-{i}.txt";
                File.WriteAllText(file, State.Waiting + "\n" + j.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            }
            Changed?.Invoke(); Send();
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } // no room or no permission: the fight itself is kept apart
    }

    static Item Read(string file)
    {
        try
        {
            string all = File.ReadAllText(file); int cut = all.IndexOf('\n'); if (cut < 0 || !Enum.TryParse(all[..cut].Trim(), out State state)) return null;
            string json = all[(cut + 1)..]; var j = JsonNode.Parse(json); string text = (string)j["text"];
            return new(file, state, DateTime.ParseExact((string)j["when"], "yyyy-MM-dd HH:mm:ss", Inv), (string)j["bossName"], text.Split('\n')[0], text, json, File.GetLastWriteTime(file));
        }
        catch { return null; } // half written or not ours
    }
    /// <summary>The reports, the newest first.</summary>
    public static List<Item> List() { try { return !Directory.Exists(Folder) ? new() : Directory.GetFiles(Folder, "????-??-??_*.txt").OrderByDescending(x => x, StringComparer.Ordinal).Select(Read).Where(x => x != null).ToList(); } catch { return new(); } }
    static void Mark(Item x, State state) { try { lock (writing) if (File.Exists(x.File)) File.WriteAllText(x.File, state + "\n" + x.Json); } catch { } } // deleted meanwhile: it does not come back

    static readonly HttpClient net = new() { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 10_000 };
    static int sending; static long again;
    public static bool Sending => Volatile.Read(ref sending) == 1;
    /// <summary>The last try could not reach the mailbox.</summary>
    public static bool Failed { get; private set; }
    /// <summary>The player asks to send everything that has not been sent, now.</summary>
    public static void SendNow()
    {
        if (Permission != Will.Yes || !Ready || Sending) return;
        foreach (var x in List()) if (x.State == State.Kept) Mark(x, State.Waiting);
        again = 0; Send(); Changed?.Invoke();
    }
    /// <summary>Sends what is waiting, one by one. Without internet they wait ten minutes for the next try.</summary>
    public static void Send() { if (Permission == Will.Yes && Ready && Environment.TickCount64 >= again && Interlocked.Exchange(ref sending, 1) == 0) Task.Run(SendAll); }
    static async Task SendAll()
    {
        Failed = false;
        try
        {
            foreach (var x in List().Where(x => x.State == State.Waiting).Reverse())
            {
                if (Permission != Will.Yes) return; // turned off meanwhile
                using var body = new StringContent(x.Json, Encoding.UTF8, "application/json"); using var r = await net.PostAsync(Address + "/informe", body);
                int code = (int)r.StatusCode;
                if (code == 200) Mark(x, (await r.Content.ReadAsStringAsync()).Contains("\"conocido\"") ? State.Known : State.Sent);
                else if (code is 400 or 413) Mark(x, State.Refused); // it will never take this one
                else { again = Environment.TickCount64 + 600_000; Failed = true; return; }
                Changed?.Invoke();
            }
        }
        catch { again = Environment.TickCount64 + 600_000; Failed = true; }
        finally { Volatile.Write(ref sending, 0); Changed?.Invoke(); }
    }

    /// <summary>Days a report is kept on this PC, sent or not (0: until the player deletes it). Each one has its own count, from the day it was made or, once sent, from the day it was sent.</summary>
    public static readonly int[] KeepChoices = { 7, 15, 30, 60, 90, 0 };
    static string KeepFile => Path.Combine(Folder, "dias.txt");
    public static int KeepDays
    {
        get { try { return int.TryParse(File.ReadAllText(KeepFile), out int d) && KeepChoices.Contains(d) ? d : 30; } catch { return 30; } }
        set { try { Directory.CreateDirectory(Folder); File.WriteAllText(KeepFile, value.ToString(Inv)); } catch { } Changed?.Invoke(); }
    }
    /// <summary>The day it is deleted; null: never. Never before that day.</summary>
    public static DateTime? Ends(Item x, int days) => days == 0 ? null : x.Since.Date.AddDays(days);
    /// <summary>Deletes the ones whose day came: only when the app opens, so after choosing fewer days there is time to change it back.</summary>
    public static void Clean() { int days = KeepDays; Delete(x => Ends(x, days) <= DateTime.Today); }
    public static bool Gone(State s) => s is State.Sent or State.Known or State.Refused;
    static void Delete(Func<Item, bool> which)
    {
        bool any = false;
        foreach (var x in List().Where(which)) try { lock (writing) File.Delete(x.File); any = true; } catch { } // open in another program: the next time
        if (any) Changed?.Invoke();
    }
    /// <summary>Deletes the ones already sent, or all of them. Only the reports of this folder.</summary>
    public static void Clear(bool all) => Delete(x => all || Gone(x.State));
    /// <summary>With the fights the player deletes go their reports.</summary>
    public static void Forget(int days) => Delete(x => days == 0 || x.When.Date < DateTime.Today.AddDays(-days));

    public static string Name(State s) => s switch { State.Sent => T("Enviado", "Sent"), State.Known => T("Ya conocido: solo se contó", "Already known: only counted"), State.Kept => T("No se envió", "Not sent"), State.Refused => T("No se aceptó", "Not accepted"), _ => Permission == Will.NotAsked ? T("Espera tu permiso", "Waits for your permission") : T("Por enviar", "To be sent") };
}
