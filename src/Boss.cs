using static LalaOverlay.Language;

namespace LalaOverlay;

public enum Tone { Alert, Danger, Own, Good, Decoy }
/// <summary>A boss timer. Advice = what to do about it, if known.</summary>
public record TimerBar(string Label, double Remaining, double Total, Tone Tone = Tone.Alert, string Advice = null, bool Pinned = false, IconKind IconKind = IconKind.Clock, double? Fill = null)
{
    /// <summary>Goes in the large panel: about to happen, or pinned there while it lasts.</summary>
    public bool Now => Pinned || Remaining <= TimerPanel.SoonSeconds;
}

/// <summary>
/// Timings and distances of the final fight, measured in five recorded fights. The game does not announce what is
/// coming: it is known from the skill that started and from the opening order, which was always the same.
/// </summary>
public class Boss
{
    public const int Id = 33420, Wind = 881950, Bomb = 881921, Burned = 881915, CloneArrow = 881951, BossArrow = 881919;
    const int Katana = 3340101, BombsSkill = 3340110, SlashSkill = 3340120, Guitar = 3340122, ClonesSkill = 3340124, ArrowsForAll = 3340102, Hiding = 3340130;
    const double WindTime = 30.1;
    // Guitar: it still hit at 18 m and never from 22 m on. Wind: hits up to 8.5 m and the blast did not reach 9.9 m.
    const double GuitarRadius = 22, WindRadius = 11;
    static readonly double[] GuitarWaves = { 1.29, 2.82, 4.27, 5.82 }, Slashes = { 2.75, 5.52, 8.33, 11.12, 13.92 }, AllHits = { 2.4, 5.5 };

    const double No = double.MinValue;
    int currentSkill, slashCount; double since = No, begin = No, wind = No, arrow = No, arrowTime, big = No;
    /// <summary>When the last round of bombs started.</summary>
    public double BombsStart { get; private set; } = No;

    public void OnSkill(int skill, double t)
    {
        if (skill < 3340100 || skill > 3340199) return;
        currentSkill = skill; since = t;
        if (begin == No) begin = t;
        if (skill == SlashSkill) slashCount++;
        if (skill == BombsSkill) BombsStart = t;
        if (skill is SlashSkill or Hiding && big == No) big = t;
    }
    public void OnWind(double t) => wind = t;
    public void OnMark(int what, double t)
    {
        if (what == BossArrow) { arrow = t; arrowTime = 2; }
    }
    public bool Started => begin != No;
    /// <summary>The next slash: when it hits and since when Nappo has been aiming it. The first one hits all around, without aiming.</summary>
    public (double HitsAt, double AimsSince)? NextSlash(double t)
    {
        if (currentSkill != SlashSkill) return null;
        for (int i = 1; i < Slashes.Length; i++) if (t < since + Slashes[i] + .1 && t > since + Slashes[i - 1] + .4) return (since + Slashes[i], since + Slashes[i - 1] + .4);
        return null;
    }

    /// <summary>What is coming, nearest first, and the dangerous radius right now (0 = none).</summary>
    public (List<TimerBar> Bars, double DangerRadius, bool MustLeave) Look(double t, double d)
    {
        var l = new List<TimerBar>();
        void Coming(IconKind i, string n, double moment, double total, Tone c = Tone.Alert, string what = null) { if (moment > t && moment - t <= total + .01) l.Add(new(n, moment - t, total, c, what, IconKind: i)); }
        double elapsed = t - since, radius = 0; bool mustLeave = false;
        string far = T("Quédate lejos", "Stay away"), a25 = T("¡Aléjate a 25 m!", "Get 25 m away!");

        if (currentSkill == Guitar && elapsed < GuitarWaves[^1] + .3)
        {
            radius = GuitarRadius;
            mustLeave = d < radius + 2; // hugging Nappo does not help: sometimes the same wave hits both the center and outside
            int i = Array.FindIndex(GuitarWaves, o => o > elapsed);
            if (i >= 0) Coming(IconKind.Guitar, $"{T("Guitarra", "Guitar")} {i + 1}/{GuitarWaves.Length}", since + GuitarWaves[i], 1.55, Tone.Danger, mustLeave ? a25 : far);
        }
        double blows = wind + WindTime;
        if (wind != No && blows > t)
        {
            bool current = blows - t <= 5, close = d < WindRadius + 1.5;
            Coming(IconKind.Wind, T("Explota el viento", "Wind explodes"), blows, WindTime, Tone.Danger, close ? T("¡Aléjate a 12 m!", "Get 12 m away!") : far);
            if (current && radius == 0) { radius = WindRadius; mustLeave = close; }
        }
        if (currentSkill == ClonesSkill) Coming(IconKind.Decoy, T("Clones con flechas", "Clones with arrows"), since + 3.4, 3.4);
        // The guitar is not announced, but all 5 times it came right after the clones, the hiding phase or slashes that were not the first ones.
        double mayStart = currentSkill switch { ClonesSkill => 8.55, Hiding => 15.06, SlashSkill when slashCount > 1 => 16.1, _ => 0 };
        if (mayStart > 0)
        {
            bool close = d < GuitarRadius + 2;
            Coming(IconKind.Guitar, T("Posible guitarra", "Possible guitar"), since + mayStart, mayStart, Tone.Danger, close ? a25 : far);
            if (elapsed > mayStart - 4.1 && elapsed < mayStart + .35 && radius < GuitarRadius) { radius = GuitarRadius; mustLeave = close; }
        }
        Coming(IconKind.Arrow, T("Flecha hacia ti", "Arrow on you"), arrow + arrowTime, arrowTime, Tone.Own);
        if (currentSkill == SlashSkill) for (int i = 0; i < Slashes.Length; i++) if (Slashes[i] > elapsed) { Coming(IconKind.Slashes, $"{T("Corte", "Slash")} {i + 1}/{Slashes.Length}", since + Slashes[i], 2.8); break; }
        // Hits everyone twice, at any distance: all you can do is have enough health.
        if (currentSkill == ArrowsForAll) for (int i = 0; i < AllHits.Length; i++) if (AllHits[i] > elapsed) { Coming(IconKind.Arrow, $"{T("Flecha a todos", "Arrow hits everyone")} {i + 1}/{AllHits.Length}", since + AllHits[i], 3.1, Tone.Danger, T("¡Cúrate o usa tu defensa!", "Heal or use a defensive!")); break; }
        if (currentSkill == Katana) Coming(IconKind.Katana, T("Golpe de katana", "Katana hit"), since + 2.85, 2.85);
        if (begin != No)
        {
            Coming(IconKind.Wind, T("Viento", "Wind"), begin + 9, 9);
            Coming(IconKind.Katana, "Katana", begin + 15.7, 15.7);
            Coming(IconKind.Spear, T("Lanza", "Spear"), begin + 19.5, 19.5);
            if (big == No) Coming(IconKind.Hiding, T("Cortes o escondite", "Slashes or hiding"), begin + (t < begin + 27.3 ? 27 : 29.6), 29.6);
        }
        l.Sort((a, b) => a.Remaining.CompareTo(b.Remaining));
        return (l, radius, mustLeave);
    }
}
