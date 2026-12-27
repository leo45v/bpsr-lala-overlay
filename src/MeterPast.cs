using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>The earlier fights, in a list of its own beside the meter: the meter stays in sight. Green: the boss died; red: it did not, with the life it had left.</summary>
public sealed class PastPanel : FrameworkElement
{
    const double W = 330, Top = 64, Row = 27, DayH = 19;
    static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), Semi = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), Glyphs = new("Segoe MDL2 Assets");
    public Action<int> FightClicked; public Action CloseClicked;
    MeterView view = new(); readonly List<(Rect Box, Action Do)> spots = new(); double at; int drawn; double dpi = 1;
    public PastPanel() { Width = W; Height = 340; Cursor = Cursors.Arrow; }

    public void Set(MeterView v, double height)
    {
        view = v; var h = new HashCode(); h.Add(v.Fight); h.Add(v.Lit); h.Add(height); h.Add(DateTime.Today); h.Add(MeterLook.Style); h.Add(MeterLook.Back); h.Add(MeterLook.Corner); h.Add(English); h.Add(Styles.Accent); foreach (var x in v.History) h.Add(x);
        int now = h.ToHashCode(); if (now == drawn) return;
        drawn = now; Height = height; InvalidateVisual();
    }
    public void ToTop() { at = 0; InvalidateVisual(); }

    static string DayOf(DateTime d) => d.Date == DateTime.Today ? "" : d.Date == DateTime.Today.AddDays(-1) ? T("Ayer", "Yesterday") : d.ToString("d MMM", CultureInfo.CurrentCulture);
    double Tall { get { double y = 0; string day = ""; foreach (var f in view.History) { var d = DayOf(f.When); if (d != day) { day = d; y += DayH; } y += Row; } return y; } }
    double Put(DrawingContext d, string s, double size, Brush b, double x, double y, double h, Typeface f, bool right = false, double max = 0)
    {
        var t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, size, b, dpi); if (max > 0) { t.MaxTextWidth = max; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; }
        d.DrawText(t, new Point(right ? x - t.Width : x, y + (h - t.Height) / 2)); return t.Width;
    }

    protected override void OnRender(DrawingContext d)
    {
        static SolidColorBrush B(string h, double a = 1) => MeterPanel.B(h, a);
        dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; spots.Clear();
        var ink = B(Styles.Ink); var soft = B(Styles.Soft); var color = Styles.Parse(Styles.Accent); var accent = MeterPanel.B(color); int style = MeterLook.Style;
        double r = MeterLook.Corner >= 0 ? MeterLook.Corner : style == 1 ? 3 : 8;
        d.DrawRoundedRectangle(B(style == 3 ? "#0B0C12" : "#121418", Math.Clamp((style == 1 ? .97 : .88) * MeterLook.Back, .01, 1)), style == 3 ? new Pen(MeterPanel.B(color, .85), 1.2) : new Pen(B("#FFFFFF", .08), 1), new Rect(0, 0, W, Height), r, r);
        Put(d, T("Peleas anteriores", "Past fights"), 12.5, ink, 12, 6, 20, Bold);
        Put(d, "\uE8BB", 9, soft, W - 12, 6, 20, Glyphs, true); spots.Add((new Rect(W - 30, 2, 28, 28), () => CloseClicked?.Invoke()));
        var live = new Rect(8, 32, W - 16, 26); bool on = view.Fight == -1;
        d.DrawRoundedRectangle(on ? MeterPanel.B(color, .16) : B("#FFFFFF", .05), on ? new Pen(MeterPanel.B(color, .75), 1) : null, live, 5, 5);
        d.DrawEllipse(B("#43D17A"), null, new Point(live.X + 13, live.Y + 13), 3.5, 3.5); Put(d, T("Pelea actual", "Current fight"), 12, ink, live.X + 24, live.Y, live.Height, Semi); spots.Add((live, () => FightClicked?.Invoke(-1)));
        double room = Height - Top - 6, all = Tall; at = Math.Clamp(at, 0, Math.Max(0, all - room));
        if (view.History.Count == 0) Put(d, T("Todavía no hay peleas", "No fights yet"), 11.5, soft, 14, Top + 4, 20, Semi);
        d.PushClip(new RectangleGeometry(new Rect(0, Top - 2, W, room + 2)));
        double y = Top - at; string day = "";
        foreach (var f in view.History)
        {
            var its = DayOf(f.When); if (its != day) { day = its; if (y > Top - DayH && y < Height) Put(d, day.ToUpper(CultureInfo.CurrentCulture), 9, soft, 12, y + 2, 16, Bold); y += DayH; }
            if (y > Top - Row && y < Height)
            {
                var q = new Rect(8, y, W - 18, Row - 3); int i = f.Index; bool lit = view.Fight == i || view.Lit == i;
                d.DrawRoundedRectangle(lit ? MeterPanel.B(color, .18) : B("#FFFFFF", .04), lit ? new Pen(MeterPanel.B(color, .7), 1) : null, q, 4, 4);
                var (killed, life) = view.Ends.GetValueOrDefault(i, (-1, -1.0));
                d.DrawRoundedRectangle(B(killed == 1 ? "#43D17A" : killed == 0 ? "#FF7A6B" : "#5A5F68"), null, new Rect(q.X, q.Y + 4, 3, q.Height - 8), 1.5, 1.5);
                double right = q.Right - 7; Put(d, MeterLook.Short(f.Dps), 12, accent, right, y, q.Height, Bold, true); right -= 48;
                right -= Put(d, f.When.ToString("t", CultureInfo.CurrentCulture) + " · " + MeterLook.Clock(f.Seconds), 10.5, soft, right, y, q.Height, Semi, true) + 6;
                if (killed == 0 && life > 0) right -= Put(d, $"{Math.Max(1, life * 100):0}%", 10.5, B("#FF7A6B"), right, y, q.Height, Bold, true) + 6;
                string name = f.Test != "" ? f.Test : f.Boss == "" ? T("Combate", "Fight") : f.Boss;
                Put(d, name, 12, f.Test == "" && f.Boss == "" ? soft : ink, q.X + 9, y, q.Height, Semi, false, Math.Max(20, right - q.X - 9));
                var seen = Rect.Intersect(q, new Rect(0, Top, W, room)); if (!seen.IsEmpty) spots.Add((seen, () => FightClicked?.Invoke(i)));
            }
            y += Row;
        }
        d.Pop();
        if (all > room) { double tall = Math.Max(18, room * room / all); d.DrawRoundedRectangle(B("#FFFFFF", .28), null, new Rect(W - 5, Top + (room - tall) * at / (all - room), 2.5, tall), 1.2, 1.2); }
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { var p = e.GetPosition(this); foreach (var (box, act) in spots) if (box.Contains(p)) { e.Handled = true; act(); return; } }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { at -= Math.Sign(e.Delta) * Row * 2; InvalidateVisual(); e.Handled = true; }
}

public partial class App
{
    PastPanel pastPanel; Overlay pastWin; DateTime pastNewest;
    /// <summary>The list beside the meter, while it is open and the meter is on screen.</summary>
    void DrawPast(MeterView v)
    {
        if (!meterHistory || !meterWin.IsVisible) { if (pastWin is { IsVisible: true }) pastWin.Hide(); return; }
        if (pastWin == null)
        {
            pastPanel = new PastPanel { FightClicked = i => meterPanel?.FightClicked(i), CloseClicked = () => meterPanel?.HistoryClicked() };
            pastWin = new Overlay(pastPanel, "Lala fights (overlay)", () => { }) { Clickable = true };
            meterWin.LocationChanged += (_, _) => PlacePast(); meterWin.SizeChanged += (_, _) => PlacePast();
        }
        // A fight that has just ended: the ones that leave the memory are looked for on disk again.
        var newest = v.History.Count > 0 ? v.History[0].When : default; if (newest != pastNewest) { bool first = pastNewest == default; pastNewest = newest; if (!first) ListSaved(); }
        pastWin.Opacity = opacity; pastPanel.Opacity = MeterLook.Opacity; if (pastWin.Zoom != meterWin.Zoom) pastWin.Zoom = meterWin.Zoom;
        pastPanel.Set(v, Math.Clamp(meterPanel.Height, 340, 620));
        PlacePast(); if (!pastWin.IsVisible) { pastPanel.ToTop(); pastWin.Show(); PlacePast(); }
    }
    /// <summary>To the left of the meter; when it does not fit there, to the right. Always whole inside the screen.</summary>
    void PlacePast()
    {
        if (pastWin == null || meterWin == null || !meterHistory) return;
        var s = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(meterWin).Handle).Bounds; var k = VisualTreeHelper.GetDpi(meterWin);
        var screen = new Rect(s.X / k.DpiScaleX, s.Y / k.DpiScaleY, s.Width / k.DpiScaleX, s.Height / k.DpiScaleY); var (left, top) = Beside(new Rect(meterWin.Left, meterWin.Top, meterWin.Box.Width, meterWin.Box.Height), pastWin.Box, screen);
        if (Math.Abs(pastWin.Left - left) > .5 || double.IsNaN(pastWin.Left)) pastWin.Left = left; if (Math.Abs(pastWin.Top - top) > .5 || double.IsNaN(pastWin.Top)) pastWin.Top = top;
    }
    public static (double Left, double Top) Beside(Rect meter, Size list, Rect screen)
    {
        const double gap = 6; double before = meter.Left - gap - list.Width, after = meter.Right + gap;
        double left = before >= screen.Left ? before : after + list.Width <= screen.Right || meter.Left - screen.Left < screen.Right - meter.Right ? after : before;
        return (Math.Max(screen.Left, Math.Min(left, screen.Right - list.Width)), Math.Max(screen.Top, Math.Min(meter.Top, screen.Bottom - list.Height)));
    }
}
