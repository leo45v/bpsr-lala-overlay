namespace LalaOverlay;

/// <summary>
/// Compares the total damage drawn in the live meter with the one that was counted some seconds before. The numbers move little by little, so they can be behind for a moment, never for long:
/// if they are, they got stuck, and the report of the fight says so.
/// </summary>
public sealed class ScreenCheck
{
    /// <summary>How long the numbers were stuck, and the worst difference: what was seen and what it was.</summary>
    public sealed record Stuck(double Seconds, double Shown, double Counted);
    /// <summary>Milliseconds the screen is given to arrive to a reading, how long it has to be behind, and the longest wait between two looks (the meter was hidden, or the PC busy).</summary>
    const long Late = 3000, Lasts = 3000, Away = 1500;
    readonly Queue<(long At, double Total)> read = new(); object fight; double due = -1, last; long since = -1, looked;

    /// <param name="counted">The total just read from the fight.</param>
    /// <param name="shown">The total drawn last (-1: the live fight is not on screen).</param>
    public Stuck Look(object of, double counted, double shown, long now, Stuck before)
    {
        if (of == null || shown < 0 || !ReferenceEquals(of, fight) || counted < last || now - looked > Away) { read.Clear(); due = -1; since = -1; }
        fight = of; last = counted; looked = now; if (of == null || shown < 0) return before;
        read.Enqueue((now, counted)); while (read.Count > 0 && now - read.Peek().At >= Late) due = read.Dequeue().Total;
        if (due <= 0 || shown >= due * .99) { since = -1; return before; }
        if (since < 0) since = now;
        if (now - since < Lasts) return before;
        double secs = (now - since) / 1000.0;
        return before != null && 1 - before.Shown / before.Counted > 1 - shown / due ? before with { Seconds = Math.Max(before.Seconds, secs) } : new(Math.Max(before?.Seconds ?? 0, secs), shown, due);
    }
}
