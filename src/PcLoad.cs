using System.Diagnostics;
using System.Runtime.InteropServices;
using static LalaOverlay.Language;
namespace LalaOverlay;

/// <summary>
/// How busy the PC was during a fight, for its report: numbers that got stuck are usually a busy PC, and with this it can be told from an error of the app.
/// It looks once every five seconds, so it takes nothing from the game.
/// </summary>
public sealed class PcLoad
{
    public const long Every = 5000;
    [StructLayout(LayoutKind.Sequential)] struct Memory { public uint Length, Load; public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended; }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory m);

    /// <summary>One look: the second of the fight, the share of the whole processor taken by the app and by everything, the memory of the app and the free one (MB), the game's FPS (-1 unknown).</summary>
    public readonly record struct Sample(double T, double Mine, double All, long Used, long Free, int Fps);
    readonly List<Sample> samples = new(); public int Draws; public double Slowest, SlowestAt;
    long drawn = -1, at = -1, idleWas, allWas; double mineWas;

    /// <summary>Each time the meter is refreshed.</summary>
    public void Look(double second, long now, int fps)
    {
        Draws++;
        if (drawn >= 0 && now - drawn > Slowest) { Slowest = now - drawn; SlowestAt = second; }
        drawn = now;
        if (at >= 0 && now - at < Every) return;
        try
        {
            using var me = Process.GetCurrentProcess(); double mine = me.TotalProcessorTime.TotalMilliseconds; if (!GetSystemTimes(out long idle, out long kernel, out long user)) return;
            var m = new Memory { Length = (uint)Marshal.SizeOf<Memory>() }; GlobalMemoryStatusEx(ref m); long all = kernel + user;
            if (at >= 0 && all > allWas && samples.Count < 720) samples.Add(new(second, (mine - mineWas) * 10000 / (all - allWas), 1 - (double)(idle - idleWas) / (all - allWas), me.PrivateMemorySize64 >> 20, (long)(m.Free >> 20), fps));
            at = now; mineWas = mine; idleWas = idle; allWas = all;
        }
        catch (Exception x) when (x is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
    /// <summary>The meter is not on screen: the time until it comes back is not a slow refresh.</summary>
    public void Away() => drawn = -1;

    /// <param name="every">Milliseconds between refreshes, as chosen.</param>
    /// <param name="near">A second of the fight to look at closely (NaN: none).</param>
    public IEnumerable<string> Lines(int every, double near = double.NaN)
    {
        if (Draws == 0) { yield return T("El medidor no estuvo a la vista", "The meter was not on screen"); yield break; }
        yield return T($"Se refrescó {Draws} veces, cada {every} ms · la espera más larga: {Slowest / 1000:0.0} s, en {Trouble.At(SlowestAt)}", $"Refreshed {Draws} times, every {every} ms · the longest wait: {Slowest / 1000:0.0} s, at {Trouble.At(SlowestAt)}");
        if (samples.Count == 0) yield break;
        string Two(Func<Sample, double> of) => $"{samples.Average(of) * 100:0} % ({T("máximo", "at most")} {samples.Max(of) * 100:0} %)";
        yield return T("Procesador", "Processor") + $": {Two(x => x.All)} · Lala: {samples.Average(x => x.Mine) * 100:0.0} % ({T("máximo", "at most")} {samples.Max(x => x.Mine) * 100:0.0} %) · {Environment.ProcessorCount} " + T("núcleos", "cores");
        var fps = samples.Where(x => x.Fps > 0).ToList();
        yield return T("Memoria", "Memory") + $": Lala {samples.Max(x => x.Used)} MB · " + T("libre", "free") + $" {samples.Min(x => x.Free)} MB" + (fps.Count == 0 ? "" : $" · FPS {fps.Average(x => x.Fps):0} ({T("mínimo", "at least")} {fps.Min(x => x.Fps)})");
        if (!double.IsNaN(near) && samples.Where(x => Math.Abs(x.T - near) <= 15).ToList() is { Count: > 0 } then)
            yield return T("Cuando se quedó quieto", "When it got stuck") + $": {T("procesador", "processor")} {then.Max(x => x.All) * 100:0} % · Lala {then.Max(x => x.Mine) * 100:0.0} %" + (then.Any(x => x.Fps > 0) ? $" · FPS {then.Where(x => x.Fps > 0).Min(x => x.Fps)}" : "");
    }
}
