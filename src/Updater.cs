using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LalaOverlay;

/// <summary>Looks for a new version and installs it. Only accepts what is signed with our key.</summary>
public static class Updater
{
    /// <summary>"user/repository" the versions come from. Empty: never looks for anything.</summary>
    const string Repo = "leo45v/bpsr-lala-overlay";
    const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEZ37VbXiJpvTrnY6Oxh5vxDz9tqxUBY3wIxb7NZzQsEjfn261tS6LOZeQWclbKtoQuebagvK5BlTUh78ORk4zig==";
    const string Label = "LalaOverlay.zip";
    static readonly string[] PackageFiles = { "LalaOverlay.exe", "LalaOverlay.dll", "ZstdSharp.dll", "LalaOverlay.runtimeconfig.json", "LalaOverlay.deps.json", "README.txt" };

    public static string Origin = Repo == "" ? null : $"https://github.com/{Repo}/releases/latest/download/";
    public static Version Current => typeof(Updater).Assembly.GetName().Version;
    /// <summary>The app ships in two forms: a single .exe, or the folder in the zip. Each one updates with its own file.</summary>
    static readonly bool SingleFile = !File.Exists(Path.Combine(AppContext.BaseDirectory, "LalaOverlay.dll"));
    static string OnOwnUpdate => Path.GetFileName(Environment.ProcessPath);
    public record Release(Version Version, string Footprint);
    static readonly HttpClient net = MakeClient();
    static HttpClient MakeClient() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 50_000_000 }; h.DefaultRequestHeaders.UserAgent.ParseAdd("LalaOverlay"); return h; }

    /// <summary>The last search could not reach the versions (no internet, or the site did not answer).</summary>
    public static bool Unreachable { get; private set; }
    public static async Task<Release> Search()
    {
        if (Origin == null) return null;
        try
        {
            Unreachable = false;
            using var j = JsonDocument.Parse(await net.GetStringAsync(Origin + "version.json"));
            string v = j.RootElement.GetProperty("version").GetString(), z = j.RootElement.GetProperty("zip").GetString(), x = j.RootElement.GetProperty("exe").GetString();
            using var k = ECDsa.Create(); k.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
            if (!k.VerifyData(Encoding.UTF8.GetBytes(v + "\n" + z + "\n" + x), Convert.FromBase64String(j.RootElement.GetProperty("signature").GetString()), HashAlgorithmName.SHA256)) return null;
            return Version.Parse(v) > new Version(Current.Major, Current.Minor, Current.Build) ? new(Version.Parse(v), SingleFile ? x : z) : null;
        }
        catch { Unreachable = true; return null; } // no internet or no releases: keep using this one
    }

    /// <summary>Downloads, verifies and swaps the files. If anything fails it leaves everything as it was and throws.</summary>
    public static async Task Install(Release n, string folder)
    {
        // Asks again: a newer version may have come out since the app looked, and its files would not match the old one.
        n = await Search() ?? throw new InvalidDataException("no release");
        var zip = await net.GetByteArrayAsync(Origin + (SingleFile ? "LalaOverlay.exe" : Label));
        if (!Convert.ToHexString(SHA256.HashData(zip)).Equals(n.Footprint, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("hash");
        var newFiles = new Dictionary<string, byte[]>();
        if (SingleFile) newFiles[OnOwnUpdate] = zip;
        else using (var z = new ZipArchive(new MemoryStream(zip)))
            foreach (var e in z.Entries.Where(e => PackageFiles.Contains(e.Name)))
            {
                using var s = e.Open(); var m = new MemoryStream(); s.CopyTo(m); newFiles[e.Name] = m.ToArray();
            }
        if (!SingleFile && (!newFiles.ContainsKey("LalaOverlay.exe") || !newFiles.ContainsKey("LalaOverlay.dll"))) throw new InvalidDataException("content");
        // Windows allows renaming files in use: the previous one stays as .old and the new one takes its place.
        foreach (var (f, b) in newFiles) File.WriteAllBytes(Path.Combine(folder, f + ".new"), b);
        var ready = new List<(string File, string Kept)>();
        try
        {
            foreach (var f in newFiles.Keys)
            {
                string r = Path.Combine(folder, f);
                ready.Add((r, File.Exists(r) ? SetAside(r) : null));
                File.Move(r + ".new", r);
            }
        }
        catch
        {
            foreach (var (r, kept) in ready) if (kept != null) File.Move(kept, r, true);
            throw;
        }
    }

    /// <summary>Renames the file in use to .old. If that one is taken by another copy of the app that is still running, to .old2 and so on.</summary>
    static string SetAside(string file)
    {
        for (int i = 1; ; i++)
        {
            string kept = file + ".old" + (i == 1 ? "" : i.ToString());
            try { File.Move(file, kept, true); return kept; } catch (Exception x) when (i < 9 && File.Exists(kept) && x is (IOException or UnauthorizedAccessException)) { }
        }
    }

    public static void Relaunch(string folder, string[] args)
    {
        var p = new ProcessStartInfo(Path.Combine(folder, SingleFile ? OnOwnUpdate : "LalaOverlay.exe")) { UseShellExecute = false, WorkingDirectory = folder };
        for (int i = 0; i < args.Length; i++) if (args[i] == "--after") i++; else p.ArgumentList.Add(args[i]);
        p.ArgumentList.Add("--after"); p.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(p);
    }
}
