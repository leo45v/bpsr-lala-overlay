using System.Globalization;
using System.Windows;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>One line of the party panel: who carries what. Left counts down in seconds; Fill is the part of the bar that is full.</summary>
public record PartyRow(string Name, string What, IconKind IconKind, Tone Tone, double? Left = null, double Fill = 1, bool Mine = false, bool Tank = false, bool Wheel = false, int Fallen = 0, string Stack = null, string Orbs = null);

/// <summary>Who in the party carries each mechanic.</summary>
public class PartyPanel : FrameworkElement
{
    const double Wide = 270, Row = 23, Title = 20; const int Most = 20;
    static SolidColorBrush B(byte a, byte r, byte g, byte b) { var s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    static readonly Brush Backdrop = B(165, 12, 16, 24), Ink = B(255, 255, 255, 255), Soft = B(255, 178, 188, 204), Gold = B(255, 255, 220, 120);
    static readonly Brush RedInk = B(200, 190, 44, 44), Violet = B(200, 122, 60, 196), Blue = B(200, 38, 96, 164), Pink = B(200, 180, 42, 136), Green = B(200, 28, 128, 70), Alarm = B(255, 255, 104, 92);
    static readonly Typeface F = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    List<PartyRow> rows = new(); List<(string Of, List<PartyRow> Dying, List<PartyRow> Safe)> stacks = new();
    public PartyPanel() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); Width = Wide; Height = Row; }
    public void Set(List<PartyRow> l)
    {
        // Who stands in each shared mark goes first and apart: those about to die on a line of their own, the others two by two.
        stacks = l.Where(r => r.Stack != null).GroupBy(r => r.Stack).Select(g => (g.Key, g.Where(r => r.Tone == Tone.Danger).ToList(), g.Where(r => r.Tone != Tone.Danger).ToList())).ToList();
        rows = l.Where(r => r.Stack == null).Take(Most).ToList();
        Height = 8 + rows.Count * Row + rows.Select(Section).Distinct().Count() * Title + stacks.Sum(s => Title + (s.Dying.Count + (s.Safe.Count + 1) / 2) * Row);
        InvalidateVisual();
    }

    static int Section(PartyRow r) => r.Orbs != null ? -3 : r.Fallen > 0 ? r.Fallen - 3 : r.IconKind == IconKind.Dark ? 7 : r.IconKind == IconKind.Crystal ? 8 : r.Wheel ? 0 : r.Tank ? 4 : r.IconKind switch { IconKind.Slashes => 3, IconKind.Figure => 2, IconKind.Bomb => 5, _ => 1 };

    static double Text(DrawingContext d, string s, double x, double y, double size, Brush c, double room, bool right = false)
    {
        var f = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, F, size, c, 1.25) { MaxTextWidth = Math.Max(10, room), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        d.DrawText(f, new Point(right ? x - f.Width : x, y - f.Height / 2));
        return f.Width;
    }

    protected override void OnRender(DrawingContext d)
    {
        if (rows.Count + stacks.Count == 0) return;
        d.DrawRoundedRectangle(Backdrop, null, new Rect(0, 0, Width, Height), 8, 8);
        double y = 4;
        foreach (var (of, dying, safe) in stacks)
        {
            int n = dying.Count + safe.Count; double left = dying.Concat(safe).Min(r => r.Left ?? 0);
            double time = Text(d, Math.Ceiling(left).ToString("0") + " s", Wide - 9, y + Title / 2, 13, dying.Count > 0 ? Alarm : Gold, 40, true);
            Text(d, T($"Stack de {of} · {n} dentro", $"Stack on {of} · {n} inside"), 9, y + Title / 2, 13, dying.Count > 0 ? Alarm : Gold, Wide - 26 - time); y += Title;
            foreach (var r in dying)
            {
                var box = new Rect(6, y + 1, Wide - 12, Row - 2); d.DrawRoundedRectangle(RedInk, null, box, 4, 4);
                Text(d, "\u26A0", box.X + 5, y + Row / 2, 14, Gold, 20);
                double name = Text(d, r.Name, box.X + Row + 2, y + Row / 2, 13, r.Mine ? Gold : Ink, 118);
                Text(d, r.What, box.Right - 6, y + Row / 2, 12, Ink, box.Width - Row - name - 14, true); y += Row;
            }
            for (int i = 0; i < safe.Count; i++)
            {
                double w = (Wide - 16) / 2; var box = new Rect(6 + i % 2 * (w + 4), y + 1, w, Row - 2); d.DrawRoundedRectangle(Green, null, box, 4, 4);
                Text(d, safe[i].Name, box.X + 7, y + Row / 2, 13, safe[i].Mine ? Gold : Ink, w - 12); if (i % 2 == 1 || i == safe.Count - 1) y += Row;
            }
        }
        foreach (var group in rows.GroupBy(Section).OrderBy(g => g.Key == 5 ? 1.5 : g.Key))
        {
            // The title of the swords turns into the warning while somebody is about to blow.
            var danger = group.Key == 3 ? group.Where(r => r.Tone == Tone.Danger).ToList() : new();
            if (danger.Count > 0)
            {
                int soonest = (int)Math.Ceiling(danger.Min(r => r.Left ?? 15));
                Text(d, danger.Count > 1 ? T($"¡PELIGRO! {danger.Count} por explotar · {soonest} s", $"DANGER! {danger.Count} about to blow · {soonest} s") : T($"¡PELIGRO! Explota {danger[0].Name}", $"DANGER! {danger[0].Name} is about to blow"), 9, y + Title / 2, 13, Alarm, Wide - 18);
            }
            else if (group.First().Orbs is { } orbs) Text(d, orbs, 9, y + Title / 2, 13, group.Any(r => r.Tone == Tone.Danger) ? Alarm : Gold, Wide - 18);
            else Text(d, group.Key switch { -2 => T("Lo que te mató", "What killed you"), -1 => T("Murieron por lo mismo", "Killed by the same thing"), 0 => T("Rueda de runas", "Rune wheel"), 1 => T("Pizza y lanza", "Pizza and spear"), 2 => T("Los sigue un clon", "Chased by a clone"), 5 => T("Orbes · ya comieron, no repetir", "Orbs · soaked, not again"), 8 => T("Ice Echo · cargas", "Ice Echo · stacks"), 7 => T("Sin · cargas y castigo", "Sin · stacks and punishment"), 3 => T("Espadas · explotan a 15, a 0 s o al saltar", "Swords · blow at 15, at 0 s or on a jump"), _ => "Tanks" }, 9, y + Title / 2, 12, Soft, Wide - 18); y += Title;
            foreach (var r in group)
            {
                var box = new Rect(6, y + 1, Wide - 12, Row - 2);
                var tone = r.Tone switch { Tone.Danger => RedInk, Tone.Own => Violet, Tone.Decoy => Pink, Tone.Good => Green, _ => Blue };
                d.PushClip(new RectangleGeometry(box, 4, 4));
                d.DrawRectangle(tone, null, new Rect(box.X, box.Y, box.Width * Math.Clamp(r.Fill, 0, 1), box.Height));
                d.Pop();
                Icons.Draw(d, r.IconKind, box.X, box.Y, box.Height);
                double used = r.Left is { } s ? Text(d, Math.Ceiling(s).ToString("0"), box.Right - 6, y + Row / 2, 13, Ink, 40, true) + 8 : 0;
                double name = Text(d, r.Name, box.X + Row + 4, y + Row / 2, 13, r.Mine ? Gold : Ink, r.What == "" ? Wide - Row - 24 : r.Fallen > 0 ? 150 : 108);
                Text(d, r.What, box.Right - 6 - used, y + Row / 2, 12, r.Mine ? Gold : Ink, box.Width - Row - name - used - 18, true);
                y += Row;
            }
        }
    }

    public static List<PartyRow> Sample => new()
    {
        new("Ana", "Pizza", IconKind.Cone, Tone.Danger, 3, .75), new("Luis", T("Clon detrás", "Clone chasing"), IconKind.Figure, Tone.Decoy), new(T("Tú", "You"), T("¡PELIGRO! 12/15", "DANGER! 12/15"), IconKind.Slashes, Tone.Danger, 9, 1, true),
        new("Marta", T("Vulnerable x2", "Vulnerable x2"), IconKind.Shield, Tone.Danger, 31, .77, Tank: true), new("Leo", T("Libre", "Ready"), IconKind.Shield, Tone.Good, Tank: true)
    };
}
