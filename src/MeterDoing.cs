using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Under the boss's life: its break bar, who it is on, and what it is casting.</summary>
public sealed partial class MeterPanel
{
    const double BreakH = 15, LineH = 20, MarkH = 29;
    double DoingH => View.Doing is not { } b ? 0 : (MeterLook.BossMarks ? MarkH : 0) + (MeterLook.ShowBreak && b.Break >= 0 ? BreakH : 0) + (MeterLook.ShowAim ? LineH : 0) + (MeterLook.ShowCast ? LineH : 0);

    double DrawDoing(DrawingContext d, double y)
    {
        if (View.Doing is not { } b) return y;
        var ink = B(Styles.Ink); var soft = B(Styles.Soft); double x = 8, w = W - 16;
        if (MeterLook.ShowBreak && b.Break >= 0)
        {
            var r = new Rect(x, y - 1, w, BreakH - 3); bool broken = b.Broken >= 0;
            d.DrawRoundedRectangle(B("#2E2A1C", .85), null, r, 3, 3);
            if (broken) d.DrawRoundedRectangle(B("#FFE08A", .95), null, r, 3, 3);
            else if (b.Break > 0) d.DrawRoundedRectangle(B("#C9A640", .85), null, new Rect(r.X, r.Y, Math.Max(3, r.Width * b.Break), r.Height), 3, 3);
            Put(d, broken ? T("¡ROTO!  pega ahora", "BROKEN!  hit it now") : "Break", 9.5, broken ? B("#1A1508") : ink, r.X + 6, r.Y, r.Height, Bold);
            Put(d, broken ? $"{b.Broken:0} s" : $"{b.Break * 100:0}%", 9.5, broken ? B("#1A1508") : ink, r.Right - 6, r.Y, r.Height, Bold, right: true);
            y += BreakH;
        }
        if (MeterLook.BossMarks) { DrawMarks(d, y); y += MarkH; }
        if (MeterLook.ShowAim)
        {
            string label = T("Apunta a", "On"); Put(d, label, 10.5, soft, x + 6, y, LineH - 3);
            double nx = x + 14 + Text(label, 10.5, soft).Width; string who = b.Aim == "" ? "–" : b.AimMe ? T("¡TI!", "YOU!") : b.Aim;
            if (b.Aim == "") Put(d, who, 11, soft, nx, y, LineH - 3);
            else
            {
                var color = b.AimMe ? Styles.Parse("#FF5A5A") : ColorOf(b.AimClass); var t = Text(who, 11, ink, Bold); double tw = Math.Min(t.Width, w - (nx - x) - 36);
                d.DrawRoundedRectangle(B(color, b.AimMe ? .55 : .3), null, new Rect(nx, y, tw + 30, LineH - 3), 4, 4);
                if (b.AimClass != 0) { d.PushOpacityMask(Mask(b.AimClass)); d.DrawRectangle(b.AimMe ? ink : B(color), null, new Rect(nx + 6, y + 2, 13, 13)); d.Pop(); }
                Put(d, who, 11, ink, nx + 23, y, LineH - 3, Bold, max: Math.Max(20, tw + 1));
            }
            y += LineH;
        }
        if (MeterLook.ShowCast)
        {
            var r = new Rect(x, y, w, LineH - 3); bool on = b.Cast != 0;
            d.DrawRoundedRectangle(B("#3A2A12", on ? .8 : .35), null, r, 4, 4);
            if (on)
            {
                double share = b.CastLong > 0 ? Math.Clamp(b.CastAge / b.CastLong, 0, 1) : 1, left = b.CastLong - b.CastAge;
                d.DrawRoundedRectangle(B("#F2A030", b.CastLong > 0 ? .8 : .45), null, new Rect(r.X, r.Y, Math.Max(3, r.Width * share), r.Height), 4, 4);
                Put(d, View.CastName, 11, ink, r.X + 6, r.Y, r.Height, Semi, max: r.Width - 54);
                if (b.CastLong > 0 && left > 0) Put(d, left.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s", 11, ink, r.Right - 6, r.Y, r.Height, Bold, right: true);
            }
            y += LineH;
        }
        return y;
    }

    /// <summary>The debuffs on the boss: its picture darkens as it runs out, red when it is about to.</summary>
    void DrawMarks(DrawingContext d, double y)
    {
        const double s = 23, Each = 55; double x = 9; int room = Math.Max(1, (int)((W - 16) / Each)), n = View.Marks.Count > room ? room - 1 : View.Marks.Count;
        if (n == 0 && View.Marks.Count == 0) { Put(d, T("Sin debuffs en el jefe", "No debuffs on the boss"), 10, B("#6E737C"), x + 5, y, s); return; }
        foreach (var m in View.Marks.Take(n))
        {
            var r = new Rect(x, y + 1, s, s); bool timed = m.Total > 0, soon = timed && m.Left < Math.Min(3, m.Total * .3);
            if (IconStore.Get(m.Icon) is { } pic) { d.PushClip(new RectangleGeometry(r, 4, 4)); d.DrawImage(pic, r); if (timed) d.DrawRectangle(B("#000000", .55), null, new Rect(r.X, r.Y, s, s * Math.Clamp(1 - m.Left / m.Total, 0, 1))); d.Pop(); }
            else { d.DrawRoundedRectangle(B("#2A2C31"), null, r, 4, 4); Put(d, m.Name[..1], 11, B(Styles.Ink), r.X + s / 2, r.Y, s, Bold, center: true); }
            d.DrawRoundedRectangle(null, new Pen(B(soon ? "#FF5A5A" : "#FFFFFF", soon ? 1 : .25), soon ? 1.6 : 1), r, 4, 4);
            if (timed) Put(d, $"{Math.Ceiling(m.Left):0} s", 9.5, B(soon ? "#FF8A7A" : Styles.Ink), x + s + 4, y + 1, s, Bold);
            if (m.Stacks > 1) { string t = m.Stacks.ToString(); double tw = t.Length > 1 ? 16 : 12; d.DrawRoundedRectangle(B("#F2C230"), null, new Rect(r.Right + 3 - tw, r.Bottom - 10, tw, 12), 3, 3); Put(d, t, 9, B("#1A1508"), r.Right + 3 - tw / 2, r.Bottom - 10, 12, Bold, center: true); }
            x += Each;
        }
        if (View.Marks.Count > n) Put(d, $"+{View.Marks.Count - n}", 11, B(Styles.Soft), x + 4, y + 1, s, Bold);
    }

    // Who took a mechanic that should be dodged: a red mark with how many hits, after the name.
    static double BadRoom(in MeterView.Row row) => row.Bad == 0 ? 0 : row.Bad > 99 ? 44 : row.Bad > 9 ? 38 : 32;
    void Bad(DrawingContext d, in MeterView.Row row, double size, double x, double right, double y, double h)
    {
        if (row.Bad == 0) return;
        double room = BadRoom(row) - 4, at = Math.Max(x, Math.Min(right - room, x + Text(row.Name == "" ? "?" : row.Name, size, Brushes.White, Semi).Width + 6)), tall = Math.Min(16, h - 4);
        var r = new Rect(at, y + (h - tall) / 2, room, tall); d.DrawRoundedRectangle(B("#D9434E", .95), null, r, 4, 4);
        Put(d, "\u26A0", tall * .64, Brushes.White, r.X + 4, r.Y, tall, Symbols); Put(d, row.Bad.ToString(), tall * .66, Brushes.White, r.Right - 4, r.Y, tall, Bold, right: true);
    }
}
